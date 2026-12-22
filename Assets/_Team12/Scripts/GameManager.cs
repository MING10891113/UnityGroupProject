using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Scenario flow:
///   Briefing room (read the rules, press E at the start door) -> Shift (normal work: 2 tasks or 60 s) -> Fire (alarm, gas, extinguisher, evacuation,
///   find both cats) -> Won / Lost.
/// Win: every cat has been carried to the exit, every customer has left, and the player opens the
/// front door (E at the exit) and goes out. Lose: the timer runs out (cats still missing), or all lives are gone.
/// The fire suit is not in the backpack at the start: pick it up from the stand next to the fire alarm.
/// Smoke bar: from half full you walk slower, a full bar costs a life.
/// Lives (fire phase only, 3 hearts): one is lost when you touch a fire (unless wearing the fire
/// suit, picked up at the counter area and put on from the backpack), when the smoke bar is full, when an evacuating customer / coworker
/// runs into you, or when a kitchen cockroach touches you. After a hit you are safe for a moment.
/// </summary>
public class GameManager : MonoBehaviour
{
    public static GameManager Instance { get; private set; }

    public enum GameState { Playing, Won, Lost }
    public enum Phase { Shift, Fire }

    public GameState State { get; private set; } = GameState.Playing;
    public Phase CurrentPhase { get; private set; } = Phase.Shift;

    [Header("Refs")]
    public FireManager fireManager;
    public Transform player;
    public Transform exitPoint;
    public float exitRadius = 2.5f;
    [Tooltip("Seconds the front door takes to swing open before the win screen.")]
    public float doorOpenSeconds = 1.2f;
    public SmokeLayer smokeLayer;

    [Header("Shift (before the fire)")]
    public bool useShiftPhase = true;
    public int shiftTasksRequired = 2;
    public float shiftMaxDuration = 180f; // the fire starts after this even if tasks aren't done

    [Header("Rules")]
    public float timeLimit = 300f;       // seconds after the fire starts
    public float maxHeatExposure = 3f;   // scale of the 濃煙 bar (full after maxHeatExposure / smokeHeatRate s in smoke)
    public float smokeHeatRate = 0.35f;  // how fast the 濃煙 bar fills
    public int bigFireNodeCount = 3;     // from this many burning nodes on, tell the player to stop fighting the fire
    public bool lockCursor = true;

    [Header("Difficulty (難易度：準備室的三個按鈕選擇)")]
    public DifficultySettings easy = DifficultySettings.DefaultEasy();
    public DifficultySettings medium = DifficultySettings.DefaultMedium();
    public DifficultySettings hard = DifficultySettings.DefaultHard();

    [Header("Lives (火災時的愛心)")]
    public int maxLives = 3;
    [Tooltip("少一顆心後，幾秒內不會再受傷")]
    public float hurtInvulnerableSeconds = 2f;
    [Tooltip("濃煙條到這個比例開始走不快（嗆到）")]
    [Range(0.1f, 1f)] public float smokeSlowAt = 0.5f;
    [Tooltip("嗆到時的移動速度倍率")]
    [Range(0.2f, 1f)] public float smokeSlowMultiplier = 0.6f;
    [Tooltip("濃煙條到這個比例（滿了）就少一顆心，然後濃煙條歸零")]
    [Range(0.1f, 1f)] public float smokeHurtAt = 1f;
    [Tooltip("逃跑中的客人 / 員工離玩家身體多近算撞到（公尺）")]
    public float npcBumpDistance = 0.45f;
    [Tooltip("蟑螂離玩家身體多近算碰到（公尺）")]
    public float roachTouchDistance = 0.15f;
    [Tooltip("起火點離放盤子的工作區（出餐台）至少要多遠（公尺，水平）；太近的會在遊戲開始時往外移")]
    public float fireClearFromTaskZone = 4f;

    [Header("Briefing room (開場準備室)")]
    [Tooltip("Start the game in the briefing room; the shift begins when the player uses the start door.")]
    public bool startInBriefing = true;
    [Tooltip("營業中有一隻貓咪跟在玩家旁邊（火警響了會被嚇跑）")]
    public bool companionCat = true;
    [Tooltip("陪伴貓咪的毛色倍率（白色 = 不變）；自訂花紋貼圖放在 Resources/CompanionCat/CoatBaseColor")]
    public Color companionCoatTint = Color.white;
    public Transform briefingSpawn;
    [Tooltip("Where the player appears in the restaurant when training starts.")]
    public Transform restaurantSpawn;
    [Tooltip("Hide the player's own white sphere so it isn't in view when looking down.")]
    public bool hidePlayerBody = true;
    public KeyCode restartKey = KeyCode.R;

    [Header("Performance")]
    public int targetFrameRate = 60;     // caps FPS: less GPU load, heat and coil whine

