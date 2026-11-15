using UnityEngine;

/// <summary>
/// Wraps the two Shuriken particle systems (flame + smoke) for one fire source,
/// plus an OPTIONAL flicker light that is only switched on when the camera is
/// close enough to matter. This is the core performance trick for Built-in RP:
///
///   - Real-time Lights are the most expensive part of a "fire" — most fires in
///     the scene should have NO light at all, or a light that's disabled unless
///     the player is near it (see lightOnDistance below).
///   - Shadows are switched off on both the particle renderers and the light.
///   - Particle counts are deliberately small (configured by whoever builds the
///     fire, see FireNode) — a handful of big soft sprites reads as "fire" fine
///     at the distance a restaurant-scene camera will usually be.
/// </summary>
public class FireVisualEffect : MonoBehaviour
{
    [Header("Particle Systems (Shuriken)")]
    public ParticleSystem flame;
    public ParticleSystem smoke;

    [Header("Flicker Light (perf-gated)")]
    public Light flickerLight;
    public float lightOnDistance = 8f;
    public float flickerSpeed = 8f;
    public float flickerIntensityMin = 0.6f;
    public float flickerIntensityMax = 1.4f;
    public float baseIntensity = 1.2f;

    Transform cam;
    float noiseSeed;

    void Awake()
    {
        noiseSeed = Random.value * 100f;
        if (flickerLight != null) flickerLight.enabled = false;
        if (Camera.main != null) cam = Camera.main.transform;
    }

    void Update()
    {
        if (flickerLight == null || cam == null || !gameObject.activeInHierarchy) return;

        float dist = Vector3.Distance(cam.position, transform.position);
        bool shouldBeOn = dist <= lightOnDistance;
        if (flickerLight.enabled != shouldBeOn) flickerLight.enabled = shouldBeOn;
        if (!shouldBeOn) return;

        float n = Mathf.PerlinNoise(noiseSeed, Time.time * flickerSpeed);
        flickerLight.intensity = Mathf.Lerp(flickerIntensityMin, flickerIntensityMax, n) * baseIntensity;
    }

    /// <summary>Turn this fire source fully on/off (used by FireNode).</summary>
    public void SetActive(bool active)
    {
        gameObject.SetActive(active);
        if (active)
        {
            if (flame != null) flame.Play();
            if (smoke != null) smoke.Play();
        }
        else
        {
            if (flame != null) flame.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            if (smoke != null) smoke.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            if (flickerLight != null) flickerLight.enabled = false;
        }
    }
}
