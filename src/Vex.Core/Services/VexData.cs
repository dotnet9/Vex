namespace Vex.Core.Services;

public static class VexData
{
    private const string PortableFolderName = "Vex-data";

    private static string? _root;

    public static string Root
    {
        get
        {
            if (_root is not null) return _root;
            var portable = Path.Combine(AppContext.BaseDirectory, PortableFolderName);
            _root = Directory.Exists(portable)
                ? portable
                : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Vex");
            return _root;
        }
    }

    internal static void ResetForTests() => _root = null;

    internal static void SetRootForTests(string root) => _root = root;
}
