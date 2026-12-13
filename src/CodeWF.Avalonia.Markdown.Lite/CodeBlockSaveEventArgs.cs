namespace CodeWF.Avalonia.Markdown.Controls;

public sealed class CodeBlockSaveEventArgs : EventArgs
{
    public CodeBlockSaveEventArgs(string code, string? language, string? path, string suggestedFileName)
    {
        Code = code;
        Language = language;
        Path = path;
        SuggestedFileName = suggestedFileName;
    }

    public string Code { get; }

    public string? Language { get; }

        public string? Path { get; }

    public string SuggestedFileName { get; }

        public bool Handled { get; set; }
}
