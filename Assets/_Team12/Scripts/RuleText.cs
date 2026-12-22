using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Keeps rule numbers in the briefing room and the H help in step with the game's settings.
/// The text is written with tokens, which are filled in from the GameManager when the game starts:
///   {shift}   = shift length in seconds        {fire}    = time limit after the fire starts
///   {tasks}   = shift tasks needed             {bigfire} = burning points at which to stop fighting the fire
///   {lives}   = hearts during the fire
///   {fire_easy} / {fire_medium} / {fire_hard} = time limit in each difficulty,
///   {cats_easy} / {cats_medium} / {cats_hard} = cats to rescue,
///   {mode}    = the chosen difficulty (簡單 / 中等 / 困難)
/// {fire} and the like follow the chosen difficulty, so the text refreshes when a difficulty button is pressed.
/// So changing a number on the GameManager updates every board and the help screen.
/// <see cref="templateEn"/> is the simple-English version, shown when the language is English (Loc).
/// Old scenes may still have Chinese-only labels or English templates with "中文"; those are
/// translated by Loc (LegacyText / EnglishText) and <see cref="BindLegacy"/> adds a RuleText to
/// labels saved in the scene without one.
/// </summary>
[RequireComponent(typeof(Text))]
public class RuleText : MonoBehaviour
{
    [TextArea(3, 12)] public string template;
    [Tooltip("Simple-English version (same tokens). Empty = show the Chinese text in English mode too.")]
    [TextArea(3, 12)] public string templateEn;

    void Start()
    {
        Refresh();
        GameManager.DifficultyChanged += Refresh;
        Loc.Changed += Refresh;
    }

    void OnDestroy()
    {
        GameManager.DifficultyChanged -= Refresh;
        Loc.Changed -= Refresh;
    }

    public void Refresh()
    {
        var text = GetComponent<Text>();
        string t = Loc.T(template, templateEn);
        if (!string.IsNullOrEmpty(t)) text.text = Fill(t, GameManager.Instance);
    }

    /// <summary>Adds (or updates) a RuleText with both languages on a Text, and shows it right away.</summary>
    public static RuleText Bind(Text text, string zh, string en)
    {
        var r = text.GetComponent<RuleText>();
        if (r == null) r = text.gameObject.AddComponent<RuleText>();
        r.template = zh;
        r.templateEn = en;
        text.text = Fill(Loc.T(zh, en), Object.FindFirstObjectByType<GameManager>());
        return r;
    }

    /// <summary>
    /// Adds a RuleText to static Text labels saved in the scene without one (old scenes), so
    /// they show English in English mode and follow the language switch. Only labels with a
    /// known English translation (Loc.LegacyText) are touched; already-English labels and labels
    /// that already have a RuleText are left alone.
    /// </summary>
    public static void BindLegacy(Transform root)
    {
        if (!root) return;
        foreach (var text in root.GetComponentsInChildren<Text>(true))
        {
            if (text.GetComponent<RuleText>()) continue;
            string en = Loc.LegacyText(text.text);
            if (en != null) Bind(text, text.text, en);
        }
    }

    public static string Fill(string s, GameManager gm)
    {
        if (gm == null) return s;
        return s.Replace("{shift}", Mathf.RoundToInt(gm.shiftMaxDuration).ToString())
                .Replace("{fire}", Mathf.RoundToInt(gm.timeLimit).ToString())
                .Replace("{tasks}", gm.shiftTasksRequired.ToString())
                .Replace("{bigfire}", gm.bigFireNodeCount.ToString())
                .Replace("{lives}", gm.maxLives.ToString())
                .Replace("{fire_easy}", Mathf.RoundToInt(gm.easy.timeLimit).ToString())
                .Replace("{fire_hard}", Mathf.RoundToInt(gm.hard.timeLimit).ToString())
                .Replace("{fire_medium}", Mathf.RoundToInt((gm.medium ?? DifficultySettings.DefaultMedium()).timeLimit).ToString())
                .Replace("{cats_medium}", (gm.medium ?? DifficultySettings.DefaultMedium()).catsToRescue.ToString())
                .Replace("{cats_easy}", gm.easy.catsToRescue.ToString())
                .Replace("{cats_hard}", gm.hard.catsToRescue.ToString())
                .Replace("{mode}", gm.DifficultyName);
    }
}
