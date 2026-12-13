using System.Runtime.CompilerServices;

using global::Avalonia.Metadata;

[assembly: XmlnsPrefix("https://codewf.com", "markdown")]


[assembly: XmlnsDefinition("https://codewf.com", "CodeWF.Avalonia.Markdown")]
[assembly: XmlnsDefinition("https://codewf.com", "CodeWF.Avalonia.Markdown.Controls")]
[assembly: XmlnsDefinition("https://codewf.com", "CodeWF.Avalonia.Markdown.Rendering")]


[assembly: XmlnsDefinition("https://codewf.com", "CodeWF.Avalonia.Markdown.Images")]
[assembly: XmlnsDefinition("https://codewf.com", "CodeWF.Avalonia.Markdown.MathRendering")]
[assembly: XmlnsDefinition("https://codewf.com", "CodeWF.Avalonia.Markdown.Mermaid")]
[assembly: XmlnsDefinition("https://codewf.com", "CodeWF.Avalonia.Markdown.Editor")]
[assembly: XmlnsDefinition("https://codewf.com", "CodeWF.Avalonia.Markdown.Editor.Controls")]
[assembly: XmlnsDefinition("https://codewf.com", "CodeWF.Avalonia.Markdown.Editor.Controls.Wysiwyg")]
[assembly: XmlnsDefinition("https://codewf.com", "CodeWF.Avalonia.Markdown.Editor.Services")]
[assembly: XmlnsDefinition("https://codewf.com", "CodeWF.Avalonia.Markdown.Themes")]

[assembly: InternalsVisibleTo("CodeWF.Avalonia.Content.Tests")]
[assembly: InternalsVisibleTo("CodeWF.Avalonia.Markdown.Tests")]
[assembly: InternalsVisibleTo("UiVerification")]


[assembly: InternalsVisibleTo("Vex")]