    // ---- difficulty ----
    public Difficulty CurrentDifficulty { get; private set; } = Difficulty.Easy;
    /// <summary>Has the player pressed a difficulty button yet?</summary>
    public bool DifficultyChosen { get; private set; }
    public DifficultySettings Settings => CurrentDifficulty == Difficulty.Hard ? hard : CurrentDifficulty == Difficulty.Medium ? medium : easy;
    public string DifficultyName => NameOf(CurrentDifficulty);
    public static string NameOf(Difficulty d) => d == Difficulty.Hard ? Loc.T("困難", "Hard") : d == Difficulty.Medium ? Loc.T("中等", "Medium") : Loc.T("簡單", "Easy");
    /// <summary>Raised when the difficulty changes (rule texts refresh their numbers).</summary>
    public static event System.Action DifficultyChanged;

    // ---- state read by the HUD ----
    public bool FireStarted => CurrentPhase == Phase.Fire;
    /// <summary>True while the player is still in the briefing room (nothing in the restaurant runs yet).</summary>
    public bool InBriefing { get; private set; }
    /// <summary>0 = clear, 1 = black. Used for the fade when leaving the briefing room.</summary>
    public float FadeAlpha { get; private set; }
    bool transitioning;
    public float TimeRemaining => Mathf.Max(0f, timeLimit - timer);
    /// <summary>濃煙 bar: 0..1, fills while your head is in the smoke layer; from smokeSlowAt you walk slower,
    /// when it is full (smokeHurtAt) you lose a life.</summary>
    public float Smoke01 => Mathf.Clamp01(smoke / Mathf.Max(0.01f, maxHeatExposure));
    public bool InSmoke { get; private set; }
    /// <summary>Half a smoke bar or more: coughing, walking slower (PlayerStamina applies smokeSlowMultiplier).</summary>
    public bool SmokeSlowed => FireStarted && State == GameState.Playing && Smoke01 >= smokeSlowAt;
    public bool InFireRadius { get; private set; }
    /// <summary>In a fire, but the fire suit is keeping you safe.</summary>
    public bool SuitProtecting { get; private set; }
    public int Lives { get; private set; }
    /// <summary>Time.time of the last lost life (HUD flash), negative if never.</summary>
    public float LastHurtTime { get; private set; } = -100f;
    public bool Invulnerable => Time.time < invulnerableUntil;
    /// <summary>Cats the player has never picked up yet.</summary>
    public int CatsNotFound
    {
        get
        {
            int n = 0;
            if (cats != null) foreach (var c in cats) if (c != null && !c.Found) n++;
            return n;
        }
    }
    public string Objective { get; private set; } = "";
    public string EndMessage { get; private set; } = "";

    public int ShiftTasksDone { get; private set; }
    public float ShiftTimeRemaining => Mathf.Max(0f, shiftMaxDuration - shiftTimer);
    public bool AlarmRaised { get; private set; }
    public bool GasClosed { get; private set; }
    /// <summary>"按 E 開門逃生" while standing at the exit with everything done, else null (shown by GameUI).</summary>
    public string DoorPrompt { get; private set; }
    /// <summary>The fire suit stand (in the counter area), or null once taken / if missing.</summary>
    public FireSuitPickup SuitPickup { get; private set; }
    bool doorOpening;
    public int TotalCats { get; private set; }
    public int CatsRescued { get; private set; }
    public int PeopleRemaining => CustomersRemaining + StaffRemaining;
    public int CustomersRemaining { get; private set; }
    public int StaffRemaining { get; private set; }
    public bool FireTooBig => fireManager != null && fireManager.BurningCount >= bigFireNodeCount;
    // Cats whose spot the guide line and the map point out (medium: one of the two, picked at random).
    readonly System.Collections.Generic.HashSet<CatAI> hintedCats = new System.Collections.Generic.HashSet<CatAI>();
    bool hintedPicked;

    /// <summary>Should the guide line / map point at this cat? (all in easy, one in medium, none in hard)</summary>
    public bool IsCatHinted(CatAI cat, bool allFlag)
    {
        if (cat == null) return false;
        if (allFlag) return true;
        if (!FireStarted || Settings.hintedCats <= 0) return false;
        if (!hintedPicked)
        {
            hintedPicked = true;
            var cats = new System.Collections.Generic.List<CatAI>();
            foreach (var c in FindObjectsByType<CatAI>(FindObjectsSortMode.None))
                if (c.isActiveAndEnabled) cats.Add(c);
            for (int i = 0; i < cats.Count && hintedCats.Count < Settings.hintedCats; i++)
            {
                int j = Random.Range(i, cats.Count);
                (cats[i], cats[j]) = (cats[j], cats[i]);
                hintedCats.Add(cats[i]);
            }
        }
        return hintedCats.Contains(cat);
    }

