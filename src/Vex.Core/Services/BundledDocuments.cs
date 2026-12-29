namespace Vex.Core.Services;

public static class BundledDocuments
{
    internal static string FolderOverride { get; set; } = string.Empty;

    public static string SamplesFolder => Path.Combine(Folder, "samples");

    public static string Folder
    {
        get
        {
            if (FolderOverride.Length > 0) return FolderOverride;
            var resources = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "Resources", "docs"));
            return OperatingSystem.IsMacOS() && Directory.Exists(resources)
                ? resources : Path.Combine(AppContext.BaseDirectory, "docs");
        }
    }

    public static string GetPath(string fileName)
    {
        var path = Path.Combine(Folder, fileName);
        if (!File.Exists(path)) throw new FileNotFoundException("Bundled document is missing.", path);
        return path;
    }
}
