using System;
using System.IO;
using CodeWF.Toolkit.EventBus;
using Vex.Core.Messaging;

namespace Vex;

public static class BusVerification
{
    public static int Run(string outputFile)
    {
        var probe = new Probe();
        EventBus.Default.Subscribe(probe);
        EventBus.Default.Publish(new MarkdownTextChangedCommand("总线自验正文", 1, 1, 1));
        var ok = probe.Captured is not null
                 && probe.Captured.Markdown == "总线自验正文"
                 && probe.Captured.LineCount == 1;
        EventBus.Default.Unsubscribe(probe);

        var directory = Path.GetDirectoryName(Path.GetFullPath(outputFile));
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }
        File.WriteAllText(outputFile, ok ? "PASS" : "FAIL");
        return ok ? 0 : 2;
    }

    private sealed class Probe
    {
        public MarkdownTextChangedCommand? Captured;

        [EventHandler]
        public void Handle(MarkdownTextChangedCommand command) => Captured = command;
    }
}
