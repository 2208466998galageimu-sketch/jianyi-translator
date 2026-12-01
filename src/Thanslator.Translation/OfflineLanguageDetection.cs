using System.Text;
using NTextCat;

namespace Thanslator.Translation;

public static class OfflineLanguageDetection
{
    private static readonly Dictionary<string, string> LanguageCodes = new()
    {
        ["dan"] = "da", ["deu"] = "de", ["eng"] = "en", ["fra"] = "fr",
        ["ita"] = "it", ["jpn"] = "ja", ["kor"] = "ko", ["nld"] = "nl",
        ["nor"] = "no", ["por"] = "pt", ["rus"] = "ru", ["spa"] = "es",
        ["swe"] = "sv", ["zho"] = "zh-Hans"
    };

    private static readonly Lazy<RankedLanguageIdentifier> Identifier = new(() =>
    {
        using var profile = typeof(OfflineLanguageDetection).Assembly.GetManifestResourceStream("Thanslator.Core14.profile.xml")!;
        return new RankedLanguageIdentifierFactory().Load(profile);
    });

    public static bool CanDetect(string code) =>
        LanguageCodes.Values.Any(language => Family(language) == Family(code));

    public static string? Detect(string text)
    {
        var input = TextProtector.Protect(text.Length > 2048 ? text[..2048] : text).MaskedText;
        var han = 0;
        var latin = 0;
        var kana = 0;
        var hangul = 0;
        var cyrillic = 0;
        foreach (var rune in input.EnumerateRunes())
        {
            if (!Rune.IsLetter(rune)) continue;
            switch (rune.Value)
            {
                case >= 0x3041 and <= 0x30FF or >= 0xFF66 and <= 0xFF9F: kana++; break;
                case >= 0x1100 and <= 0x11FF or >= 0x3130 and <= 0x318F or >= 0xAC00 and <= 0xD7AF: hangul++; break;
                case >= 0x3400 and <= 0x4DBF or >= 0x4E00 and <= 0x9FFF or >= 0x20000 and <= 0x323AF: han++; break;
                case >= 0x0400 and <= 0x052F: cyrillic++; break;
                case >= 'A' and <= 'Z' or >= 'a' and <= 'z' or >= 0x00C0 and <= 0x024F or >= 0x1E00 and <= 0x1EFF
                    or >= 0xFF21 and <= 0xFF3A or >= 0xFF41 and <= 0xFF5A: latin++; break;
                default: return null;
            }
        }

        if (kana > 0 && hangul == 0 && cyrillic == 0 && (kana + han) * 2 >= latin) return "ja";
        if (hangul > 0 && kana == 0 && cyrillic == 0 && (hangul + han) * 2 >= latin) return "ko";
        if (hangul > 0 || kana > 0) return null;
        // shortcut: Han-only Hanzi/Kanji uses the Chinese profile, revisit with separate script variants.
        if (han > 0 && cyrillic == 0 && han >= latin * 2) return "zh-Hans";
        if ((han > 0 && latin < han * 8) || (cyrillic > 0 && latin > 0) || latin + cyrillic < 8) return null;

        var best = Identifier.Value.Identify(input).Take(2).ToArray();
        return best.Length == 2 && best[1].Item2 - best[0].Item2 >= 3
            ? LanguageCodes.GetValueOrDefault(best[0].Item1.Iso639_3) : null;
    }

    public static string[] SourceChoices((string Source, string Target)[] pairs, string manualSource, string manualTarget) =>
        pairs.Where(pair => pair.Source == manualTarget ? pair.Target == manualSource : pair.Target == manualTarget)
            .Select(pair => pair.Source).Distinct().ToArray();

    public static (string Source, string Target)? Resolve(string? detected, string? chosen, string manualSource,
        string manualTarget, string[] choices, string[] excluded)
    {
        var source = chosen;
        if (source is null && detected is not null)
        {
            source = choices.Contains(detected) ? detected : choices.Where(code => Family(code) == Family(detected))
                .Take(2).ToArray() is [var only] ? only : null;
            if (source is not null && excluded.Contains(source, StringComparer.OrdinalIgnoreCase)) return null;
        }
        return source is not null && choices.Contains(source)
            ? (source, source == manualTarget ? manualSource : manualTarget) : null;
    }

    private static string Family(string code) => code.Split('-')[0].ToLowerInvariant();
}