    public bool CarryingCat => interaction != null && interaction.CarriedCat != null;

    /// <summary>Short HUD message (e.g. "還有客人在店裡"), cleared after a few seconds.</summary>
    public string Notice => Time.time < noticeUntil ? notice : "";

    float timer;
    float shiftTimer;
    float smoke;  // smoke exposure
    float baseSmokeRate, baseSinkDuration;
    CatAI[] allCats;
    bool gasWarned;
    float invulnerableUntil;
    float playerRadius = 0.4f;
    FireNode[] nodes;
    CatAI[] cats;
    NPCEvacuate[] npcs = new NPCEvacuate[0];
    PlayerMovement playerMove;
    InteractionController interaction;
    Transform eye;
    string notice;
    float noticeUntil;

    void Awake()
    {
        Instance = this;
        QualitySettings.vSyncCount = 0;          // targetFrameRate only applies with VSync off
        Application.targetFrameRate = targetFrameRate;

        // The shift phase decides when the fire starts, not FireManager's own timer.
        if (useShiftPhase && fireManager != null) fireManager.autoStart = false;
    }

    void Start()
    {
        nodes = FindObjectsByType<FireNode>(FindObjectsSortMode.None);
        allCats = FindObjectsByType<CatAI>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        System.Array.Sort(allCats, (a, b) => string.CompareOrdinal(a.name, b.name));
        cats = allCats;
        TotalCats = cats.Length;
        Lives = maxLives;
        baseSmokeRate = smokeHeatRate;
        if (smokeLayer != null) baseSinkDuration = smokeLayer.sinkDuration;
        ApplyDifficulty(); // easy until the player picks one in the briefing room
        KeepFireAwayFromTaskZones();
        if (FindFirstObjectByType<GroundGuide>() == null) new GameObject("GroundGuide").AddComponent<GroundGuide>();
        if (FindFirstObjectByType<GameMenu>() == null) new GameObject("GameMenu").AddComponent<GameMenu>();   // Esc pause menu + end-screen buttons

        if (player != null)
        {
            interaction = player.GetComponentInChildren<InteractionController>();
            // Smooth camera: physics runs at 50 Hz, rendering at 60 FPS -> without
            // interpolation the Rigidbody-driven player visibly stutters.
            if (player.TryGetComponent<Rigidbody>(out var rb))
                rb.interpolation = RigidbodyInterpolation.Interpolate;

            // Sprint / stamina and the backpack (fire suit) live on the player; added here so the scene needs no change.
            playerMove = player.GetComponent<PlayerMovement>();
            if (player.GetComponent<PlayerBackpack>() == null) player.gameObject.AddComponent<PlayerBackpack>();
            if (player.GetComponent<PlayerStamina>() == null) player.gameObject.AddComponent<PlayerStamina>();
            if (player.GetComponent<PlayerFootsteps>() == null) player.gameObject.AddComponent<PlayerFootsteps>();
            if (player.TryGetComponent<Collider>(out var pc)) playerRadius = Mathf.Clamp(pc.bounds.extents.x, 0.2f, 0.6f);
        }
        if (interaction != null && interaction.eye != null) eye = interaction.eye.transform;
        else if (player != null)
        {
            var cam = player.GetComponentInChildren<Camera>();
            if (cam != null) eye = cam.transform;
        }

        // Fire suit stand next to the fire alarm (counter area), unless one was placed in the scene.
        float k = 1.4f; // scene scale (the player's eye is ~1.6 m above the feet in real life)
        if (player != null && eye != null && player.TryGetComponent<Collider>(out var pcol))
            k = Mathf.Clamp((eye.position.y - pcol.bounds.min.y) / 1.6f, 0.6f, 3f);
        SuitPickup = FindFirstObjectByType<FireSuitPickup>();
        if (SuitPickup == null)
        {
            var alarm = FindFirstObjectByType<FireAlarm>();
            if (alarm != null) SuitPickup = FireSuitPickup.Spawn(alarm.transform, k);
        }

        // A pet cat that walks beside the player during the shift (a copy of one of the scene's cats).
        if (companionCat && allCats.Length > 0 && FindFirstObjectByType<CompanionCat>() == null)
        {
            // Prefer a cat with bones and an Animator (the briefing-room display cats) so it really walks.
            GameObject animated = null;
            foreach (var bc in FindObjectsByType<BriefingCat>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                var a = bc.GetComponentInChildren<Animator>(true);
                if (a != null && a.runtimeAnimatorController != null) { animated = bc.gameObject; break; }
            }
            CompanionCat.Create(animated, allCats[0], k, companionCoatTint);
        }

        if (hidePlayerBody && player != null && player.TryGetComponent<Renderer>(out var body))
            body.enabled = false;

        if (startInBriefing && briefingSpawn != null && restaurantSpawn != null)
        {
            InBriefing = true;
            TeleportPlayer(briefingSpawn);
        }
        // "重來（同難度）" from the pause menu / end screen: skip the briefing room, same difficulty.
        if (restartWith.HasValue)
        {
            var d = restartWith.Value;
            restartWith = null;
            SetDifficulty(d);
            if (InBriefing && restaurantSpawn != null)
            {
                TeleportPlayer(restaurantSpawn);
                InBriefing = false;
            }
            ShowNotice(Loc.T($"【{DifficultyName}模式】重新開始！先完成 {shiftTasksRequired} 項營業工作", $"{DifficultyName} mode: start again! First do {shiftTasksRequired} jobs"), 4f);
        }

        if (fireManager != null) fireManager.OnFireStarted += HandleFireStarted;
        if (lockCursor) { Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false; }
        UpdateObjective();
    }

