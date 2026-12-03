using System.Text;

namespace Jellyfin.Plugin.DustJacket.Core;

/// <summary>
/// Makes text from outside (a service or a metadata.json file) safe to store in Jellyfin: no angle brackets, so it can never be read as
/// markup by a client; no control or direction-changing characters; and a sane length.
/// </summary>
public static class SourceText
{
    /// <summary>A single line: line breaks become spaces.</summary>
    public static string? Line(string? value, int maxLength) => Clean(value, maxLength, keepLineBreaks: false);

    /// <summary>Text with paragraphs: line breaks are kept.</summary>
    public static string? Block(string? value, int maxLength) => Clean(value, maxLength, keepLineBreaks: true);

    private static string? Clean(string? value, int maxLength, bool keepLineBreaks)
    {
        if (string.IsNullOrEmpty(value))
        {
            return null;
        }

        var text = new StringBuilder(Math.Min(value.Length, maxLength + 1));
        foreach (var c in value)
        {
            if (text.Length > maxLength)
            {
                break;
            }

            if (c is '<' or '>' or '\r' or (>= '\u202A' and <= '\u202E') or (>= '\u2066' and <= '\u2069'))
            {
                continue;
            }

            if (c == '\n')
            {
                text.Append(keepLineBreaks ? '\n' : ' ');
            }
            else if (c == '\t' || c is '\u2028' or '\u2029')
            {
                text.Append(' ');
            }
            else if (!char.IsControl(c))
            {
                text.Append(c);
            }
        }

        if (text.Length > maxLength)
        {
            text.Length = maxLength;
            if (char.IsHighSurrogate(text[^1]))
            {
                text.Length--;
            }
        }

        var clean = text.ToString().Trim();
        return clean.Length == 0 ? null : clean;
    }
}
