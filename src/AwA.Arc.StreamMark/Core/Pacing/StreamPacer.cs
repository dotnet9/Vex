using System.Globalization;

namespace StreamMark.Core.Pacing;

/// <summary>流式文本的入场释放粒度。</summary>
public enum StreamRevealUnit
{
    /// <summary>逐字素簇（逐字母 / 逐汉字）释放（默认）。</summary>
    Letter,

    /// <summary>逐词释放：英文按单词 + 尾随空白，中日韩按词块/标点释放。</summary>
    Word,

    /// <summary>逐短语/逐句释放：按逗号、句号、分号、换行等句读边界整句释放。</summary>
    Phrase,
}

/// <summary>节奏预设：目标落后时间越短，显示越贴近网络到达，越长越平滑。</summary>
public enum PacingPreset
{
    /// <summary>目标落后约 40ms。</summary>
    Responsive,
    /// <summary>目标落后约 120ms（默认）。</summary>
    Balanced,
    /// <summary>目标落后约 200ms。</summary>
    Smooth,
}

public sealed record StreamPacerOptions
{
    public static StreamPacerOptions Default { get; } = new();

    public PacingPreset Preset { get; init; } = PacingPreset.Balanced;

    /// <summary>流式释放粒度：逐字母（Letter）、逐词（Word）或逐短语/逐句（Phrase）。</summary>
    public StreamRevealUnit Unit { get; init; } = StreamRevealUnit.Letter;

    /// <summary>
    /// 可选固定释放速率（字符/秒，例如 110）。设为正数时按稳定速率放出文本；
    /// 为 null 时使用自适应网络到达速率平滑算法。
    /// </summary>
    public double? CharsPerSecond { get; init; }

    /// <summary>任何字符从到达到显示的最长等待时间（仅自适应模式生效）。</summary>
    public TimeSpan MaxLag { get; init; } = TimeSpan.FromMilliseconds(400);

    /// <summary>流结束后放完剩余积压的时间范围（仅自适应模式生效）。</summary>
    public TimeSpan MinDrain { get; init; } = TimeSpan.FromMilliseconds(180);

    public TimeSpan MaxDrain { get; init; } = TimeSpan.FromMilliseconds(520);

    /// <summary>
    /// 积压中已经包含完整的块（遇到空行）时，直接放出到最后一个空行，只对最后一个未完成的块做逐字平滑。
    /// 适合网络突发很大的情况（例如恢复连接后一次到达多个段落）。默认关闭。
    /// </summary>
    public bool SkipCompletedBlocks { get; init; }

    /// <summary>积压超过这个字符数时直接放出（例如一次性粘贴的大段文本）。</summary>
    public int BypassThreshold { get; init; } = 4096;

    /// <summary>记录显示时间的最近批次数（每次 <see cref="StreamPacer.Tick"/> 放出的一批文本为一个批次，供渐显动画使用）。</summary>
    public int RevealHistory { get; init; } = 256;

    internal TimeSpan TargetLag => Preset switch
    {
        PacingPreset.Responsive => TimeSpan.FromMilliseconds(40),
        PacingPreset.Smooth => TimeSpan.FromMilliseconds(200),
        _ => TimeSpan.FromMilliseconds(120),
    };
}

/// <summary>
/// 把突发的网络分片整理成平滑的显示节奏。纯算法、无计时器：调用方在到达文本时调用 <see cref="Push"/>，
/// 在每个动画帧调用 <see cref="Tick"/> 取出本帧应显示的文本。时间由调用方传入，便于测试。
/// </summary>
/// <remarks>
/// 速率 = max(到达速率的滑动平均, 积压 / 目标落后时间)，并保证任何字符的等待不超过 <see cref="StreamPacerOptions.MaxLag"/>；
/// 流结束后在 180–520ms 内放完剩余积压。只在字素簇边界切分，中日韩文字逐字显示。
/// 非线程安全：Push 与 Tick 应在同一线程（通常是界面线程）调用。
/// </remarks>
public sealed class StreamPacer
{
    private readonly StreamPacerOptions _options;
    // 滑动头指针的字符缓冲：释放前缀只推进 _head，避免每帧 StringBuilder.ToString() 与 Remove(0, cut) 搬移
    private char[] _buffer = [];
    private int _head;
    private int _tail;
    private readonly Queue<(long End, TimeSpan Time)> _arrivals = new();
    private readonly long[] _revealOffsets;
    private readonly TimeSpan[] _revealTimes;
    private int _revealHead;
    private int _revealCount;