    void Update()
    {
        if (State != GameState.Playing)
        {
            if (Input.GetKeyDown(restartKey)) Restart();
            return;
        }
#if UNITY_EDITOR
        // Test shortcuts, only inside the Unity editor (never in a built game):
        //   F9 = start the fire now, F10 = lose right away (to check the end screen).
        if (!InBriefing && !GameMenu.IsPaused)
        {
            if (Input.GetKeyDown(KeyCode.F9) && CurrentPhase == Phase.Shift) { Debug.Log("(Test) F9: fire now"); StartFireNow(); }   // keep the normal "Fire! You have 3 hearts" notice
            if (Input.GetKeyDown(KeyCode.F10)) { End(false, Loc.T("（測試）F10：直接失敗", "(Test) F10: lose now")); return; }
        }
#endif
        if (InBriefing) { UpdateObjective(); return; }

        if (CurrentPhase == Phase.Shift)
        {
            if (useShiftPhase)
            {
                shiftTimer += Time.deltaTime;
                if (ShiftTasksDone >= shiftTasksRequired || shiftTimer >= shiftMaxDuration)
                    StartFireNow();
            }
            UpdateObjective();
            return;
        }

        if (doorOpening) return; // walking out of the front door: the win screen follows

        timer += Time.deltaTime;
        if (timer >= timeLimit)
        {
            int missing = TotalCats - CatsRescued;
            End(false, missing > 0 ? Loc.T($"時間到，還有 {missing} 隻貓咪沒有救出", $"Time is up. {missing} cat(s) are still inside")
                                   : Loc.T("時間到，火勢已無法控制", "Time is up. The fire is out of control"));
            return;
        }

        UpdateHazards();
        if (State != GameState.Playing) return;
        UpdateGas();

        bool atExit = player != null && exitPoint != null &&
                      Vector3.Distance(Flat(player.position), Flat(exitPoint.position)) <= exitRadius;

        if (atExit && interaction != null && interaction.CarriedCat != null)
        {
            var cat = interaction.CarriedCat;
            interaction.ReleaseCarriedCat();
            cat.Rescue(exitPoint.position + Random.insideUnitSphere.WithY(0f) * 1.2f);
            CatsRescued++;
            if (PeopleRemaining > 0) ShowNotice(Loc.T("貓咪安全了！但店裡還有人", "The cat is safe! But people are still inside"));
            else if (CatsRescued < TotalCats) ShowNotice(Loc.T($"救出 {CatsRescued} 隻貓咪，還有 {TotalCats - CatsRescued} 隻", $"Saved {CatsRescued} cat(s), {TotalCats - CatsRescued} to go"));
        }

        // Everything done and standing at the exit: open the front door (E) to get out.
        DoorPrompt = null;
        if (atExit && CatsRescued >= TotalCats && PeopleRemaining <= 0)
        {
            DoorPrompt = Loc.T("按 E 開門逃生", "Press E to open the door and get out");
            bool eFree = interaction == null || string.IsNullOrEmpty(interaction.CurrentPrompt);
            if (eFree && Input.GetKeyDown(KeyCode.E))
            {
                StartCoroutine(OpenDoorAndWin());
                return;
            }
        }
        if (atExit && CatsRescued >= TotalCats && PeopleRemaining > 0)
            ShowNotice(AlarmRaised ? Loc.T("店裡還有人，等他們離開", "People are still inside. Wait for them to leave")
                                     : Loc.T("店裡還有人！先按下火災警報", "People are still inside! Press the fire alarm first"));

        UpdateObjective();
    }

