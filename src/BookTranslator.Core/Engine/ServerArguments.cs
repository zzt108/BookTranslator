using System.Globalization;
using System.Text;

namespace BookTranslator.Core.Engine;

public static class ServerArguments
{
    public static IReadOnlyList<string> Build(ModelProfile profile, string modelPath, int port)
    {
        var server = profile.Server;
        var args = new List<string> { "-m", modelPath, "-ngl", Text(server.GpuLayers) };
        if (server.CpuMoeLayers is int moe) args.AddRange(["--n-cpu-moe", Text(moe)]);
        args.AddRange(["-c", Text(server.ContextSize)]);
        if (server.Jinja) args.Add("--jinja");
        args.AddRange(["--host", "127.0.0.1", "--port", Text(port)]);
        if (RefusedArgument(server.ExtraArgs) is { } refused)
            throw new InvalidOperationException(Refusal(refused));
        args.AddRange(Split(server.ExtraArgs));
        return args;
    }

    /// <summary>The first extra argument the app refuses, or null.</summary>
    public static string? RefusedArgument(string? extraArgs) => Split(extraArgs).FirstOrDefault(IsBinding);

    public static string Refusal(string argument) =>
        $"The extra argument {argument} is not allowed: the app sets the server's address and port.";

    /// <summary>The app owns the binding: the server must stay on the loopback address.</summary>
    private static bool IsBinding(string argument) =>
        argument.Split('=')[0] is "--host" or "--port";

    /// <summary>Splits on white space; a quoted part stays together and loses its quotes.</summary>
    private static IEnumerable<string> Split(string? text)
    {
        var current = new StringBuilder();
        bool quoted = false, any = false;
        foreach (var c in text ?? "")
        {
            if (c == '"') { quoted = !quoted; any = true; }
            else if (char.IsWhiteSpace(c) && !quoted)
            {
                if (any) yield return current.ToString();
                current.Clear();
                any = false;
            }
            else { current.Append(c); any = true; }
        }
        if (any) yield return current.ToString();
    }

    private static string Text(int value) => value.ToString(CultureInfo.InvariantCulture);
}

public static class ModelPaths
{
    /// <summary>The model's file: the profile's local path, or <c>models\&lt;repo&gt;\&lt;file&gt;</c>.</summary>
    public static string Resolve(ModelRef model, string modelsRoot)
    {
        if (!string.IsNullOrWhiteSpace(model.LocalPath)) return model.LocalPath;
        if (string.IsNullOrWhiteSpace(model.Repo) || string.IsNullOrWhiteSpace(model.File))
            throw new InvalidOperationException("The profile names no model.");

        // The file must stay in its repository's folder, and that folder in the models folder.
        var root = Path.GetFullPath(modelsRoot);
        var repository = Path.GetFullPath(Path.Combine(root, model.Repo));
        var path = Path.GetFullPath(Path.Combine(repository, model.File));
        return IsUnder(repository, root) && IsUnder(path, repository)
            ? path
            : throw new InvalidOperationException("The model name points outside the models folder.");
    }

    private static bool IsUnder(string path, string folder) =>
        path.StartsWith(folder + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
}
