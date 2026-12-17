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
/// </summary>
[RequireComponent(typeof(Text))]
public class RuleText : MonoBehaviour
{
    [TextArea(3, 12)] public string template;

    void Start()
    {
        Refresh();
        GameManager.DifficultyChanged += Refresh;
    }

    void OnDestroy() => GameManager.DifficultyChanged -= Refresh;

    void Refresh()
    {
        var text = GetComponent<Text>();
        if (!string.IsNullOrEmpty(template)) text.text = Fill(template, GameManager.Instance);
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
