# VR Team12：餐廳火災逃生與尋找走失貓咪

Unity 訓練情境專案（VR 課程 team12 小組作品）。玩家扮演餐廳員工，在餐廳發生火災時，協助疏散、滅火，並找到躲起來的走失貓咪，帶牠離開現場。

目前為**桌面鍵盤／滑鼠測試版**，之後再移植到 VR 裝置。

## 環境需求

| 項目 | 版本／設定 |
| --- | --- |
| Unity | **2023.2.22f1**（請用同一版本，避免專案升級造成大量檔案變動） |
| 渲染管線 | Built-in Render Pipeline |
| 輸入系統 | 舊版 Input Manager |
| 作業系統 | Windows（開發環境） |

## 如何開啟專案

1. 安裝 [Git](https://git-scm.com/) 與 [GitHub Desktop](https://desktop.github.com/)。
2. 在 GitHub Desktop 選 **File → Clone repository**，複製本倉庫。
3. 開啟 Unity Hub，選 **Add → Add project from disk**，指向複製下來的資料夾。
4. 確認使用 Unity **2023.2.22f1** 開啟。
5. 第一次開啟會重新匯入全部素材（`Library` 資料夾不在版本控制內），需要等一段時間。
6. 開啟場景 `Assets/group.unity`，按 Play 即可測試。

## 操作方式（桌面測試版）

| 按鍵 | 功能 |
| --- | --- |
| W / A / S / D | 移動 |
| Space | 跳躍 |
| E | 撿起物品／互動（找到貓咪） |
| Q | 放下手上的物品 |
| 滑鼠左鍵 | 使用手上的物品（滅火器：按住噴射） |
| 滑鼠右鍵 | 使用物品（次要動作） |

## 遊戲流程

1. 遊戲開始後，餐廳先維持正常營業，約 15 秒後**起火**（延遲可在 `FireManager` 調整）。
2. 火勢會沿著預先設定的起火點（FireNode）逐步蔓延，並產生火焰、煙霧與閃爍光源。
3. 店內 NPC 在起火後會開始疏散並離開場景。
4. 貓咪會在起火後躲到其中一個藏身處，玩家靠近後按 **E** 找到牠。
5. 找到貓咪後，抱著牠走到出口（門口的 ExitPoint）即**過關**。
6. 以下情況會**失敗**：
   - 起火後超過 150 秒仍未離開。
   - 累計待在高熱區域超過 3 秒。
7. 場景內有滅火器可撿起，按住滑鼠左鍵對著火點噴射即可撲滅附近燃燒中的起火點。

## 專案結構

```
Assets/
├─ group.unity                 主場景
├─ PlayerMovement.cs           玩家移動
├─ _Team12/
│  ├─ Scripts/                 本組撰寫的遊戲腳本
│  ├─ Editor/                  場景自動設定工具
│  └─ Materials/               火焰、滅火器等材質
├─ EEJANAI_Team/               機器人 NPC 素材
├─ kitchen_creation_kit/       廚房素材
├─ TMI - Kitchen/              廚房道具（烤箱等）
├─ Realistic Cat Demo/         貓咪模型
├─ LeartesStudios/             餐廳場景素材
└─ msVFX_Free Smoke Effects Pack/  煙霧特效
```

### 主要腳本（`Assets/_Team12/Scripts`）

| 腳本 | 說明 |
| --- | --- |
| `GameManager.cs` | 管理遊戲狀態、倒數計時、熱度與勝負判斷；設定目標幀率 |
| `FireManager.cs` / `FireNode.cs` | 起火點節點圖與火勢蔓延邏輯 |
| `FireVisualEffect.cs` | 火焰、煙霧與閃爍光源；僅在玩家附近啟用光源以節省效能 |
| `FireExtinguisher.cs` | 滅火器，按住左鍵朝前方錐形範圍內的起火點滅火 |
| `CatAI.cs` | 貓咪起火後躲藏；玩家按 E 找到後視為帶在身上 |
| `NPCEvacuate.cs` | NPC 起火後疏散 |
| `InteractionController.cs` | 處理 E / Q / 左鍵 / 右鍵互動 |
| `HoldableItem.cs`、`IInteractable.cs` | 可手持物品與可互動物件的介面 |
| `GameUI.cs` | 畫面上的提示與狀態顯示 |

### 場景快速設定工具

選單 **Tools → Team12 → Setup Fire Scenario (current scene)** 會依照物件名稱，自動在目前場景建立火災情境所需的起火點、貓咪藏身處、NPC、滅火器、出口、管理器與 HUD。可重複執行。

## 效能設計

- 火焰使用 Shuriken 粒子系統加 Additive 材質，粒子數量控制得很低。
- 閃爍光源不投射陰影，且只在玩家靠近時啟用。
- 遊戲啟動時關閉垂直同步並固定目標幀率（預設 60，可在 `GameManager` 的 Inspector 調整）。
- 玩家的 Rigidbody 啟用 Interpolate，讓移動畫面更平順。

## 團隊協作規範

1. **開始工作前先 Fetch／Pull，做完立刻 Commit 並 Push。**
2. **不要兩個人同時修改 `group.unity`。** 場景檔很容易合併衝突，修改前請先在群組說一聲，或改在各自的 Prefab／獨立場景裡做。
3. Commit 訊息請寫清楚做了什麼，例如「新增廚房起火點」。
4. 不要提交 `Library`、`Logs`、`UserSettings`、`Temp` 等自動產生的資料夾（已寫在 `.gitignore`）。
5. 新增大型素材前先確認大小；單一檔案超過 100 MB 無法推送到 GitHub。
6. 不要隨意升級 Unity 版本或更動 `Packages/manifest.json`，需要時先跟組員討論。
7. 每次 Push 後，GitHub Actions 會自動新增一筆「docs: record team upload」提交，記錄上傳者與修改檔案（說明見 [docs/team-activity/GUIDE.md](docs/team-activity/GUIDE.md)）。因此下次開始工作前一定要先 Pull，不要使用強制推送。

## 已知事項

- 目前為桌面測試版，VR 輸入（手把、抓取）尚未實作。
- 場景中有一個既有物件使用負縮放的 BoxCollider，Console 會出現相關警告，不影響遊戲。

## 組員

| 姓名 | 負責項目 |
| --- | --- |
| （請填寫） | （請填寫） |

## 素材授權

本專案使用的第三方素材（Toon Shader、EEJANAI_Team、kitchen_creation_kit、TMI - Kitchen、Realistic Cat Demo、LeartesStudios、msVFX Free Smoke Effects Pack）版權屬於各自作者，僅供課程學習使用，請勿用於商業用途或另行散布。

<!-- team-activity:start -->
## 自動組員更新紀錄

最近上傳者：ccalice07；時間：2026-11-26 14:22:53 +08:00。

[每次上傳的帳號、時間、提交與檔案差異](docs/team-activity/README.md)

| 時間（Asia/Taipei） | 上傳帳號 | 變更摘要 |
|---|---|---|
| 2026-11-26 14:22:53 +08:00 | ccalice07 | [ci: add automatic team upload records；docs: record team upload 45132983501；Merge pull request #2 from MING10891113/ci/team-upload-records](docs/team-activity/pushes/45767791985.md) |
| 2026-11-23 15:41:51 +08:00 | ccalice07 | [ci: add automatic team upload records](docs/team-activity/pushes/45132983501.md) |
<!-- team-activity:end -->
