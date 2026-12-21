using System.Runtime.InteropServices;

namespace StreamMark.Core.Model;

/// <summary>
/// 64 位内容指纹。块模型的结构化比较只用于判断"渲染结果是否需要更新"，
/// 用指纹代替逐字段深比较，避免在不可变数组上反复遍历。
/// </summary>
internal struct Fingerprint
{
    private const ulong Offset = 14695981039346656037UL;
    private const ulong Prime = 1099511628211UL;

    private ulong _hash;

    public static Fingerprint Create() => new() { _hash = Offset };

    public readonly ulong Value => _hash;

    public void Add(int value)
    {
        unchecked
        {
            _hash ^= (uint)value;
            _hash *= Prime;
        }
    }

    public void Add(ulong value)
    {
        unchecked
        {
            _hash ^= value;
            _hash *= Prime;
        }
    }

    public void Add(string? value)
    {
        if (value is null)
        {
            Add(-1);
            return;
        }
        Add(value.Length);
        unchecked
        {
            var span = value.AsSpan();
            // Mix 4 chars (8 bytes) per iteration via ulong reinterpretation
            var words = MemoryMarshal.Cast<char, ulong>(span);
            for (var i = 0; i < words.Length; i++)
            {
                _hash ^= words[i];
                _hash *= Prime;
            }
            for (var i = words.Length * 4; i < span.Length; i++)
            {
                _hash ^= span[i];
                _hash *= Prime;
            }
        }
    }
}
