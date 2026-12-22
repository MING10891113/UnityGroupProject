using UnityEngine;

/// <summary>
/// 疾走與體力：按住 Left Shift 疾走（移動速度變快），會消耗體力。
/// 體力用完會「疲勞」：移動速度只剩正常的一半，要等體力回復到一定程度才恢復正常。
/// 蹲下時不能疾走。GameManager 會在遊戲開始時自動把這個元件加到玩家身上。
/// </summary>
public class PlayerStamina : MonoBehaviour
{
    public KeyCode sprintKey = KeyCode.LeftShift;
    [Tooltip("疾走時的速度倍率")]
    public float sprintMultiplier = 1.7f;
    [Tooltip("體力用完（疲勞）時的速度倍率：0.5 = 比正常走路慢 50%")]
    public float exhaustedMultiplier = 0.5f;
    [Tooltip("滿體力可以連續疾走幾秒")]
    public float sprintSeconds = 5f;
    [Tooltip("體力從 0 回到滿要幾秒")]
    public float recoverSeconds = 6f;
    [Tooltip("停止疾走後隔多久開始回復體力")]
    public float recoverDelay = 0.8f;
    [Tooltip("疲勞時，體力回到這個比例才恢復正常速度")]
    [Range(0.1f, 1f)] public float recoverFromExhaustedAt = 0.6f;
    [Tooltip("穿脫防火裝時的速度倍率")]
    public float dressingMultiplier = 0.3f;

    /// <summary>0..1</summary>
    public float Stamina01 { get; private set; } = 1f;
    public bool IsSprinting { get; private set; }
    public bool Exhausted { get; private set; }

    PlayerMovement move;
    PlayerCrouch crouch;
    PlayerBackpack backpack;
    float lastSprint;

    void Start()
    {
        move = GetComponent<PlayerMovement>();
        crouch = GetComponent<PlayerCrouch>();
        backpack = GetComponent<PlayerBackpack>();
    }

    void Update()
    {
        var gm = GameManager.Instance;
        bool playing = gm == null || gm.State == GameManager.GameState.Playing;
        bool moving = Mathf.Abs(Input.GetAxisRaw("Horizontal")) + Mathf.Abs(Input.GetAxisRaw("Vertical")) > 0.1f;
        bool crouching = crouch != null && crouch.IsCrouching;
        bool dressing = backpack != null && backpack.IsDressing;

        IsSprinting = playing && moving && !crouching && !dressing && !Exhausted && Input.GetKey(sprintKey);
        bool unlimited = gm != null && !gm.InBriefing && gm.Settings.unlimitedStamina > 0;   // easy mode: run as much as you like
        if (unlimited) { Stamina01 = 1f; Exhausted = false; }
        if (IsSprinting && !unlimited)
        {
            Stamina01 -= Time.deltaTime / Mathf.Max(0.1f, sprintSeconds);
            lastSprint = Time.time;
            if (Stamina01 <= 0f)
            {
                Stamina01 = 0f;
                Exhausted = true;
                IsSprinting = false;
                if (gm != null) gm.ShowNotice(Loc.T("體力用完了！走路變慢，休息一下", "Out of stamina! You walk slowly. Rest a bit"), 2.5f);
            }
        }
        else if (Time.time - lastSprint > recoverDelay)
        {
            Stamina01 = Mathf.Min(1f, Stamina01 + Time.deltaTime / Mathf.Max(0.1f, recoverSeconds));
        }
        if (Exhausted && Stamina01 >= recoverFromExhaustedAt) Exhausted = false;

        if (move != null)
        {
            float m = IsSprinting ? sprintMultiplier : Exhausted ? exhaustedMultiplier : 1f;
            if (dressing) m *= dressingMultiplier;
            if (gm != null && gm.SmokeSlowed) m *= gm.smokeSlowMultiplier;   // choking on the smoke
            move.speedMultiplier = m;
        }
    }

    void OnDisable()
    {
        if (move != null) move.speedMultiplier = 1f;
    }
}
