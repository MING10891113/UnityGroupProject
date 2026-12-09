using UnityEngine;

/// <summary>
/// Smoke collects under the ceiling and sinks while the fire burns.
///   Visual: a dark see-through sheet at the smoke height + Unity fog that is thick
///           when the camera is inside the smoke and light when it is below.
///   Gameplay: GameManager asks IsInSmoke(eyeY); standing in smoke builds up heat,
///             crouching (C) under it does not.
/// Nearly free performance-wise: one quad and the built-in fog.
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
    public Color smokeColor = new Color(0.16f, 0.15f, 0.15f);
    public float fogDensityInSmoke = 0.18f;
    public float fogDensityBelow = 0.03f;

    public float CurrentY { get; private set; }
    public bool Active { get; private set; }

    float startTime;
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
        RenderSettings.fogColor = smokeColor;
        RenderSettings.fogDensity = 0f;
        if (sheet != null) sheet.enabled = true;
    }

    public bool IsInSmoke(float y) => Active && y >= CurrentY;

    void Update()
    {
        if (!Active) return;
        float t = Mathf.Clamp01((Time.time - startTime) / Mathf.Max(1f, sinkDuration));
        CurrentY = Mathf.Lerp(ceilingY, lowestY, t * (2f - t)); // fast at first, then slows down
        if (sheet != null)
        {
            var p = sheet.transform.position; p.y = CurrentY; sheet.transform.position = p;
        }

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