    private long _arrived;
    private long _revealed;
    private double _carry;
    private double _rate;
    private TimeSpan? _lastPush;
    private TimeSpan? _lastTick;
    private bool _finished;
    private double _drainRate;

    public StreamPacer(StreamPacerOptions? options = null)
    {
        _options = options ?? StreamPacerOptions.Default;
        _revealOffsets = new long[Math.Max(1, _options.RevealHistory)];
        _revealTimes = new TimeSpan[_revealOffsets.Length];
    }

    /// <summary>已到达的总字符数。</summary>
    public long Arrived => _arrived;

    /// <summary>已显示的总字符数。</summary>
    public long Revealed => _revealed;

    public long Backlog => _arrived - _revealed;

    public bool IsFinished => _finished;

    /// <summary>已结束且积压全部放完。</summary>
    public bool IsDrained => _finished && Backlog == 0;

    /// <summary>当前平滑后的到达速率（字符/秒）。</summary>
    public double ArrivalRate => _rate;

    /// <summary>当前生效的节奏速率（字符/秒）：固定速率优先，否则返回平滑后的到达速率。</summary>
    public double EffectiveRate => _options.CharsPerSecond is > 0 and var fixedRate
        ? fixedRate
        : (_rate > 0 ? _rate : 110.0);

    /// <summary>当前配置的释放粒度。</summary>
    public StreamRevealUnit Unit => _options.Unit;

    public void Push(ReadOnlySpan<char> text, TimeSpan now)
    {
        if (text.IsEmpty)
        {
            return;
        }
        if (_finished)
        {
            throw new InvalidOperationException("The stream has finished.");
        }
        if (_lastPush is { } last && now > last)
        {
            var instant = text.Length / Math.Max((now - last).TotalSeconds, 0.001);
            _rate = _rate == 0 ? instant : _rate * 0.8 + instant * 0.2;
        }
        _lastPush = now;
        if (Backlog == 0)
        {
            // 空闲之后的第一帧：不能把空闲时长当作这一帧的间隔（否则会一次放出全部积压）
            _lastTick = null;
        }
        AppendPending(text);
        _arrived += text.Length;
        _arrivals.Enqueue((_arrived, now));
    }

    private int PendingLength => _tail - _head;

    private void AppendPending(ReadOnlySpan<char> text)
    {
        var pending = PendingLength;
        var needed = _tail + text.Length;
        if (needed > _buffer.Length)
        {
            if (_head > 0 && pending + text.Length <= _buffer.Length)
            {
                Array.Copy(_buffer, _head, _buffer, 0, pending);
                _head = 0;
                _tail = pending;
            }
            else
            {
                var nextSize = Math.Max(256, Math.Max(pending + text.Length, _buffer.Length * 2));
                var next = new char[nextSize];
                if (pending > 0)
                {
                    Array.Copy(_buffer, _head, next, 0, pending);
                }
                _buffer = next;
                _head = 0;
                _tail = pending;
            }
        }
        text.CopyTo(_buffer.AsSpan(_tail));
        _tail += text.Length;
    }

