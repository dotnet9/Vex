using CodeWF.Toolkit.EventBus;
using Vex.Core.Messaging;
using Xunit;

namespace Vex.Tests.UiVerification;

[Collection("VexSequential")]
public sealed class BusVerificationTests
{
    [Fact]
    public void TextChangedReachesSubscriber()
    {
        var probe = new Probe();
        EventBus.Default.Subscribe(probe);
        try
        {
            EventBus.Default.Publish(new MarkdownTextChangedCommand("总线自验正文", 1, 1, 1) { DocumentSource = Guid.NewGuid() });
            Assert.NotNull(probe.Captured);
            Assert.Equal("总线自验正文", probe.Captured.Markdown);
            Assert.Equal(1, probe.Captured.LineCount);
        }
        finally
        {
            EventBus.Default.Unsubscribe(probe);
        }
    }

    private sealed class Probe
    {
        public MarkdownTextChangedCommand? Captured;

        [EventHandler]
        public void Handle(MarkdownTextChangedCommand command) => Captured = command;
    }
}
