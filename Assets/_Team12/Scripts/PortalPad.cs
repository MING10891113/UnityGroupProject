using UnityEngine;

/// <summary>
/// One of the three glowing launch pads in the briefing room (簡單 / 中等 / 困難): a ring on the
/// floor with a beam of light going up into the ceiling and rings rising through it. Step onto the
/// pad and press E to start the training in that difficulty. Built by Tools → Team12 → Build Briefing Room.
/// </summary>
public class PortalPad : MonoBehaviour
{
    public Difficulty mode = Difficulty.Easy;
    public Color color = Color.cyan;
    [Tooltip("Standing within this distance of the pad's centre (metres, flat) counts as on the pad.")]
    public float radius = 0.7f;
    [Tooltip("Height the rings rise to (the ceiling).")]
    public float beamHeight = 5f;

    public Renderer beam, floorRing, core;
    public Transform[] risingRings;
    public Transform hologram;
    public Light glow;

    /// <summary>The pad the player is standing on right now (null if none).</summary>
    public static PortalPad Current { get; private set; }

    Material beamMat, ringMat, coreMat;
    float glowBase;
    Vector3 holoRest;

    public string Prompt => Loc.T($"按 E 以【{GameManager.NameOf(mode)}】模式開始訓練",
                                  $"Press E to start in {GameManager.NameOf(mode)} mode");

    void Start()
    {
        if (beam != null) beamMat = beam.material;          // own copies so each pad glows on its own
        if (floorRing != null) ringMat = floorRing.material;
        if (core != null) coreMat = core.material;
        if (glow != null) glowBase = glow.intensity;
        if (hologram != null) holoRest = hologram.localPosition;
        if (risingRings != null)
            foreach (var r in risingRings) if (r != null) r.GetComponent<Renderer>().sharedMaterial = ringMat != null ? ringMat : r.GetComponent<Renderer>().sharedMaterial;
    }

    void OnDisable() { if (Current == this) Current = null; }

    void Update()
    {
        var gm = GameManager.Instance;
        bool open = gm != null && gm.InBriefing;

        // Is the player standing on this pad?
        bool on = false;
        if (open && gm.player != null)
        {
            Vector3 d = gm.player.position - transform.position;
            float up = d.y; d.y = 0f;
            on = d.magnitude < radius && up > -1f && up < 3f;
        }
        if (on) Current = this;
        else if (Current == this) Current = null;

        if (on && !GameMenu.IsPaused && Input.GetKeyDown(KeyCode.E))
        {
            gm.SetDifficulty(mode);
            gm.BeginTraining();
        }

        // Look: a slow pulse, much brighter while the player is on it.
        float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 2.4f + (int)mode);
        float level = on ? 1.6f + 0.4f * pulse : 0.55f + 0.3f * pulse;
        if (beamMat != null) beamMat.SetColor("_TintColor", new Color(color.r, color.g, color.b, (on ? 0.32f : 0.14f) + 0.05f * pulse));
        if (ringMat != null) ringMat.SetColor("_EmissionColor", color * level * 1.4f);
        if (coreMat != null) coreMat.SetColor("_EmissionColor", color * level * 0.6f);
        if (glow != null) glow.intensity = glowBase * (on ? 2f : 0.8f + 0.3f * pulse);

        // Rings rise through the beam and start again at the floor.
        if (risingRings != null)
            for (int i = 0; i < risingRings.Length; i++)
            {
                var r = risingRings[i];
                if (r == null) continue;
                float t = Mathf.Repeat(Time.time * (on ? 0.45f : 0.22f) + i / (float)risingRings.Length, 1f);
                var p = r.localPosition; p.y = t * beamHeight; r.localPosition = p;
                r.localScale = Vector3.one * Mathf.Lerp(1f, 0.55f, t) * radius;
                r.localRotation = Quaternion.Euler(0f, Time.time * 40f * (i % 2 == 0 ? 1f : -1f), 0f);
            }

        // The hologram label floats up and down a little.
        if (hologram != null) hologram.localPosition = holoRest + Vector3.up * (Mathf.Sin(Time.time * 1.3f + (int)mode) * 0.04f * radius);
    }
}
