using UnityEngine;

public enum Lang { Chinese = 0, English = 1 }

/// <summary>
/// Language switch for everything shown on screen (simple English / 中文).
/// English is the default on a fresh install; an explicit choice is remembered on this computer
/// (PlayerPrefs). Switch with L, or from the Esc menu.
/// Code writes both versions next to each other: <c>Loc.T("中文", "English")</c>.
/// Texts made once (boards, labels) use <see cref="RuleText"/> with a Chinese and an English
/// template; they refresh themselves when the language changes.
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
            if (!loaded)
            {
                current = PlayerPrefs.GetInt(PrefKey, (int)Lang.English) == (int)Lang.Chinese
                    ? Lang.Chinese : Lang.English;
                loaded = true;
            }
            return current;
        }
    }

    public static bool English => Current == Lang.English;

    /// <summary>The Chinese or the English text, whichever language is on.</summary>
    public static string T(string zh, string en)
    {
        if (!English) return zh;
        if (!string.IsNullOrEmpty(en)) return EnglishText(en);
        return LegacyText(zh) ?? zh;
    }

    /// <summary>
    /// English shown in English mode must not contain the Chinese name of the language
    /// (old scene templates still say "L: 中文" / "中文 / English"). Turn it into "Chinese".
    /// </summary>
    static string EnglishText(string en) => en.Replace("中文", "Chinese");

    /// <summary>
    /// English for a Chinese text saved in the scene before both languages were stored
    /// (old boards/labels with no English template). Null when there is no known translation.
    /// </summary>
    public static string LegacyText(string zh)
    {
        if (string.IsNullOrEmpty(zh)) return null;
        return Legacy.TryGetValue(zh, out var en) ? en : null;
    }

    // Exact Chinese strings saved in the scene without any translation (decor signs and the
    // menu board). Only exact matches are translated, so dynamic texts are never overwritten.
    static readonly System.Collections.Generic.Dictionary<string, string> Legacy = new System.Collections.Generic.Dictionary<string, string>
    {
        { "出口  EXIT", "EXIT" },
        { "STORAGE  倉庫", "STORAGE" },
        { "TOILET  廁所", "TOILET" },
        { "CAT LOUNGE  =^.^=\n貓咪休息區", "CAT LOUNGE  =^.^=" },
        { "MEOW CAFÉ  ·  貓咪咖啡", "MEOW CAFÉ" },
        { "貓掌拿鐵  Paw Latte\n焦糖瑪奇朵  Caramel Macchiato\n冷萃咖啡  Cold Brew", "Paw Latte\nCaramel Macchiato\nCold Brew" },
    };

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
        { "瓦斯", "Gas" }, { "火災警報", "Fire alarm" }, { "大門", "Front door" }, { "工作", "Task" },
    };
}
