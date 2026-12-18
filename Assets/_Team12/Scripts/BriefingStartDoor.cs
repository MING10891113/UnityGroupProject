using UnityEngine;

/// <summary>
/// The green "開始訓練" door in the briefing room. Look at it and press E:
/// the screen fades, the player is moved into the restaurant and the shift begins.
/// </summary>
public class BriefingStartDoor : MonoBehaviour, IInteractable
{
    [Tooltip("Optional light above the door that pulses to draw the eye.")]
    public Light glow;
    public float pulseSpeed = 2f;

    float baseIntensity;

    public string InteractionPrompt
    {
        get
        {
            var gm = GameManager.Instance;
            if (gm != null && !gm.DifficultyChosen && FindFirstObjectByType<DifficultyButton>() != null)
                return Loc.T("先按門兩旁的按鈕選擇【簡單】【中等】或【困難】", "First choose Easy, Medium or Hard");
            return gm != null && gm.DifficultyChosen ? Loc.T($"按 E 開始訓練（{gm.DifficultyName}模式）", $"Press E to start ({gm.DifficultyName})") : Loc.T("按 E 開始訓練（進入餐廳）", "Press E to start");
        }
    }

    public bool CanInteract(InteractionController interactor) =>
        GameManager.Instance != null && GameManager.Instance.InBriefing;

    public void Interact(InteractionController interactor)
    {
        if (!CanInteract(interactor)) return;
        GameManager.Instance.BeginTraining();
    }

    void Start()
    {
        if (glow != null) baseIntensity = glow.intensity;
    }

    void Update()
    {
        if (glow == null) return;
        glow.intensity = baseIntensity * (0.6f + 0.4f * Mathf.Sin(Time.time * pulseSpeed));
    }
}