    /// <summary>Hard mode: the gas left open feeds the fire (it spreads faster and the flames grow).</summary>
    void UpdateGas()
    {
        bool boost = Settings.gasMatters && !GasClosed;
        if (fireManager != null) fireManager.SetGasBoost(boost);
        if (boost && !gasWarned && timer > 15f)
        {
            gasWarned = true;
            ShowNotice(Loc.T("瓦斯沒關，火勢越來越大了！", "The gas is still on. The fire is getting bigger!"), 3.5f);
        }
    }

    // ---------------- difficulty ----------------

    /// <summary>Called by the difficulty buttons in the briefing room.</summary>
    public void SetDifficulty(Difficulty d)
    {
        CurrentDifficulty = d;
        DifficultyChosen = true;
        ApplyDifficulty();
        ShowNotice(d == Difficulty.Hard
            ? Loc.T("已選擇【困難】模式：沒有路線引導、地圖預設關閉，自己記得步驟！", "Hard mode: no path, map is off. Remember the steps yourself!")
            : d == Difficulty.Medium
                ? Loc.T("已選擇【中等】模式：有路線引導和步驟清單，但貓咪要自己找", "Medium mode: path and step list, but find the cats yourself")
                : Loc.T("已選擇【簡單】模式：地上有路線引導，地圖會標出貓咪", "Easy mode: a path on the floor, and the map shows the cats"), 4f);
        DifficultyChanged?.Invoke();
        UpdateObjective();
    }

    void ApplyDifficulty()
    {
        if (medium == null) medium = DifficultySettings.DefaultMedium();
        easy.ResolveAuto(Difficulty.Easy);
        medium.ResolveAuto(Difficulty.Medium);
        hard.ResolveAuto(Difficulty.Hard);
        var s = Settings;
        timeLimit = s.timeLimit;
        Cockroach.SizeScale = s.roachScale;
        Cockroach.SpeedScale = s.roachSpeedScale;
        Cockroach.RoamAnywhere = s.roachRoamAnywhere > 0;
        if (smokeLayer != null && baseSinkDuration > 0f) smokeLayer.sinkDuration = baseSinkDuration * s.smokeSinkScale;
        if (fireManager != null)
        {
            fireManager.maxBurning = s.maxBurning;
            fireManager.spreadDelayScale = s.spreadDelayScale;
        }

        // Only as many cats as this mode needs take part; the others stay out of the restaurant.
        var active = new System.Collections.Generic.List<CatAI>();
        for (int i = 0; i < allCats.Length; i++)
        {
            var cat = allCats[i];
            if (cat == null) continue;
            bool use = i < Mathf.Max(1, s.catsToRescue);
            if (cat.gameObject.activeSelf != use && cat.State == CatAI.CatState.Idle) cat.gameObject.SetActive(use);
            if (!use) continue;
            active.Add(cat);
            cat.minMeowInterval = s.meowInterval.x;
            cat.maxMeowInterval = Mathf.Max(s.meowInterval.x, s.meowInterval.y);
            cat.stayStill = s.catsStayStill;
            cat.relocate = s.catsRelocate;
        }
        cats = active.ToArray();
        TotalCats = cats.Length;
    }

    /// <summary>
    /// The stove flame used to sit about 2 m from the serving counter, so a player who had
    /// just put the plate down got burned the moment the fire started. Push any fire node that
    /// is closer than <see cref="fireClearFromTaskZone"/> to a plate drop zone straight away from it.
    /// </summary>
    void KeepFireAwayFromTaskZones()
    {
        if (nodes == null || fireClearFromTaskZone <= 0f) return;
        var zones = FindObjectsByType<TaskDropZone>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        foreach (var n in nodes)
        {
            if (n == null) continue;
            foreach (var z in zones)
            {
                Vector3 d = Flat(n.transform.position) - Flat(z.transform.position);
                float dist = d.magnitude;
                if (dist >= fireClearFromTaskZone) continue;
                Vector3 dir = dist > 0.01f ? d / dist : Vector3.right;
                Vector3 p = n.transform.position + dir * (fireClearFromTaskZone - dist);
                n.transform.position = p;
            }
        }
    }

