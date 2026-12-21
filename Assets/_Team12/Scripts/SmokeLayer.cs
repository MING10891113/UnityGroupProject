using UnityEngine;

/// <summary>
/// Smoke collects under the ceiling and sinks while the fire burns.
///   Visual: a thick body of light grey smoke from the ceiling down to the smoke height, made of
///           several stacked see-through layers with drifting noise (so it has depth when you jump
///           or look across the room, not one flat sheet), soft billowing puffs along its lower edge,
///           and Unity fog that is thick when the camera is inside the smoke and light below it.
///   Gameplay: GameManager asks IsInSmoke(eyeY); standing in smoke builds up heat,
///             crouching (C) under it does not.
/// Cheap: a handful of quads, one particle system (capped) and the built-in fog.
/// </summary>
public class SmokeLayer : MonoBehaviour
{
    [Tooltip("World height where the smoke starts (just under the ceiling).")]
    public float ceilingY = 3f;
    [Tooltip("Lowest world height the smoke sinks to.")]
    public float lowestY = 1.2f;
    [Tooltip("Seconds after the fire starts until the smoke reaches its lowest height.")]
    public float sinkDuration = 110f;
    public Renderer sheet;
    [Tooltip("The player's camera (falls back to Camera.main).")]
    public Camera viewer;

    [Header("Fog")]
    [Tooltip("Fog colour inside the smoke (light grey = thick white smoke).")]
    public Color fogColor = new Color(0.58f, 0.58f, 0.56f);
    public float fogDensityInSmoke = 0.22f;
    public float fogDensityBelow = 0.03f;

    [Header("Look of the smoke body")]
    [Tooltip("Colour of the smoke layers and puffs (light grey = thick white smoke).")]
    public Color layerColor = new Color(0.86f, 0.86f, 0.84f, 1f);
    [Tooltip("Number of stacked layers between the smoke's lower edge and the ceiling.")]
    [Range(2, 24)] public int layerCount = 16;
    [Tooltip("Opacity of the top (thickest) layer; lower layers fade out towards the soft lower edge.")]
    [Range(0f, 1f)] public float layerOpacity = 0.36f;   // more, thinner layers read as one body of smoke
    [Tooltip("The smoke is always at least this thick (metres), even right after it starts.")]
    public float minThickness = 0.9f;
    [Tooltip("Size of one noise tile on the layers (metres).")]
    public float noiseTileSize = 7f;
    [Tooltip("Billowing puffs hanging below the lower edge.")]
    public bool billows = true;
    [Range(0, 600)] public int maxBillows = 260;

    public float CurrentY { get; private set; }
    public bool Active { get; private set; }

    float startTime;
    Transform[] layers;
    Material[] layerMats;
    Vector2[] layerDrift;
    Color[] layerBase;
    ParticleSystem puffs;
    Transform puffT;
    // original fog settings, restored on disable
    bool origFog; Color origColor; FogMode origMode; float origDensity;

    void Awake()
    {
        CurrentY = ceilingY;
        if (sheet != null) sheet.enabled = false;
    }

    public void Begin()
    {
        if (Active) return;
        Active = true;
        startTime = Time.time;
        origFog = RenderSettings.fog; origColor = RenderSettings.fogColor;
        origMode = RenderSettings.fogMode; origDensity = RenderSettings.fogDensity;
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogColor = fogColor;
        RenderSettings.fogDensity = 0f;
        if (!BuildBody() && sheet != null) sheet.enabled = true; // fall back to the old flat sheet
    }

    // ---------------------------------------------------------------- smoke body

    float Thickness => Mathf.Max(ceilingY - CurrentY, minThickness);

