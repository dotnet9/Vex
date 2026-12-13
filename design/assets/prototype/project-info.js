                                        
window.VexProject = {
  "version": "2.4.1.0",
  "releaseDate": "2026-12-11",
  "website": "https://vex.codewf.com/",
  "copyright": "Copyright © 2026 CodeWF · 维刻 Vex",
  "repository": "https://github.com/dotnet9/Vex",
  "license": "MIT",
  "components": [
    "ModelContextProtocol",
    "Microsoft.NET.Test.Sdk",
    "xunit.v3",
    "xunit.runner.visualstudio",
    "ModelContextProtocol.AspNetCore",
    "ModelContextProtocol.Core",
    "AnimatedImage.Avalonia",
    "Mermaider",
    "Svg.Controls.Skia.Avalonia",
    "Sylinko.CSharpMath.Avalonia",
    "TextMateSharp",
    "TextMateSharp.Grammars",
    "CodeWF.Avalonia.Controls",
    "CodeWF.Avalonia.DataGrid",
    "CodeWF.Avalonia.Lang",
    "CodeWF.Toolkit.Core",
    "CodeWF.Toolkit.Lang",
    "CodeWF.Toolkit.EventBus",
    "CodeWF.Toolkit.Files",
    "CodeWF.Toolkit.Logging",
    "Avalonia",
    "Avalonia.AvaloniaEdit",
    "Avalonia.Controls.ColorPicker",
    "Avalonia.Controls.DataGrid",
    "Avalonia.Desktop",
    "Avalonia.Headless",
    "Svg.Skia",
    "Avalonia.Skia",
    "Markdig",
    "Microsoft.CodeAnalysis.BannedApiAnalyzers",
    "Irihi.Ursa.Themes.Semi",
    "PdfPig",
    "ReverseMarkdown",
    "ReactiveUI.Avalonia",
    "Semi.Avalonia",
    "Semi.Avalonia.ColorPicker",
    "Semi.Avalonia.AvaloniaEdit",
    "System.Reactive",
    "LibGit2Sharp",
    "System.Security.Cryptography.ProtectedData",
    "Microsoft.SourceLink.GitHub",
    "VC-LTL",
    "YY-Thunks"
  ]
};
if (window.VEX_DATA) Object.assign(VEX_DATA.metadata, {version: VexProject.version, copyright: VexProject.copyright});
document.addEventListener("DOMContentLoaded", () => {
  document.querySelectorAll("[data-project-components]").forEach(el => el.textContent = VexProject.components.join(" · "));
  document.querySelectorAll("[data-project-website]").forEach(el => el.href = VexProject.website);
});
