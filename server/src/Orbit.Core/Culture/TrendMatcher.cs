namespace Orbit.Core.Culture;

/// <summary>
/// Decides whether a platform's trending item is about one of ORBIT's trends. Deliberately
/// strict: a false match would claim a meme is "trending on Bluesky" when it isn't.
/// A match needs a multi-word keyword phrase to appear in the item, a distinctive single
/// word (7+ letters, not common) to appear as a whole word, or — for hashtags — the
/// keyword with its spaces removed to equal the tag.
/// </summary>
public static class TrendMatcher
{
    private static readonly HashSet<string> Common = new(StringComparer.Ordinal)
    {
        "trending", "viral", "internet", "meme", "memes", "tiktok", "twitter", "instagram", "youtube", "reddit", "online",
        "election", "president", "football", "playoffs", "halloween", "october", "november", "christmas", "weekend",
        "everyone", "something", "people", "video", "videos", "challenge", "trend", "trends", "social", "streamer",
    };

    public static bool Matches(IEnumerable<string> keywords, string title, string context, bool isHashtag)
    {
        var haystack = " " + Text.Normalize(title + " " + context) + " ";
        var tag = Text.Normalize(title).Replace(" ", "").Replace("-", "");
        foreach (var raw in keywords)
        {
            var k = Text.Normalize(raw);
            if (k.Length < 3) continue;
            var words = k.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (isHashtag)
            {
                var joined = string.Concat(words).Replace("-", "");
                if (joined.Length >= 6 && joined == tag) return true;
                continue;
            }
            if (words.Length >= 2 && haystack.Contains(" " + k + " ", StringComparison.Ordinal)) return true;
            if (words.Length == 1 && k.Length >= 7 && !Common.Contains(k) && haystack.Contains(" " + k + " ", StringComparison.Ordinal)) return true;
        }
        return false;
    }
}