    void UpdateHazards()
    {
        InFireRadius = false;
        FireNode touching = null;
        if (player != null)
        {
            foreach (var n in nodes)
            {
                if (n.CurrentState == FireNode.State.Burning &&
                    Vector3.Distance(Flat(player.position), Flat(n.transform.position)) < n.DangerRadius)
                { InFireRadius = true; touching = n; break; }
            }
        }
        InSmoke = smokeLayer != null && eye != null && smokeLayer.IsInSmoke(eye.position.y);
        float rate = baseSmokeRate * Settings.smokeFillScale;
        smoke = InSmoke ? smoke + rate * Time.deltaTime : Mathf.Max(0f, smoke - rate * 0.5f * Time.deltaTime);

        // 1) Fire: the fire suit protects you completely.
        SuitProtecting = InFireRadius && PlayerBackpack.SuitOn;
        if (InFireRadius && !SuitProtecting) Hurt(Loc.T("被火燒到", "Burned by the fire"), touching.transform.position);

        // 2) Smoke: from half a bar you walk slower (PlayerStamina); a full bar costs a life, then it starts over.
        if (Smoke01 >= smokeHurtAt - 0.0001f && Hurt(Loc.T("吸入太多濃煙", "Too much smoke"), null)) smoke = 0f;
        if (player == null) return;

        // 3) Customers / coworkers running for the exit.
        Vector3 me = Flat(player.position);
        foreach (var npc in npcs)
        {
            if (npc == null || !npc.isActiveAndEnabled || npc.State != NPCEvacuate.NPCState.Evacuating || npc.MoveAmount < 0.5f) continue;
            if (Mathf.Abs(npc.transform.position.y - player.position.y) > 2f) continue;
            Vector3 d = me - Flat(npc.transform.position);
            if (d.magnitude > playerRadius + npcBumpDistance) continue;
            if (Vector3.Dot(npc.transform.forward, d.normalized) < 0.2f) continue; // only when it runs into you
            Hurt(npc.isStaff ? Loc.T("被逃跑的員工撞到", "Hit by a running worker") : Loc.T("被逃跑的客人撞到", "Hit by a running guest"), npc.transform.position);
            break;
        }

        // 4) Kitchen cockroaches.
        float feetY = player.TryGetComponent<Collider>(out var pc) ? pc.bounds.min.y : player.position.y;
        foreach (var roach in Cockroach.All)
        {
            if (roach == null) continue;
            Vector3 rp = roach.transform.position;
            if (Mathf.Abs(rp.y - feetY) > 0.5f) continue;
            // Giant hard-mode roaches reach further.
            if ((me - Flat(rp)).magnitude > playerRadius + roachTouchDistance * Mathf.Max(1f, Cockroach.SizeScale)) continue;
            Hurt(Loc.T("被蟑螂爬到", "A cockroach got you"), rp);
            break;
        }
    }

    /// <summary>Lose one life (fire phase only, not right after another hit). Returns true if a life was lost.</summary>
    public bool Hurt(string reason, Vector3? from)
    {
        if (State != GameState.Playing || !FireStarted || Invulnerable) return false;
        Lives--;
        LastHurtTime = Time.time;
        invulnerableUntil = Time.time + hurtInvulnerableSeconds;
        if (from.HasValue && playerMove != null) playerMove.Knockback(player.position - from.Value, 8f);
        if (Lives <= 0) End(false, Loc.T($"{reason}，{maxLives} 顆心都用完了，訓練失敗", $"{reason}. All {maxLives} hearts are gone. Training failed"));
        else ShowNotice(Loc.T($"{reason}！少一顆心（剩 {Lives} 顆）", $"{reason}! -1 heart ({Lives} left)"), 2.5f);
        return true;
    }

    static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

    void StartFireNow()
    {
        if (fireManager != null) fireManager.StartFire(); // raises OnFireStarted -> HandleFireStarted
        else HandleFireStarted();
    }

    void HandleFireStarted()
    {
        if (CurrentPhase == Phase.Fire) return;
        CurrentPhase = Phase.Fire;

        foreach (var cat in FindObjectsByType<CatAI>(FindObjectsSortMode.None)) cat.OnFireStarted();
        npcs = FindObjectsByType<NPCEvacuate>(FindObjectsSortMode.None);
        Lives = maxLives;
        CustomersRemaining = 0; StaffRemaining = 0;
        foreach (var npc in npcs)
        {
            if (npc.isStaff) StaffRemaining++; else CustomersRemaining++;
            npc.OnFireStarted();
        }
        if (smokeLayer != null) smokeLayer.Begin();
        ShowNotice(Loc.T($"失火了！你有 {maxLives} 顆心：小心火焰、濃煙、逃跑的人和蟑螂", $"Fire! You have {maxLives} hearts. Watch out for fire, smoke, running people and cockroaches"), 4f);
        UpdateObjective();
    }

    // ---------------- briefing room ----------------

    /// <summary>Called by the start door in the briefing room: fade out, move to the restaurant, start the shift.</summary>
    public void BeginTraining()
    {
        if (!InBriefing || transitioning) return;
        if (!DifficultyChosen && FindFirstObjectByType<DifficultyButton>() != null)
        {
            ShowNotice(Loc.T("先選擇難度：對著【簡單】【中等】或【困難】按鈕按 E", "Choose a mode first: look at Easy, Medium or Hard and press E"), 3f);
            return;
        }
        StartCoroutine(EnterRestaurant());
    }

