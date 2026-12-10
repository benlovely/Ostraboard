using System.Windows;
using System.Windows.Media;
using ICSharpCode.AvalonEdit.Document;
using ICSharpCode.AvalonEdit.Rendering;
using SQLBI.Whiteboard.Core.Model;

namespace SQLBI.Whiteboard;

/// <summary>
/// Paints bold, italic, and underline on the runs of the text box being edited.
/// The rest of the line keeps the editor's ordinary type.
/// </summary>
internal sealed class TextRunColorizer : DocumentColorizingTransformer
{
    private ImmutableStyle _styles = new([], 0, 1);

    public void Update(IReadOnlyList<TextStyleSpan> spans, int textLength, double visualScale = 1)
    {
        _styles = new ImmutableStyle(spans, textLength, visualScale > 0 ? visualScale : 1);
    }

    protected override void ColorizeLine(DocumentLine line)
    {
        if (_styles.TextLength <= 0 || _styles.Spans.Count == 0)
        {
            return;
        }

        double scale = _styles.VisualScale;
        foreach (TextStyleSpan span in _styles.Spans)
        {
            int start = Math.Max(line.Offset, span.Start);
            int end = Math.Min(line.EndOffset, span.Start + span.Length);
            if (end <= start)
            {
                continue;
            }

            bool bold = span.Bold;
            bool italic = span.Italic;
            bool underline = span.Underline;
            uint argb = span.Argb;
            string? fontFamily = span.FontFamily;
            double fontSize = span.FontSize;
            ChangeLinePart(start, end, element =>
            {
                var family = string.IsNullOrWhiteSpace(fontFamily)
                    ? element.TextRunProperties.Typeface.FontFamily
                    : new FontFamily(fontFamily);
                element.TextRunProperties.SetTypeface(new Typeface(
                    family,
                    italic ? FontStyles.Italic : FontStyles.Normal,
                    bold ? FontWeights.Bold : FontWeights.Normal,
                    element.TextRunProperties.Typeface.Stretch));
                if (fontSize > 0)
                {
                    element.TextRunProperties.SetFontRenderingEmSize(fontSize * scale);
                }

                if (underline)
                {
                    element.TextRunProperties.SetTextDecorations(TextDecorations.Underline);
                }

                if (argb != 0)
                {
                    element.TextRunProperties.SetForegroundBrush(BrushFor(argb));
                }
            });
        }
    }

    private readonly record struct ImmutableStyle(IReadOnlyList<TextStyleSpan> Spans, int TextLength, double VisualScale);

    private static readonly Dictionary<uint, Brush> Brushes = [];

    private static Brush BrushFor(uint argb)
    {
        if (!Brushes.TryGetValue(argb, out Brush? brush))
        {
            var created = new SolidColorBrush(Color.FromArgb(
                (byte)(argb >> 24),
                (byte)(argb >> 16),
                (byte)(argb >> 8),
                (byte)argb));
            created.Freeze();
            Brushes[argb] = created;
            brush = created;
        }

        return brush;
    }
}
