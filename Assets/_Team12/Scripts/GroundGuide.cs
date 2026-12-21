using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 地面路線引導：在地上畫一條會發光、箭頭會往前流動的線，從玩家腳下沿著可走的路（繞過牆壁和桌子）
/// 連到「下一個目標」，目標端還有一道光柱。目標跟著左上角的任務切換：
///   營業：還沒拿東西 → 要拿的餐點 / 空盤；拿著 → 要放的那張桌子（綠框）
///   失火：警報器 → 瓦斯開關 → （簡單模式）還沒救的貓咪 → 大門；抱著貓 → 大門
/// 只在難度設定有開 guideLine 時顯示（簡單開、困難關）。GameManager 會自動加上這個元件。
/// </summary>
public class GroundGuide : MonoBehaviour
{
    public Color color = new Color(0.25f, 1f, 0.55f);
    [Tooltip("線寬（公尺）")]
    public float width = 0.45f;
    [Tooltip("箭頭間距（公尺）")]
    public float arrowSpacing = 0.9f;
    public float flowSpeed = 1.2f;
    [Tooltip("離目標多近就不畫線")]
    public float hideWithin = 1.6f;
    public float repathInterval = 0.35f;

    /// <summary>The guide in the scene (the map draws the same route).</summary>
    public static GroundGuide Instance { get; private set; }
    /// <summary>The route currently drawn on the floor (world points, player first).</summary>
    public readonly List<Vector3> PathPoints = new List<Vector3>();
    /// <summary>True while the route is shown on the floor.</summary>
    public bool Showing => line != null && line.enabled;

    void Awake() => Instance = this;

    LineRenderer line, halo, beacon;
    Material lineMat, haloMat;
    readonly List<Vector3> corners = new List<Vector3>();
    float nextPath;
    Transform alarm, gas;
    InteractionController interaction;

    void Start()
    {
        var a = FindFirstObjectByType<FireAlarm>(); if (a != null) alarm = a.transform;
        var g = FindFirstObjectByType<GasValve>(); if (g != null) gas = g.transform;

        var tex = ArrowTexture();
        Shader add = Shader.Find("Legacy Shaders/Particles/Additive");
        if (add == null) add = Shader.Find("Particles/Additive");
        if (add == null) add = Shader.Find("Sprites/Default");
        lineMat = new Material(add) { mainTexture = tex };
        haloMat = new Material(add) { mainTexture = HaloTexture() };
        SetTint(lineMat, color);
        SetTint(haloMat, color * 0.55f);

        halo = MakeLine("GuideHalo", haloMat, width * 2.6f, LineTextureMode.Stretch);
        line = MakeLine("GuideLine", lineMat, width, LineTextureMode.Tile);
        lineMat.mainTextureScale = new Vector2(1f / arrowSpacing, 1f);

        beacon = MakeLine("GuideBeacon", haloMat, 0.5f, LineTextureMode.Stretch);
        beacon.alignment = LineAlignment.View;
        SetVisible(false);
    }

    static void SetTint(Material m, Color c)
    {
        if (m.HasProperty("_TintColor")) m.SetColor("_TintColor", c * 0.5f);
        m.color = c;
    }