    /// <summary>流结束：固定速率模式继续按设定速率放完；自适应模式在 MinDrain–MaxDrain 内放完。</summary>
    public void Finish(TimeSpan now)
    {
        if (_finished)
        {
            return;
        }
        _finished = true;
        if (_options.CharsPerSecond is > 0 and var fixedRate)
        {
            _drainRate = fixedRate;
            return;
        }
        var backlog = Backlog;
        var natural = _rate > 0 ? TimeSpan.FromSeconds(backlog / _rate) : _options.MinDrain;
        var drain = natural < _options.MinDrain ? _options.MinDrain : natural > _options.MaxDrain ? _options.MaxDrain : natural;
        _drainRate = backlog / Math.Max(drain.TotalSeconds, 0.001);
    }

    /// <summary>放出全部积压（例如窗口不可见、用户点击"跳到结尾"）。</summary>
    public string Flush(TimeSpan now) => Release((int)Backlog, now);

    /// <summary>推进到 <paramref name="now"/>，返回本帧新显示的文本（可能为空）。</summary>
    public string Tick(TimeSpan now)
    {
        var dt = _lastTick is { } last ? Math.Max((now - last).TotalSeconds, 0) : 1.0 / 60;
        _lastTick = now;
        var backlog = Backlog;
        if (backlog == 0)
        {
            _carry = 0;
            return "";
        }
        if (backlog > _options.BypassThreshold)
        {
            _carry = 0;
            return Release((int)backlog, now);
        }

        var hasFixedRate = _options.CharsPerSecond is > 0;
        double rate;
        if (hasFixedRate)
        {
            rate = _options.CharsPerSecond!.Value;
        }
        else
        {
            rate = Math.Max(_rate, backlog / _options.TargetLag.TotalSeconds);
            if (_finished)
            {
                rate = Math.Max(rate, _drainRate);
            }
        }

        var forcedCount = 0;
        if (!hasFixedRate)
        {
            // 最大等待：到达时间早于 now - MaxLag 的字符必须显示
            var deadline = now - _options.MaxLag;
            foreach (var (end, time) in _arrivals)
            {
                if (time > deadline)
                {
                    break;
                }
                forcedCount = (int)Math.Max(forcedCount, end - _revealed);
            }
        }

        if (_options.SkipCompletedBlocks && backlog > forcedCount)
        {
            var boundary = _buffer.AsSpan(_head, PendingLength).LastIndexOf("\n\n");
            if (boundary >= 0)
            {
                forcedCount = Math.Max(forcedCount, boundary + 2);
            }
        }

        if (_options.Unit != StreamRevealUnit.Letter)
        {
            return TickGroupedUnit(now, dt, rate, forcedCount);
        }

        _carry += rate * dt;
        var count = Math.Max((int)Math.Min(_carry, backlog), forcedCount);
        if (count <= 0)
        {
            return "";
        }
        var text = Release(count, now);
        _carry = Math.Max(_carry - text.Length, 0);
        return text;
    }

    private string TickGroupedUnit(TimeSpan now, double dt, double rate, int forcedCount)
    {
        _carry += rate * dt;
        var pending = _buffer.AsSpan(_head, PendingLength);
        if (pending.IsEmpty)
        {
            return "";
        }

        var totalCut = 0;
        if (forcedCount > 0)
        {
            // MaxLag 强制推进时至少放出 forcedCount，并尽量对齐到完整词/短语边界
            totalCut = Math.Min(forcedCount, pending.Length);
        }

        while (_carry >= 0 && totalCut < pending.Length)
        {
            var unitLen = MeasureNextUnit(pending[totalCut..], _options.Unit, _finished, out var isComplete);
            if (unitLen <= 0 || !isComplete)
            {
                break;
            }
            totalCut += unitLen;
            _carry -= unitLen;
            // 短语模式下单帧只放出一个短语，避免相邻两句共享同一时间戳失去逐句节奏
            if (_options.Unit == StreamRevealUnit.Phrase)
            {
                break;
            }
        }

        if (totalCut <= 0)
        {
            return "";
        }

        var text = Release(totalCut, now);
        if (forcedCount > 0 && _carry > 0)
        {
            _carry = Math.Max(_carry - text.Length, 0);
        }
        return text;
    }

