# Team12 Unity 專案備忘（給 Claude）

餐廳火災應變訓練 + 找回走失的貓咪。Unity 2023.2.22f1，Built-in Render Pipeline，舊版 Input Manager，桌機鍵盤滑鼠展示。

## 必須同步的地方
改了玩法（流程步驟、按鍵、過關/失敗條件、時間、工作內容）時，以下四處要一起更新，並在回覆中告訴使用者改了哪些：
1. `Assets/_Team12/Editor/Team12BriefingRoomBuilder.cs`：準備室看板（任務簡報、遊戲流程、操作按鍵、注意事項）與 `Link()` 裡的 H 操作說明
2. `Assets/_Team12/Scripts/GameManager.cs` 的 `UpdateObjective()`（畫面左上角目標）與 `GameUI.cs` 的檢查清單
3. `README.md` 的操作方式與遊戲流程
4. 數字（秒數、工作數、燃燒點數、愛心數）用 `{shift}` `{fire}` `{tasks}` `{bigfire}` `{lives}` 代號，分難度的用 `{fire_easy}` `{fire_medium}` `{fire_hard}` `{cats_easy}` `{cats_medium}` `{cats_hard}`、目前難度 `{mode}`（`RuleText.cs` 會在遊戲開始時代入 GameManager 的值），不要寫死

看板文字改了以後，使用者要在 Unity 重跑 Tools → Team12 → Build Briefing Room 才會更新。

