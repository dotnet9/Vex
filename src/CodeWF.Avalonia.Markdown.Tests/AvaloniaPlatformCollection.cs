using Avalonia;
using global::Avalonia.Headless;

using Xunit;

namespace CodeWF.Avalonia.Markdown.Tests;

public sealed class AvaloniaPlatformFixture
{
    private static readonly HeadlessUnitTestSession Session = StartSession();

    private static HeadlessUnitTestSession StartSession()
    {
        
        CodeWF.Toolkit.Logging.Logger.Initialize(new CodeWF.Toolkit.Logging.LoggerOptions
        {
            MinimumLevel = Microsoft.Extensions.Logging.LogLevel.Warning,
            EnableConsole = false,
        });
        return HeadlessUnitTestSession.StartNew(typeof(TestEntryPoint), AvaloniaTestIsolationLevel.PerAssembly);
    }

        public void Run(Action action) => Session.Dispatch(action, CancellationToken.None).GetAwaiter().GetResult();

        public T Run<T>(Func<T> action) => Session.Dispatch(action, CancellationToken.None).GetAwaiter().GetResult();

    public Task RunAsync(Func<Task> action) => Session.Dispatch(async () =>
    {
        await action();
        return true;
    }, CancellationToken.None)
        
        .ContinueWith(task => task.GetAwaiter().GetResult(), CancellationToken.None,
            TaskContinuationOptions.None, TaskScheduler.Default);

    public sealed class TestEntryPoint
    {
        public static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure<Application>()
            .UseSkia()
            .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false })
            .AfterSetup(_ => Application.Current!.Styles.Add(
                new global::CodeWF.Avalonia.Markdown.Themes.MarkdownThemes()));
    }
}

[CollectionDefinition("AvaloniaPlatform")]
public sealed class AvaloniaPlatformCollection : ICollectionFixture<AvaloniaPlatformFixture>
{
}
