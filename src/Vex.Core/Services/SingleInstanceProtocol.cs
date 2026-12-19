namespace Vex.Core.Services;

public enum ForwardVerb
{
    Open,
    OpenFolder,
    NewDocument,
}

public sealed record ForwardCommand(ForwardVerb Verb, string FullPath);

public static class SingleInstanceProtocol
{
    public const string EndLine = "END";
    public const string AcknowledgementLine = "ACK";

    private const string OpenVerb = "open";
    private const string FolderVerb = "folder";
    private const string NewVerb = "new";

    public static string Encode(ForwardCommand command)
    {
        var verb = command.Verb switch
        {
            ForwardVerb.Open => OpenVerb,
            ForwardVerb.OpenFolder => FolderVerb,
            ForwardVerb.NewDocument => NewVerb,
            _ => throw new ArgumentOutOfRangeException(nameof(command), command.Verb, null),
        };
        return verb + "\t" + command.FullPath;
    }

    public static ForwardCommand? Decode(string line)
    {
        if (string.IsNullOrEmpty(line)) return null;
        var separator = line.IndexOf('\t');
        if (separator < 0) return null;
        var verb = line[..separator] switch
        {
            OpenVerb => ForwardVerb.Open,
            FolderVerb => ForwardVerb.OpenFolder,
            NewVerb => ForwardVerb.NewDocument,
            _ => (ForwardVerb?)null,
        };
        if (verb is null) return null;
        return new ForwardCommand(verb.Value, line[(separator + 1)..]);
    }
}
