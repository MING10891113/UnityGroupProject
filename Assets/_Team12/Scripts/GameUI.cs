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

    // 灼傷 / 濃煙 bars (made in code at start, bottom-left of the HUD).
    GameObject barsRoot;
    RectTransform burnFill, smokeFill;
    Image burnFillImg, smokeFillImg;
    Text burnPct, smokePct;
    static readonly Color BurnColor = new Color(1f, 0.42f, 0.12f);
    static readonly Color SmokeColor = new Color(0.62f, 0.62f, 0.72f);

    // Balance bar while a carried cat struggles (centre of the screen, below the crosshair).
    GameObject balanceRoot;
    RectTransform balanceMarker;
    Image balanceMarkerImg;
    RectTransform struggleTimeFill;

    void Start() => BuildBars();

    void BuildBars()
    {
        Text any = warningText != null ? warningText : objectiveText != null ? objectiveText : promptText;
        if (any == null) return;
        var canvas = any.GetComponentInParent<Canvas>();
        if (canvas == null) return;

        barsRoot = new GameObject("ExposureBars", typeof(RectTransform));
        var rt = (RectTransform)barsRoot.transform;
        rt.SetParent(canvas.transform, false);
        rt.anchorMin = rt.anchorMax = rt.pivot = Vector2.zero;
        rt.anchoredPosition = new Vector2(40f, 100f);
        rt.sizeDelta = new Vector2(520f, 90f);
        MakeBar(rt, any.font, "灼傷", BurnColor, 48f, out burnFill, out burnFillImg, out burnPct);
        MakeBar(rt, any.font, "濃煙", SmokeColor, 0f, out smokeFill, out smokeFillImg, out smokePct);
        barsRoot.SetActive(false);

        BuildBalanceBar(canvas.transform, any.font);
    }

    static Image Box(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax, Vector2 pos, Vector2 size, Color c)
    {
        var go = new GameObject(name, typeof(RectTransform));
        var r = (RectTransform)go.transform;
        r.SetParent(parent, false);
        r.anchorMin = anchorMin; r.anchorMax = anchorMax; r.pivot = new Vector2(0.5f, 0.5f);
        r.anchoredPosition = pos; r.sizeDelta = size;
        var img = go.AddComponent<Image>();
        img.color = c; img.raycastTarget = false;
        return img;
    }

    void BuildBalanceBar(Transform canvas, Font font)
    {
        const float W = 560f, H = 30f;
        balanceRoot = new GameObject("CatBalance", typeof(RectTransform));
        var rt = (RectTransform)balanceRoot.transform;
        rt.SetParent(canvas, false);
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = new Vector2(0f, -170f);
        rt.sizeDelta = new Vector2(W, 120f);

        var title = new GameObject("Title", typeof(RectTransform));
        var tr = (RectTransform)title.transform;
        tr.SetParent(rt, false);
        tr.anchorMin = tr.anchorMax = tr.pivot = new Vector2(0.5f, 0.5f);
        tr.anchoredPosition = new Vector2(0f, 42f); tr.sizeDelta = new Vector2(W + 300f, 40f);
        var tt = title.AddComponent<Text>();
        tt.font = font; tt.fontSize = 30; tt.alignment = TextAnchor.MiddleCenter; tt.color = new Color(1f, 0.85f, 0.4f);
        tt.text = "貓咪在掙扎！按住 滑鼠左鍵 ← / → 右鍵，把貓咪保持在中間"; tt.raycastTarget = false;
        title.AddComponent<Outline>().effectColor = new Color(0f, 0f, 0f, 0.8f);

        var c = new Vector2(0.5f, 0.5f);
        Box(rt, "Back", c, c, Vector2.zero, new Vector2(W, H), new Color(0f, 0f, 0f, 0.6f));
        Box(rt, "DangerL", c, c, new Vector2(-W * 0.42f, 0f), new Vector2(W * 0.16f, H - 6f), new Color(0.85f, 0.15f, 0.1f, 0.8f));
        Box(rt, "DangerR", c, c, new Vector2(W * 0.42f, 0f), new Vector2(W * 0.16f, H - 6f), new Color(0.85f, 0.15f, 0.1f, 0.8f));
        Box(rt, "Safe", c, c, Vector2.zero, new Vector2(W * 0.3f, H - 6f), new Color(0.3f, 0.85f, 0.4f, 0.7f));
        balanceMarkerImg = Box(rt, "Marker", c, c, Vector2.zero, new Vector2(12f, H + 18f), Color.white);
        balanceMarker = balanceMarkerImg.rectTransform;

        // How long the struggle still lasts.
        var timeBack = Box(rt, "TimeBack", c, c, new Vector2(0f, -30f), new Vector2(W, 8f), new Color(0f, 0f, 0f, 0.5f));
        var fill = Box(timeBack.transform, "TimeFill", Vector2.zero, new Vector2(1f, 1f), Vector2.zero, Vector2.zero, new Color(1f, 0.85f, 0.4f));
        struggleTimeFill = fill.rectTransform;
        struggleTimeFill.offsetMin = struggleTimeFill.offsetMax = Vector2.zero;
        balanceRoot.SetActive(false);
    }

    static void MakeBar(RectTransform parent, Font font, string label, Color color, float y,
                        out RectTransform fill, out Image fillImg, out Text pct)
    {
        Text MakeText(string name, string text, float x, float w, TextAnchor a)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var r = (RectTransform)go.transform;
            r.SetParent(parent, false);
            r.anchorMin = r.anchorMax = r.pivot = Vector2.zero;
            r.anchoredPosition = new Vector2(x, y);
            r.sizeDelta = new Vector2(w, 40f);
            var t = go.AddComponent<Text>();
            t.font = font; t.fontSize = 28; t.alignment = a; t.color = Color.white; t.text = text;
            t.raycastTarget = false;
            var o = go.AddComponent<Outline>(); o.effectColor = new Color(0f, 0f, 0f, 0.8f);
            return t;
        }
        MakeText(label + "Label", label, 0f, 80f, TextAnchor.MiddleLeft);

        var bg = new GameObject(label + "Bar", typeof(RectTransform));
        var br = (RectTransform)bg.transform;
        br.SetParent(parent, false);
        br.anchorMin = br.anchorMax = br.pivot = Vector2.zero;
        br.anchoredPosition = new Vector2(80f, y + 8f);
        br.sizeDelta = new Vector2(330f, 24f);
        var bgImg = bg.AddComponent<Image>();
        bgImg.color = new Color(0f, 0f, 0f, 0.55f);
        bgImg.raycastTarget = false;

        var f = new GameObject("Fill", typeof(RectTransform));
        fill = (RectTransform)f.transform;
        fill.SetParent(br, false);
        fill.anchorMin = Vector2.zero; fill.anchorMax = new Vector2(0f, 1f);
        fill.offsetMin = new Vector2(2f, 2f); fill.offsetMax = new Vector2(-2f, -2f);
        fillImg = f.AddComponent<Image>();
        fillImg.color = color;
        fillImg.raycastTarget = false;

        pct = MakeText(label + "Percent", "0%", 420f, 100f, TextAnchor.MiddleLeft);
    }

    void UpdateBar(RectTransform fill, Image img, Text pct, float v, Color baseColor)
    {
        if (fill == null) return;
        fill.anchorMax = new Vector2(Mathf.Clamp01(v), 1f);
        // Flash red as it gets close to full.
        Color c = baseColor;
        if (v > 0.66f) c = Color.Lerp(baseColor, Color.red, 0.5f + 0.5f * Mathf.Sin(Time.time * 12f));
        img.color = c;
        if (pct != null) pct.text = Mathf.RoundToInt(Mathf.Clamp01(v) * 100f) + "%";
    }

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
                if (interaction.CarriedCat != null)
                    p = interaction.CarriedCat.IsStruggling ? "" : "抱著貓咪（走到大門 / Q 放下）";
                else if (interaction.HeldItem != null)
                    p = TaskDropZone.SnapZoneFor(interaction.HeldItem, interaction) != null
                        ? $"按 Q 把{interaction.HeldItem.itemName}放進綠框"
                        : TaskDropZone.NearZoneFor(interaction.HeldItem, interaction) != null
                            ? $"準星對準桌上的綠框再按 Q（沒對準會掉到地上）"
                            : $"手持：{interaction.HeldItem.itemName}（左鍵使用 / Q 放下）";
            }
            promptText.text = p ?? "";
        }

        if (barsRoot != null)
        {
            bool show = gm.FireStarted && gm.State == GameManager.GameState.Playing;
            if (barsRoot.activeSelf != show) barsRoot.SetActive(show);
            if (show)
            {
                UpdateBar(burnFill, burnFillImg, burnPct, gm.Burn01, BurnColor);
                UpdateBar(smokeFill, smokeFillImg, smokePct, gm.Smoke01, SmokeColor);
            }
        }

        if (balanceRoot != null)
        {
            var cat = interaction != null ? interaction.CarriedCat : null;
            bool show = cat != null && cat.IsStruggling && gm.State == GameManager.GameState.Playing;
            if (balanceRoot.activeSelf != show) balanceRoot.SetActive(show);
            if (show)
            {
                float b = Mathf.Clamp(cat.Balance, -1f, 1f);
                balanceMarker.anchoredPosition = new Vector2(b * 560f * 0.5f, 0f);
                balanceMarkerImg.color = Mathf.Abs(b) > 0.7f ? Color.Lerp(Color.white, Color.red, 0.5f + 0.5f * Mathf.Sin(Time.time * 14f)) : Color.white;
                struggleTimeFill.anchorMax = new Vector2(cat.StruggleLeft01, 1f);
            }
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
