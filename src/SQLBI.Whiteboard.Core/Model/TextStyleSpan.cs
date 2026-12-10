using System.Collections.Immutable;

namespace SQLBI.Whiteboard.Core.Model;

/// <summary>
/// Bold, italic, underline, color, font, and size on one run of a plain text box.
/// Characters with no run use the box's ordinary type. Zero color or size keeps the
/// box default; an empty font name keeps the box family.
/// </summary>
public readonly record struct TextStyleSpan(
    int Start,
    int Length,
    bool Bold,
    bool Italic,
    bool Underline,
    uint Argb = 0,
    string? FontFamily = null,
    double FontSize = 0);

public static class TextStyleSpans
{
    public const byte BoldFlag = 1;
    public const byte ItalicFlag = 2;
    public const byte UnderlineFlag = 4;

    public static ImmutableArray<TextStyleSpan> Normalize(IEnumerable<TextStyleSpan>? spans, int textLength) =>
        Coalesce(Expand(spans, textLength));

    public static bool RangeHas(IReadOnlyList<TextStyleSpan> spans, int textLength, int start, int count, byte flag)
    {
        if (count <= 0 || textLength <= 0)
        {
            return false;
        }

        Cell[] cells = Expand(spans, textLength);
        int end = Math.Min(textLength, start + count);
        bool any = false;
        for (int index = Math.Max(0, start); index < end; index++)
        {
            any = true;
            if ((cells[index].Flags & flag) == 0)
            {
                return false;
            }
        }

        return any;
    }

    public static ImmutableArray<TextStyleSpan> Set(
        IReadOnlyList<TextStyleSpan> spans,
        int textLength,
        int start,
        int count,
        byte flag,
        bool enabled)
    {
        Cell[] cells = Expand(spans, textLength);
        int end = Math.Min(cells.Length, start + count);
        for (int index = Math.Max(0, start); index < end; index++)
        {
            byte flags = enabled
                ? (byte)(cells[index].Flags | flag)
                : (byte)(cells[index].Flags & ~flag);
            cells[index] = cells[index] with { Flags = flags };
        }

        return Coalesce(cells);
    }

    public static ImmutableArray<TextStyleSpan> SetColor(
        IReadOnlyList<TextStyleSpan> spans,
        int textLength,
        int start,
        int count,
        uint argb)
    {
        Cell[] cells = Expand(spans, textLength);
        int end = Math.Min(cells.Length, start + count);
        for (int index = Math.Max(0, start); index < end; index++)
        {
            cells[index] = cells[index] with { Argb = argb };
        }

        return Coalesce(cells);
    }

    public static ImmutableArray<TextStyleSpan> SetFontFamily(
        IReadOnlyList<TextStyleSpan> spans,
        int textLength,
        int start,
        int count,
        string fontFamily)
    {
        Cell[] cells = Expand(spans, textLength);
        int end = Math.Min(cells.Length, start + count);
        for (int index = Math.Max(0, start); index < end; index++)
        {
            cells[index] = cells[index] with { FontFamily = fontFamily };
        }

        return Coalesce(cells);
    }

    public static ImmutableArray<TextStyleSpan> SetFontSize(
        IReadOnlyList<TextStyleSpan> spans,
        int textLength,
        int start,
        int count,
        double fontSize)
    {
        Cell[] cells = Expand(spans, textLength);
        int end = Math.Min(cells.Length, start + count);
        for (int index = Math.Max(0, start); index < end; index++)
        {
            cells[index] = cells[index] with { FontSize = fontSize };
        }

        return Coalesce(cells);
    }

