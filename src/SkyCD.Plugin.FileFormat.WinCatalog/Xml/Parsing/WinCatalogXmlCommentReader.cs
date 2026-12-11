using System;
using System.IO;
using System.Text;

namespace SkyCD.Plugin.FileFormat.WinCatalog.Xml.Parsing;

/// <summary>
/// Shields raw control characters exported in Comments text from XML validation.
/// All other markup is still processed by the hardened XML reader.
/// </summary>
internal sealed class WinCatalogXmlCommentReader(TextReader source) : TextReader
{
    private const string CommentStart = "<Comments>";
    private const string CommentEnd = "</Comments>";
    private const char Escape = '\uE000';
    private const char EncodedControlStart = '\uE001';
    private const char EncodedControlEnd = '\uE020';

    private int matched;
    private bool inComment;
    private int pending = -1;

    public override int Read()
    {
        if (pending >= 0)
        {
            var next = pending;
            pending = -1;
            return next;
        }

        var value = source.Read();
        if (value < 0)
        {
            return value;
        }

        var delimiter = inComment ? CommentEnd : CommentStart;
        if (value == delimiter[matched])
        {
            if (++matched == delimiter.Length)
            {
                inComment = !inComment;
                matched = 0;
            }

            return value;
        }

        matched = value == delimiter[0] ? 1 : 0;
        if (inComment && (value == Escape || (value < 32 && value is not ('\t' or '\n' or '\r'))))
        {
            pending = value == Escape ? Escape : EncodedControlStart + value;
            return Escape;
        }

        return value;
    }

    public override int Read(char[] buffer, int index, int count) => Read(buffer.AsSpan(index, count));

    public override int Read(System.Span<char> buffer)
    {
        var index = 0;
        while (index < buffer.Length && Read() is var value && value >= 0)
        {
            buffer[index++] = (char)value;
        }

        return index;
    }

    internal static string Restore(string value)
    {
        var firstEscape = value.IndexOf(Escape);
        if (firstEscape < 0)
        {
            return value;
        }

        var restored = new StringBuilder(value.Length);
        restored.Append(value.AsSpan(0, firstEscape));
        for (var index = firstEscape; index < value.Length; index++)
        {
            var current = value[index];
            if (current == Escape && index + 1 < value.Length)
            {
                var next = value[index + 1];
                if (next == Escape)
                {
                    index++;
                }
                else if (next is >= EncodedControlStart and <= EncodedControlEnd)
                {
                    current = (char)(next - EncodedControlStart);
                    index++;
                }
            }

            restored.Append(current);
        }

        return restored.ToString();
    }
}
