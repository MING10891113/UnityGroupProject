using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Polls GameManager / InteractionController each frame and updates the HUD.
/// </summary>
public class GameUI : MonoBehaviour
{
    public GameManager gameManager;
    public InteractionController interaction;

    public Text objectiveText;
    public Text timerText;
    public Text promptText;
    public Text warningText;
    public GameObject endPanel;
    public Text endText;

    void Update()
    {
        var gm = gameManager != null ? gameManager : GameManager.Instance;
        if (gm == null) return;

        if (objectiveText) objectiveText.text = gm.Objective;

        if (timerText)
        {
            if (gm.FireStarted)
            {
                float t = gm.TimeRemaining;
                timerText.text = $"{Mathf.FloorToInt(t / 60f):00}:{Mathf.FloorToInt(t % 60f):00}";
            }
            else timerText.text = "";
        }

        if (promptText)
        {
            string p = interaction != null ? interaction.CurrentPrompt : null;
            if (string.IsNullOrEmpty(p) && interaction != null && interaction.HeldItem != null)
                p = $"手持：{interaction.HeldItem.itemName}（左鍵使用 / Q 放下）";
            promptText.text = p ?? "";
        }

        if (warningText) warningText.text = gm.HeatExposure01 > 0.05f ? "太燙了！快離開火源" : "";

        bool ended = gm.State != GameManager.GameState.Playing;
        if (endPanel && endPanel.activeSelf != ended) endPanel.SetActive(ended);
        if (ended && endText)
            endText.text = (gm.State == GameManager.GameState.Won ? "任務成功\n" : "任務失敗\n") + gm.EndMessage;
    }
}
