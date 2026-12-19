using Tetris.Core.Model;

namespace Tetris.Core.Engine;

/// <summary>
/// FIFO incoming garbage queue with countering and per-lock rise cap matching docs/DESIGN.md §4.2–§4.3.
/// </summary>
public sealed class GarbageQueue
{
    public const int MaxRisePerLock = 8;

    private readonly List<GarbageBatch> _batches = new();

    public int TotalLines { get; private set; }

    public IReadOnlyList<GarbageBatch> Batches => _batches;

    public void Clear()
    {
        _batches.Clear();
        TotalLines = 0;
    }

    public void Enqueue(int lines, int holeColumn)
    {
        if (lines <= 0)
        {
            return;
        }

        if (holeColumn < 0 || holeColumn >= Board.Width)
        {
            throw new ArgumentOutOfRangeException(nameof(holeColumn));
        }

        _batches.Add(new GarbageBatch(lines, holeColumn));
        TotalLines += lines;
    }

    public (int Cancelled, int RemainingAttack) Cancel(int attackLines)
    {
        if (attackLines <= 0)
        {
            return (0, 0);
        }

        var remaining = attackLines;
        var cancelled = 0;

        while (remaining > 0 && _batches.Count > 0)
        {
            var head = _batches[0];
            var take = Math.Min(head.Lines, remaining);
            cancelled += take;
            remaining -= take;
            TotalLines -= take;

            if (take == head.Lines)
            {
                _batches.RemoveAt(0);
            }
            else
            {
                _batches[0] = head with { Lines = head.Lines - take };
            }
        }

        return (cancelled, remaining);
    }

    public int PopForRise(int maxLines, List<int> outHoleColumns)
    {
        if (maxLines <= 0)
        {
            return 0;
        }

        var risen = 0;
        while (risen < maxLines && _batches.Count > 0)
        {
            var head = _batches[0];
            var take = Math.Min(head.Lines, maxLines - risen);
            for (var i = 0; i < take; i++)
            {
                outHoleColumns.Add(head.HoleColumn);
            }

            risen += take;
            TotalLines -= take;

            if (take == head.Lines)
            {
                _batches.RemoveAt(0);
            }
            else
            {
                _batches[0] = head with { Lines = head.Lines - take };
            }
        }

        return risen;
    }
}