    /// <summary>Stacked noise layers + billow particles, sized like the old sheet. False if no shader.</summary>
    bool BuildBody()
    {
        var shader = Shader.Find("Legacy Shaders/Particles/Alpha Blended");
        if (shader == null) shader = Shader.Find("Particles/Standard Unlit");
        if (shader == null || sheet == null) return false;

        var noise = MakeNoiseTexture(128, 5, 1234);
        Vector3 size = sheet.transform.lossyScale; // quad: x and y are the floor size
        Vector2 tiles = new Vector2(Mathf.Max(1f, size.x / noiseTileSize), Mathf.Max(1f, size.y / noiseTileSize));

        int n = Mathf.Max(2, layerCount);
        layers = new Transform[n];
        layerMats = new Material[n];
        layerDrift = new Vector2[n];
        layerBase = new Color[n];
        var rng = new System.Random(7);
        for (int i = 0; i < n; i++)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = "SmokeBody_" + i;
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(transform, false);
            go.transform.SetPositionAndRotation(sheet.transform.position, sheet.transform.rotation);
            go.transform.localScale = new Vector3(size.x, size.y, 1f);
            var r = go.GetComponent<Renderer>();
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            var m = new Material(shader) { mainTexture = noise };
            float f = n == 1 ? 1f : i / (float)(n - 1);           // 0 = lower edge .. 1 = ceiling
            float a = layerOpacity * Mathf.Lerp(0.3f, 1f, Mathf.SmoothStep(0f, 1f, f));
            Color c = layerColor * Mathf.Lerp(0.9f, 1.05f, f);    // a little darker underneath
            c.a = a;
            // The legacy particle shader doubles the tint, so halve it.
            if (m.HasProperty("_TintColor")) m.SetColor("_TintColor", new Color(c.r * 0.5f, c.g * 0.5f, c.b * 0.5f, c.a * 0.5f));
            else m.color = c;
            m.mainTextureScale = tiles * Mathf.Lerp(0.8f, 1.3f, (float)rng.NextDouble());
            m.mainTextureOffset = new Vector2((float)rng.NextDouble(), (float)rng.NextDouble());
            m.renderQueue = 3000 + i;
            r.sharedMaterial = m;
            layers[i] = go.transform;
            layerMats[i] = m;
            layerBase[i] = c;
            float ang = (float)rng.NextDouble() * Mathf.PI * 2f;
            layerDrift[i] = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * Mathf.Lerp(0.004f, 0.012f, (float)rng.NextDouble());
        }

