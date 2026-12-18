using UnityEngine;

/// <summary>
/// One of the three big buttons against the north wall of the briefing room (簡單 / 中等 / 困難).
/// Look at it + E: that difficulty is chosen and the training starts right away.
/// Built by Tools → Team12 → Build Briefing Room.
/// </summary>
public class DifficultyButton : MonoBehaviour, IInteractable
{
    public Difficulty mode = Difficulty.Easy;
    [Tooltip("The round button cap (lit up when this mode is chosen).")]
    public Renderer cap;
    public Light glow;
    public Color color = Color.green;

    Material mat;
    Vector3 capRest;
    float baseIntensity;

    public string InteractionPrompt =>
        Loc.T($"按 E 以【{GameManager.NameOf(mode)}】模式開始訓練", $"Press E to start in {GameManager.NameOf(mode)} mode");

    public bool CanInteract(InteractionController interactor) =>
        GameManager.Instance != null && GameManager.Instance.InBriefing;

    public void Interact(InteractionController interactor)
    {
        if (!CanInteract(interactor)) return;
        GameManager.Instance.SetDifficulty(mode);
        if (cap != null) cap.transform.localPosition = capRest - Vector3.up * (cap.transform.localScale.y * 0.6f); // pressed in
        GameManager.Instance.BeginTraining();   // straight into the restaurant (no door any more)
    }

    void Start()
    {
        if (cap != null)
        {
            mat = cap.material; // own copy so each button lights up separately
            mat.EnableKeyword("_EMISSION");
            capRest = cap.transform.localPosition;
        }
        if (glow != null) baseIntensity = glow.intensity;
    }

    void Update()
    {
        var gm = GameManager.Instance;
        bool chosen = gm != null && gm.DifficultyChosen && gm.CurrentDifficulty == mode;
        bool none = gm == null || !gm.DifficultyChosen;
        // Not chosen yet: both pulse to invite a press. Chosen: this one glows, the other dims.
        float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 3f);
        float level = chosen ? 1.2f : none ? 0.35f + 0.45f * pulse : 0.08f;
        if (mat != null) mat.SetColor("_EmissionColor", color * level);
        if (glow != null) glow.intensity = baseIntensity * (chosen ? 1.2f : none ? 0.5f + 0.4f * pulse : 0.15f);
        if (cap != null && !chosen)
            cap.transform.localPosition = Vector3.Lerp(cap.transform.localPosition, capRest, Time.deltaTime * 6f);
    }
}
