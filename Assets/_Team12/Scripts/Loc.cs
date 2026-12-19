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

    /// <summary>
    /// Names that are stored in Chinese in the scene (item names, map labels, bar labels):
    /// the English name when the language is English, else the name unchanged.
    /// </summary>
    public static string Name(string zh)
    {
        if (!English || string.IsNullOrEmpty(zh)) return zh;
        return Names.TryGetValue(zh.Trim(), out var en) ? en : zh;
    }

    /// <summary>Short names for the small map, where long English words would overlap.</summary>
    public static string MapName(string zh)
    {
        if (English && !string.IsNullOrEmpty(zh) && MapNames.TryGetValue(zh.Trim(), out var en)) return en;
        return Name(zh);
    }

    static readonly System.Collections.Generic.Dictionary<string, string> MapNames = new System.Collections.Generic.Dictionary<string, string>
    {
        { "滅火器", "Ext." }, { "防火裝", "Suit" }, { "防火裝衣架", "Suit" }, { "警報器", "Alarm" }, { "瓦斯開關", "Gas" },
    };

    static readonly System.Collections.Generic.Dictionary<string, string> Names = new System.Collections.Generic.Dictionary<string, string>
    {
        { "餐點", "food" }, { "空盤", "empty plate" }, { "滅火器", "fire extinguisher" }, { "防火裝", "fire suit" },
        { "廚房", "Kitchen" }, { "用餐區", "Dining" }, { "VIP 區", "VIP" }, { "VIP區", "VIP" }, { "倉庫", "Storage" },
        { "廁所", "Toilets" }, { "櫃檯", "Counter" }, { "出口", "Exit" }, { "警報器", "Alarm" }, { "瓦斯開關", "Gas" },
        { "出餐台", "Pass" }, { "體力", "Stamina" }, { "濃煙", "Smoke" }, { "貓咪", "Cat" }, { "防火裝衣架", "Fire suit" },
    };
}