        if (billows && maxBillows > 0) BuildPuffs(shader, size);
        return true;
    }

    void BuildPuffs(Shader shader, Vector3 size)
    {
        var go = new GameObject("SmokeBillows");
        go.transform.SetParent(transform, false);
        go.transform.position = sheet.transform.position;
        puffT = go.transform;
        puffs = go.AddComponent<ParticleSystem>();
        puffs.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        float unit = Mathf.Max(0.5f, ceilingY - lowestY);        // ~ smoke depth at its lowest
        var main = puffs.main;
        main.loop = true;
        main.duration = 5f;
        main.playOnAwake = false;
        main.maxParticles = maxBillows;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startLifetime = new ParticleSystem.MinMaxCurve(9f, 15f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.02f, 0.12f);
        main.startSize = new ParticleSystem.MinMaxCurve(unit * 0.9f, unit * 1.8f);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        Color c = layerColor; c.a = 0.45f;
        Color c2 = layerColor * 0.82f; c2.a = 0.35f;
        main.startColor = new ParticleSystem.MinMaxGradient(c2, c);

        var em = puffs.emission;
        em.rateOverTime = maxBillows / 12f;

        var shape = puffs.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(size.x, 0.1f, size.y);
        shape.rotation = Vector3.zero;

        var rot = puffs.rotationOverLifetime;
        rot.enabled = true;
        rot.z = new ParticleSystem.MinMaxCurve(-0.15f, 0.15f);

        var col = puffs.colorOverLifetime;
        col.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                  new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.25f), new GradientAlphaKey(1f, 0.7f), new GradientAlphaKey(0f, 1f) });
        col.color = g;

        var sizeLife = puffs.sizeOverLifetime;
        sizeLife.enabled = true;
        sizeLife.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.75f, 1f, 1.15f));

        var pr = go.GetComponent<ParticleSystemRenderer>();
        var m = new Material(shader) { mainTexture = MakePuffTexture(64, 99) };
        if (m.HasProperty("_TintColor")) m.SetColor("_TintColor", new Color(0.5f, 0.5f, 0.5f, 0.5f));
        m.renderQueue = 2999; // under the layers
        pr.sharedMaterial = m;
        pr.renderMode = ParticleSystemRenderMode.Billboard;
        pr.sortMode = ParticleSystemSortMode.Distance;
        pr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        pr.receiveShadows = false;
        pr.maxParticleSize = 3f;
        puffs.Play();
    }

    void UpdateBody()
    {
        if (layers == null) return;
        float bottom = Mathf.Min(CurrentY, ceilingY - minThickness);
        float top = ceilingY;
        int n = layers.Length;
        for (int i = 0; i < n; i++)
        {
            float f = n == 1 ? 1f : i / (float)(n - 1);
            // Denser spacing near the lower edge, where you see it from the side.
            float y = Mathf.Lerp(bottom, top - 0.02f, f * f * 0.6f + f * 0.4f);
            var p = layers[i].position; p.y = y; layers[i].position = p;
            layerMats[i].mainTextureOffset += layerDrift[i] * Time.deltaTime;
            // A see-through sheet seen edge-on (at eye height) piles up into one bright line across the view,
            // which is what makes the smoke look striped: fade the sheets near the eye, keep the others.
            if (viewer != null)
            {
                float band = Mathf.Max(0.35f, Thickness * 0.18f);
                float fade = Mathf.SmoothStep(0f, 1f, Mathf.Abs(viewer.transform.position.y - y) / band);
                Color c = layerBase[i]; c.a *= Mathf.Lerp(0.08f, 1f, fade);
                if (layerMats[i].HasProperty("_TintColor")) layerMats[i].SetColor("_TintColor", new Color(c.r * 0.5f, c.g * 0.5f, c.b * 0.5f, c.a * 0.5f));
                else layerMats[i].color = c;
            }
        }
        if (puffT != null)
        {
            // Puffs hang around the lower edge: half inside the smoke, half below it.
            var p = puffT.position; p.y = bottom + Thickness * 0.12f; puffT.position = p;
        }
    }

    /// <summary>Tileable fractal value noise: white with a cloudy alpha.</summary>
    static Texture2D MakeNoiseTexture(int res, int octaves, int seed)
    {
        var tex = new Texture2D(res, res, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat, name = "SmokeNoise" };
        var px = new Color32[res * res];
        for (int y = 0; y < res; y++)
            for (int x = 0; x < res; x++)
            {
                float v = 0f, amp = 0.5f, total = 0f;
                for (int o = 0; o < octaves; o++)
                {
                    int cells = 4 << o;
                    v += amp * TileNoise(x * cells / (float)res, y * cells / (float)res, cells, seed + o * 31);
                    total += amp; amp *= 0.5f;
                }
                v /= total;
                float a = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.28f, 0.78f, v));
                byte g = (byte)(225 + 30 * v);
                px[y * res + x] = new Color32(g, g, g, (byte)(a * 255f));
            }
        tex.SetPixels32(px);
        tex.Apply(true, true);
        return tex;
    }

    /// <summary>Soft round cloud puff for the billow particles.</summary>
    static Texture2D MakePuffTexture(int res, int seed)
    {
        var tex = new Texture2D(res, res, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, name = "SmokePuff" };
        var px = new Color32[res * res];
        for (int y = 0; y < res; y++)
            for (int x = 0; x < res; x++)
            {
                float dx = (x + 0.5f) / res * 2f - 1f, dy = (y + 0.5f) / res * 2f - 1f;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                float n = 0.6f * TileNoise(x * 4f / res, y * 4f / res, 4, seed) + 0.4f * TileNoise(x * 8f / res, y * 8f / res, 8, seed + 5);
                float a = Mathf.Clamp01(1f - d) ;
                a = a * a * (3f - 2f * a) * Mathf.Lerp(0.55f, 1f, n);
                byte g = (byte)(215 + 40 * n);
                px[y * res + x] = new Color32(g, g, g, (byte)(Mathf.Clamp01(a) * 255f));
            }
        tex.SetPixels32(px);
        tex.Apply(true, true);
        return tex;
    }

    static float Hash(int x, int y, int seed)
    {
        unchecked
        {
            int h = x * 374761393 + y * 668265263 + seed * 144665;
            h = (h ^ (h >> 13)) * 1274126177;
            return ((h ^ (h >> 16)) & 0xffff) / 65535f;
        }
    }

    /// <summary>Smooth value noise that repeats every `period` cells.</summary>
    static float TileNoise(float x, float y, int period, int seed)
    {
        int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
        float fx = x - x0, fy = y - y0;
        fx = fx * fx * (3f - 2f * fx); fy = fy * fy * (3f - 2f * fy);
        int ax = ((x0 % period) + period) % period, bx = (ax + 1) % period;
        int ay = ((y0 % period) + period) % period, by = (ay + 1) % period;
        float a = Mathf.Lerp(Hash(ax, ay, seed), Hash(bx, ay, seed), fx);
        float b = Mathf.Lerp(Hash(ax, by, seed), Hash(bx, by, seed), fx);
        return Mathf.Lerp(a, b, fy);
    }

    public bool IsInSmoke(float y) => Active && y >= CurrentY;

    void Update()
    {
        if (!Active) return;
        float t = Mathf.Clamp01((Time.time - startTime) / Mathf.Max(1f, sinkDuration));
        CurrentY = Mathf.Lerp(ceilingY, lowestY, t); // sinks at a steady rate
        if (sheet != null)
        {
            var p = sheet.transform.position; p.y = CurrentY; sheet.transform.position = p;
        }
        UpdateBody();

        var cam = viewer != null ? viewer : Camera.main;
        if (cam == null) return;
        float target = IsInSmoke(cam.transform.position.y)
            ? fogDensityInSmoke
            : Mathf.Lerp(0f, fogDensityBelow, t);
        RenderSettings.fogDensity = Mathf.MoveTowards(RenderSettings.fogDensity, target, Time.deltaTime * 0.5f);
    }

    void OnDisable()
    {
        if (!Active) return;
        RenderSettings.fog = origFog; RenderSettings.fogColor = origColor;
        RenderSettings.fogMode = origMode; RenderSettings.fogDensity = origDensity;
    }
}