    IEnumerator EnterRestaurant()
    {
        transitioning = true;
        for (float t = 0f; t < 1f; t += Time.deltaTime / 0.4f) { FadeAlpha = t; yield return null; }
        FadeAlpha = 1f;
        TeleportPlayer(restaurantSpawn);
        InBriefing = false;
        ShowNotice(Loc.T($"【{DifficultyName}模式】開始營業！先完成 {shiftTasksRequired} 項營業工作", $"{DifficultyName} mode: the cafe is open! First do {shiftTasksRequired} jobs"), 4f);
        UpdateObjective();
        yield return new WaitForSeconds(0.15f);
        for (float t = 1f; t > 0f; t -= Time.deltaTime / 0.6f) { FadeAlpha = t; yield return null; }
        FadeAlpha = 0f;
        transitioning = false;
    }

    void TeleportPlayer(Transform spot)
    {
        if (player == null || spot == null) return;
        if (player.TryGetComponent<PlayerMovement>(out var move)) move.TeleportTo(spot.position, spot.eulerAngles.y);
        else player.SetPositionAndRotation(spot.position, Quaternion.Euler(0f, spot.eulerAngles.y, 0f));
    }

    /// <summary>Difficulty to start the next load with, straight in the restaurant (null = normal start in the briefing room).</summary>
    static Difficulty? restartWith;

    /// <summary>Reload the scene and start again in the restaurant with the same difficulty.</summary>
    public void RestartSameDifficulty()
    {
        restartWith = DifficultyChosen ? CurrentDifficulty : (Difficulty?)null;
        Restart();
    }

    /// <summary>Reload the scene (after winning or losing). Works even if the scene isn't in Build Settings.</summary>
    public void Restart()
    {
        Time.timeScale = 1f;
        AudioListener.pause = false;
        var scene = SceneManager.GetActiveScene();
        if (scene.buildIndex >= 0) { SceneManager.LoadScene(scene.buildIndex); return; }
#if UNITY_EDITOR
        UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(
            scene.path, new LoadSceneParameters(LoadSceneMode.Single));
#endif
    }

    // ---------------- called by scene objects ----------------

    public void OnShiftTaskDone()
    {
        if (CurrentPhase != Phase.Shift) return;
        ShiftTasksDone++;
        ShowNotice(Loc.T($"完成工作 {ShiftTasksDone}/{shiftTasksRequired}", $"Job done {ShiftTasksDone}/{shiftTasksRequired}"));
    }

    public void OnAlarmRaised()
    {
        if (AlarmRaised) return;
        AlarmRaised = true;
        foreach (var npc in FindObjectsByType<NPCEvacuate>(FindObjectsSortMode.None)) npc.OnAlarm();
        ShowNotice(Loc.T("已按下火災警報，客人開始疏散", "Fire alarm on. Guests are leaving"));
    }

    public void OnGasClosed()
    {
        if (GasClosed) return;
        GasClosed = true;
        ShowNotice(Settings.gasMatters ? Loc.T("已關閉瓦斯總開關，火勢不會再被瓦斯助長", "Gas is off. The fire won't grow from the gas now") : Loc.T("已關閉瓦斯總開關", "Gas is off"));
    }

    public void OnPersonEscaped(bool isStaff = false)
    {
        if (isStaff) StaffRemaining = Mathf.Max(0, StaffRemaining - 1);
        else CustomersRemaining = Mathf.Max(0, CustomersRemaining - 1);
        if (PeopleRemaining == 0) ShowNotice(Loc.T("所有客人和員工都已離開", "All guests and workers are out"));
    }

    /// <summary>Kept for older scene setups; picking up a cat is now tracked by InteractionController.</summary>
    public void OnCatFound() { }

    public void ShowNotice(string msg, float seconds = 3f)
    {
        notice = msg;
        noticeUntil = Time.time + seconds;
    }

