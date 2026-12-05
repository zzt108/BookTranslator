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
    public TrayIcon(string url, Func<bool> isJobRunning, Func<Task> exit, ILogger logger)
    {
        _thread = new Thread(() => Run(url, isJobRunning, exit, logger)) { IsBackground = true, Name = "tray" };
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

    private void Run(string url, Func<bool> isJobRunning, Func<Task> exit, ILogger logger)
    {
        using var invoker = new Control();
        _ = invoker.Handle; // create it on this thread, so Dispose can reach the message loop
        _invoker = invoker;
        _context = new ApplicationContext();

        using var menu = new ContextMenuStrip();
        using var icon = new NotifyIcon
        {
            Icon = System.Drawing.SystemIcons.Application,
            Text = "BookTranslator",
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

        _ready.Set();
        Application.Run(_context);
        icon.Visible = false;
    }
}
