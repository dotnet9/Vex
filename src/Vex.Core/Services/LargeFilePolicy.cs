using System;

namespace Vex.Core.Services;

public enum LargeFileLevel
{
    Notice,
    Warning,
}

public sealed record LargeFileAdvice(long Length, LargeFileLevel Level)
{
    public double Megabytes => Length / (1024d * 1024d);
}

public static class LargeFilePolicy
{
    public const long NoticeBytes = 10L * 1024 * 1024;
    public const long WarningBytes = 50L * 1024 * 1024;

    public static LargeFileAdvice? Advise(long length)
    {
        if (length < NoticeBytes) return null;
        return new LargeFileAdvice(length, length >= WarningBytes ? LargeFileLevel.Warning : LargeFileLevel.Notice);
    }
}