    LineRenderer MakeLine(string name, Material mat, float w, LineTextureMode mode)
    {
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);
        go.transform.rotation = Quaternion.Euler(90f, 0f, 0f); // TransformZ alignment: lie flat on the floor
        var lr = go.AddComponent<LineRenderer>();
        lr.sharedMaterial = mat;
        lr.useWorldSpace = true;
        lr.alignment = LineAlignment.TransformZ;
        lr.textureMode = mode;
        lr.widthMultiplier = w;
        lr.numCornerVertices = 4;
        lr.numCapVertices = 4;
        lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        lr.receiveShadows = false;
        lr.positionCount = 0;
        return lr;
    }

    void SetVisible(bool on)
    {
        if (line == null) return;
        line.enabled = halo.enabled = beacon.enabled = on;
    }

    void Update()
    {
        var gm = GameManager.Instance;
        if (gm == null || line == null) return;
        if (interaction == null && gm.player != null) interaction = gm.player.GetComponentInChildren<InteractionController>();

        Vector3? target = null;
        if (gm.Settings.guideLine && !gm.InBriefing && gm.State == GameManager.GameState.Playing && gm.player != null)
            target = PickTarget(gm);
        if (!target.HasValue) { SetVisible(false); return; }

        Vector3 feet = Feet(gm.player);
        Vector3 to = target.Value - feet; to.y = 0f;
        if (to.magnitude < hideWithin) { SetVisible(false); return; }

        if (Time.time >= nextPath || !line.enabled)
        {
            nextPath = Time.time + repathInterval;
            BuildPath(feet, target.Value);
        }
        SetVisible(true);

        // Arrows flow towards the target; the halo breathes.
        lineMat.mainTextureOffset = new Vector2(-Time.time * flowSpeed / arrowSpacing, 0f);
        float breathe = 0.75f + 0.25f * Mathf.Sin(Time.time * 3f);
        SetTint(haloMat, color * 0.55f * breathe);
    }

    void BuildPath(Vector3 feet, Vector3 target)
    {
        var nav = EvacNavMesh.Instance;
        if (nav == null || !nav.TryGetPath(feet + Vector3.up * 0.5f, target, corners))
        {
            corners.Clear();
            corners.Add(feet);
            corners.Add(target);
        }
        corners[0] = feet;
        // Lie just above the floor all the way (the path corners are on the walkable surface).
        float floorY = feet.y;
        var pts = new Vector3[corners.Count];
        for (int i = 0; i < corners.Count; i++)
        {
            Vector3 p = corners[i];
            p.y = (i == 0 ? floorY : Mathf.Min(p.y, floorY + 0.3f)) + 0.06f;
            pts[i] = p;
        }
        // Start a little ahead of the feet so the line isn't hidden under the player.
        if (pts.Length >= 2)
        {
            Vector3 d = pts[1] - pts[0]; d.y = 0f;
            if (d.magnitude > 0.8f) pts[0] += d.normalized * 0.5f;
        }
        PathPoints.Clear();
        PathPoints.AddRange(pts);
        line.positionCount = halo.positionCount = pts.Length;
        line.SetPositions(pts);
        halo.SetPositions(pts);

        Vector3 end = pts[pts.Length - 1];
        beacon.positionCount = 2;
        beacon.SetPosition(0, new Vector3(end.x, floorY, end.z));
        beacon.SetPosition(1, new Vector3(end.x, floorY + 3.5f, end.z));
    }

    static Vector3 Feet(Transform player)
    {
        if (player.TryGetComponent<Collider>(out var c)) { var b = c.bounds; return new Vector3(b.center.x, b.min.y, b.center.z); }
        return player.position;
    }

    Vector3? PickTarget(GameManager gm)
    {
        if (!gm.FireStarted)
        {
            if (!gm.useShiftPhase) return null;
            var held = interaction != null ? interaction.HeldItem : null;
            TaskDropZone first = null;
            foreach (var z in TaskDropZone.All)
            {
                if (z == null || z.Done || z.requiredItem == null) continue;
                if (held != null && z.requiredItem == held) return z.transform.position;   // carrying it: go to its table
                if (first == null) first = z;
            }
            if (held != null) return null;                // holding something unrelated
            return first != null ? first.requiredItem.transform.position : (Vector3?)null;
        }

        // Order: gas first (kitchen), then the alarm and the fire suit next to it (counter).
        if (!gm.GasClosed && gas != null) return gas.position;
        if (!gm.AlarmRaised && alarm != null) return alarm.position;
        if (gm.SuitPickup != null && gm.SuitPickup.gameObject.activeInHierarchy && !PlayerBackpack.SuitOn)
            return gm.SuitPickup.transform.position;
        if (gm.CarryingCat) return gm.exitPoint != null ? gm.exitPoint.position : (Vector3?)null;
        if (gm.CatsRescued < gm.TotalCats)
        {
            CatAI best = null; float bestD = float.MaxValue;
            Vector3 me = gm.player.position;
            foreach (var cat in FindObjectsByType<CatAI>(FindObjectsSortMode.None))
            {
                if (cat.State != CatAI.CatState.Hidden || !gm.IsCatHinted(cat, gm.Settings.guideToCats)) continue;
                float d = (cat.transform.position - me).sqrMagnitude;
                if (d < bestD) { bestD = d; best = cat; }
            }
            if (best != null) return best.transform.position;
        }
        return gm.exitPoint != null ? gm.exitPoint.position : (Vector3?)null;
    }

    // ---- textures made in code ----

    /// <summary>A bright chevron (pointing along the line) on a softer continuous stripe.</summary>
    static Texture2D ArrowTexture()
    {
        const int W = 64, H = 64;
        var tex = new Texture2D(W, H, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear };
        var px = new Color32[W * H];
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                float u = (x + 0.5f) / W, v = (y + 0.5f) / H;
                float across = Mathf.Abs(v - 0.5f) * 2f;                 // 0 middle .. 1 edge
                float chevU = 0.72f - 0.38f * across;                     // ">" pointing to +u
                float d = Mathf.Abs(u - chevU);
                float chev = Mathf.Clamp01(1f - (d - 0.07f) / 0.05f) * Mathf.Clamp01((0.92f - across) / 0.1f);
                float stripe = 0.35f * Mathf.Clamp01((0.55f - across) / 0.25f);
                float a = Mathf.Max(chev, stripe);
                byte b = (byte)(a * 255f);
                px[y * W + x] = new Color32(b, b, b, b);
            }
        tex.SetPixels32(px);
        tex.Apply();
        return tex;
    }

    /// <summary>Soft glow fading out to both edges (for the halo under the line and the beacon).</summary>
    static Texture2D HaloTexture()
    {
        const int W = 8, H = 64;
        var tex = new Texture2D(W, H, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        var px = new Color32[W * H];
        for (int y = 0; y < H; y++)
        {
            float v = Mathf.Abs((y + 0.5f) / H - 0.5f) * 2f;
            float a = Mathf.Pow(1f - v, 2.2f) * 0.6f;
            byte b = (byte)(a * 255f);
            for (int x = 0; x < W; x++) px[y * W + x] = new Color32(b, b, b, b);
        }
        tex.SetPixels32(px);
        tex.Apply();
        return tex;
    }
}
