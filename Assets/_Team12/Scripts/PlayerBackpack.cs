using UnityEngine;

/// <summary>
/// 背包：按 B 打開 / 關上；打開時按 1 穿上（或脫下）防火裝，要花 dressSeconds 秒，穿的時候走很慢。
/// 防火裝一開始不在背包裡，要先到櫃檯區（火災警報旁）的衣架拿（FireSuitPickup）。
/// 穿著防火裝被火燒到不會少一顆心（濃煙還是會）。
/// GameManager 會在遊戲開始時自動把這個元件加到玩家身上；畫面由 GameUI 畫。
/// </summary>
public class PlayerBackpack : MonoBehaviour
{
    public KeyCode openKey = KeyCode.B;
    public KeyCode suitKey = KeyCode.Alpha1;
    [Tooltip("穿上 / 脫下防火裝要幾秒")]
    public float dressSeconds = 1.5f;

    public bool IsOpen { get; private set; }
    public bool WearingSuit { get; private set; }
    /// <summary>Picked up the fire suit from the counter area (it's in the backpack or being worn).</summary>
    public bool HasSuit { get; private set; }

    /// <summary>Called by FireSuitPickup.</summary>
    public void GiveSuit() => HasSuit = true;
    public bool IsDressing { get; private set; }
    /// <summary>0..1 progress of putting on / taking off the suit.</summary>
    public float Dressing01 { get; private set; }

    /// <summary>The player's backpack, for scripts that only need to know if the suit is on.</summary>
    public static PlayerBackpack Instance { get; private set; }
    public static bool SuitOn => Instance != null && Instance.WearingSuit;

    void Awake() => Instance = this;

    void Update()
    {
        var gm = GameManager.Instance;
        if (gm != null && (gm.State != GameManager.GameState.Playing || gm.InBriefing)) { IsOpen = false; return; }   // no backpack in the briefing room
        if (GameMenu.IsPaused) return;

        if (Input.GetKeyDown(openKey)) IsOpen = !IsOpen;

        if (IsDressing)
        {
            Dressing01 += Time.deltaTime / Mathf.Max(0.1f, dressSeconds);
            if (Dressing01 >= 1f)
            {
                IsDressing = false;
                Dressing01 = 0f;
                WearingSuit = !WearingSuit;
                if (gm != null) gm.ShowNotice(WearingSuit ? Loc.T("已穿上防火裝：被火燒到不會少一顆心", "Fire suit on: fire won't take your hearts") : Loc.T("已脫下防火裝", "Fire suit off"), 3f);
            }
            return;
        }

        if (IsOpen && Input.GetKeyDown(suitKey))
        {
            if (!HasSuit)
            {
                if (gm != null) gm.ShowNotice(Loc.T("背包裡沒有防火裝，先到櫃檯區（火災警報旁）拿", "No fire suit in your bag. Get it at the counter (by the fire alarm)"), 3f);
                return;
            }
            IsDressing = true;
            Dressing01 = 0f;
        }
    }
}
