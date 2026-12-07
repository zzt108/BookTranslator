using System.Drawing;
using System.Windows.Forms;

namespace BookTranslator.App.Hosting;

/// <summary>The notification area icon, on an STA thread with its own message loop.</summary>
public sealed class TrayIcon : IDisposable
{
    private readonly Thread _thread;
    private readonly ManualResetEventSlim _ready = new();
    private Control? _invoker;
    private ApplicationContext? _context;

    /// <param name="isJobRunning">Exit asks for confirmation when this is true.</param>
    /// <param name="exit">Stops the job, the engine and the app.</param>
    public TrayIcon(string url, TrayTooltip tooltip, Func<bool> isJobRunning, Func<Task> exit, ILogger logger)
    {
        _thread = new Thread(() => Run(url, tooltip, isJobRunning, exit, logger)) { IsBackground = true, Name = "tray" };
        _thread.SetApartmentState(ApartmentState.STA);
        _thread.Start();
        _ready.Wait();
    }

    public static void ShowError(string message) =>
        MessageBox.Show(message, "BookTranslator", MessageBoxButtons.OK, MessageBoxIcon.Error);

    public void Dispose()
    {
        if (_invoker is { IsHandleCreated: true } invoker) invoker.BeginInvoke(() => _context!.ExitThread());
        _thread.Join(TimeSpan.FromSeconds(5));
        _ready.Dispose();
    }

    /// <returns>Null when the resource is missing: a build mistake that must not stop the app.</returns>
    private static Icon? LoadIcon(ILogger logger)
    {
        using var stream = typeof(TrayIcon).Assembly.GetManifestResourceStream("BookTranslator.app.ico");
        if (stream is not null) return new Icon(stream, SystemInformation.SmallIconSize); // the entry that fits the DPI
        logger.LogWarning("The embedded app icon is missing; the system icon is used.");
        return null;
    }

    private void Run(string url, TrayTooltip tooltip, Func<bool> isJobRunning, Func<Task> exit, ILogger logger)
    {
        using var invoker = new Control();
        _ = invoker.Handle; // create it on this thread, so Dispose can reach the message loop
        _invoker = invoker;
        _context = new ApplicationContext();

        using var menu = new ContextMenuStrip();
        using var image = LoadIcon(logger); // disposed after the NotifyIcon that shows it
        using var icon = new NotifyIcon
        {
            Icon = image ?? SystemIcons.Application,
            ContextMenuStrip = menu,
            Visible = true,
        };
        menu.Items.Add("Open", null, (_, _) => Open());
        menu.Items.Add("Exit", null, (_, _) => Exit());
        icon.DoubleClick += (_, _) => Open();

        void Open()
        {
            try { Shell.Open(url); }
            catch (Exception ex) { logger.LogError(ex, "The browser did not open."); }
        }

        async void Exit()
        {
            if (isJobRunning() && MessageBox.Show(
                    "A translation job is running. Stop it and exit?", "BookTranslator",
                    MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes)
                return;
            // Shutting down takes a while: an icon that stays would offer to open a server that no longer answers.
            icon.Visible = false;
            try { await exit(); }
            catch (Exception ex)
            {
                logger.LogError(ex, "Exit failed.");
                icon.Visible = true;
            }
        }

        void SetText()
        {
            // On the message loop an exception would open the WinForms crash dialog.
            try
            {
                var text = tooltip.Current;
                if (icon.Text != text) icon.Text = text;
            }
            catch (Exception ex) { logger.LogWarning(ex, "The tray tooltip was not updated."); }
        }

        // The notifiers call from any thread; the NotifyIcon belongs to this one.
        void Refresh()
        {
            if (!invoker.IsHandleCreated) return;
            try { invoker.BeginInvoke(SetText); }
            catch (InvalidOperationException) { } // shutting down: the handle is gone (or disposed)
        }

        tooltip.Changed += Refresh;
        _context.ThreadExit += (_, _) => tooltip.Changed -= Refresh;
        SetText();

        _ready.Set();
        Application.Run(_context);
        icon.Visible = false;
    }
}
