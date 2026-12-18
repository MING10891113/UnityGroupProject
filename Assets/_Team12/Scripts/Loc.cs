using UnityEngine;

public enum Lang { Chinese = 0, English = 1 }

/// <summary>
/// Language switch for everything shown on screen (中文 / simple English).
/// Code writes both versions next to each other: <c>Loc.T("中文", "English")</c>.
/// Texts made once (boards, labels) use <see cref="RuleText"/> with a Chinese and an English
/// template; they refresh themselves when the language changes.
/// The choice is remembered on this computer (PlayerPrefs). Switch with L, or from the Esc menu.
/// </summary>
public static class Loc
{
    const string PrefKey = "Team12.Language";
    static bool loaded;
    static Lang current;

    public static event System.Action Changed;

    public static Lang Current
    {
        get
        {
            if (!loaded) { current = (Lang)PlayerPrefs.GetInt(PrefKey, 0); loaded = true; }
            return current;
        }
    }

    public static bool English => Current == Lang.English;

    /// <summary>The Chinese or the English text, whichever language is on.</summary>
    public static string T(string zh, string en) => English && !string.IsNullOrEmpty(en) ? en : zh;

    public static void Set(Lang lang)
    {
        if (Current == lang) return;
        current = lang;
        PlayerPrefs.SetInt(PrefKey, (int)lang);
        PlayerPrefs.Save();
        Changed?.Invoke();
    }

    public static void Toggle() => Set(English ? Lang.Chinese : Lang.English);
}
