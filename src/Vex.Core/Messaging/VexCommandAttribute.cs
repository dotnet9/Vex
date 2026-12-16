namespace Vex.Core.Messaging;

[AttributeUsage(AttributeTargets.Field, AllowMultiple = false)]
public sealed class VexCommandAttribute : Attribute
{
        public string Group { get; }

        public string Label { get; }

        public string Gesture { get; set; } = string.Empty;

    public VexCommandAttribute(string group, string label)
    {
        Group = group;
        Label = label;
    }
}