    /// <summary>
    /// Moves runs across an insertion or deletion. Inserted characters take the
    /// style that was current at the caret.
    /// </summary>
    public static ImmutableArray<TextStyleSpan> ApplyEdit(
        IReadOnlyList<TextStyleSpan> spans,
        int oldLength,
        int offset,
        int removed,
        int inserted,
        byte insertedStyle,
        uint insertedArgb,
        string? insertedFontFamily,
        double insertedFontSize)
    {
        Cell[] previous = Expand(spans, oldLength);
        int newLength = Math.Max(0, oldLength - Math.Max(0, removed) + Math.Max(0, inserted));
        var next = new Cell[newLength];
        int head = Math.Clamp(offset, 0, previous.Length);
        if (head > 0)
        {
            Array.Copy(previous, 0, next, 0, Math.Min(head, next.Length));
        }

        var insertedCell = new Cell(insertedStyle, insertedArgb, insertedFontFamily, insertedFontSize);
        for (int index = 0; index < inserted && head + index < next.Length; index++)
        {
            next[head + index] = insertedCell;
        }

        int source = Math.Min(previous.Length, head + Math.Max(0, removed));
        int destination = head + Math.Max(0, inserted);
        while (source < previous.Length && destination < next.Length)
        {
            next[destination++] = previous[source++];
        }

        return Coalesce(next);
    }

    public static byte Pack(TextStyleSpan span) =>
        (byte)((span.Bold ? BoldFlag : 0) | (span.Italic ? ItalicFlag : 0) | (span.Underline ? UnderlineFlag : 0));

    public static byte At(IReadOnlyList<TextStyleSpan> spans, int index) => CellAt(spans, index).Flags;

    public static uint ColorAt(IReadOnlyList<TextStyleSpan> spans, int index) => CellAt(spans, index).Argb;

    public static string? FontFamilyAt(IReadOnlyList<TextStyleSpan> spans, int index) =>
        CellAt(spans, index).FontFamily;

    public static double FontSizeAt(IReadOnlyList<TextStyleSpan> spans, int index) =>
        CellAt(spans, index).FontSize;

    private static Cell CellAt(IReadOnlyList<TextStyleSpan> spans, int index)
    {
        foreach (TextStyleSpan span in spans)
        {
            if (index >= span.Start && index < span.Start + span.Length)
            {
                return new Cell(
                    Pack(span),
                    span.Argb,
                    string.IsNullOrWhiteSpace(span.FontFamily) ? null : span.FontFamily,
                    span.FontSize > 0 ? span.FontSize : 0);
            }
        }

        return default;
    }

    private static Cell[] Expand(IEnumerable<TextStyleSpan>? spans, int textLength)
    {
        var cells = new Cell[Math.Max(0, textLength)];
        if (spans is null)
        {
            return cells;
        }

        foreach (TextStyleSpan span in spans)
        {
            if (span.Length <= 0)
            {
                continue;
            }

            var cell = new Cell(
                Pack(span),
                span.Argb,
                string.IsNullOrWhiteSpace(span.FontFamily) ? null : span.FontFamily,
                span.FontSize > 0 ? span.FontSize : 0);
            int end = Math.Min(cells.Length, span.Start + span.Length);
            for (int index = Math.Max(0, span.Start); index < end; index++)
            {
                cells[index] = cell;
            }
        }

        return cells;
    }

    private static ImmutableArray<TextStyleSpan> Coalesce(Cell[] cells)
    {
        var runs = ImmutableArray.CreateBuilder<TextStyleSpan>();
        int index = 0;
        while (index < cells.Length)
        {
            if (IsEmptyCell(cells[index]))
            {
                index++;
                continue;
            }

            int start = index;
            Cell value = cells[index];
            while (index < cells.Length && cells[index] == value)
            {
                index++;
            }

            runs.Add(new TextStyleSpan(
                start,
                index - start,
                (value.Flags & BoldFlag) != 0,
                (value.Flags & ItalicFlag) != 0,
                (value.Flags & UnderlineFlag) != 0,
                value.Argb,
                value.FontFamily,
                value.FontSize));
        }

        return runs.ToImmutable();
    }

    private static bool IsEmptyCell(Cell cell) =>
        cell.Flags == 0 &&
        cell.Argb == 0 &&
        string.IsNullOrEmpty(cell.FontFamily) &&
        cell.FontSize <= 0;

    private readonly record struct Cell(byte Flags, uint Argb, string? FontFamily, double FontSize);
}