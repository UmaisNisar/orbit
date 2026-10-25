using System.Globalization;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace Orbit.Core;

/// <summary>Text normalisation shared by clustering, topic tagging and search.</summary>
public static partial class Text
{
    private static readonly HashSet<string> Stop = new(StringComparer.Ordinal)
    {
        "a","an","the","and","or","but","if","of","in","on","at","to","for","from","by","with","as","is","are","was","were","be","been","being",
        "it","its","this","that","these","those","he","she","they","them","his","her","their","we","you","i","our","your","us","who","whom","which",
        "what","when","where","why","how","not","no","yes","do","does","did","has","have","had","will","would","can","could","should","may","might",
        "must","about","after","before","over","under","into","out","up","down","than","then","so","such","more","most","new","says","said","say",
        "also","just","after","amid","against","between","during","since","until","while","all","any","some","one","two","three","first","last",
        "year","years","week","weeks","day","days","today","yesterday","tomorrow","now","news","report","reports","live","latest","update","updates",
        "via","per","get","gets","got","make","makes","made","take","takes","here","there","been","s","t","don","t","mr","ms","dr","vs","video",
        "watch","photos","pictures","analysis","opinion","explainer","explained","could","would","new","very","much","many","other","own","still",
        "back","off","only","even","way","time","people","man","woman","told","according","set","use","used","like","see","around","across","per"
    };

    public static string StripHtml(string? html)
    {
        if (string.IsNullOrWhiteSpace(html)) return string.Empty;
        var noTags = TagRx().Replace(html, " ");
        var decoded = WebUtility.HtmlDecode(noTags);
        return SpaceRx().Replace(decoded, " ").Trim();
    }

    /// <summary>Lower-case, accent-folded, punctuation turned into spaces.</summary>
    public static string Normalize(string? s)
    {
        if (string.IsNullOrEmpty(s)) return string.Empty;
        var folded = s.Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(folded.Length);
        foreach (var ch in folded)
        {
            var cat = CharUnicodeInfo.GetUnicodeCategory(ch);
            if (cat == UnicodeCategory.NonSpacingMark) continue;
            if (char.IsLetterOrDigit(ch)) sb.Append(char.ToLowerInvariant(ch));
            else if (ch is '\'' or '’') continue; // "Canada's" -> "canadas" then stemmed
            else if (ch == '-') sb.Append('-');
            else sb.Append(' ');
        }
        return SpaceRx().Replace(sb.ToString(), " ").Trim();
    }

    public static IEnumerable<string> Tokens(string? s)
    {
        foreach (var raw in Normalize(s).Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            var t = raw.Trim('-');
            if (t.Length < 2 || Stop.Contains(t)) continue;
            if (t.All(char.IsDigit) && t.Length < 3) continue;
            yield return Stem(t);
        }
    }

    /// <summary>
    /// A deliberately light stemmer: plural and possessive endings only. Heavier stemming
    /// merges unrelated words ("polic-y" vs "polic-e") and hurts clustering precision.
    /// </summary>
    public static string Stem(string t)
    {
        if (t.Length > 4 && t.EndsWith("ies", StringComparison.Ordinal)) return t[..^3] + "y";
        if (t.Length > 4 && t.EndsWith("es", StringComparison.Ordinal) && (t.EndsWith("ches") || t.EndsWith("shes") || t.EndsWith("sses") || t.EndsWith("xes"))) return t[..^2];
        if (t.Length > 3 && t.EndsWith('s') && !t.EndsWith("ss") && !t.EndsWith("us") && !t.EndsWith("is")) return t[..^1];
        return t;
    }

    /// <summary>
    /// Capitalised words and acronyms from a headline — a cheap stand-in for named
    /// entities, used to keep clusters from merging stories that merely share vocabulary.
    /// </summary>
    public static HashSet<string> Entities(string? title)
    {
        var set = new HashSet<string>(StringComparer.Ordinal);
        if (string.IsNullOrWhiteSpace(title)) return set;
        var words = WordRx().Matches(title);
        for (var i = 0; i < words.Count; i++)
        {
            var w = words[i].Value;
            if (w.Length < 2) continue;
            // Skip the first word of the headline: it is capitalised by position, not by name.
            if (i == 0 && !w.All(char.IsUpper)) continue;
            if (!char.IsUpper(w[0])) continue;
            var norm = Normalize(w);
            if (norm.Length < 2 || Stop.Contains(norm)) continue;
            set.Add(Stem(norm));
        }
        return set;
    }

    public static int WordCount(string? s) =>
        string.IsNullOrWhiteSpace(s) ? 0 : s.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Length;

    public static string Truncate(string s, int max)
    {
        if (s.Length <= max) return s;
        var cut = s.LastIndexOf(' ', Math.Min(max, s.Length - 1));
        return (cut > max / 2 ? s[..cut] : s[..max]).TrimEnd(',', ';', ':', ' ') + "…";
    }

    /// <summary>Number-like tokens (e.g. "4.5", "1,200", "2026", "30%") for grounding checks.</summary>
    public static IEnumerable<string> Numbers(string? s)
    {
        if (string.IsNullOrEmpty(s)) yield break;
        foreach (Match m in NumberRx().Matches(s))
            yield return m.Value.Replace(",", "").TrimEnd('.');
    }

    [GeneratedRegex("<[^>]+>")] private static partial Regex TagRx();
    [GeneratedRegex(@"\s+")] private static partial Regex SpaceRx();
    [GeneratedRegex(@"[\p{L}\p{N}][\p{L}\p{N}'’\-\.]*")] private static partial Regex WordRx();
    [GeneratedRegex(@"\d[\d,]*(\.\d+)?")] private static partial Regex NumberRx();
}
