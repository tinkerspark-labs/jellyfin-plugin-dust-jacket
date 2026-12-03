using System.Net;
using System.Text.RegularExpressions;

namespace Jellyfin.Plugin.DustJacket.Core;

/// <summary>Turns the simple HTML of a publisher's summary into plain text with paragraphs.</summary>
public static class HtmlText
{
    /// <summary>Longer input is cut: no real summary is this long, and the cleaning time grows with the length.</summary>
    public const int MaxInputLength = 200_000;

    private static readonly Regex Breaks = new(@"<br\s*/?>", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);

    private static readonly Regex ParagraphEnds = new(@"</p\s*>", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);

    private static readonly Regex Tags = new("<[^<>]*>", RegexOptions.CultureInvariant);

    private static readonly Regex SpaceAroundLines = new(@"[ \t]*\n[ \t]*", RegexOptions.CultureInvariant);

    private static readonly Regex ManyLines = new(@"\n{3,}", RegexOptions.CultureInvariant);

    public static string? ToPlain(string? html)
    {
        if (string.IsNullOrWhiteSpace(html))
        {
            return null;
        }

        var text = ParagraphEnds.Replace(Breaks.Replace(html.Length > MaxInputLength ? html[..MaxInputLength] : html, "\n"), "\n\n");
        text = WebUtility.HtmlDecode(Tags.Replace(text, string.Empty)).Replace("\r", string.Empty, StringComparison.Ordinal);
        text = ManyLines.Replace(SpaceAroundLines.Replace(text, "\n"), "\n\n").Trim();
        return text.Length == 0 ? null : text;
    }
}
