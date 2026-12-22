using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Pause menu (Esc) and end-screen buttons, built in code (GameManager adds it at start, so the
/// scene needs no change).
///   - Esc while playing: pauses the game (time stops, sound pauses, the cursor is freed) and shows
///     繼續 / 重來（同難度） / 重新選難度 / 退出遊戲. Esc again resumes.
///   - After winning or losing: 重來（同難度） / 重新選難度 / 退出遊戲 under the result text.
/// "重來（同難度）" restarts straight in the restaurant with the same difficulty; "重新選難度" goes back
/// to the briefing room. Other scripts check <see cref="IsPaused"/> to ignore input while paused.
/// Also the language switch: L at any time, or the "English / Chinese" button in the pause menu
/// (the button shows the other language: "English" in Chinese mode, "Chinese" in English mode).
/// </summary>
public class GameMenu : MonoBehaviour
{
    public static bool IsPaused { get; private set; }

    public KeyCode pauseKey = KeyCode.Escape;
    public KeyCode languageKey = KeyCode.L;

    GameObject pausePanel, endButtons;
    Font font;
    readonly System.Collections.Generic.List<(Text text, string zh, string en)> labels = new System.Collections.Generic.List<(Text, string, string)>();

    void Awake()
    {
        IsPaused = false;
        Time.timeScale = 1f;
        AudioListener.pause = false;
    }

    void Start()
    {
        font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (FindFirstObjectByType<EventSystem>() == null)
            new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));

        var canvasGO = new GameObject("GameMenuCanvas", typeof(RectTransform));
        canvasGO.transform.SetParent(transform, false);
        var canvas = canvasGO.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;   // above the HUD and the end panel
        var scaler = canvasGO.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        canvasGO.AddComponent<GraphicRaycaster>();

        // ---- pause menu: dark full-screen backdrop with a centred card ----
        pausePanel = Panel(canvasGO.transform, "PauseMenu", new Color(0f, 0f, 0f, 0.6f));
        var card = Rect("Card", pausePanel.transform);
        card.sizeDelta = new Vector2(560f, 560f);
        card.gameObject.AddComponent<Image>().color = new Color(0.08f, 0.09f, 0.11f, 0.95f);
        card.sizeDelta = new Vector2(560f, 650f);
        Label(card, "暫停", "Paused", 56, new Vector2(0f, 245f));
        Label(card, "按 Esc 繼續", "Press Esc to go on", 24, new Vector2(0f, 190f)).color = new Color(1f, 1f, 1f, 0.6f);
        Button(card, "繼續", "Continue", new Vector2(0f, 105f), Resume);
        Button(card, "重來（同難度）", "Restart (same mode)", new Vector2(0f, 15f), RestartSame);
        Button(card, "重新選難度", "Choose mode again", new Vector2(0f, -75f), ChooseDifficulty);
        Button(card, "English", "Chinese", new Vector2(0f, -165f), Loc.Toggle);   // shows the other language
        Button(card, "退出遊戲", "Quit game", new Vector2(0f, -255f), Quit);
        pausePanel.SetActive(false);

        // ---- end screen: a row of buttons below the result text (GameUI draws the text) ----
        endButtons = new GameObject("EndButtons", typeof(RectTransform));
        endButtons.transform.SetParent(canvasGO.transform, false);
        var row = (RectTransform)endButtons.transform;
        row.anchorMin = row.anchorMax = new Vector2(0.5f, 0.5f);
        row.anchoredPosition = new Vector2(0f, -250f);
        Button(row, "重來（同難度）", "Restart (same mode)", new Vector2(-340f, 0f), RestartSame);
        Button(row, "重新選難度", "Choose mode again", new Vector2(0f, 0f), ChooseDifficulty);
        Button(row, "退出遊戲", "Quit game", new Vector2(340f, 0f), Quit);
        endButtons.SetActive(false);

        Loc.Changed += RefreshLabels;
    }

    void RefreshLabels()
    {
        foreach (var (text, zh, en) in labels) if (text != null) text.text = Loc.T(zh, en);
    }

    void Update()
    {
        var gm = GameManager.Instance;
        bool ended = gm != null && gm.State != GameManager.GameState.Playing;
        if (endButtons != null && endButtons.activeSelf != ended) endButtons.SetActive(ended);
        if (ended)
        {
            if (IsPaused) Resume();
            return;
        }
        if (Input.GetKeyDown(languageKey)) Loc.Toggle();
        if (Input.GetKeyDown(pauseKey))
        {
            if (IsPaused) Resume(); else Pause();
        }
    }

    void Pause()
    {
        IsPaused = true;
        Time.timeScale = 0f;
        AudioListener.pause = true;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        pausePanel.SetActive(true);
    }

    void Resume()
    {
        IsPaused = false;
        Time.timeScale = 1f;
        AudioListener.pause = false;
        var gm = GameManager.Instance;
        if (gm == null || gm.lockCursor) { Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false; }
        if (pausePanel != null) pausePanel.SetActive(false);
    }

    void RestartSame()
    {
        Unfreeze();
        if (GameManager.Instance != null) GameManager.Instance.RestartSameDifficulty();
    }

    void ChooseDifficulty()
    {
        Unfreeze();
        if (GameManager.Instance != null) GameManager.Instance.Restart();
    }

    void Quit()
    {
        Unfreeze();
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    static void Unfreeze()
    {
        IsPaused = false;
        Time.timeScale = 1f;
        AudioListener.pause = false;
    }

    void OnDestroy()
    {
        Loc.Changed -= RefreshLabels;
        if (IsPaused) Unfreeze();
    }

    // ---------------- UI helpers ----------------

    static RectTransform Rect(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return (RectTransform)go.transform;
    }

    static GameObject Panel(Transform parent, string name, Color color)
    {
        var rt = Rect(name, parent);
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
        rt.gameObject.AddComponent<Image>().color = color;
        return rt.gameObject;
    }

    Text Label(Transform parent, string zh, string en, int size, Vector2 pos)
    {
        var rt = Rect("Label", parent);
        rt.anchoredPosition = pos;
        rt.sizeDelta = new Vector2(520f, 70f);
        var t = rt.gameObject.AddComponent<Text>();
        t.font = font; t.text = Loc.T(zh, en); t.fontSize = size; t.fontStyle = FontStyle.Bold;
        labels.Add((t, zh, en));
        t.alignment = TextAnchor.MiddleCenter; t.color = Color.white; t.raycastTarget = false;
        return t;
    }

    void Button(Transform parent, string zh, string en, Vector2 pos, UnityEngine.Events.UnityAction onClick)
    {
        var rt = Rect("Button_" + en, parent);
        rt.anchoredPosition = pos;
        rt.sizeDelta = new Vector2(320f, 70f);
        var img = rt.gameObject.AddComponent<Image>();
        img.color = Color.white;   // the button's colour block tints this
        var b = rt.gameObject.AddComponent<UnityEngine.UI.Button>();
        var colors = b.colors;
        colors.normalColor = new Color(0.2f, 0.22f, 0.26f, 1f);
        colors.highlightedColor = new Color(0.85f, 0.62f, 0.25f, 1f);
        colors.pressedColor = new Color(0.7f, 0.5f, 0.2f, 1f);
        colors.selectedColor = colors.normalColor;
        b.colors = colors;
        b.targetGraphic = img;
        b.onClick.AddListener(onClick);
        var label = Label(rt, zh, en, 30, Vector2.zero);
        label.rectTransform.sizeDelta = new Vector2(292f, 58f);
        label.resizeTextForBestFit = true;
        label.resizeTextMinSize = 21;
        label.resizeTextMaxSize = 30;
    }
}
