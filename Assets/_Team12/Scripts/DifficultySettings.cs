using UnityEngine;

// Medium is added at the end (value 2) so scenes saved with Easy = 0 / Hard = 1 keep their buttons.
public enum Difficulty { Easy = 0, Hard = 1, Medium = 2 }

/// <summary>
/// Everything that changes between 簡單, 中等 and 困難. The GameManager holds one of these for each mode
/// (edit the numbers there in the Inspector) and applies the chosen one when the player presses
/// a difficulty button in the briefing room.
/// </summary>
[System.Serializable]
public class DifficultySettings
{
    [Header("引導與資訊")]
    [Tooltip("地上顯示發光路線，指向下一個目標")]
    public bool guideLine = true;
    [Tooltip("找貓時，路線也會指向貓咪")]
    public bool guideToCats = true;
    [Tooltip("一進餐廳地圖就開著")]
    public bool mapOpenOnEnter = true;
    [Tooltip("地圖上標出貓咪的位置")]
    public bool mapShowsCats = true;
    [Tooltip("路線和地圖會提示幾隻貓的位置（其他隻要自己跟著叫聲找；-1 = 自動：簡單全部、中等 1 隻、困難 0）。上面兩個勾勾打開時一律全部提示")]
    public int hintedCats = -1;
    [Tooltip("左上角顯示完整的任務與檢查清單；關掉時失火後只顯示「失火了！」")]
    public bool fullChecklist = true;

    [Header("時間與貓咪")]
    [Tooltip("起火後的限時（秒）")]
    public float timeLimit = 300f;
    [Tooltip("需要救出幾隻貓（多的貓不會出現）")]
    [Min(1)] public int catsToRescue = 1;

    [Header("火勢與濃煙")]
    [Tooltip("最多同時燃燒幾個點")]
    [Min(1)] public int maxBurning = 3;
    [Tooltip("火勢蔓延的等待時間倍率：大於 1 = 比較慢")]
    public float spreadDelayScale = 1.6f;
    [Tooltip("濃煙降到最低所需時間的倍率：大於 1 = 降得比較慢")]
    public float smokeSinkScale = 1.5f;
    [Tooltip("濃煙條累積速度的倍率：小於 1 = 累積比較慢")]
    public float smokeFillScale = 0.6f;
    [Tooltip("沒關瓦斯會讓火勢變大（蔓延更快、火焰與危險範圍變大、可以燒更多點）")]
    public bool gasMatters = false;

    [Header("貓咪行為")]
    [Tooltip("貓咪叫的間隔（秒，最短 / 最長）")]
    public Vector2 meowInterval = new Vector2(1.5f, 3f);
    [Tooltip("貓只會躲在這些藏身處（CatHideSpots 底下的物件名稱，用逗號分開），每次隨機選；空白 = 全部。auto = 自動：簡單只躲廁所或 VIP 角落，中等、困難全部")]
    public string catSpots = "auto";
    [Tooltip("躲好後就待著不動（不會在附近亂跑）")]
    public bool catsStayStill = true;
    [Tooltip("玩家靠太近或火燒過來時，貓咪會跑到別的藏身處")]
    public bool catsRelocate = false;

    [Header("操作手感")]
    [Tooltip("拿盤子 / 放進綠框的距離與綠框判定範圍倍率（-1 = 自動：簡單 1.6、中等 1.3、困難 1）")]
    public float handReach = -1f;

    [Header("體力")]
    [Tooltip("按 Shift 疾走不消耗體力、不會疲勞（-1 = 自動：只有簡單；0 = 會消耗；1 = 不消耗）")]
    public int unlimitedStamina = -1;

    [Header("蟑螂")]
    [Tooltip("蟑螂大小倍率（-1 = 自動：簡單 1、中等 1.8、困難 3）")]
    public float roachScale = -1f;
    [Tooltip("蟑螂速度倍率，大於 1 時一開始就在廚房裡亂竄、會衝向玩家（-1 = 自動：簡單 1、中等 1.4、困難 2）")]
    public float roachSpeedScale = -1f;
    [Tooltip("失火後蟑螂會跑出廚房、到餐廳其他區域亂竄；營業中一律只待在廚房（-1 = 自動：只有困難；0 = 不會；1 = 會）")]
    public int roachRoamAnywhere = -1;

    /// <summary>
    /// Fill the "-1 = automatic" fields with this mode's defaults. Needed because a scene saved before
    /// these fields existed loads them with the field initialiser, which would be the easy value for hard.
    /// </summary>
    public void ResolveAuto(Difficulty mode)
    {
        if (handReach <= 0f) handReach = mode == Difficulty.Hard ? 1f : mode == Difficulty.Medium ? 1.3f : 1.6f;
        if (roachScale <= 0f) roachScale = mode == Difficulty.Hard ? 3f : mode == Difficulty.Medium ? 1.8f : 1f;
        if (roachSpeedScale <= 0f) roachSpeedScale = mode == Difficulty.Hard ? 2f : mode == Difficulty.Medium ? 1.4f : 1f;
        if (roachRoamAnywhere < 0) roachRoamAnywhere = mode == Difficulty.Hard ? 1 : 0;
        if (catSpots == "auto") catSpots = mode == Difficulty.Easy ? "HideSpot_Bathroom,HideSpot_VIPCorner" : "";
        if (unlimitedStamina < 0) unlimitedStamina = mode == Difficulty.Easy ? 1 : 0;
        if (hintedCats < 0) hintedCats = mode == Difficulty.Hard ? 0 : mode == Difficulty.Medium ? 1 : 99;
    }

    public static DifficultySettings DefaultEasy() => new DifficultySettings();

    /// <summary>Between easy and hard: a guide line and the map point at one cat (hintedCats), the step list, the map open.</summary>
    public static DifficultySettings DefaultMedium() => new DifficultySettings
    {
        guideLine = true, guideToCats = false,
        mapOpenOnEnter = true, mapShowsCats = false,
        fullChecklist = true,
        timeLimit = 220f, catsToRescue = 2,
        maxBurning = 4, spreadDelayScale = 1.0f, smokeSinkScale = 0.8f, smokeFillScale = 1.0f,
        gasMatters = true,
        meowInterval = new Vector2(3f, 6f), catsStayStill = false, catsRelocate = false,
    };

    public static DifficultySettings DefaultHard() => new DifficultySettings
    {
        guideLine = false, guideToCats = false,
        mapOpenOnEnter = false, mapShowsCats = false,
        fullChecklist = false,
        timeLimit = 150f, catsToRescue = 2,
        maxBurning = 5, spreadDelayScale = 0.6f, smokeSinkScale = 0.35f, smokeFillScale = 1.5f,
        gasMatters = true,
        meowInterval = new Vector2(6f, 12f), catsStayStill = false, catsRelocate = true,
    };
}
