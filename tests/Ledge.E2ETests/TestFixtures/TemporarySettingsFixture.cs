namespace Ledge.E2ETests.TestFixtures;

public sealed class TemporarySettingsFixture : IDisposable
{
    public string DirectoryPath { get; }
    public string SettingsPath { get; }

    public TemporarySettingsFixture()
    {
        DirectoryPath = Path.Combine(Path.GetTempPath(), "Ledge_Tests_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(DirectoryPath);
        SettingsPath = Path.Combine(DirectoryPath, "settings.json");
    }

    public void WriteRawJson(string content)
    {
        File.WriteAllText(SettingsPath, content);
    }

    public void CorruptFile()
    {
        File.WriteAllText(SettingsPath, "{ \"TopOffsetDelta\": 12.5, \"CollapsedWidth\": [INVALID_JSON_STREAM... ");
    }

    public void CreateEmptyFile()
    {
        File.WriteAllBytes(SettingsPath, Array.Empty<byte>());
    }

    public string ReadCurrentJson()
    {
        return File.Exists(SettingsPath) ? File.ReadAllText(SettingsPath) : string.Empty;
    }

    public bool FileExists => File.Exists(SettingsPath);

    public bool BackupExists => File.Exists(SettingsPath + ".bak");

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(DirectoryPath))
            {
                Directory.Delete(DirectoryPath, recursive: true);
            }
        }
        catch
        {
            // Ignore transient file lock exceptions during cleanup
        }
    }
}
