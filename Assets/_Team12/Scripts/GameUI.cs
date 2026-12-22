using System.Collections.Generic;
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

    // 體力 / 濃煙 bars (made in code at start, bottom-left of the HUD).
    GameObject barsRoot, smokeRoot;
    RectTransform staminaFill, smokeFill;
    Image staminaFillImg, smokeFillImg;
    Text staminaPct, smokePct;
    static readonly Color StaminaColor = new Color(0.35f, 0.85f, 0.45f);
    static readonly Color SmokeColor = new Color(0.62f, 0.62f, 0.72f);

    // Hearts, cats counter and fire-suit badge (top-right, under the timer); red flash when hurt.
    GameObject livesRoot;
    RawImage[] hearts;
    Text catsText, suitText;
    Image hurtFlash;
    static Texture2D heartTex;

    // Backpack panel (B).
    GameObject backpackRoot;
    Text backpackText;
    RectTransform dressFill;
    PlayerStamina stamina;
    PlayerBackpack backpack;

    // Balance bar while a carried cat struggles (centre of the screen, below the crosshair).
    GameObject balanceRoot;
    RectTransform balanceMarker;
    Image balanceMarkerImg;
    RectTransform struggleTimeFill;

    RectTransform checklistRect;
    float checklistBaseY;

    void Start()
    {
        // Only the static signs in the restaurant need legacy translations.
        var decor = GameObject.Find("Team12_Decor");
        if (decor)
        {
            RuleText.BindLegacy(decor.transform);
            CollectFitTexts(decor.transform);
        }
        BuildBars();
        // The H help panel and the briefing room boards: text that doesn't fit (English is longer,
        // small or wide game windows) gets smaller instead of running off the panel or the screen.
        if (helpPanel != null)
        {
            RefreshHelpText();
            CollectFitTexts(helpPanel.transform);
            FitHelpPanel();
        }
        var briefing = GameObject.Find("Team12_BriefingRoom");
        if (briefing != null) CollectFitTexts(briefing.transform);
        refitPending = true;                  // after RuleText has filled in the numbers
        // Notices ("Fire! You have 3 hearts…") go in the middle of the screen, a bit above the
        // crosshair, so they don't cover the step list at the top left and players see them first.
        if (noticeText != null)
        {
            var nr = noticeText.rectTransform;
            nr.anchorMin = nr.anchorMax = new Vector2(0.5f, 0.5f);
            nr.pivot = new Vector2(0.5f, 0.5f);
            nr.anchoredPosition = new Vector2(0f, 90f);
            nr.sizeDelta = new Vector2(1400f, 120f);
            noticeText.alignment = TextAnchor.MiddleCenter;
            noticeText.horizontalOverflow = HorizontalWrapMode.Wrap;
            noticeText.verticalOverflow = VerticalWrapMode.Overflow;
            if (noticeText.GetComponent<Outline>() == null)
            {
                var o = noticeText.gameObject.AddComponent<Outline>();
                o.effectColor = new Color(0f, 0f, 0f, 0.85f);
                o.effectDistance = new Vector2(2f, -2f);
            }
        }
        Loc.Changed += OnLanguageChangedRefit;
        // Long objectives (English is longer) wrap onto more lines and push the checklist down,
        // and never run under the timer on the right.
        if (objectiveText != null)
        {
            objectiveText.horizontalOverflow = HorizontalWrapMode.Wrap;
            objectiveText.verticalOverflow = VerticalWrapMode.Overflow;
            var r = objectiveText.rectTransform;
            if (r.anchorMin == r.anchorMax && r.sizeDelta.x > 1100f) r.sizeDelta = new Vector2(1100f, r.sizeDelta.y);
        }
        if (checklistText != null)
        {
            checklistText.horizontalOverflow = HorizontalWrapMode.Wrap;
            checklistRect = checklistText.rectTransform;
            checklistBaseY = checklistRect.anchoredPosition.y;
            checklistRect.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, 260f);
        }
    }

    // Texts that get smaller when they don't fit their box (H panel, briefing boards).
    // Unity's own "Best Fit" treats a Chinese sentence (no spaces) as one long word and shrinks it until
    // the whole sentence fits on one line, so the size is worked out here instead: step down until the
    // wrapped text fits the box's height.
    readonly List<(Text text, int maxSize)> fitTexts = new List<(Text, int)>();
    bool refitPending;

    void CollectFitTexts(Transform root)
    {
        foreach (var t in root.GetComponentsInChildren<Text>(true))
        {
            // Centre painting captions so italic letters do not overhang the left edge.
            if (t.alignment == TextAnchor.MiddleLeft && t.name == "Label" && t.transform.parent.name == "Text")
                t.alignment = TextAnchor.MiddleCenter;
            t.resizeTextForBestFit = false;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            fitTexts.Add((t, t.fontSize));
        }
    }

    void RefreshHelpText()
    {
        // RuleText.Start has not run on the initially hidden help panel.
        if (helpPanel && !helpPanel.activeInHierarchy)
            foreach (var rule in helpPanel.GetComponentsInChildren<RuleText>(true)) rule.Refresh();
    }

    void OnLanguageChangedRefit()
    {
        RefreshHelpText();
        refitPending = true;
    }

    void OnDestroy() => Loc.Changed -= OnLanguageChangedRefit;

    Vector2 lastScreen;
    bool helpVisible;
    readonly Dictionary<Text, (string value, int max)> dynamicSizes = new Dictionary<Text, (string, int)>();

    // These labels change during play. Measure only when the text or layout changes,
    // and always start from the design size so a shorter message grows back.
    void FitMessage(Text t, bool layoutChanged)
    {
        if (!t || !t.isActiveAndEnabled || string.IsNullOrEmpty(t.text)) return;
        if (!dynamicSizes.TryGetValue(t, out var old)) old = (null, t.fontSize);
        if (!layoutChanged && old.value == t.text) return;
        dynamicSizes[t] = (t.text, old.max);
        FitText(t, old.max);
    }

    void LateUpdate()
    {
        var screen = new Vector2(Screen.width, Screen.height);
        bool help = helpPanel && helpPanel.activeInHierarchy;
        bool layoutChanged = refitPending || screen != lastScreen || (help && !helpVisible);
        lastScreen = screen;
        helpVisible = help;
        if (layoutChanged)
        {
            refitPending = false;
            if (help) FitHelpPanel();
            Canvas.ForceUpdateCanvases();
            foreach (var (t, max) in fitTexts) FitText(t, max);
        }
        if (objectiveText && (layoutChanged || lastObjective != objectiveText.text))
        {
            lastObjective = objectiveText.text;
            PlaceChecklist();
        }
        FitMessage(checklistText, layoutChanged);
        FitMessage(promptText, layoutChanged);
        FitMessage(noticeText, layoutChanged);
        FitMessage(warningText, layoutChanged);
        FitMessage(endText, layoutChanged);
        FitMessage(backpackText, layoutChanged);
        FitMessage(suitText, layoutChanged);
    }
    string lastObjective;

    // Wrapped copy is constrained by its line height. Single-line signs must fit
    // their width as well. Reserve padding for outlines and font rounding.
    static void FitText(Text t, int max)
    {
        if (!t || !t.isActiveAndEnabled || string.IsNullOrEmpty(t.text)) return;
        var box = t.rectTransform.rect;
        if (box.width <= 8f || box.height <= 8f) return;
        t.fontSize = max;
        int min = Mathf.Max(12, max / 2);
        while (t.fontSize > min)
        {
            float ratio = (box.height - 5f) / Mathf.Max(1f, t.preferredHeight);
            if (t.horizontalOverflow == HorizontalWrapMode.Overflow)
                ratio = Mathf.Min(ratio, (box.width - 10f) / Mathf.Max(1f, t.preferredWidth));
            if (ratio >= 1f) break;
            if (t.horizontalOverflow == HorizontalWrapMode.Wrap) ratio = Mathf.Sqrt(ratio);
            t.fontSize = Mathf.Clamp(Mathf.FloorToInt(t.fontSize * ratio), min, t.fontSize - 1);
        }
    }

    /// <summary>The H panel is at most 1480 x 920, and never bigger than the screen (minus a margin).</summary>
    void FitHelpPanel()
    {
        if (helpPanel == null) return;
        var rt = helpPanel.transform as RectTransform;
        var canvas = helpPanel.GetComponentInParent<Canvas>();
        if (rt == null || canvas == null) return;
        Vector2 screen = ((RectTransform)canvas.rootCanvas.transform).rect.size;
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = Vector2.zero;
        rt.sizeDelta = new Vector2(Mathf.Min(1480f, screen.x - 72f), Mathf.Min(920f, screen.y - 72f));
    }

    void PlaceChecklist()
    {
        if (checklistRect == null || objectiveText == null) return;
        var o = objectiveText.rectTransform;
        float height = Mathf.Max(60f, Mathf.Ceil(objectiveText.preferredHeight) + 6f);
        o.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);
        float objBottom = o.anchoredPosition.y - height - 10f;
        checklistRect.anchoredPosition = new Vector2(checklistRect.anchoredPosition.x, Mathf.Min(checklistBaseY, objBottom));
    }

    void BuildBars()
    {
        Text any = warningText != null ? warningText : objectiveText != null ? objectiveText : promptText;
        if (any == null) return;
        var canvas = any.GetComponentInParent<Canvas>();
        if (canvas == null) return;

        barsRoot = new GameObject("PlayerBars", typeof(RectTransform));
        var rt = (RectTransform)barsRoot.transform;
        rt.SetParent(canvas.transform, false);
        rt.anchorMin = rt.anchorMax = rt.pivot = Vector2.zero;
        rt.anchoredPosition = new Vector2(40f, 100f);
        rt.sizeDelta = new Vector2(560f, 90f);
        MakeBar(rt, any.font, "體力", StaminaColor, 48f, out staminaFill, out staminaFillImg, out staminaPct);

        smokeRoot = new GameObject("SmokeBar", typeof(RectTransform));
        var sr = (RectTransform)smokeRoot.transform;
        sr.SetParent(rt, false);
        sr.anchorMin = sr.anchorMax = sr.pivot = Vector2.zero;
        sr.anchoredPosition = Vector2.zero; sr.sizeDelta = new Vector2(560f, 40f);
        MakeBar(sr, any.font, "濃煙", SmokeColor, 0f, out smokeFill, out smokeFillImg, out smokePct);
        // The line where you start walking slower (a full bar costs a life).
        var gm = gameManager != null ? gameManager : GameManager.Instance;
        float slowAt = gm != null ? gm.smokeSlowAt : 0.5f;
        var tick = Box(sr, "SlowLine", Vector2.zero, Vector2.zero, new Vector2(80f + 330f * slowAt, 20f), new Vector2(4f, 34f), new Color(1f, 0.7f, 0.15f));
        tick.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        barsRoot.SetActive(false);

        BuildBalanceBar(canvas.transform, any.font);
        BuildLives(canvas.transform, any.font);
        BuildBackpack(canvas.transform, any.font);

        hurtFlash = Box(canvas.transform, "HurtFlash", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(1f, 0f, 0f, 0f));
        hurtFlash.rectTransform.offsetMin = hurtFlash.rectTransform.offsetMax = Vector2.zero;
        hurtFlash.transform.SetAsFirstSibling(); // behind the text
    }

    static Text Label(Transform parent, string name, Font font, int size, TextAnchor a, Vector2 anchor, Vector2 pos, Vector2 sizeDelta, Color c)
    {
        var go = new GameObject(name, typeof(RectTransform));
        var r = (RectTransform)go.transform;
        r.SetParent(parent, false);
        r.anchorMin = r.anchorMax = r.pivot = anchor;
        r.anchoredPosition = pos; r.sizeDelta = sizeDelta;
        var t = go.AddComponent<Text>();
        t.font = font; t.fontSize = size; t.alignment = a; t.color = c; t.raycastTarget = false;
        t.supportRichText = true;
        go.AddComponent<Outline>().effectColor = new Color(0f, 0f, 0f, 0.85f);
        return t;
    }

    /// <summary>A white heart shape (alpha mask), tinted by each RawImage.</summary>
    static Texture2D HeartTexture()
    {
        if (heartTex != null) return heartTex;
        const int N = 64;
        heartTex = new Texture2D(N, N, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        var px = new Color32[N * N];
        for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                // Classic implicit heart: (x²+y²-1)³ - x²y³ <= 0, sampled 4x for soft edges.
                int inside = 0;
                for (int sy = 0; sy < 2; sy++)
                    for (int sx = 0; sx < 2; sx++)
                    {
                        float u = ((x + 0.25f + sx * 0.5f) / N - 0.5f) * 2.6f;
                        float v = ((y + 0.25f + sy * 0.5f) / N - 0.45f) * 2.6f;
                        float q = u * u + v * v - 1f;
                        if (q * q * q - u * u * v * v * v <= 0f) inside++;
                    }
                px[y * N + x] = new Color32(255, 255, 255, (byte)(inside * 255 / 4));
            }
        heartTex.SetPixels32(px);
        heartTex.Apply();
        return heartTex;
    }

    void BuildLives(Transform canvas, Font font)
    {
        livesRoot = new GameObject("Lives", typeof(RectTransform));
        var rt = (RectTransform)livesRoot.transform;
        rt.SetParent(canvas, false);
        rt.anchorMin = rt.anchorMax = rt.pivot = Vector2.one;
        rt.anchoredPosition = new Vector2(-40f, -105f);
        rt.sizeDelta = new Vector2(520f, 160f);

        var gm = gameManager != null ? gameManager : GameManager.Instance;
        int n = gm != null ? Mathf.Max(1, gm.maxLives) : 3;
        hearts = new RawImage[n];
        const float S = 56f;
        for (int i = 0; i < n; i++)
        {
            float x = -S * 0.5f - (n - 1 - i) * (S + 10f);
            foreach (bool back in new[] { true, false })
            {
                var go = new GameObject(back ? "HeartOutline" : "Heart", typeof(RectTransform));
                var r = (RectTransform)go.transform;
                r.SetParent(rt, false);
                r.anchorMin = r.anchorMax = Vector2.one; r.pivot = new Vector2(0.5f, 0.5f);
                r.anchoredPosition = new Vector2(x, -S * 0.5f);
                r.sizeDelta = back ? new Vector2(S + 6f, S + 6f) : new Vector2(S, S);
                var img = go.AddComponent<RawImage>();
                img.texture = HeartTexture(); img.raycastTarget = false;
                img.color = back ? new Color(0f, 0f, 0f, 0.8f) : new Color(0.95f, 0.15f, 0.2f);
                if (!back) hearts[i] = img;
            }
        }
        catsText = Label(rt, "CatsLeft", font, 32, TextAnchor.UpperRight, Vector2.one, new Vector2(0f, -66f), new Vector2(520f, 44f), new Color(1f, 0.85f, 0.4f));
        suitText = Label(rt, "SuitBadge", font, 28, TextAnchor.UpperRight, Vector2.one, new Vector2(0f, -110f), new Vector2(520f, 40f), new Color(1f, 0.7f, 0.3f));
        livesRoot.SetActive(false);
    }

    void BuildBackpack(Transform canvas, Font font)
    {
        backpackRoot = new GameObject("Backpack", typeof(RectTransform));
        var rt = (RectTransform)backpackRoot.transform;
        rt.SetParent(canvas, false);
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = new Vector2(0f, 40f);
        rt.sizeDelta = new Vector2(660f, 336f);
        var bg = Box(rt, "Back", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(0.08f, 0.07f, 0.06f, 0.85f));
        bg.rectTransform.offsetMin = bg.rectTransform.offsetMax = Vector2.zero;
        Label(rt, "Title", font, 36, TextAnchor.MiddleCenter, new Vector2(0.5f, 1f), new Vector2(0f, -40f), new Vector2(600f, 50f), new Color(1f, 0.85f, 0.4f))
            .text = "";
        RuleText.Bind(rt.Find("Title").GetComponent<Text>(), "背包　<size=26>（B 關閉）</size>", "Backpack　<size=26>(B to close)</size>");
        // The fire suit slot.
        Box(rt, "Slot", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -10f), new Vector2(600f, 160f), new Color(1f, 1f, 1f, 0.08f));
        Box(rt, "SuitIcon", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-220f, -10f), new Vector2(80f, 100f), new Color(0.85f, 0.8f, 0.65f));
        Box(rt, "SuitStripe", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-220f, -25f), new Vector2(80f, 10f), new Color(1f, 0.9f, 0.2f));
        backpackText = Label(rt, "SuitText", font, 30, TextAnchor.MiddleLeft, new Vector2(0.5f, 0.5f), new Vector2(50f, -10f), new Vector2(440f, 148f), Color.white);
        var back = Box(rt, "DressBack", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 36f), new Vector2(560f, 16f), new Color(0f, 0f, 0f, 0.6f));
        var fill = Box(back.transform, "DressFill", Vector2.zero, new Vector2(0f, 1f), Vector2.zero, Vector2.zero, new Color(1f, 0.7f, 0.3f));
        dressFill = fill.rectTransform;
        dressFill.offsetMin = dressFill.offsetMax = Vector2.zero;
        backpackRoot.SetActive(false);
    }

    void UpdateLivesAndBackpack(GameManager gm)
    {
        if (stamina == null && gm.player != null) stamina = gm.player.GetComponent<PlayerStamina>();
        if (backpack == null && gm.player != null) backpack = gm.player.GetComponent<PlayerBackpack>();
        bool playing = gm.State == GameManager.GameState.Playing;

        if (livesRoot != null)
        {
            bool show = gm.FireStarted && playing;
            if (livesRoot.activeSelf != show) livesRoot.SetActive(show);
            if (show)
            {
                for (int i = 0; i < hearts.Length; i++)
                {
                    bool full = i < gm.Lives;
                    // The heart just lost blinks while you are briefly safe.
                    bool justLost = i == gm.Lives && gm.Invulnerable;
                    Color c = full ? new Color(0.95f, 0.15f, 0.2f) : new Color(0.35f, 0.35f, 0.35f, 0.8f);
                    if (justLost && Mathf.Repeat(Time.time * 6f, 1f) < 0.5f) c = Color.white;
                    hearts[i].color = c;
                    float pulse = full && gm.Lives == 1 ? 1f + 0.12f * Mathf.Sin(Time.time * 8f) : 1f;
                    hearts[i].rectTransform.localScale = Vector3.one * pulse;
                }
                int notFound = gm.CatsNotFound;
                catsText.text = notFound > 0
                    ? Loc.T($"未找到的貓咪：<size=40><b>{notFound}</b></size> 隻　已救出 {gm.CatsRescued}/{gm.TotalCats}", $"Cats not found: <size=40><b>{notFound}</b></size>　Saved {gm.CatsRescued}/{gm.TotalCats}")
                    : Loc.T($"貓咪都找到了！已救出 {gm.CatsRescued}/{gm.TotalCats}", $"All cats found! Saved {gm.CatsRescued}/{gm.TotalCats}");
                suitText.text = backpack != null && backpack.WearingSuit ? Loc.T("已穿防火裝（火燒不扣心）", "Fire suit on (fire won't take hearts)") : "";
            }
        }

        if (hurtFlash != null)
        {
            float a = Mathf.Clamp01(1f - (Time.time - gm.LastHurtTime) / 0.6f) * 0.45f;
            hurtFlash.color = new Color(1f, 0f, 0f, a);
            hurtFlash.enabled = a > 0.001f;
        }

        if (backpackRoot != null)
        {
            bool show = backpack != null && (backpack.IsOpen || backpack.IsDressing) && playing && !gm.InBriefing;
            if (backpackRoot.activeSelf != show) backpackRoot.SetActive(show);
            if (show)
            {
                string key = backpack.suitKey == KeyCode.Alpha1 ? "1" : backpack.suitKey.ToString();
                backpackText.text = !backpack.HasSuit
                    ? Loc.T("<b>防火裝</b>　<color=#FF7A5C>還沒拿</color>\n到<b>櫃檯區</b>（火災警報旁）的衣架\n對準按 E 拿進背包",
                            "<b>Fire suit</b> · <color=#FF7A5C>Not collected</color>\nFind the rack by the alarm.\nPress E to take the suit.")
                    : backpack.IsDressing
                    ? (backpack.WearingSuit ? Loc.T("<b>防火裝</b>\n脫下中…", "<b>Fire suit</b>\nTaking it off…") : Loc.T("<b>防火裝</b>\n穿上中…（走路會變很慢）", "<b>Fire suit</b>\nPutting it on… (you walk slowly)"))
                    : backpack.WearingSuit
                        ? Loc.T($"<b>防火裝</b>　<color=#6BE38C>已穿上</color>\n被火燒到不會少一顆心\n按 <b>{key}</b> 脫下", $"<b>Fire suit</b>　<color=#6BE38C>on</color>\nFire won't take your hearts\nPress <b>{key}</b> to take it off")
                        : Loc.T($"<b>防火裝</b>　未穿\n按 <b>{key}</b> 穿上（約 {backpack.dressSeconds:0.#} 秒）\n穿上後被火燒到不會少一顆心", $"<b>Fire suit</b>　off\nPress <b>{key}</b> to put it on (about {backpack.dressSeconds:0.#} s)\nThen fire won't take your hearts");
                dressFill.anchorMax = new Vector2(backpack.IsDressing ? backpack.Dressing01 : 0f, 1f);
            }
        }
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
        tt.raycastTarget = false;
        RuleText.Bind(tt, "貓咪在掙扎！按住 滑鼠左鍵 ← / → 右鍵，把貓咪保持在中間", "Hold left or right click to keep the cat centered");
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
        var labelText = MakeText(label + "Label", label, 0f, 76f, TextAnchor.MiddleLeft);
        labelText.resizeTextForBestFit = true;   // English words are longer: shrink to fit instead of cutting off
        labelText.resizeTextMinSize = 14;
        labelText.resizeTextMaxSize = 28;
        RuleText.Bind(labelText, label, label == "體力" ? "Stamina" : label == "濃煙" ? "Smoke" : label);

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

        pct = MakeText(label + "Percent", "0%", 420f, 140f, TextAnchor.MiddleLeft);
    }

    void UpdateBar(RectTransform fill, Image img, Text pct, float v, Color baseColor, float flashFrom = 0.66f)
    {
        if (fill == null) return;
        fill.anchorMax = new Vector2(Mathf.Clamp01(v), 1f);
        // Flash red as it gets close to full.
        Color c = baseColor;
        if (v > flashFrom) c = Color.Lerp(baseColor, Color.red, 0.5f + 0.5f * Mathf.Sin(Time.time * 12f));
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
        if (helpPanel && Input.GetKeyDown(helpKey))
        {
            helpPanel.SetActive(!helpPanel.activeSelf);
            if (helpPanel.activeSelf)
            {
                refitPending = true;
                // In front of the stamina / smoke bars and other HUD added at runtime;
                // only the full-screen fade stays on top.
                helpPanel.transform.SetAsLastSibling();
                if (fadeImage != null && fadeImage.transform.parent == helpPanel.transform.parent) fadeImage.transform.SetAsLastSibling();
            }
        }

        if (objectiveText && objectiveText.text != gm.Objective) objectiveText.text = gm.Objective;
        if (checklistText) checklistText.text = BuildChecklist(gm);
        if (noticeText) noticeText.text = gm.Notice;

        if (timerText)
        {
            float t = gm.FireStarted ? gm.TimeRemaining : gm.ShiftTimeRemaining;
            string label = gm.FireStarted ? "" : Loc.T("營業 ", "Open ");
            timerText.text = gm.InBriefing ? "" : gm.FireStarted || gm.useShiftPhase
                ? $"{label}{Mathf.FloorToInt(t / 60f):00}:{Mathf.FloorToInt(t % 60f):00}"
                : "";
        }

        if (promptText)
        {
            string p = interaction != null ? interaction.CurrentPrompt : null;
            if (string.IsNullOrEmpty(p) && !string.IsNullOrEmpty(gm.DoorPrompt)) p = gm.DoorPrompt;
            if (string.IsNullOrEmpty(p) && interaction != null)
            {
                if (interaction.CarriedCat != null)
                    p = interaction.CarriedCat.IsStruggling ? "" : Loc.T("抱著貓咪（走到大門 / Q 放下）", "Carrying the cat (go to the front door / Q to put down)");
                else if (interaction.HeldItem != null)
                    p = TaskDropZone.SnapZoneFor(interaction.HeldItem, interaction) != null
                        ? Loc.T($"按 E 把{interaction.HeldItem.itemName}放進綠框", $"Press E to put the {Loc.Name(interaction.HeldItem.itemName)} in the green box")
                        : TaskDropZone.NearZoneFor(interaction.HeldItem, interaction) != null
                            ? Loc.T("準星對準桌上的綠框再按 E 放進去", "Aim at the green box on the table, then press E")
                            : Loc.T($"手持：{interaction.HeldItem.itemName}（左鍵使用 / Q 放下）", $"Holding: {Loc.Name(interaction.HeldItem.itemName)} · Left click: use · Q: drop");
            }
            promptText.text = p ?? "";
        }

        UpdateLivesAndBackpack(gm);

        if (barsRoot != null)
        {
            bool show = !gm.InBriefing && gm.State == GameManager.GameState.Playing;
            if (barsRoot.activeSelf != show) barsRoot.SetActive(show);
            if (show)
            {
                if (stamina != null)
                {
                    staminaFill.anchorMax = new Vector2(stamina.Stamina01, 1f);
                    staminaFillImg.color = stamina.Exhausted
                        ? Color.Lerp(new Color(0.9f, 0.5f, 0.1f), Color.red, 0.5f + 0.5f * Mathf.Sin(Time.time * 10f))
                        : Color.Lerp(new Color(1f, 0.8f, 0.2f), StaminaColor, stamina.Stamina01 * 2f);
                    staminaPct.text = stamina.Exhausted ? Loc.T("疲勞！", "Tired!") : stamina.IsSprinting ? Loc.T("疾走", "Running") : Loc.T("Shift 疾走", "Shift: run");
                }
                bool smokeOn = gm.FireStarted;
                if (smokeRoot.activeSelf != smokeOn) smokeRoot.SetActive(smokeOn);
                // From the slow line you walk slower; a full bar costs a life. Flash once you're slowed.
                if (smokeOn) UpdateBar(smokeFill, smokeFillImg, smokePct, gm.Smoke01, SmokeColor, gm.smokeSlowAt);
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
                if (gm.SuitProtecting) w = Loc.T("防火裝保護中，盡快離開火源", "The fire suit protects you. Get away from the fire");
                else if (gm.InFireRadius) w = Loc.T("被火燒到了！快離開火源", "You are burning! Get away from the fire");
                else if (gm.SmokeSlowed) w = gm.InSmoke ? Loc.T("被濃煙嗆到，走不快了！按 C 蹲低，濃煙條滿了會少一顆心", "Smoke slows you. C: crouch. Full bar: lose a heart.")
                                                       : Loc.T("被濃煙嗆到，走不快了！先待在濃煙下方喘口氣", "Stay below the smoke to catch your breath.");
                else if (gm.InSmoke) w = Loc.T("吸入濃煙！按 C 蹲低前進", "You are in the smoke! Press C to get low");
                else if (gm.FireTooBig && interaction != null && interaction.HeldItem is FireExtinguisher)
                    w = Loc.T("火勢太大，請放棄滅火、立即疏散", "The fire is too big. Stop and get everyone out now");
            }
            warningText.text = w;
        }

        bool ended = gm.State != GameManager.GameState.Playing;
        if (endPanel && endPanel.activeSelf != ended) endPanel.SetActive(ended);
        if (ended && endText)
            endText.text = (gm.State == GameManager.GameState.Won ? Loc.T("任務成功\n", "Mission complete\n") : Loc.T("任務失敗\n", "Mission failed\n")) + gm.EndMessage
                         + Loc.T($"\n\n<size=36>按 {gm.restartKey} 重新開始</size>", $"\n\n<size=36>Press {gm.restartKey} to restart</size>");
    }

    string BuildChecklist(GameManager gm)
    {
        sb.Clear();
        if (gm.InBriefing) return "";
        if (!gm.FireStarted)
        {
            if (gm.useShiftPhase) sb.Append(Mark(gm.ShiftTasksDone >= gm.shiftTasksRequired))
                                    .Append(Loc.T($" 營業工作 {gm.ShiftTasksDone}/{gm.shiftTasksRequired}", $" Jobs {gm.ShiftTasksDone}/{gm.shiftTasksRequired}"));
            return sb.ToString();
        }
        if (!gm.Settings.fullChecklist) return "";   // hard mode: no step list once the fire starts
        // Numbered steps: the one to do now is bright yellow with ▶, finished ones green ✔ and faded,
        // later ones grey. The fire suit is optional, so it has no number and is never "the step now".
        bool suit = backpack != null && backpack.HasSuit;
        var steps = new (bool done, string text)[]
        {
            (gm.GasClosed, Loc.T("關閉瓦斯總開關（廚房）", "Turn off the gas (kitchen)")),
            (gm.AlarmRaised, Loc.T("按下火災警報（櫃檯）", "Press the fire alarm (counter)")),
            (gm.TotalCats > 0 && gm.CatsRescued >= gm.TotalCats, Loc.T($"救出貓咪 {gm.CatsRescued}/{gm.TotalCats}", $"Save the cats {gm.CatsRescued}/{gm.TotalCats}")),
            (gm.State == GameManager.GameState.Won, Loc.T("大家都出去後，到大門按 E 開門逃生", "When everyone is out, open the front door (E)")),
        };
        int now = -1;
        for (int i = 0; i < steps.Length; i++) if (!steps[i].done) { now = i; break; }
        for (int i = 0; i < steps.Length; i++)
        {
            string line = $"{i + 1}. {steps[i].text}";
            if (steps[i].done) sb.Append("<color=#6BE38C99>✔ ").Append(line).Append("</color>\n");
            else if (i == now) sb.Append("<color=#FFD84A><b>▶ ").Append(line).Append("</b></color>\n");
            else sb.Append("<color=#C8CCD2AA>   ").Append(line).Append("</color>\n");
            if (i == 1)
            {
                // Optional fire suit, just under the alarm.
                string suitText = suit ? (backpack.WearingSuit ? Loc.T("已穿上防火裝", "Fire suit on") : Loc.T("穿上防火裝（B → 1）", "Put on the fire suit (B → 1)"))
                                       : Loc.T("拿防火裝（可選，警報旁的衣架）", "Get the fire suit (optional, rack by the alarm)");
                bool suitDone = suit && backpack.WearingSuit;
                sb.Append(suitDone ? "<color=#6BE38C99>   ✔ " : "<color=#C8CCD2AA>   ○ ").Append(suitText).Append("</color>\n");
                // People leave by themselves after the alarm: just a status line, nothing to do.
                if (gm.PeopleRemaining == 0)
                    sb.Append("<color=#6BE38C99>   ✔ ").Append(Loc.T("客人和員工都出去了", "Guests and workers are all out")).Append("</color>\n");
                else if (gm.AlarmRaised)
                    sb.Append("<color=#C8CCD2AA>   … ").Append(Loc.T($"客人和員工正自己走向大門（還剩 {gm.PeopleRemaining} 人）", $"Evacuating: {gm.PeopleRemaining} still inside")).Append("</color>\n");
                else
                    sb.Append("<color=#C8CCD2AA>   … ").Append(Loc.T("按下警報後，客人和員工會自己走向大門", "Guests and staff leave when the alarm sounds")).Append("</color>\n");
            }
        }
        return sb.ToString();
    }

    static string Mark(bool done) => done ? "●" : "○";
}
