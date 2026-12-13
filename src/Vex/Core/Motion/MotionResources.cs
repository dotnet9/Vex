using Avalonia;
using Avalonia.Controls;

namespace Vex.Core.Motion;

public static class MotionModes
{
    public const string Full = "full", Reduced = "reduced", Off = "off";

        public static double Scale(string? mode) => mode switch
    {
        Reduced => .35,
        Off => 0,
        _ => 1,
    };
}

public static class MotionResources
{
    public const string FastKey = "MotionDurationFast";
    public const string MidKey = "MotionDurationMid";
    public const string SlowKey = "MotionDurationSlow";
    public const string EnabledKey = "VexMotionEnabled";

        public static readonly TimeSpan Mid = TimeSpan.FromMilliseconds(220);

    private static readonly (string Key, TimeSpan Duration)[] Tokens =
    [
        (FastKey, TimeSpan.FromMilliseconds(140)),
        (MidKey, Mid),
        (SlowKey, TimeSpan.FromMilliseconds(260))
    ];

        public static bool IsEnabled { get; private set; } = true;

        public static double Scale { get; private set; } = 1;

    public static event Action? Changed;

        public static void Apply(string mode) => Apply(MotionModes.Scale(mode));

        public static void Apply(double scale)
    {
        Scale = scale;
        IsEnabled = scale > 0;
        if (Application.Current is { } app)
        {
            Apply(app.Resources, scale);
        }
        Changed?.Invoke();
    }

        public static void Apply(IResourceDictionary resources, double scale)
    {
        resources[EnabledKey] = scale > 0;
        foreach (var (key, duration) in Tokens)
        {
            resources[key] = TimeSpan.FromMilliseconds(duration.TotalMilliseconds * scale);
        }
    }
}