    void UpdateObjective()
    {
        if (InBriefing)
        {
            Objective = DifficultyChosen
                ? Loc.T($"準備室：【{DifficultyName}】模式，準備進入餐廳…", $"Briefing room: {DifficultyName} mode, going in…")
                : Loc.T("準備室：看完牆上的說明，對著前方的難度按鈕（簡單／中等／困難）按 E 開始訓練",
                        "Read the boards, then look at a mode button and press E to start");
            return;
        }
        if (CurrentPhase == Phase.Shift)
        {
            Objective = useShiftPhase
                ? Loc.T("營業中：把廚房的餐點送到用餐區、把 VIP 區的空盤收回廚房（到綠色標記處，準星對準桌上的綠框按 E）",
                        "Cafe open: food to the dining area, empty plate from VIP back to the kitchen (aim at the green box, press E)")
                : Loc.T("營業中：熟悉餐廳環境", "Cafe open: look around the restaurant");
            return;
        }

        if (!Settings.fullChecklist) Objective = Loc.T("失火了！", "Fire!");   // hard mode: remember the steps yourself
        else if (!GasClosed) Objective = Loc.T("失火了！先到廚房關閉瓦斯總開關（E）", "Fire! First turn off the gas in the kitchen (E)");
        else if (!AlarmRaised) Objective = Loc.T("接著到櫃檯按下火災警報（E），旁邊的衣架有防火裝", "Now press the fire alarm at the counter (E). Fire suit on the rack next to it");
        else if (CarryingCat) Objective = Loc.T("抱著貓咪，從大門逃生（掙扎時按住左/右鍵保持平衡）", "Take the cat out the front door (if it fights, hold left/right click)");
        else if (CatsRescued < TotalCats) Objective = Loc.T($"跟著叫聲找到躲起來的貓咪（還有 {CatsNotFound} 隻沒找到），一次抱一隻到大門", $"Follow the meows to find the cats ({CatsNotFound} left). Take one at a time to the front door");
        else if (PeopleRemaining > 0) Objective = Loc.T("等客人和員工全部離開，再從大門逃生（別擋在門口，會被撞到）", "Wait until everyone is out, then leave by the front door (don't block it)");
        else Objective = Loc.T("走到大門按 E 開門逃生！", "Go to the front door and press E to get out!");
    }

    /// <summary>Swing the front door leaves (DoorLeaf_L / DoorLeaf_R from the decoration) open, then win.</summary>
    IEnumerator OpenDoorAndWin()
    {
        doorOpening = true;
        DoorPrompt = null;
        ShowNotice(Loc.T("推開大門…", "Opening the door…"), doorOpenSeconds + 0.5f);
        var leaves = new System.Collections.Generic.List<(Transform t, Quaternion from, Quaternion to)>();
        foreach (var t in FindObjectsByType<Transform>(FindObjectsSortMode.None))
        {
            float sgn = t.name == "DoorLeaf_L" ? 1f : t.name == "DoorLeaf_R" ? -1f : 0f;
            if (sgn == 0f) continue;
            // +z of the shopfront is into the room; turning L by +80 and R by -80 swings both outwards.
            leaves.Add((t, t.localRotation, t.localRotation * Quaternion.Euler(0f, 80f * sgn, 0f)));
        }
        for (float t = 0f; t < 1f; t += Time.deltaTime / Mathf.Max(0.1f, doorOpenSeconds))
        {
            float e = Mathf.SmoothStep(0f, 1f, t);
            foreach (var l in leaves) l.t.localRotation = Quaternion.Slerp(l.from, l.to, e);
            yield return null;
        }
        foreach (var l in leaves) l.t.localRotation = l.to;

        // The rescued cats dash out through the open door, then the mission is complete.
        if (leaves.Count > 0)
        {
            Vector3 door = Vector3.zero;
            foreach (var l in leaves) door += l.t.position;
            door /= leaves.Count;
            Transform front = leaves[0].t.parent != null ? leaves[0].t.parent : leaves[0].t;
            Vector3 outward = -front.forward; outward.y = 0f;   // the shopfront's +z points into the room
            if (outward.sqrMagnitude < 0.01f && exitPoint != null) outward = door - exitPoint.position;
            outward.y = 0f; outward.Normalize();
            // Only the middle of the shopfront opens: line up in front of the doorway, go straight through
            // its middle, then on outside (one behind the other, barely side by side, so not into the glass).
            Vector3 across = Vector3.Cross(Vector3.up, outward);
            int running = 0;
            foreach (var cat in FindObjectsByType<CatAI>(FindObjectsSortMode.None))
            {
                if (cat.State != CatAI.CatState.Rescued) continue;
                float side = (running % 2 == 0 ? -1f : 1f) * 0.12f;
                cat.RunOut(door - outward * (1.2f + running * 0.5f) + across * side,
                           door + across * side,
                           door + outward * 4f + across * side * 2f);
                running++;
            }
            if (running > 0) yield return new WaitForSeconds(2.2f);
        }
        End(true, TotalCats > 1 ? Loc.T($"打開大門，成功帶著 {TotalCats} 隻貓咪逃出！", $"You opened the door and got out with {TotalCats} cats!")
                                : Loc.T("打開大門，成功帶著貓咪逃出！", "You opened the door and got out with the cat!"));
    }

    void End(bool won, string msg)
    {
        State = won ? GameState.Won : GameState.Lost;
        EndMessage = msg;
        if (lockCursor) { Cursor.lockState = CursorLockMode.None; Cursor.visible = true; }
    }
}

static class Team12VectorExt
{
    public static Vector3 WithY(this Vector3 v, float y) => new Vector3(v.x, y, v.z);
}
