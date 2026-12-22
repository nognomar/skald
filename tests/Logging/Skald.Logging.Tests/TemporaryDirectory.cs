namespace Skald.Logging.Tests;

internal sealed class TemporaryDirectory : IDisposable
{
    private readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory("skald-logging-tests-");

    public void Dispose()
    {
        _directory.Delete(recursive: true);
    }

    public string GetPath(params string[] segments)
    {
        return Path.Combine([_directory.FullName, .. segments]);
    }
}
