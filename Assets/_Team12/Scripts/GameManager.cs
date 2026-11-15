using UnityEngine;

/// <summary>
/// Scenario flow: work normally -> fire starts -> find the hidden cat -> reach the exit.
/// Lose if the timer runs out or you stand in fire for too long.
/// </summary>
public class GameManager : MonoBehaviour
{
    public static GameManager Instance { get; private set; }

    public enum GameState { Playing, Won, Lost }
    public GameState State { get; private set; } = GameState.Playing;

    [Header("Refs")]
    public FireManager fireManager;
    public Transform player;
    public Transform exitPoint;
    public float exitRadius = 2.5f;

    [Header("Rules")]
    public float timeLimit = 150f;     // seconds after the fire starts
    public float maxHeatExposure = 3f; // seconds you can stand inside a fire's danger radius
    public bool lockCursor = true;

    public bool FireStarted { get; private set; }
    public bool CatFound { get; private set; }
    public float TimeRemaining => Mathf.Max(0f, timeLimit - timer);
    public float HeatExposure01 => Mathf.Clamp01(heat / maxHeatExposure);
    public string Objective { get; private set; } = "";
    public string EndMessage { get; private set; } = "";

    float timer;
    float heat;
    FireNode[] nodes;

    [Header("Performance")]
    public int targetFrameRate = 60; // caps FPS: less GPU load, heat and coil whine

    void Awake()
    {
        Instance = this;
        QualitySettings.vSyncCount = 0;          // targetFrameRate only applies with VSync off
        Application.targetFrameRate = targetFrameRate;
    }

    void Start()
    {
        nodes = FindObjectsByType<FireNode>(FindObjectsSortMode.None);

        // Smooth camera: physics runs at 50 Hz, rendering at 60 FPS -> without
        // interpolation the Rigidbody-driven player visibly stutters.
        if (player != null && player.TryGetComponent<Rigidbody>(out var rb))
            rb.interpolation = RigidbodyInterpolation.Interpolate;
        if (fireManager != null) fireManager.OnFireStarted += HandleFireStarted;
        Objective = "營業中：熟悉餐廳環境";
        if (lockCursor) { Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false; }
    }

    void Update()
    {
        if (State != GameState.Playing || !FireStarted) return;

        timer += Time.deltaTime;
        if (timer >= timeLimit) { End(false, "時間到，火勢已無法控制"); return; }

        // Heat damage when standing too close to burning fire.
        bool inFire = false;
        if (player != null)
        {
            foreach (var n in nodes)
            {
                if (n.CurrentState == FireNode.State.Burning &&
                    Vector3.Distance(Flat(player.position), Flat(n.transform.position)) < n.dangerRadius)
                { inFire = true; break; }
            }
        }
        heat = Mathf.Max(0f, heat + (inFire ? Time.deltaTime : -Time.deltaTime * 0.5f));
        if (heat >= maxHeatExposure) { End(false, "被火焰灼傷，訓練失敗"); return; }

        if (CatFound && player != null && exitPoint != null &&
            Vector3.Distance(Flat(player.position), Flat(exitPoint.position)) <= exitRadius)
        {
            End(true, "成功帶著貓咪逃出！");
        }
    }

    static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

    void HandleFireStarted()
    {
        FireStarted = true;
        Objective = "失火了！貓咪不見了，找到牠再從大門逃生";
        foreach (var cat in FindObjectsByType<CatAI>(FindObjectsSortMode.None)) cat.OnFireStarted();
        foreach (var npc in FindObjectsByType<NPCEvacuate>(FindObjectsSortMode.None)) npc.OnFireStarted();
    }

    public void OnCatFound()
    {
        CatFound = true;
        Objective = "已抱起貓咪！快從大門逃生";
    }

    void End(bool won, string msg)
    {
        State = won ? GameState.Won : GameState.Lost;
        EndMessage = msg;
        if (lockCursor) { Cursor.lockState = CursorLockMode.None; Cursor.visible = true; }
    }
}
