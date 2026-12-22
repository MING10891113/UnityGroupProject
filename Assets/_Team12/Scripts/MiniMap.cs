using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Pocket map of the restaurant.
///   - Hidden while playing; press M to open it in the bottom-right corner, M again to close.
///   - Shows the area names, where you are (yellow arrow = your facing), the exit, the
///     fire alarm, gas valve and extinguisher, and fires as they start (red dots).
/// The floor plan is photographed ONCE from above when the game starts, so it costs
/// almost nothing per frame; only the markers move.
/// Area names come from the children of `labelRoot` (MapLabels in the scene): each child's
/// name is the text and its position is where it appears. Move or rename them freely.
/// </summary>
public class MiniMap : MonoBehaviour
{
    [Header("Area covered (set by the scene setup tool)")]
    public Vector3 center;
    [Tooltip("Width = height of the square area shown, in metres.")]
    public float size = 80f;
    public float floorY;

    [Header("What to show")]
    public Transform player;
    public Transform labelRoot;
    [Tooltip("Things with a fixed label on the map, e.g. 出口 / 警報器 / 瓦斯 / 滅火器.")]
    public List<Transform> pointsOfInterest = new List<Transform>();
    public List<string> pointLabels = new List<string>();

    [Header("Look")]
    public KeyCode toggleKey = KeyCode.M;
    [Tooltip("Show a small map in the corner while the big one is closed.")]
    public bool showCornerMap = false;
    public float smallSize = 300f;
    public float largeSize = 820f; // kept for older scenes; the open map uses openSize
    [Tooltip("Size of the map when opened with M, in the bottom-right corner.")]
    public float openSize = 410f;
    [Tooltip("Show the map as soon as the player enters the restaurant (M still hides / shows it).")]
    public bool openOnEnter = true;
    public int textureSize = 1024;

    RectTransform panel, mapRect, arrow;
    readonly List<(RectTransform rt, Transform target)> movers = new List<(RectTransform, Transform)>();
    readonly List<(GameObject dot, FireNode node)> fireDots = new List<(GameObject, FireNode)>();
    readonly List<(GameObject dot, CatAI cat)> catDots = new List<(GameObject, CatAI)>();
    Text hint;
    bool large;
    bool wasInBriefing = true;
    Font font;

    // Route to the next goal: the same path as the glowing line on the floor (easy / medium).
    readonly List<RectTransform> routeSegs = new List<RectTransform>();
    readonly List<Image> routeImgs = new List<Image>();
    RectTransform routeEnd;
    static readonly Color RouteColor = new Color(0.25f, 1f, 0.55f);

    readonly List<(Text text, string zh)> nameLabels = new List<(Text, string)>();
    readonly List<Text> catLetters = new List<Text>();

    void OnLanguageChanged()
    {
        foreach (var (t, zh) in nameLabels) if (t != null) SetLabel(t, zh);
        foreach (var t in catLetters) if (t != null) t.text = Loc.T("貓", "Cat");
        Layout();
    }

    void OnDestroy() => Loc.Changed -= OnLanguageChanged;

    void Start()
    {
        Loc.Changed += OnLanguageChanged;
        font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        var tex = PhotographFloorPlan();
        BuildUI(tex);
        Layout();
    }

    Texture PhotographFloorPlan()
    {
        var rt = new RenderTexture(textureSize, textureSize, 16) { name = "MiniMapPlan" };
        var go = new GameObject("MiniMapCamera");
        var cam = go.AddComponent<Camera>();
        cam.orthographic = true;
        cam.orthographicSize = size * 0.5f;
        cam.transform.SetPositionAndRotation(new Vector3(center.x, floorY + 60f, center.z), Quaternion.Euler(90f, 0f, 0f));
        cam.nearClipPlane = 0.3f;
        cam.farClipPlane = 120f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.12f, 0.12f, 0.13f, 0.9f);
        cam.cullingMask = ~(1 << 5); // everything except UI
        cam.targetTexture = rt;
        cam.enabled = false;