## 場景工具（Tools → Team12）
- Setup Fire Scenario：火災情境（起火點、貓、NPC、警報、瓦斯、HUD…）
- Build Briefing Room：開場準備室（看板、北牆前一排三個難度按鈕 DifficultyButton＝簡單／中等／困難，對著按 E 直接開始；北牆是完整的牆、沒有門；進入餐廳的位置 RestaurantSpawn）
- 難度的數值在 GameManager 的 Easy / Medium / Hard（`DifficultySettings`；enum 值 Easy=0、Hard=1、Medium=2，不要改順序），選了難度才套用到限時、火勢、濃煙、貓咪
- Decorate Restaurant (Phase 1)：牆面/地板材質、天花板、燈具、壁畫、鏡子、雕像、盆栽、廚房設備（沿牆排，牆角兩面牆的位置重疊時只放一個）、倉庫（貨架、紙箱、塑膠箱）、廁所（洗手台、馬桶隔間、烘手機）、VIP 沙發區、香檳塔、靠牆高級擺設（貓雕像模型的臉不在 +Z，轉向時要加 `CatStatueFaceYaw`；書架只放書，不放盆栽；`Team12DecorRooms.cs`；使用者不要方向指示牌，別再加，會避開貓的躲藏點、起火點、出口）；Remove Restaurant Decoration 可還原
- Fix Walls And Furniture Clipping：補牆角縫隙、剪掉門口多出來的牆、把穿過另一面牆凸出幾公分的牆角剪平、把穿進牆的桌椅（連同座位上的客人、桌上的盤子）推出來、補地板和牆之間的空隙（FloorFill），並自動重跑裝潢；可重複執行
- 防火裝衣架（`FireSuitPickup`）：場景裡沒有就在遊戲開始時自動放在火災警報旁；大門的兩扇門（`DoorLeaf_L/R`，裝潢工具產生）在過關時由 GameManager 推開
- 營業中陪玩家的貓（`CompanionCat`）在遊戲開始時由 GameManager 複製準備室的 DisplayCat（有骨架與走路／跑步／坐下動畫；救援用的 cat_5 是不會動的靜態模型，所以 `CatAI` 在 Start 也會複製一份 DisplayCat 當身體、對齊原模型大小位置、換回原本的毛色貼圖、藏起原模型，碰撞體和腳本留在原物件上；救出後在出口附近走動）並縮成救援貓的大小（拿掉腳本與碰撞體），叫聲在 `Resources/CatMeows/`，毛色用 `Resources/CompanionCat/CoatBaseColor.jpg`（組員家藍灰色英短的毛色，版面同 cat_5_Atlas_4K_Base_color，只套在陪伴貓的材質複本上）；廚房起火點離放盤子的工作區太近時會在遊戲開始時往外推（`fireClearFromTaskZone`）
- Restyle Plates (nicer plates + food)：把餐點和空盤換成白瓷盤（深藍盤緣），餐點盤上放可頌和果醬，空盤上有刀叉和麵包屑；Setup Fire Scenario 產生的盤子也是這樣
- Apply NPC Skins（`Team12NpcSkinner.cs`）：把 NPC 的紅色假人換成 `Assets/_Team12/Characters/` 的 Mixamo 人物（廚師 Ch13 煮飯；客人 Remy 吃飯坐、Ch03 喝水坐（桌上有餐點和筆電；站著的話腿會穿進卡座，沒有空間站）、Ch22 吃飯坐、Ch33 吃飯坐、Ch06 喝水坐），NPC 本身的腳本與位置不動，身體換成同高度的 `Skin_…` 子物件（Humanoid Animator、不用 root motion）；頭髮用各自的 `_HairCutout.mat`，睫毛片用 `NPC_Hidden.mat` 藏起來，身體和衣服用資料夾裡同名的 `.mat`（貼圖從 FBX 抽出放在 `Textures/`，FBX 內嵌的貼圖在 Unity 會變全白）；道具（`Team12NpcProps.cs`）：廚師左手平底鍋（煮飯動畫是左手握拳翻鍋）、吃飯的左手碗、右手湯匙、桌上一盤餐點，喝水的右手杯子（動畫是右手喝），每位客人桌上一杯水（`WaterGlass`），都掛在手的骨頭下跟著動畫動，位置從 T-pose 的手指骨算；沒人坐的空桌每張擺兩份未使用的餐具（`Team12TableSettings.cs`：白瓷盤、餐巾＋叉子、刀子、空水杯；放在有卡座的兩側，沒有卡座就放長邊；桌上已有東西的位置會往旁邊挪或略過）；桌上的東西放在 `Team12_FireScenario/NPCTableProps`，每次重跑會重建；客人開始逃生時 `NpcHandProps` 把手上的東西藏起來；坐姿 `SitPose` 會往後找座位的前緣和椅背（卡座離桌子遠近不同），屁股坐在坐墊上（髖關節高一個大腿厚度），腳踩地板、腳掌放平；坐著的客人會移到卡座中間，並依桌高放大（身高約桌高 2.3 倍，最多 1.5 倍）；廚師的鍋子有 `HeldLevel`：手腕拉直、鍋子保持水平；Setup Fire Scenario 跑完也會自動套用
- 客人共 14 位（`Team12NpcSkinner.cs` 的 Roles，NPC_Customer_1～14，Ch03／Ch06／Ch22／Ch33／Remy 重複使用、換吃飯或喝水）；要加人就在 Roles 加一行，再請使用者跑 Tools → Team12 → Fill Dining Booths（只補缺的客人，不動其他東西）；重複的人用 Role 最後的 look（1／2）換衣服顏色：材質和貼圖在 `Characters/<模型>/Variants/<材質>_V1/_V2`（只改衣服的色相，不動皮膚頭髮），Tools → Team12 → Recolor Repeated Diners 只換場景裡現有客人的材質
- 客人逃生（`NPCEvacuate`）：先找座位旁可以站的空位（優先沿卡座往兩側，檢查碰撞體和沒有碰撞體的家具外框）再走 NavMesh；`EvacNavMesh` 會把沒有碰撞體的矮家具（桌面、椅子）標成不可走，高的（門框、書架）不算，以免擋住門口；路線只到一半時不會穿牆直走到出口
- Rehang Wall Art (paintings + cat posters, no repeats)（`Team12WallArt.cs`）：只重新掛牆上的畫，其他裝潢和手動加的東西不動；6 張貓咪海報＋名畫（`Textures/Paintings/`，`Tools/fetch_paintings.py` 從 The Met Open Access 下載的 CC0 名畫，金框、畫燈、名牌），每張只掛一次，用餐區／VIP 優先掛名畫；會避開牆前面所有東西（看 Renderer 外框）。Decorate Restaurant 也用同一套。Add 2 Paintings Where Scene View Looks（Scene 視窗中間對準的牆左右各加一幅 1.5 倍大畫，名稱 `Painting_Aimed_n`）與 Add Paintings Beside Counter Bookshelf（`Painting_Counter_L/R`）只會加畫；這兩種畫使用者可能手動調過位置大小，Rehang Wall Art 會保留它們、不重複掛同一幅。⚠️ 場景裡有組員手動加的擺設（AddEquipment），不要重跑 Decorate Restaurant／Fix Walls，只改畫就用 Rehang Wall Art
- Move Serving Counter Beside Stove：把出餐台（連同餐點、收空盤綠圈）從廚房門口移到爐子旁的空地，並自動重跑裝潢
- 素材：Poly Haven（CC0）用 `Tools/polyhaven_fetch.py` 下載轉檔到 `Assets/_Team12/PolyHaven/`；新增素材時改腳本裡的清單再重跑
- 裝潢後玩家攝影機是 Deferred 渲染，霧由 `DeferredFog`（影像效果）畫出；新增燈光不用擔心數量，但要關陰影
- 裝潢物件不要加碰撞體（客人找路的 NavMesh 主要看碰撞體，矮的無碰撞體家具另外標成不可走），要擋玩家的大型物件（書架、盆栽、廚房設備）只加一個世界軸向的 BoxCollider「Blocker」；天花板等會擋住地圖拍照的東西放在有 `HideFromMiniMap` 的物件底下

## 語言（中文 / English）
- `Loc.T("中文", "English")`：程式裡會顯示在畫面上的文字都要這樣寫兩種語言，英文用簡單的英文
- 一次建好的文字（看板、標籤）用 `RuleText.Bind(text, 中文, 英文)`，切換語言時自動更新；數字代號照常可用
- L 鍵或 Esc 選單切換，會存在 PlayerPrefs

## 測試
- Unity 編輯器裡（`#if UNITY_EDITOR`，正式遊戲沒有）進餐廳後：F9 立刻起火、F10 直接失敗（看結算畫面）

## 工作方式
- 雲端沒有 Unity：改程式後用 dotnet 編譯檢查，再請使用者 Pull、在 Unity 執行選單工具、存場景、Play 測試並截圖。
- 場景物件盡量用 Editor 選單工具產生（可重複執行、保留手動調整的位置），不要手改 `group.unity`，除非只是改數值。
- 新增 .cs 要一起提交 .meta（fileFormatVersion 2 + 隨機 guid）。
- 只有一個主場景 `Assets/group.unity`，同一時間只能一個人改。
