using UnityEngine;

/// <summary>
/// Fire alarm call point (at the counter). Look at it + E once the fire has started:
/// a siren plays, the red light flashes and customers start to evacuate.
/// The siren is generated in code, so no audio file is needed.
/// </summary>
public class FireAlarm : MonoBehaviour, IInteractable
{
    public Light flashLight;
    public float flashRate = 2f;
    [Range(0f, 1f)] public float volume = 0.35f;

    public bool Raised { get; private set; }

    AudioSource siren;

    public string InteractionPrompt => Loc.T("按 E 按下火災警報", "Press E to sound the fire alarm");

    public bool CanInteract(InteractionController interactor) =>
        !Raised && GameManager.Instance != null && GameManager.Instance.FireStarted;

    public void Interact(InteractionController interactor)
    {
        if (!CanInteract(interactor)) return;
        Raised = true;

        siren = gameObject.AddComponent<AudioSource>();
        siren.clip = MakeSirenClip();
        siren.loop = true;
        siren.volume = volume;
        siren.spatialBlend = 0f; // heard everywhere in the restaurant
        siren.Play();

        if (flashLight != null) flashLight.enabled = true;
        GameManager.Instance.OnAlarmRaised();
    }

    void Awake()
    {
        if (flashLight != null) flashLight.enabled = false;
    }

    void Update()
    {
        if (!Raised || flashLight == null) return;
        flashLight.intensity = Mathf.PingPong(Time.time * flashRate * 2f, 1f) > 0.5f ? 3f : 0f;
        if (GameManager.Instance != null && GameManager.Instance.State != GameManager.GameState.Playing && siren != null)
            siren.Stop();
    }

    static AudioClip MakeSirenClip()
    {
        const int rate = 22050;
        const float seconds = 1f;
        int n = (int)(rate * seconds);
        var data = new float[n];
        float phase = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = (float)i / n;
            float freq = t < 0.5f ? 960f : 720f;          // two-tone alarm
            phase += 2f * Mathf.PI * freq / rate;
            data[i] = (Mathf.Sin(phase) > 0f ? 0.6f : -0.6f) * 0.5f; // soft square wave
        }
        var clip = AudioClip.Create("FireAlarmSiren", n, 1, rate, false);
        clip.SetData(data, 0);
        return clip;
    }
}