        // Leave the player's own body and the cats out of the photo (the cats move later).
        var hidden = new List<Renderer>();
        var hideRoots = new List<Transform>();
        if (player != null) hideRoots.Add(player);
        foreach (var cat in FindObjectsByType<CatAI>(FindObjectsSortMode.None)) hideRoots.Add(cat.transform);
        foreach (var h in FindObjectsByType<HideFromMiniMap>(FindObjectsSortMode.None)) hideRoots.Add(h.transform); // ceiling, lamps
        foreach (var root in hideRoots)
            foreach (var r in root.GetComponentsInChildren<Renderer>())
                if (r.enabled) { r.enabled = false; hidden.Add(r); }

        cam.Render();

        foreach (var r in hidden) r.enabled = true;
        cam.targetTexture = null;
        Destroy(go);
        return rt;
    }

    void BuildUI(Texture tex)
    {
        panel = NewRect("MiniMap", transform);
        var bg = panel.gameObject.AddComponent<Image>();
        bg.color = new Color(0f, 0f, 0f, 0.55f);

        mapRect = NewRect("Plan", panel);
        mapRect.anchorMin = Vector2.zero; mapRect.anchorMax = Vector2.one;
        mapRect.offsetMin = new Vector2(6f, 6f); mapRect.offsetMax = new Vector2(-6f, -6f);
        var raw = mapRect.gameObject.AddComponent<RawImage>();
        raw.texture = tex;

        // Area names
        if (labelRoot != null)
            foreach (Transform t in labelRoot)
                AddLabel(t, t.name, new Color(1f, 1f, 1f), 30, true);

        // Points of interest
        for (int i = 0; i < pointsOfInterest.Count; i++)
            if (pointsOfInterest[i] != null)
                AddLabel(pointsOfInterest[i], i < pointLabels.Count ? pointLabels[i] : pointsOfInterest[i].name,
                         new Color(0.55f, 1f, 0.6f), 22, false);

        // Fires (shown once burning)
        foreach (var node in FindObjectsByType<FireNode>(FindObjectsSortMode.None))
        {
            var dot = NewRect("Fire", mapRect);
            dot.sizeDelta = new Vector2(18f, 18f);
            var img = dot.gameObject.AddComponent<Image>();
            img.color = new Color(1f, 0.25f, 0.1f, 0.95f);
            dot.gameObject.SetActive(false);
            movers.Add((dot, node.transform));
            fireDots.Add((dot.gameObject, node));
        }

        // Cats (easy mode only, while they are still hiding)
        foreach (var cat in FindObjectsByType<CatAI>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            var t = NewText("Cat", mapRect, Loc.T("貓", "Cat"), 22, TextAnchor.MiddleCenter);
            catLetters.Add(t);
            t.fontStyle = FontStyle.Bold;
            t.color = new Color(1f, 0.6f, 0.15f);
            t.rectTransform.sizeDelta = new Vector2(40f, 40f);
            var ring = NewRect("Ring", t.rectTransform);
            ring.sizeDelta = new Vector2(34f, 34f);
            var ri = ring.gameObject.AddComponent<Image>();
            ri.color = new Color(1f, 0.55f, 0.1f, 0.35f);
            ring.SetAsFirstSibling();
            t.gameObject.SetActive(false);
            movers.Add((t.rectTransform, cat.transform));
            catDots.Add((t.gameObject, cat));
        }

        // You are here
        arrow = NewRect("Player", mapRect);
        arrow.sizeDelta = new Vector2(40f, 40f);
        var at = arrow.gameObject.AddComponent<Text>();
        at.font = font; at.fontSize = 34; at.alignment = TextAnchor.MiddleCenter;
        at.color = new Color(1f, 0.85f, 0.1f); at.text = "▲";
        arrow.gameObject.AddComponent<Outline>().effectColor = Color.black;
        // Red dot on the tip of the triangle: the way you are facing.
        var tip = NewRect("FacingDot", arrow);
        tip.anchoredPosition = new Vector2(0f, 17f);
        tip.sizeDelta = new Vector2(22f, 22f);
        var tipText = tip.gameObject.AddComponent<Text>();
        tipText.font = font; tipText.fontSize = 18; tipText.alignment = TextAnchor.MiddleCenter;
        tipText.color = new Color(1f, 0.15f, 0.12f); tipText.text = "●";
        tip.gameObject.AddComponent<Outline>().effectColor = Color.black;

        hint = NewText("Hint", panel, Loc.T("M 放大地圖", "M: bigger map"), 20, TextAnchor.MiddleCenter);
        var hr = hint.rectTransform;
        hr.anchorMin = new Vector2(0f, 0f); hr.anchorMax = new Vector2(1f, 0f);
        hr.pivot = new Vector2(0.5f, 1f); hr.anchoredPosition = new Vector2(0f, -4f); hr.sizeDelta = new Vector2(0f, 34f);
        hint.resizeTextForBestFit = true;
        hint.resizeTextMinSize = 14;
        hint.resizeTextMaxSize = 20;
        hint.horizontalOverflow = HorizontalWrapMode.Wrap;
    }

    static void SetLabel(Text t, string text)
    {
        t.text = Loc.MapName(text);
        t.rectTransform.sizeDelta = new Vector2(Mathf.Ceil(t.preferredWidth) + 8f, 40f);
    }

    void AddLabel(Transform target, string text, Color color, int fontSize, bool bold)
    {
        var t = NewText("Label_" + text, mapRect, Loc.MapName(text), fontSize, TextAnchor.MiddleCenter);
        nameLabels.Add((t, text));   // re-translated when the language changes
        t.color = color;
        if (bold) t.fontStyle = FontStyle.Bold;
        SetLabel(t, text);
        movers.Add((t.rectTransform, target));
    }

    void Update()
    {
        // The map shows the restaurant, so it only opens once the player is in there.
        var gm = GameManager.Instance;
        bool inBriefing = gm != null && gm.InBriefing;
        if (inBriefing && large) { large = false; Layout(); }
        bool openNow = gm != null ? gm.Settings.mapOpenOnEnter : openOnEnter;   // difficulty decides
        if (wasInBriefing && !inBriefing && openNow) { large = true; Layout(); } // just entered the restaurant
        wasInBriefing = inBriefing;
        if (Input.GetKeyDown(toggleKey))
        {
            if (inBriefing) gm.ShowNotice(Loc.T("進入餐廳後才能使用地圖", "The map works in the restaurant"));
            else { large = !large; Layout(); }
        }

        // Clamp the entire label to the map, not just its centre.
        foreach (var m in movers)
        {
            if (m.target == null) continue;
            Vector2 pos = ToMap(m.target.position);
            Vector2 limit = Vector2.Max(Vector2.zero, (mapRect.rect.size - m.rt.rect.size * m.rt.localScale.x) * 0.5f);
            m.rt.anchoredPosition = new Vector2(Mathf.Clamp(pos.x, -limit.x, limit.x), Mathf.Clamp(pos.y, -limit.y, limit.y));
        }
        bool showCats = gm != null && gm.FireStarted;
        foreach (var c in catDots)
        {
            bool on = showCats && c.cat != null && c.cat.isActiveAndEnabled && c.cat.State == CatAI.CatState.Hidden
                      && gm.IsCatHinted(c.cat, gm.Settings.mapShowsCats);
            if (c.dot.activeSelf != on) c.dot.SetActive(on);
            if (on) c.dot.transform.localScale = Vector3.one * (1f + 0.15f * Mathf.Sin(Time.time * 5f));
        }
        foreach (var f in fireDots)
        {
            bool on = f.node != null && f.node.CurrentState == FireNode.State.Burning;
            if (f.dot.activeSelf != on) f.dot.SetActive(on);
        }
        if (player != null && arrow != null)
        {
            arrow.anchoredPosition = ToMap(player.position);
            Vector3 f = player.forward;
            var cam = player.GetComponentInChildren<Camera>();
            if (cam != null) f = cam.transform.forward;
            float yaw = Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg;
            arrow.localRotation = Quaternion.Euler(0f, 0f, -yaw);
        }
        UpdateRoute();
    }

    /// <summary>Draws the floor guide's route on the map as a glowing line with a dot at the goal.</summary>
    void UpdateRoute()
    {
        if (mapRect == null) return;
        var g = GroundGuide.Instance;
        int used = 0;
        Vector2 last = Vector2.zero;
        bool show = g != null && g.Showing && g.PathPoints.Count >= 2 && panel.gameObject.activeInHierarchy;
        float pulse = 0.65f + 0.35f * Mathf.Sin(Time.unscaledTime * 4f);
        if (show)
        {
            float thick = large ? 6f : 4f;
            for (int i = 0; i + 1 < g.PathPoints.Count; i++)
            {
                Vector2 a = ToMap(g.PathPoints[i]), b = ToMap(g.PathPoints[i + 1]);
                Vector2 d = b - a;
                float len = d.magnitude;
                last = b;
                if (len < 0.5f) continue;
                if (used == routeSegs.Count)
                {
                    var seg = NewRect("Route", mapRect);
                    seg.SetSiblingIndex(0);   // under the names, fires and the player arrow
                    seg.pivot = new Vector2(0f, 0.5f);
                    var img = seg.gameObject.AddComponent<Image>();
                    img.raycastTarget = false;
                    routeSegs.Add(seg); routeImgs.Add(img);
                }
                var r = routeSegs[used];
                r.gameObject.SetActive(true);
                r.anchoredPosition = a;
                r.sizeDelta = new Vector2(len + thick * 0.5f, thick);
                r.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
                routeImgs[used].color = new Color(RouteColor.r, RouteColor.g, RouteColor.b, 0.55f + 0.4f * pulse);
                used++;
            }
        }
        for (int i = used; i < routeSegs.Count; i++)
            if (routeSegs[i].gameObject.activeSelf) routeSegs[i].gameObject.SetActive(false);

        if (routeEnd == null)
        {
            var t = NewText("RouteGoal", mapRect, "◎", 30, TextAnchor.MiddleCenter);
            t.color = RouteColor;
            routeEnd = t.rectTransform;
            routeEnd.sizeDelta = new Vector2(40f, 40f);
        }
        bool endOn = show && used > 0;
        if (routeEnd.gameObject.activeSelf != endOn) routeEnd.gameObject.SetActive(endOn);
        if (endOn)
        {
            routeEnd.anchoredPosition = last;
            routeEnd.localScale = Vector3.one * (large ? 1f : 0.7f) * (0.9f + 0.2f * pulse);
        }
    }

    /// <summary>World position -> position inside the map image (anchored at its centre).</summary>
    Vector2 ToMap(Vector3 world)
    {
        float w = mapRect.rect.width, h = mapRect.rect.height;
        float u = (world.x - center.x) / size;
        float v = (world.z - center.z) / size;
        return new Vector2(Mathf.Clamp(u, -0.5f, 0.5f) * w, Mathf.Clamp(v, -0.5f, 0.5f) * h);
    }

    void Layout()
    {
        if (panel == null) return;
        bool visible = large || showCornerMap;
        panel.gameObject.SetActive(visible);
        if (!visible) return;
        if (large)
        {
            // Bottom-right corner, so it doesn't cover the middle of the screen.
            panel.anchorMin = panel.anchorMax = panel.pivot = new Vector2(1f, 0f);
            panel.anchoredPosition = new Vector2(-30f, 60f);
            panel.sizeDelta = new Vector2(openSize, openSize);
            hint.text = Loc.T("▲ 你的位置（<color=#FF3A2E>●</color> 面向）　｜　按 M 關閉地圖", "▲ You (<color=#FF3A2E>●</color> facing)　|　M: close map");
        }
        else
        {
            panel.anchorMin = panel.anchorMax = panel.pivot = new Vector2(1f, 0f);
            panel.anchoredPosition = new Vector2(-30f, 50f);
            panel.sizeDelta = new Vector2(smallSize, smallSize);
            hint.text = Loc.T("按 M 放大地圖", "M: bigger map");
        }
        // Text scales with the map so names stay readable in both sizes.
        float s = large ? Mathf.Clamp(openSize / largeSize * 1.25f, 0.55f, 1f) : 0.6f;
        foreach (var m in movers) m.rt.localScale = Vector3.one * s;
        if (arrow != null) arrow.localScale = Vector3.one * (large ? Mathf.Max(0.75f, s) : 0.75f);
    }

    static RectTransform NewRect(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return (RectTransform)go.transform;
    }

    Text NewText(string name, Transform parent, string text, int fontSize, TextAnchor align)
    {
        var rt = NewRect(name, parent);
        var t = rt.gameObject.AddComponent<Text>();
        t.font = font; t.fontSize = fontSize; t.alignment = align; t.text = text;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        t.raycastTarget = false;
        rt.gameObject.AddComponent<Outline>().effectColor = new Color(0f, 0f, 0f, 0.9f);
        return t;
    }
}
