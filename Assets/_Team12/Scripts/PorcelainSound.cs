using UnityEngine;

/// <summary>
/// Porcelain clink for plates: a light "ting" when one is set down on a table and a louder
/// clatter when it hits something hard (dropped on the floor). The sounds are generated in
/// code (a few high, quickly fading partials plus a click of noise), so no audio files are needed.
/// TaskDropZone adds this to its plate automatically.
/// </summary>
[RequireComponent(typeof(Rigidbody))]
public class PorcelainSound : MonoBehaviour
{
    [Tooltip("Impacts slower than this (m/s) are silent (resting contacts, small slides).")]
    public float minImpactSpeed = 0.5f;
    [Tooltip("Impacts at least this fast (m/s) use the heavy clatter, e.g. a plate dropped on the floor.")]
    public float heavyImpactSpeed = 3.6f;
    [Range(0f, 1f)] public float volume = 0.9f;

    static AudioClip[] clinks, clatters;

    AudioSource source;
    Rigidbody rb;
    float lastPlay = -10f;

    void Awake()
    {
        rb = GetComponent<Rigidbody>();
        source = gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = 1f;
        source.minDistance = 1.5f;
        source.maxDistance = 25f;
        source.dopplerLevel = 0f;
        if (clinks == null)
        {
            clinks = new AudioClip[3];
            clatters = new AudioClip[3];
            for (int i = 0; i < 3; i++)
            {
                clinks[i] = MakeClink("PorcelainClink" + i, 101 + i);
                clatters[i] = MakeClatter("PorcelainClatter" + i, 201 + i);
            }
        }
    }

    /// <summary>A soft "ting": the plate was set down on the table.</summary>
    public void PlayPlace(float vol = 0.7f) => Play(clinks, vol);

    void OnCollisionEnter(Collision c)
    {
        if (rb != null && rb.isKinematic) return;
        float speed = c.relativeVelocity.magnitude;
        if (speed < minImpactSpeed) return;
        if (speed >= heavyImpactSpeed) Play(clatters, 1f);
        else Play(clinks, Mathf.Lerp(0.25f, 0.9f, Mathf.InverseLerp(minImpactSpeed, heavyImpactSpeed, speed)));
    }

    void Play(AudioClip[] set, float vol)
    {
        if (source == null || set == null || Time.time - lastPlay < 0.08f) return;
        lastPlay = Time.time;
        source.pitch = Random.Range(0.94f, 1.07f);
        source.PlayOneShot(set[Random.Range(0, set.Length)], vol * volume);
    }

    // ---------- sound synthesis ----------

    const int Rate = 44100;

    /// <summary>One strike of porcelain: inharmonic partials that ring briefly, plus a click.</summary>
    static void Strike(float[] data, int start, float amp, float f0, System.Random rng, float decayScale)
    {
        float[] ratio = { 1f, 1.59f, 2.41f, 3.17f, 4.43f };
        float[] gain = { 1f, 0.65f, 0.45f, 0.3f, 0.18f };
        float[] decay = { 9f, 13f, 18f, 25f, 34f };
        var phase = new float[ratio.Length];
        for (int p = 0; p < phase.Length; p++) phase[p] = (float)rng.NextDouble() * 6.283f;
        for (int i = start; i < data.Length; i++)
        {
            float t = (i - start) / (float)Rate;
            float s = 0f;
            for (int p = 0; p < ratio.Length; p++)
            {
                float env = Mathf.Exp(-t * decay[p] * decayScale);
                if (env < 0.0005f) continue;
                s += gain[p] * env * Mathf.Sin(phase[p] + 2f * Mathf.PI * f0 * ratio[p] * t);
            }
            // The contact click: a few milliseconds of noise.
            float click = Mathf.Exp(-t * 450f);
            if (click > 0.001f) s += click * 1.2f * ((float)rng.NextDouble() * 2f - 1f);
            data[i] += amp * s;
        }
    }

    static AudioClip Finish(string name, float[] data)
    {
        float peak = 0.0001f;
        foreach (float v in data) peak = Mathf.Max(peak, Mathf.Abs(v));
        float g = 0.9f / peak;
        for (int i = 0; i < data.Length; i++) data[i] *= g;
        var clip = AudioClip.Create(name, data.Length, 1, Rate, false);
        clip.SetData(data, 0);
        return clip;
    }

    static AudioClip MakeClink(string name, int seed)
    {
        var rng = new System.Random(seed);
        var data = new float[(int)(Rate * 0.5f)];
        float f0 = 2100f + (float)rng.NextDouble() * 400f;
        Strike(data, 0, 1f, f0, rng, 1f);
        Strike(data, (int)(Rate * 0.035f), 0.25f, f0 * 1.02f, rng, 1.3f); // tiny settle
        return Finish(name, data);
    }

    static AudioClip MakeClatter(string name, int seed)
    {
        var rng = new System.Random(seed);
        var data = new float[(int)(Rate * 0.75f)];
        float f0 = 1500f + (float)rng.NextDouble() * 350f;
        // A dull knock on the floor under the ring.
        for (int i = 0; i < data.Length; i++)
        {
            float t = i / (float)Rate;
            data[i] += 0.8f * Mathf.Exp(-t * 28f) * Mathf.Sin(2f * Mathf.PI * 170f * t);
        }
        // Bounces and rattles: a few quicker, weaker strikes.
        float at = 0f, amp = 1f;
        for (int b = 0; b < 5; b++)
        {
            Strike(data, (int)(Rate * at), amp, f0 * (1f + 0.04f * b), rng, 1.4f + 0.3f * b);
            at += 0.05f + (float)rng.NextDouble() * 0.05f - 0.006f * b;
            amp *= 0.55f;
        }
        return Finish(name, data);
    }
}