    private static int MeasureNextUnit(ReadOnlySpan<char> span, StreamRevealUnit unit, bool finished, out bool isComplete)
    {
        if (span.IsEmpty)
        {
            isComplete = false;
            return 0;
        }
        return unit == StreamRevealUnit.Word
            ? MeasureNextWord(span, finished, out isComplete)
            : MeasureNextPhrase(span, finished, out isComplete);
    }

    private static int MeasureNextWord(ReadOnlySpan<char> span, bool finished, out bool isComplete)
    {
        const int MaxWordChars = 24;
        var i = 0;

        // 换行单独作为一个单元，保持 Markdown 块边界清晰
        if (span[0] == '\r' || span[0] == '\n')
        {
            while (i < span.Length && (span[i] == '\r' || span[i] == '\n')) i++;
            isComplete = true;
            return i;
        }

        // 先消费前导水平空白（若有）
        while (i < span.Length && (span[i] == ' ' || span[i] == '\t')) i++;
        if (i >= span.Length)
        {
            isComplete = finished || i > 0;
            return i;
        }

        if (IsCjk(span[i]))
        {
            // 中日韩按 2 字词块推进，遇到标点或非 CJK 提前结束
            var cjkCount = 0;
            while (i < span.Length && cjkCount < 2 && IsCjk(span[i]))
            {
                i += StringInfo.GetNextTextElementLength(span[i..]);
                cjkCount++;
            }
            // 若紧跟句读标点，附着到该词末尾，避免标点孤立成词
            while (i < span.Length && IsAttachablePunctuation(span[i]))
            {
                i += StringInfo.GetNextTextElementLength(span[i..]);
            }
            while (i < span.Length && (span[i] == ' ' || span[i] == '\t')) i++;
            isComplete = true;
            return i;
        }

        if (IsWordChar(span[i]))
        {
            while (i < span.Length && i < MaxWordChars && IsWordChar(span[i]))
            {
                i += StringInfo.GetNextTextElementLength(span[i..]);
            }
            if (!finished && i == span.Length && i < MaxWordChars)
            {
                isComplete = false;
                return 0;
            }
            while (i < span.Length && IsAttachablePunctuation(span[i]))
            {
                i += StringInfo.GetNextTextElementLength(span[i..]);
            }
            while (i < span.Length && (span[i] == ' ' || span[i] == '\t')) i++;
            isComplete = true;
            return i;
        }

        // 其它符号/表情：取一个字素簇及尾随水平空白
        i += StringInfo.GetNextTextElementLength(span[i..]);
        while (i < span.Length && (span[i] == ' ' || span[i] == '\t')) i++;
        isComplete = true;
        return i;
    }

    private static int MeasureNextPhrase(ReadOnlySpan<char> span, bool finished, out bool isComplete)
    {
        const int MaxPhraseChars = 64;
        var i = 0;
        var lastSoftBreak = -1;

        while (i < span.Length && i < MaxPhraseChars)
        {
            var ch = span[i];
            if (ch == '\r' || ch == '\n')
            {
                while (i < span.Length && (span[i] == '\r' || span[i] == '\n')) i++;
                isComplete = true;
                return i;
            }

            var step = StringInfo.GetNextTextElementLength(span[i..]);
            i += step;

            if (IsPhraseDelimiter(ch) && !(ch == '.' && i < span.Length && char.IsAsciiDigit(span[i])))
            {
                // 吞并连续标点（如 "..."、"——"）及右引号/右括号
                while (i < span.Length && (IsPhraseDelimiter(span[i]) || IsClosingBracketOrQuote(span[i])))
                {
                    if (span[i] == '\r' || span[i] == '\n') break;
                    i += StringInfo.GetNextTextElementLength(span[i..]);
                }
                while (i < span.Length && (span[i] == ' ' || span[i] == '\t')) i++;
                isComplete = true;
                return i;
            }

            if (ch == ' ' || ch == '\t' || IsCjk(ch))
            {
                lastSoftBreak = i;
            }
        }

        if (i >= MaxPhraseChars)
        {
            isComplete = true;
            return lastSoftBreak > 0 ? lastSoftBreak : i;
        }

        if (finished)
        {
            isComplete = true;
            return span.Length;
        }

        isComplete = false;
        return 0;
    }

