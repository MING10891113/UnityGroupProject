using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Keeps rule numbers in the briefing room and the H help in step with the game's settings.
/// The text is written with tokens, which are filled in from the GameManager when the game starts:
///   {shift}   = shift length in seconds        {fire}    = time limit after the fire starts
///   {tasks}   = shift tasks needed             {bigfire} = burning points at which to stop fighting the fire
///   {lives}   = hearts during the fire
/// So changing a number on the GameManager updates every board and the help screen.
/// </summary>
[RequireComponent(typeof(Text))]
public class RuleText : MonoBehaviour
{
    [TextArea(3, 12)] public string template;

    void Start()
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
                .Replace("{lives}", gm.maxLives.ToString());
    }
}
