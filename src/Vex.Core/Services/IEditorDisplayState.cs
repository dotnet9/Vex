namespace Vex.Core.Services;

public interface IEditorDisplayState
{
    event EventHandler? Changed;

    double EditorFontSize { get; }

    bool ShowLineNumbers { get; }

        bool EnableAutoPair { get; }

    void Update(double editorFontSize, bool showLineNumbers, bool enableAutoPair);
}