    private static bool IsWordChar(char ch) =>
        (ch <= 0x7F && (char.IsAsciiLetterOrDigit(ch) || ch is '\'' or '-' or '_'))
        || ch == '’'
        || (!IsCjk(ch) && char.IsLetterOrDigit(ch));

    private static bool IsCjk(char ch) =>
        (ch >= '\u4E00' && ch <= '\u9FFF')
        || (ch >= '\u3400' && ch <= '\u4DBF')
        || (ch >= '\u3040' && ch <= '\u30FF')
        || (ch >= '\uAC00' && ch <= '\uD7AF');

    private static bool IsPhraseDelimiter(char ch) =>
        ch is ',' or '.' or '!' or '?' or ';' or ':' or '—' or '…'
            or '，' or '。' or '！' or '？' or '；' or '：' or '、';

    private static bool IsClosingBracketOrQuote(char ch) =>
        ch is '"' or '\'' or ')' or ']' or '”' or '’' or '）' or '】' or '》' or '」' or '』';

    private static bool IsAttachablePunctuation(char ch) =>
        IsPhraseDelimiter(ch) || IsClosingBracketOrQuote(ch);

    /// <summary>
    /// 已显示文本中第 <paramref name="offset"/> 个字符的显示时间；早于记录窗口的字符返回 null（视为早已完全显示）。
    /// </summary>
    public TimeSpan? GetRevealTime(long offset)
    {
        if (offset < 0 || offset >= _revealed || _revealCount == 0)
        {
            return null;
        }
        // 环形缓冲按显示顺序记录 (该批次起点, 时间)，从新到旧找第一个起点不大于 offset 的批次
        for (var i = 0; i < _revealCount; i++)
        {
            var slot = (_revealHead - 1 - i + _revealOffsets.Length) % _revealOffsets.Length;
            if (_revealOffsets[slot] <= offset)
            {
                return _revealTimes[slot];
            }
        }
        return null;
    }

    private string Release(int count, TimeSpan now)
    {
        count = (int)Math.Min(count, Backlog);
        if (count <= 0)
        {
            return "";
        }
        // 对齐到字素簇边界，避免拆开代理对、组合字符或 emoji 序列（直接在 Span 上扫描，零中间字符串分配）
        var pending = _buffer.AsSpan(_head, PendingLength);
        var cut = 0;
        while (cut < count && cut < pending.Length)
        {
            cut += StringInfo.GetNextTextElementLength(pending[cut..]);
        }
        if (cut > pending.Length)
        {
            cut = pending.Length;
        }
        // 流未结束时，末尾不完整的代理对留到下一帧
        if (!_finished && cut == pending.Length && cut > 0 && char.IsHighSurrogate(pending[cut - 1]))
        {
            cut--;
        }
        if (cut == 0)
        {
            return "";
        }
        var text = new string(pending[..cut]);
        _head += cut;
        if (_head == _tail)
        {
            _head = 0;
            _tail = 0;
            if (_buffer.Length > 64 * 1024)
            {
                _buffer = [];
            }
        }

        _revealOffsets[_revealHead] = _revealed;
        _revealTimes[_revealHead] = now;
        _revealHead = (_revealHead + 1) % _revealOffsets.Length;
        _revealCount = Math.Min(_revealCount + 1, _revealOffsets.Length);

        _revealed += cut;
        while (_arrivals.Count > 0 && _arrivals.Peek().End <= _revealed)
        {
            _arrivals.Dequeue();
        }
        return text;
    }
}
