namespace BookTranslator.Specs.Steps;

/// <summary>A folder per scenario; Reqnroll disposes it with the scenario container.</summary>
public sealed class TempFolder : IDisposable
{
    public string Path { get; } =
        Directory.CreateDirectory(System.IO.Path.Combine(System.IO.Path.GetTempPath(), "bt-specs-" + Guid.NewGuid().ToString("N"))).FullName;

    public string File(params string[] parts) => System.IO.Path.Combine([Path, .. parts]);

    public void Dispose()
    {
        if (!Directory.Exists(Path)) return;
        foreach (var folder in new DirectoryInfo(Path).EnumerateDirectories("*", SearchOption.AllDirectories))
            folder.Attributes &= ~FileAttributes.ReadOnly;
        Directory.Delete(Path, recursive: true);
    }
}
