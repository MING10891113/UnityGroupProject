using System.Text;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Polls GameManager / InteractionController each frame and updates the HUD:
/// objective, checklist of training steps, timer, interaction prompt, warnings, end panel,
/// the H help overlay and the fade used when leaving the briefing room.
/// </summary>
public class GameUI : MonoBehaviour
{
    public GameManager gameManager;
    public InteractionController interaction;

    public Text objectiveText;
    public Text checklistText;
    public Text timerText;
    public Text promptText;
    public Text warningText;
    public Text noticeText;
    public GameObject endPanel;
    public Text endText;

    [Header("Added by the briefing-room tool")]
    [Tooltip("Full-screen black image used for the fade into the restaurant.")]
    public Image fadeImage;
    [Tooltip("Controls / rules overlay, toggled with helpKey.")]
    public GameObject helpPanel;
    public KeyCode helpKey = KeyCode.H;

    readonly StringBuilder sb = new StringBuilder();

    void Update()
    {
        var gm = gameManager != null ? gameManager : GameManager.Instance;
        if (gm == null) return;

        if (fadeImage)
        {
            var c = fadeImage.color; c.a = gm.FadeAlpha; fadeImage.color = c;
            fadeImage.enabled = gm.FadeAlpha > 0.001f;
        }
        if (helpPanel && Input.GetKeyDown(helpKey)) helpPanel.SetActive(!helpPanel.activeSelf);

        if (objectiveText) objectiveText.text = gm.Objective;
        if (checklistText) checklistText.text = BuildChecklist(gm);
        if (noticeText) noticeText.text = gm.Notice;

        if (timerText)
        {
            float t = gm.FireStarted ? gm.TimeRemaining : gm.ShiftTimeRemaining;
            string label = gm.FireStarted ? "" : "營業 ";
            timerText.text = gm.InBriefing ? "" : gm.FireStarted || gm.useShiftPhase
                ? $"{label}{Mathf.FloorToInt(t / 60f):00}:{Mathf.FloorToInt(t % 60f):00}"
                : "";
        }

        if (promptText)
        {
            string p = interaction != null ? interaction.CurrentPrompt : null;
            if (string.IsNullOrEmpty(p) && interaction != null)
            {
                if (interaction.CarriedCat != null) p = "抱著貓咪（走到大門 / Q 放下）";
                else if (interaction.HeldItem != null)
                    p = TaskDropZone.SnapZoneFor(interaction.HeldItem, interaction) != null
                        ? $"按 Q 把{interaction.HeldItem.itemName}放進綠框"
                        : TaskDropZone.NearZoneFor(interaction.HeldItem, interaction) != null
                            ? $"準星對準桌上的綠框再按 Q（沒對準會掉到地上）"
                            : $"手持：{interaction.HeldItem.itemName}（左鍵使用 / Q 放下）";
            }
            promptText.text = p ?? "";
        }

        if (warningText)
        {
            string w = "";
            if (gm.FireStarted && gm.State == GameManager.GameState.Playing)
            {
                if (gm.InFireRadius) w = "太燙了！快離開火源";
                else if (gm.InSmoke) w = "吸入濃煙！按住 C 蹲低前進";
                else if (gm.FireTooBig && interaction != null && interaction.HeldItem is FireExtinguisher)
                    w = "火勢太大，請放棄滅火、立即疏散";
            }
            warningText.text = w;
        }

        bool ended = gm.State != GameManager.GameState.Playing;
        if (endPanel && endPanel.activeSelf != ended) endPanel.SetActive(ended);
        if (ended && endText)
            endText.text = (gm.State == GameManager.GameState.Won ? "任務成功\n" : "任務失敗\n") + gm.EndMessage
                         + $"\n\n<size=36>按 {gm.restartKey} 重新開始</size>";
    }

    string BuildChecklist(GameManager gm)
    {
        sb.Clear();
        if (gm.InBriefing) return "";
        if (!gm.FireStarted)
        {
            if (gm.useShiftPhase) sb.Append(Mark(gm.ShiftTasksDone >= gm.shiftTasksRequired))
                                    .Append($" 營業工作 {gm.ShiftTasksDone}/{gm.shiftTasksRequired}");
            return sb.ToString();
        }
        sb.Append(Mark(gm.AlarmRaised)).Append(" 按下火災警報\n");
        sb.Append(Mark(gm.GasClosed)).Append(" 關閉瓦斯總開關\n");
        sb.Append(Mark(gm.AlarmRaised && gm.PeopleRemaining == 0))
          .Append(gm.PeopleRemaining > 0
              ? $" 疏散人員（店內還有客人 {gm.CustomersRemaining} 位、員工 {gm.StaffRemaining} 位）\n"
              : " 疏散客人與員工\n");
        sb.Append(Mark(gm.TotalCats > 0 && gm.CatsRescued >= gm.TotalCats))
          .Append($" 救出貓咪 {gm.CatsRescued}/{gm.TotalCats}");
        return sb.ToString();
    }

    static string Mark(bool done) => done ? "●" : "○";
}
