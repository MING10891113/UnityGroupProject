# VR Team12：餐廳火災逃生與尋找走失貓咪

**Find the Grumpy Cat in the Restaurant Fire**

Unity 訓練情境專案（VR 課程 team12 小組作品）。玩家扮演餐廳員工，先完成營業工作，餐廳起火後依序做出正確的應變動作：關瓦斯、按警報、初期滅火、疏散客人，最後找到躲起來的貓咪（簡單 1 隻，中等、困難 2 隻），帶牠們離開現場。

目前為**桌面鍵盤／滑鼠測試版**，之後再移植到 VR 裝置。畫面文字**預設英文**，按 L 或 Esc 選單可切換中文／英文（切換後會記住，下次開啟沿用）；有簡單／中等／困難三種難度。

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
| E | 撿起物品／互動（抱起貓咪、按火災警報、關瓦斯、拿防火裝）；拿著盤子時準星對準桌上的綠框按 E 放進去；一切完成後在大門按 E 開門逃生 |
| Q | 直接放下手上的物品（會掉下去）／把貓咪放下 |
| Left Shift（按住） | 疾走：移動速度 1.7 倍，消耗體力（左下角體力條）；體力用完會「疲勞」，移動速度比正常慢 50%，體力回到六成才恢復 |
| C（切換） | 按一下蹲下、再按一下站起來：在濃煙下方前進，移動速度減半；頭上有東西（例如在桌子底下）時站不起來；蹲著按 Shift 會站起來疾走 |
| B | 打開／關上背包（準備室裡不能用） |
| 1（背包打開時） | 穿上／脫下防火裝（約 1.5 秒，期間走得很慢）；穿著時被火燒到不會少一顆心。防火裝一開始不在背包裡，要先到櫃檯區火災警報旁的衣架按 E 拿 |
| M | 開關隨身地圖：顯示目前位置與面向、各區域名稱；簡單、中等模式會畫出和地上一樣的綠色路線（進入餐廳後才能用） |
| H | 開關操作說明（遊戲中隨時可看） |
| R | 過關或失敗後重新開始（也可以點結算畫面的按鈕：重來（同難度）、重新選難度、退出遊戲） |
| Esc | 暫停遊戲並打開選單：繼續、重來（同難度，直接回餐廳）、重新選難度（回準備室）、切換語言（按鈕顯示另一種語言：English／Chinese）、退出遊戲 |
| L | 切換語言：English / 中文（預設英文；切換後會記住，下次開也一樣） |
| 滑鼠左鍵 | 使用手上的物品（滅火器：按住噴射） |
| 滑鼠右鍵 | 使用物品（次要動作） |
| 滑鼠左／右鍵（抱貓時） | 貓咪掙扎時按住左鍵或右鍵，把平衡條拉回中間；指標碰到兩端貓咪會掙脫 |

> 測試用（只在 Unity 編輯器裡有效）：進餐廳後按 **F9** 立刻起火、**F10** 直接失敗。

## 遊戲流程

0. **開場準備室**：按 Play 後先出現在「訓練準備室」。牆上有任務簡報、遊戲流程、操作按鍵、注意事項四塊看板，看完後對著北牆前三個難度按鈕其中一個（綠＝簡單、黃＝中等、紅＝困難）按 E，就用那個難度直接開始，畫面淡出後進入餐廳。進入餐廳時站在櫃檯，面向吧台（執行裝潢工具後；沒有吧台時面向用餐區）。每個按鈕上方只有一塊小牌子寫難度名稱（簡單／中等／困難，英文 EASY／MEDIUM／HARD），牌子上方的牆上寫著「▼ 選擇難度，對著按鈕按 E 開始 ▼」；各難度要救幾隻貓、限時幾秒寫在任務簡報看板，差別寫在遊戲流程看板。北牆上方是海報風格的標題（金色立體字「餐廳火災應變訓練／Restaurant Fire Drill」，下面兩行「Find the Grumpy Cat / in the Restaurant Fire」）。
1. **營業階段**：店長的貓咪會陪著玩家，待在前方視野的左邊或右邊（不用低頭就看得到），每隔幾秒在這個範圍內換個位置，停下來時會坐著看你，不時發出可愛的喵叫聲，叫聲取自組員錄的家貓影片、已去除人聲）；火警一響牠會被嚇跑。把廚房出餐台的餐點送到用餐區、把 VIP 區的空盤收回廚房（地上有綠色標記，按 E 拿起；拿著盤子時目標桌上會出現綠框，準星對準綠框（或把盤子拿到綠框正上方）按 **E** 就會把盤子穩穩放進框內；按 Q 是直接放手，會掉下去（可能掉到地上）。放進框內才算完成，放下與掉落時有瓷器碰撞聲）。完成兩項工作，或營業 180 秒後**起火**。
   - **難度差別**（數值可在 GameManager 的 Easy / Medium / Hard 欄位調整）：

     | 項目 | 簡單 | 中等 | 困難 |
     | --- | --- | --- | --- |
     | 地面路線引導 | 一直顯示，也會指向貓咪 | 顯示，只指向其中 1 隻貓（隨機），另一隻要聽叫聲找 | 不顯示 |
     | 地圖（M） | 一進餐廳就開著，標出貓咪位置 | 一進餐廳就開著，只標出其中 1 隻貓（隨機） | 預設關閉，不標貓 |
     | 左上角任務清單 | 完整步驟 | 完整步驟 | 失火後只顯示「失火了！」 |
     | 火災限時 | 300 秒 | 220 秒 | 150 秒 |
     | 火勢蔓延 | 慢，最多燒 3 個點 | 一般，最多燒 4 個點 | 快，可燒 5 個點 |
     | 濃煙下降 | 慢（1.5 倍時間） | 稍快（0.8 倍時間） | 快（0.35 倍時間） |
     | 濃煙條累積 | 慢（0.6 倍） | 一般（1 倍） | 快（1.5 倍） |
     | 貓咪 | 一直叫、躲好不動 | 每 3～6 秒叫一次，不會換藏身處 | 偶爾才叫，玩家靠太近（最多 2 次）或火燒過來時會跑到別的藏身處 |
     | 需要救的貓 | 1 隻 | 2 隻 | 2 隻 |
     | 關瓦斯 | 只是打勾項目 | 沒關的話火勢變大 | 沒關的話火勢變大（蔓延更快、火焰和危險範圍變大、可多燒 2 個點） |
     | 拿／放盤子 | 範圍較大（1.6 倍距離，綠框判定也比較寬） | 稍大（1.3 倍） | 一般範圍 |
     | 蟑螂 | 一般大小，平常會躲玩家 | 比較大（1.8 倍）、速度 1.4 倍，在廚房亂竄 | 超大隻（3 倍）、速度 2 倍，一開始就在廚房裡亂竄、玩家靠近時會衝過來；營業中只待在廚房，失火後才會從廚房跑到用餐區、走道等其他區域（沿著可走的路，不穿牆） |

   - **地面路線引導**（簡單、中等模式；中等只指向其中 1 隻貓）：地上有一條發光、箭頭往前流動的線，沿著可走的路從腳下連到下一個目標，目標處有光柱。營業時指向要拿的餐點／空盤，拿著時指向要放的桌子；失火後依序指向瓦斯開關 → 警報器 → 防火裝（還沒拿時） → 還沒救的貓咪（簡單：全部；中等：隨機 1 隻，另一隻要自己聽叫聲找） → 大門。隨身地圖（M）上也會畫出同一條綠色路線。
2. **起火**：火勢沿起火點（FireNode）蔓延（廚房起火點在遊戲開始時會自動移到離出餐台至少 4 公尺的地方，放完盤子不會一起火就被燒到），天花板下的白色濃煙會逐漸往下降（好幾層有厚度的煙，下緣有翻滾的煙團，跳起來或從旁邊看都不是一片平面）。用餐中的客人在座位上驚慌，廚師在廚房檯面前停下手邊工作。
3. **應變步驟**（畫面左上角有檢查清單：1 關瓦斯 → 2 按警報 → 3 救貓 → 4 大家都出去後開大門；現在要做的那一步是黃色 ▶，做完變綠色 ✔）：
   - 先到廚房關閉**瓦斯總開關**（E）：簡單模式只是打勾項目；中等、困難模式沒關的話火勢會變大。
   - 再到櫃檯按下**火災警報**（E）：警報響起，客人和員工會自己走向大門（玩家不用帶，清單上只顯示還剩幾人）。警報旁的衣架有**防火裝**，按 E 拿進背包，B → 1 穿上（可選）。
   - 火還小時可以用**滅火器**撲滅；燃燒點達 3 個時，畫面會提示放棄滅火、立即疏散。
4. **找貓**：貓咪（簡單 1 隻、中等 2 隻、困難 2 隻）起火後各自躲到不同的藏身處，受驚後會不時發出凶猛的嘶吼（3D 音效，越近越大聲）並在附近亂跑，可以跟著叫聲找（每次起火隨機選藏身處：簡單模式只會在廁所或 VIP 角落；中等、困難在廁所、VIP 角落、倉庫、用餐區座位角落四處裡挑，兩隻各躲一處。要改，改 GameManager → Easy／Medium／Hard → Cat Spots；簡單模式路線和地圖指出全部的貓，中等只指出隨機 1 隻，困難都不指）。按 E 抱起，畫面中會看到雙手抱著貓（蹲下時會改成把貓橫抱在懷裡，站起來再變回直的）；一次只能抱一隻（抱貓時雙手會放下其他物品），走到大門就算救出一隻。畫面右上角會顯示「未找到的貓咪」數量，要在時限內把全部貓咪救出。抱著時貓咪會時而看著玩家、時而撇頭、時而委屈地叫，偶爾會掙扎：畫面中間出現平衡條，按住滑鼠左鍵或右鍵把指標拉回中間；指標碰到兩端貓咪會掙脫跑掉，要再抱起來。
5. **過關**：貓咪全部救出、客人全部離開，然後玩家走到大門按 **E 開門**出去（門會往外推開，救出的貓咪會跟著跑出門外）。
6. **生命（起火後才有）**：畫面右上角有 3 顆心，以下情況各少一顆，少一顆後 2 秒內不會再受傷（畫面閃紅、被推開）：
   - 碰到火（進入燃燒點的危險範圍）；穿著**防火裝**（櫃檯區拿）就不會扣。
   - 左下角「濃煙」條累積滿了：站著時頭部在濃煙裡會上升，扣心後歸零；蹲下就不會吸入濃煙。濃煙條過一半（橘線）會嗆到，移動速度變慢（0.6 倍），降回一半以下就恢復。
   - 被逃跑中的客人或員工迎面撞到（不要擋在走道和門口）。
   - 碰到廚房的蟑螂：起火後蟑螂會在廚房地上到處亂竄；困難模式的蟑螂超大隻，一開始就在廚房裡亂竄、會衝向玩家，失火後會從廚房跑到餐廳各處。營業中所有蟑螂都只待在廚房。
7. **失敗**：
   - 起火後超過限時（簡單 300 秒、中等 220 秒、困難 150 秒）還沒救出全部貓咪（或還沒完成其他條件）。
   - 3 顆心都用完。
## 專案結構

```
Assets/
├─ group.unity                 主場景
├─ PlayerMovement.cs           玩家移動
├─ _Team12/                    本組自己的東西
│  ├─ Scripts/                 遊戲腳本
│  ├─ Editor/                  場景自動設定工具（Tools → Team12 選單）
│  ├─ Characters/              NPC 的 Mixamo 人物（模型、貼圖、材質）
│  ├─ PolyHaven/               Poly Haven 模型與牆面地板貼圖（CC0）
│  ├─ Resources/               貓叫聲（CatMeows）、陪伴貓毛色（CompanionCat）、腳步聲（Footsteps）
│  ├─ Textures/                貓咪海報、裝潢用貼圖
│  ├─ Materials/、Meshes/      工具產生的材質與模型
│  └─ Shaders/                 牆面地板用的 WorldTriplanar、濃煙用的霧
├─ EEJANAI_Team/               料理動作與 Unity Toon Shader
├─ kitchen_creation_kit/       廚房素材
├─ TMI - Kitchen/              廚房道具（烤箱、盤子、杯子等）
├─ Realistic Cat Demo/         貓咪模型與動作
├─ LeartesStudios/             咖啡店室內場景素材
└─ msVFX_Free Smoke Effects Pack/  煙霧特效
Tools/                         產生素材用的 Python 腳本（Poly Haven 下載、海報、貼圖）
```

### 主要腳本（`Assets/_Team12/Scripts`）

| 腳本 | 說明 |
| --- | --- |
| `GameManager.cs` | 營業／起火兩個階段、倒數計時、3 顆心（火、濃煙、被人撞、蟑螂）、過關條件；遊戲開始時幫玩家加上體力與背包；設定目標幀率 |
| `DifficultySettings.cs` | 簡單／中等／困難的所有差別（路線、地圖、清單、限時、火勢、濃煙、貓咪、瓦斯；Hinted Cats＝路線和地圖提示幾隻貓） |
| `Loc.cs` | 語言切換（預設英文，未選過時用英文；選過會記住中文／English），`Loc.T("中文", "English")`；舊場景中文標籤的英文對照（`LegacyText`）與英文模板的「中文」修正（`EnglishText`） |
| `GameMenu.cs` | Esc 暫停選單、結算畫面按鈕、L 切換語言（選單語言按鈕在英文模式顯示 Chinese、中文模式顯示 English） |
| `DifficultyButton.cs` | 準備室北牆前的三個難度按鈕：對著按 E 直接開始 |
| `GroundGuide.cs` | 地面發光路線：沿可走的路從玩家連到下一個目標（失火後：瓦斯 → 警報 → 防火裝 → 貓 → 大門） |
| `PlayerStamina.cs` | 按住 Shift 疾走與體力值；體力用完移動速度減半 |
| `PlayerFootsteps.cs` | 玩家腳步聲：走路一步一聲，按 Shift 疾走時步伐快、比較大聲，蹲著走很小聲；依地板材質換木頭／磁磚石頭／地毯的聲音（`Resources/Footsteps/`） |
| `PlayerBackpack.cs` | B 背包，按 1 穿脫防火裝（穿著時火燒不扣心；要先拿到防火裝） |
| `FireSuitPickup.cs` | 櫃檯區火災警報旁的防火裝衣架（場景裡沒有時遊戲開始會自動放一個），按 E 拿進背包 |
| `FireManager.cs` / `FireNode.cs` | 起火點節點圖與火勢蔓延；可關閉蔓延、限制同時燃燒數量 |
| `FireVisualEffect.cs` | 火焰、煙霧與閃爍光源；僅在玩家附近啟用光源以節省效能 |
| `FireExtinguisher.cs` | 滅火器，按住左鍵朝前方錐形範圍內的起火點滅火 |
| `CatAI.cs` | 貓咪營業時在附近走動，起火後各自躲到不同藏身處，會發出凶猛的嘶吼（程式產生；Panic Clips 欄位可換成自己的音檔）；簡單模式躲好不動，困難模式會在附近亂跑，玩家靠太近或火燒過來時換藏身處；抱起時畫面中顯示雙手抱貓；藏身、放下、救出時會避開桌面與門框等模型；遊戲開始時換上準備室有骨架的貓當身體（保留原本毛色），走路、跑步、坐下都有動畫，救出後會在出口附近走動 |
| `NPCEvacuate.cs` | 客人起火後原地驚慌，按下警報後先從卡座側邊走出座位，再沿疏散路線走到出口（不穿過桌椅和牆） |
| `PanicMotion.cs` | 用程式做的驚慌動作：張望、發抖、雙手舉起、走路擺動（不需要動畫檔） |
| `FireAlarm.cs` / `GasValve.cs` | 火災警報器（程式產生警報聲、紅燈閃爍）／瓦斯總開關 |
| `TaskDropZone.cs` | 營業工作：拿著盤子時在桌面顯示綠框，準星對準綠框按 E（或 Q）會把盤子放進框內，沒對準時按 Q 就照常掉落；放進框內才算完成 |
| `PorcelainSound.cs` | 盤子放上桌的「叮」聲與掉到地上的瓷器碰撞聲（程式產生，不需要音效檔） |
| `SmokeLayer.cs` | 下降的濃煙層與霧效（跟眼睛差不多高的那幾層會變淡，從側面看才不會變成一條條橫線） |
| `EvacNavMesh.cs` | 遊戲開始時自動建立可行走地圖，讓客人繞過牆壁和桌椅（沒有碰撞體的桌面、椅子也算障礙）走到出口（不需手動烘焙） |
| `PlayerCrouch.cs` | 按 C 切換蹲下／站起（頭上有東西時站不起來） |
| `CompanionCat.cs` | 營業中待在玩家前方視野左右兩側、會隨機換位置的貓咪（複製準備室有骨架動畫的貓、縮成一般大小，會走路、跑步、坐下並播放對應動作、喵喵叫，火警響了嚇跑）；叫聲在 `Resources/CatMeows/`；毛色換成組員家的藍灰色英國短毛貓（`Resources/CompanionCat/CoatBaseColor.jpg`，GameManager 的 Companion Coat Tint 可再微調顏色） |
| `Cockroach.cs` | 廚房蟑螂：平常會躲玩家，起火後在廚房地上亂竄，碰到玩家少一顆心；困難模式超大隻、一開始就在廚房亂竄並衝向玩家；營業中只待在廚房，困難模式失火後才跑出廚房到處亂竄 |
| `SitPose.cs` | 讓客人坐在座位上（程式調整下半身），上半身繼續吃東西、喝飲料 |
| `HeldItemArms.cs` | 手上拿東西（盤子、滅火器）時畫出兩隻手臂托著（抱貓的手臂在 CatAI 裡） |
| `MiniMap.cs` | 隨身地圖：區域名稱、目前位置與面向、出口、警報器、瓦斯開關、滅火器、起火點、到下一個目標的綠色路線（跟地面路線同一條） |
| `InteractionController.cs` | 處理 E / Q / 左鍵 / 右鍵互動，以及抱貓 |
| `HoldableItem.cs`、`IInteractable.cs` | 可手持物品與可互動物件的介面 |
| `GameUI.cs` | 畫面上的提示（顯示在畫面中間、準星上方）與狀態顯示、左上角失火步驟清單（現在這一步黃色 ▶、做完綠色 ✔）、H 操作說明（會配合畫面大小、字放不下時自動縮小、打開時蓋在體力條上面；準備室看板的字也一樣會縮小）、進入餐廳的淡出 |
| `RuleText.cs` | 看板和說明裡的 `{fire}`、`{cats_easy}` 等代號，在遊戲開始時換成 GameManager 的數值；切換語言時換成英文版；舊場景沒有英文模板的中文標籤會自動補上 `RuleText` 並套用已知英文對照 |
| `NpcHandProps.cs` / `HeldLevel.cs` | 客人手上的碗、湯匙、杯子（逃生時放下）／廚師的平底鍋保持水平 |
| `BriefingCat.cs` | 準備室裡坐在墊子上的展示貓 |
| `Wiggle.cs` | 讓物件來回擺動（例如招財貓的手） |
| `DeferredFog.cs` | 玩家攝影機用延遲渲染時，補上濃煙的霧 |
| `HideFromMiniMap.cs` | 標記：底下的東西（天花板、吊燈）不會出現在地圖上 |
| `DecorBackup.cs` | 記住裝潢前牆面、地板原本的材質，讓 Remove Restaurant Decoration 可以還原 |
| `BriefingStartDoor.cs` | （舊）開場準備室的「開始訓練」門，已拿掉，改成按難度按鈕直接開始 |

### 場景快速設定工具

場景裡的東西大多是用 Unity 上方選單 **Tools → Team12** 的工具自動產生的。場景整個壞掉、要從頭重建時，依序執行：

> ⚠️ **現在的場景有手動加的東西，不要重跑 Decorate Restaurant 或 Fix Walls**：組員 12/19 在場景裡手動加了牆面貓跳台、書架、座位地毯、廁所格局、吧台區（AddEquipment），櫃檯旁兩幅大畫也有手動微調。這兩個工具會把整個裝潢刪掉重建，這些都會不見。只想改畫就用 **Rehang Wall Art**；下面的「從頭重建」只在場景真的壞掉、而且不在乎手動擺設時才用。

1. **Setup Fire Scenario**：起火點、貓、NPC（會自動套上人物模型和餐桌擺設）、警報、瓦斯、盤子、HUD
2. **Fix Walls And Furniture Clipping**：修牆和家具，最後會自動跑 Decorate Restaurant
3. **Build Briefing Room**：開場準備室（要在 Setup Fire Scenario 之後）
4. 按 **Ctrl+S** 存場景

只想更新某一部分時，單獨跑那個工具就好（例如只改了看板文字 → Build Briefing Room；NPC 怪怪的 → Apply NPC Skins）。

| 工具 | 程式 |
| --- | --- |
| Setup Fire Scenario | `Team12ScenarioBuilder.cs` |
| Build Briefing Room | `Team12BriefingRoomBuilder.cs` |
| Decorate Restaurant／Remove Restaurant Decoration | `Team12DecorBuilder.cs`、`Team12DecorRooms.cs`（倉庫、廁所、VIP、盤子） |
| Restyle Plates | `Team12DecorRooms.cs` |
| Apply NPC Skins | `Team12NpcSkinner.cs`、`Team12NpcProps.cs`、`Team12TableSettings.cs` |
| Fix Walls And Furniture Clipping | `Team12WallFixer.cs` |
| Move Serving Counter Beside Stove | `Team12ServingCounterMover.cs` |
| Rehang Wall Art | `Team12WallArt.cs`（只重新掛牆上的畫，其他東西都不動） |
| Add Paintings Beside Counter Bookshelf | `Team12WallArt.cs`（只在櫃檯區靠廚房的書架左右加兩幅大畫，其他都不動） |
| Add 2 Paintings Where Scene View Looks | `Team12WallArt.cs`（在 Scene 視窗把畫面中間對準一面牆，執行後在那個位置左右各加一幅大畫；不動其他東西，Ctrl+Z 可復原。加好的畫手動調過也沒關係，Rehang Wall Art 不會動它們） |

**餐廳裝潢（第一階段）**：選單 **Tools → Team12 → Decorate Restaurant (Phase 1…)**。工業風 Loft 貓咪咖啡廳：清水模混凝土牆配黑鐵踢腳板、磨石水泥地板（廁所大理石）、天花板加高 1.5 倍並外露水泥橫樑、通風管與水管；每張桌子上方一組琥珀色愛迪生燈泡、VIP 區一大群燈泡、櫃檯上方一排；卡座與桌子重新上色為橡木桌面、黑鐵桌腳、黑皮革坐墊；櫃檯區有黑大理石吧台兼收銀檯（收銀機、甜點玻璃櫃、招財貓、小費罐、後方黑鐵酒架、咖啡機、磨豆機、咖啡豆、黑板菜單、粉紅霓虹招牌、高腳椅、檯面下暖光燈條）；廚房依出餐動線分區：離出餐台最近是回收與洗碗（收碗盆、洗碗機、雙槽水槽、濕滑警示牌），接著是烹飪線（爐台、油炸機、煎台，上方整排抽油煙機），再來是備料（砧板、蔬果、刀架、香料架、水槽），最遠是冷藏與倉儲（冰箱、烤盤推車、乾貨架），出餐台上有保溫燈與出單夾，白磁磚牆、吊鍋架，廚房深處角落（遠離廚房門口）放一組垃圾桶，旁邊有會躲玩家的蟑螂；櫃檯區靠牆有貓咪休息區（貓跳台、牆面攀爬跳板、牆上招牌、貓床、碗、玩具、客人軟墊）；用餐區與 VIP 有黑鐵書架；大門改成落地黑鐵玻璃門面並加上綠色出口標示；加上貓咪海報、大面鏡子、貓咪雕像與盆栽。可以重複執行；**Tools → Team12 → Remove Restaurant Decoration** 會移除裝潢並還原牆面與地板的材質。裝潢物件大多沒有碰撞體；書架、盆栽、廚房設備、貓跳台另外放了一個簡單方塊（Blocker）擋住玩家，客人找路時也會繞開。

**倉庫、廁所、VIP**（同一個 Decorate Restaurant 工具一起做）：倉庫四周是放滿貨的鐵架（紙箱、塑膠箱、罐頭、乾糧、清潔劑），中間一排排棧板（紙箱、塑膠箱、米袋麵粉袋、瓶裝水），靠牆有冷凍櫃、油桶、拖把水桶、梯子、推車，牆上有急救箱和門牌；廁所有白磁磚牆、鏡子下的雙洗手台（兩側燈、擦手紙、垃圾桶、烘手機、小黃鴨）、馬桶隔間、小便斗、盆栽、貓咪小海報；VIP 區在最空曠的牆邊放沙發、邊桌（花瓶、檯燈）、茶几、兩張單人沙發、紅地毯、「VIP LOUNGE」招牌，角落一個酒桶，最空曠的地方放香檳塔（大理石圓桌、冰桶）、紅絨繩圍欄和水晶吊燈，空著的牆邊輪流放紅酒展示櫃（玻璃門、亮燈）、大理石邊桌（花瓶、燭台）、大理石柱貓雕像、大盆栽。會避開貓的躲藏點、起火點、出口與警報器，放不下就不放。

**牆上的畫**：選單 **Tools → Team12 → Rehang Wall Art** 只重新掛畫，不動其他裝潢和手動加的東西。6 張貓咪海報和 17 幅名畫（梵谷、竇加、北齋、維梅爾、布勒哲爾、塞尚、歌川國芳、林布蘭、雷諾瓦、秀拉、高更、畢沙羅、馬奈）每張只掛一次；用餐區、VIP、櫃檯區優先掛名畫（櫃檯區放大 1.5 倍；金色畫框、深色內襯、上方黃銅畫燈、旁邊白色名牌寫畫家與畫名），廁所優先掛貓咪海報；不會擋到鏡子、書架、招牌、貓跳台等牆前面的東西。名畫由 `Tools/fetch_paintings.py` 從大都會博物館 Open Access 下載。

**手動加的擺設（AddEquipment，12/19）**：組員直接在場景裡加的，沒有對應的工具：用餐區牆面的貓跳台和書架（減少牆面留白）、每個座位區的地毯、改過的廁所格局、兩個吧台區；VIP 地毯改成深灰色、橡木顏色改深（`Decor_VipRug.mat`、`Decor_Oak.mat`）。重跑 Decorate Restaurant 會把這些清掉、材質顏色也會變回去。

**盤子**：選單 **Tools → Team12 → Restyle Plates (nicer plates + food)** 把餐點和空盤換成白瓷盤（深藍盤緣），餐點是兩個可頌加果醬，空盤上有刀叉、麵包屑和醬汁痕（盤子比真的大一點，比較好看清楚）。

**出餐台位置**：選單 **Tools → Team12 → Move Serving Counter Beside Stove** 會把出餐台從廚房門口移到爐子旁邊的空地（餐點、收空盤的綠圈一起移動，爐子與起火點不動），並自動重跑裝潢讓保溫燈跟著移動；跑完記得 Ctrl+S。

- 模型與材質來自 [Poly Haven](https://polyhaven.com)（CC0，可自由使用），放在 `Assets/_Team12/PolyHaven/`，用 `Tools/polyhaven_fetch.py` 下載與轉檔。
- 貓咪海報由 `Tools/make_cat_posters.py` 產生，放在 `Assets/_Team12/Textures/Posters/`；黑大理石與卡座重新上色的貼圖由 `Tools/make_industrial_textures.py` 產生，放在 `Assets/_Team12/Textures/Decor/`。
- 牆面與地板使用 `Team12/WorldTriplanar` shader：依世界座標貼材質，拉長的牆面方塊也不會變形。
- 燈很多，所以玩家攝影機改用 Deferred（延遲渲染）；內建霧在 Deferred 下不會顯示，由 `DeferredFog` 補上濃煙的霧。天花板會擋住陽光，室內完全由燈具照亮。

**開場準備室**：選單 **Tools → Team12 → Build Briefing Room (開場準備室)**，要先執行過下面的 Setup Fire Scenario。準備室蓋在餐廳旁 200 m 處，可以重複執行；進入餐廳時出現的位置是 `Team12_BriefingRoom/RestaurantSpawn`，在 Scene 視窗拖動後，重建時會保留位置。之後重跑 Setup Fire Scenario 也會自動重新連上準備室。不想要準備室時，在 `GameManager` 取消勾選 **Start In Briefing**。

**規則數字會自動同步**：準備室看板與 H 操作說明裡的秒數、工作數量、放棄滅火的燃燒點數，是遊戲開始時從 `GameManager` 讀出來的（`RuleText.cs`）。在 Inspector 改 `Shift Max Duration`、`Time Limit` 等數值，看板會跟著變，不用重建準備室。改了玩法本身（步驟、按鍵、過關條件）時，請同步更新 `Team12BriefingRoomBuilder.cs` 裡的看板文字、H 說明和本 README。

選單 **Tools → Team12 → Fill Dining Booths** 會把場景裡還沒有的客人補上（目前共 14 位：NPC_Customer_1～14，名單在 `Team12NpcSkinner.cs`），保留現有客人（手動移過的位置也不動）和工作區；新客人會坐到離大家最遠的空卡座，一桌一位，空卡座不夠時會在 Console 說少放幾位。重複用同一個人物模型的客人會換衣服顏色（`Characters/<模型>/Variants/`），**Tools → Team12 → Recolor Repeated Diners** 只換現有客人的衣服顏色，不動位置。新增的客人也會在警報響起後跟著疏散。

選單 **Tools → Team12 → Build Entrance Courtyard** 可單獨重建大門外的鋪面、長椅、植栽與庭院燈。

選單 **Tools → Team12 → Apply NPC Skins** 會把餐廳裡的 NPC 從紅色假人換成真人模型（Mixamo 人物，放在 `Assets/_Team12/Characters/`）：廚房員工 Ch13 在爐台前煮飯（左手拿平底鍋）；客人 Remy、Ch22、Ch33 坐著吃飯（桌上一盤餐點，左手捧碗、右手拿湯匙），Ch03 坐著喝水（桌上有餐點和筆電），Ch06 坐著喝水；喝水的客人右手拿著杯子；每位客人的桌上都有一杯水。沒有客人坐的空桌，每張擺兩份還沒用過的餐具（白瓷盤、餐巾和叉子、刀子、空水杯），放在有卡座的兩側。客人開始逃生時會放下手上的東西。只換身體，位置、驚慌動作與逃生路線都不變；頭髮改成透空材質，睫毛片隱藏，身體和衣服換成有貼圖的材質。Setup Fire Scenario 重建 NPC 後也會自動套用。

選單 **Tools → Team12 → Fix Walls And Furniture Clipping** 會整理牆壁與家具：補上牆角的小縫隙（看得到外面天空的地方）、剪掉通往 VIP 區門口多出來的一段牆、把穿進牆裡的桌椅整組推出來（座位上的客人、桌上的盤子與工作標記一起移），補上地板和牆之間的空隙（地板沒有接到牆的地方加一條同材質的地板 FloorFill），最後自動重跑裝潢。可以重複執行，Console 會列出改了哪些。

選單 **Tools → Team12 → Setup Fire Scenario (current scene)** 會依照物件名稱，自動在目前場景建立整個情境：起火點、貓的藏身處、NPC、火災警報器、瓦斯開關、營業工作物品與區域、疏散路線、濃煙層、滅火器、出口、管理器與 HUD，並在玩家身上加上蹲下功能。

- **可以重複執行。** 在場景裡手動移動過的物件（起火點、藏身處、NPC、警報器、瓦斯開關、工作物品與區域、疏散路線、出口、滅火器）重跑時會保留位置。
- **Setup Fire Scenario (reset positions)** 會讓所有物件回到預設位置。
- 警報器和瓦斯開關會自動貼到最近的牆面，位置不理想時直接在 Scene 視窗拖動即可。
- 客人會自動找路繞過牆壁走到出口（`EvacNavMesh`）。客人先沿座位側邊離座，再排隊走向大門中央內側。導航未就緒或找不到完整路線時會重試，不會直線穿牆。只有未配置導航元件的舊場景才使用 `EvacRoute`。
- 場景比實際尺寸大約 1.4 倍，設定工具會量玩家眼睛高度，自動調整設備高度、區域大小、濃煙高度與蹲下高度。
- 廚房原本沒有檯面，設定工具會加一個出餐台（`Kitchen_ServingCounter`）放餐點。

## 效能設計

- 火焰使用 Shuriken 粒子系統加 Additive 材質，粒子數量控制得很低。
- 閃爍光源不投射陰影，且只在玩家靠近時啟用。
- 遊戲啟動時關閉垂直同步並固定目標幀率（預設 60，可在 `GameManager` 的 Inspector 調整）。
- 玩家的 Rigidbody 啟用 Interpolate，讓移動畫面更平順。
- 濃煙是幾片半透明的平面疊起來，加上少量煙團粒子和霧效，耗效能很少。
- **電腦太卡時**：選 `Team12_FireScenario/FireManager`，取消勾選 **Allow Spread**，火只會停在起始的起火點，不再蔓延（可在 **Extra Start Nodes** 加入其他固定起火點）。同時燃燒的數量上限依難度不同（簡單 3、中等 4、困難 5，在 GameManager 的 Easy / Medium / Hard 欄位調整）。

## 團隊協作規範

1. **開始工作前先 Fetch／Pull，做完立刻 Commit 並 Push。**
2. **不要兩個人同時修改 `group.unity`。** 場景檔很容易合併衝突，修改前請先在群組說一聲，或改在各自的 Prefab／獨立場景裡做。
3. Commit 訊息請寫清楚做了什麼，例如「新增廚房起火點」。
4. 不要提交 `Library`、`Logs`、`UserSettings`、`Temp` 等自動產生的資料夾（已寫在 `.gitignore`）。
5. 新增大型素材前先確認大小；單一檔案超過 100 MB 無法推送到 GitHub。
6. 不要隨意升級 Unity 版本或更動 `Packages/manifest.json`，需要時先跟組員討論。
7. 每次 Push 後，GitHub Actions 會自動新增一筆「docs: record team upload」提交，記錄上傳者與修改檔案（說明見 [docs/team-activity/GUIDE.md](docs/team-activity/GUIDE.md)）。因此下次開始工作前一定要先 Pull，不要使用強制推送。README 下方的表格只顯示最近 100 筆，完整紀錄在 [docs/team-activity/README.md](docs/team-activity/README.md)。
8. **Pull 時出現「Unable to merge unrelated histories」或 diverged**（main 的歷史曾被整理過時會發生）：先確認 GitHub Desktop 的 Changes 是 0、沒有還沒推的東西，按 Fetch origin，再從 **Repository → Open in Command Prompt** 輸入 `git reset --hard origin/main`。有還沒推的改動時先在群組問，不要直接 reset。

## 交接紀錄

最近一次交接（做了什麼、要注意什麼、接下來要做什麼）：[docs/HANDOFF.md](docs/HANDOFF.md)

## 待辦清單（2026/12/21 更新）

✅ 已完成
- 12/21（最新更動）xym0116：H 說明文字超出畫面（會配合畫面大小、字自動縮小、蓋在體力條上）、準備室標題改成海報字、牆上的畫不重複並加上 17 幅美術館名畫；濃煙不再有橫線、拿盤子和抱貓的手更自然、蹲下時橫抱貓、過關時貓從門中間跑出去；失火步驟改成先關瓦斯再按警報，左上清單標出現在要做的那一步（客人自己離開，只顯示人數）；提示文字移到畫面中間；中等模式路線和地圖只提示 1 隻貓

還要做的（建議順序）：

1. **救貓玩法**：討論怎麼讓找貓、抱貓更好玩（貓的躲法、叫聲提示、掙扎的難度）
2. **完整測試火災流程**：三個難度各玩一次到過關或失敗，記下卡住或不好玩的地方（編輯器裡按 F9 可以直接起火），可照 [docs/TEST_CHECKLIST.md](docs/TEST_CHECKLIST.md) 測
3. **難度數值**：限時、火勢、濃煙、貓的數量要不要調（在 GameManager 的 Easy / Medium / Hard）
4. **檢查英文和 UI 重疊**：H 說明、準備室看板、地圖、Esc 選單已經檢查過；其他畫面（目標、提示、背包、結算、難度按鈕）在預設英文下截圖檢查超出畫面或字疊在一起的地方，再按 L 切到中文確認
5. **各空間繼續加東西**
   - 用餐區到廁所的走道：一整面空牆
   - 櫃檯／入口：迎賓擺設（招牌、植物、候位椅、菜單立牌）
   - 廚房：檯面上加食材、鍋具、出餐單
   - 客人桌上加甜點和餐巾（要的話）

⚠️ 改場景前先 Pull，同一時間只能一個人改 `group.unity`。不要重跑 Decorate Restaurant／Fix Walls（會清掉手動加的擺設）。

## 已知事項

- 目前為桌面測試版，VR 輸入（手把、抓取）尚未實作。
- 場景中有一個既有物件使用負縮放的 BoxCollider，Console 會出現相關警告，不影響遊戲。
- 本倉庫目前是公開的，但第三方素材（見下方「素材授權」）的授權通常不允許公開散布原始檔，評分結束後建議改成私人倉庫。

## 組員

| 姓名 | 負責項目 |
| --- | --- |
| （請填寫） | （請填寫） |

## 素材授權

本專案使用的第三方素材（Toon Shader、EEJANAI_Team、kitchen_creation_kit、TMI - Kitchen、Realistic Cat Demo、LeartesStudios、msVFX Free Smoke Effects Pack）版權屬於各自作者，僅供課程學習使用，請勿用於商業用途或另行散布。

其他素材：
- `Assets/_Team12/PolyHaven/`：[Poly Haven](https://polyhaven.com) 的模型與貼圖，CC0（公共領域），可自由使用。
- `Assets/_Team12/Textures/Paintings/`：[大都會博物館 Open Access](https://www.metmuseum.org/about-the-met/policies-and-documents/open-access) 的名畫，CC0（公共領域），清單與來源在同資料夾的 `CREDITS.txt`。
- `Assets/_Team12/Characters/`：[Mixamo](https://www.mixamo.com) 的人物與動作（Adobe），可用在自己的專案裡，但不能單獨散布模型檔。
- 腳步聲（`Resources/Footsteps/`）：Kenney「Impact Sounds」，CC0（公有領域）。
- 貓叫聲（`Resources/CatMeows/`）與陪伴貓毛色（`Resources/CompanionCat/`）：取自組員自家貓咪的影片和照片。
- 貓咪海報與裝潢貼圖：由 `Tools/` 裡的腳本自己產生。

<!-- team-activity:start -->
## 自動組員更新紀錄

最近上傳者：xym0116；時間：2026-12-23 04:27:10 +08:00。

[每次上傳的帳號、時間、提交與檔案差異](docs/team-activity/README.md)

| 時間（Asia/Taipei） | 上傳帳號 | 變更摘要 |
|---|---|---|
| 2026-12-23 04:27:10 +08:00 | xym0116 | [Footsteps: faster walking rhythm, louder walk and run](docs/team-activity/pushes/51161673628.md) |
| 2026-12-23 04:23:26 +08:00 | xym0116 | [新增 6 位客人、換衣服顏色；Merge branch 'feature/more-diners' of https://github.com/MING10891113/UnityGroupProject into feature/more-diners](docs/team-activity/pushes/51160890104.md) |
| 2026-12-23 04:20:36 +08:00 | xym0116 | [Player footsteps: walk, run (Shift) and crouch, by floor type (Kenney CC0 sounds)；Merge branch 'feature/more-diners' of https://github.com/MING10891113/UnityGroupProject into feature/more-diners](docs/team-activity/pushes/51160296827.md) |
| 2026-12-23 04:14:07 +08:00 | xym0116 | [Repeated diners wear recoloured clothes; Recolor Repeated Diners tool；Merge branch 'feature/more-diners' of https://github.com/MING10891113/UnityGroupProject into feature/more-diners](docs/team-activity/pushes/51158915564.md) |
| 2026-12-23 04:02:05 +08:00 | xym0116 | [Six more seated diners (14 in all); Fill Dining Booths seats them at the free tables farthest from everyone](docs/team-activity/pushes/51156325496.md) |
| 2026-12-23 03:58:41 +08:00 | xym0116 | [fix vip paintings position](docs/team-activity/pushes/51155593466.md) |
| 2026-12-22 23:41:32 +08:00 | sesfinalend | [feat: add seated guests and a courtyard, fix evacuation and plate handling；docs: record team upload 51098245855；Merge pull request #24 from MING10891113/feature/seated-customers-outdoor](docs/team-activity/pushes/51099005727.md) |
| 2026-12-22 23:38:09 +08:00 | sesfinalend | [feat: add seated guests and a courtyard, fix evacuation and plate handling](docs/team-activity/pushes/51098245855.md) |
| 2026-12-22 15:56:51 +08:00 | xym0116 | [Cats: only the toilet and VIP hiding spots; easy mode always hides in the toilet；docs: record team upload 51003316144；Cats: keep all four hiding spots; easy picks the toilet or the VIP corner at random；Merge branch 'feature/easy-cat-spot' of https://github.com/MING10891113/UnityGroupProject into feature/easy-cat-spot；docs: record team upload 51004240778；Merge remote-tracking branch 'origin/main' into feature/easy-cat-spot；Merge pull request #23 from MING10891113/feature/easy-cat-spot](docs/team-activity/pushes/51005234931.md) |
| 2026-12-22 15:41:51 +08:00 | xym0116 | [Briefing room: mode signs show only the name (EASY / MEDIUM / HARD), smaller sign；docs: record team upload 50987207674；Briefing room: 'Choose a mode' line above the mode signs；Merge branch 'feature/mode-buttons-simple' of https://github.com/MING10891113/UnityGroupProject into feature/mode-buttons-simple；docs: record team upload 50987868669；Briefing room: velvet ropes block the player, framed mode signs, 'Choose a mode' on a dark banner；Merge branch 'feature/mode-buttons-simple' of https://github.com/MING10891113/UnityGroupProject into feature/mode-buttons-simple；docs: record team upload 50992186025；fix cat position；docs: record team upload 50995908394；Mode signs: dark frame instead of gold；docs: record team upload 50999607158；Mode signs: no frame, just the mode colour；docs: record team upload 51001273729；準備室牌子拿掉框；docs: record team upload 51002558648；Merge pull request #22 from MING10891113/feature/mode-buttons-simple](docs/team-activity/pushes/51002730883.md) |
| 2026-12-22 15:40:49 +08:00 | xym0116 | [準備室牌子拿掉框](docs/team-activity/pushes/51002558648.md) |
| 2026-12-22 15:33:12 +08:00 | xym0116 | [Mode signs: no frame, just the mode colour](docs/team-activity/pushes/51001273729.md) |
| 2026-12-22 15:23:17 +08:00 | xym0116 | [Mode signs: dark frame instead of gold](docs/team-activity/pushes/50999607158.md) |
| 2026-12-22 15:01:30 +08:00 | xym0116 | [fix cat position](docs/team-activity/pushes/50995908394.md) |
| 2026-12-22 14:38:29 +08:00 | xym0116 | [Briefing room: velvet ropes block the player, framed mode signs, 'Choose a mode' on a dark banner；Merge branch 'feature/mode-buttons-simple' of https://github.com/MING10891113/UnityGroupProject into feature/mode-buttons-simple](docs/team-activity/pushes/50992186025.md) |
| 2026-12-22 14:11:36 +08:00 | xym0116 | [Briefing room: 'Choose a mode' line above the mode signs；Merge branch 'feature/mode-buttons-simple' of https://github.com/MING10891113/UnityGroupProject into feature/mode-buttons-simple](docs/team-activity/pushes/50987868669.md) |
| 2026-12-22 14:07:30 +08:00 | xym0116 | [Briefing room: mode signs show only the name (EASY / MEDIUM / HARD), smaller sign](docs/team-activity/pushes/50987207674.md) |
| 2026-12-21 19:06:34 +08:00 | xym0116 | [README: cats per mode, medium hints one cat, notices in the middle, guide order；docs: record team upload 50786742472；Merge pull request #21 from MING10891113/docs/readme-1221-evening](docs/team-activity/pushes/50786851024.md) |
| 2026-12-21 19:05:55 +08:00 | xym0116 | [README: cats per mode, medium hints one cat, notices in the middle, guide order](docs/team-activity/pushes/50786742472.md) |
| 2026-12-21 19:03:13 +08:00 | xym0116 | [失火後的步驟清單：加編號，現在這一步黃色 ▶，做完綠色 ✔ 變淡，還沒到灰色；防火裝標成可選；docs: record team upload 50778389126；Merge remote-tracking branch 'origin/main' into feature/clearer-fire-steps；docs: record team upload 50778538754；Fire steps: gas first, then alarm; people leaving is a status line, not a step；Merge branch 'feature/clearer-fire-steps' of https://github.com/MING10891113/UnityGroupProject into feature/clearer-fire-steps；docs: record team upload 50780306763；Boards, H help, README: gas first, then the alarm; people leave by themselves；docs: record team upload 50780939208；^^；docs: record team upload 50782592058；Notices in the middle of the screen, above the crosshair；Merge branch 'feature/clearer-fire-steps' of https://github.com/MING10891113/UnityGroupProject into feature/clearer-fire-steps；docs: record team upload 50782766406；F9 test fire shows the normal fire notice；Merge branch 'feature/clearer-fire-steps' of https://github.com/MING10891113/UnityGroupProject into feature/clearer-fire-steps；docs: record team upload 50783606681；Medium: guide line and map point at one of the two cats；Merge branch 'feature/clearer-fire-steps' of https://github.com/MING10891113/UnityGroupProject into feature/clearer-fire-steps；docs: record team upload 50784716816；hungry*；Merge branch 'feature/clearer-fire-steps' of https://github.com/MING10891113/UnityGroupProject into feature/clearer-fire-steps；docs: record team upload 50786013815；Merge remote-tracking branch 'origin/main' into feature/clearer-fire-steps；Merge branch 'feature/clearer-fire-steps' of https://github.com/MING10891113/UnityGroupProject into feature/clearer-fire-steps；docs: record team upload 50786156772；Merge pull request #20 from MING10891113/feature/clearer-fire-steps](docs/team-activity/pushes/50786278652.md) |
| 2026-12-21 19:02:31 +08:00 | xym0116 | [docs: record team upload 50778505787；Merge remote-tracking branch 'origin/main' into feature/clearer-fire-steps；Merge branch 'feature/clearer-fire-steps' of https://github.com/MING10891113/UnityGroupProject into feature/clearer-fire-steps](docs/team-activity/pushes/50786156772.md) |
| 2026-12-21 19:01:38 +08:00 | xym0116 | [hungry*；Merge branch 'feature/clearer-fire-steps' of https://github.com/MING10891113/UnityGroupProject into feature/clearer-fire-steps](docs/team-activity/pushes/50786013815.md) |
| 2026-12-21 18:53:50 +08:00 | xym0116 | [Medium: guide line and map point at one of the two cats；Merge branch 'feature/clearer-fire-steps' of https://github.com/MING10891113/UnityGroupProject into feature/clearer-fire-steps](docs/team-activity/pushes/50784716816.md) |
| 2026-12-21 18:47:00 +08:00 | xym0116 | [F9 test fire shows the normal fire notice；Merge branch 'feature/clearer-fire-steps' of https://github.com/MING10891113/UnityGroupProject into feature/clearer-fire-steps](docs/team-activity/pushes/50783606681.md) |
| 2026-12-21 18:41:59 +08:00 | xym0116 | [Notices in the middle of the screen, above the crosshair；Merge branch 'feature/clearer-fire-steps' of https://github.com/MING10891113/UnityGroupProject into feature/clearer-fire-steps](docs/team-activity/pushes/50782766406.md) |
| 2026-12-21 18:40:56 +08:00 | xym0116 | [^^](docs/team-activity/pushes/50782592058.md) |
| 2026-12-21 18:31:05 +08:00 | xym0116 | [Boards, H help, README: gas first, then the alarm; people leave by themselves](docs/team-activity/pushes/50780939208.md) |
| 2026-12-21 18:27:17 +08:00 | xym0116 | [Fire steps: gas first, then alarm; people leaving is a status line, not a step；Merge branch 'feature/clearer-fire-steps' of https://github.com/MING10891113/UnityGroupProject into feature/clearer-fire-steps](docs/team-activity/pushes/50780306763.md) |
| 2026-12-21 18:16:58 +08:00 | xym0116 | [拿東西的手改成真人比例：手掌從下面托住、大拇指壓在盤緣上、深色袖子加白色袖口；docs: record team upload 50769969778；手臂接到手腕、手指變細；蹲下抱貓不會穿到地板下；濃煙眼睛高度的層變淡（去掉橫線）；開門時救出的貓跑出門外；Merge remote-tracking branch 'origin/fix/held-item-hands' into fix/held-item-hands；docs: record team upload 50772033161；抱貓改用新的手（手掌、手指、袖子）；蹲下時把貓橫抱在懷裡；濃煙改成 16 層、每層更透明；Merge remote-tracking branch 'origin/fix/held-item-hands' into fix/held-item-hands；docs: record team upload 50774163972；開門時貓先跑到門口正前方，再從門中間打開的地方穿出去（不會穿過旁邊的玻璃）；docs: record team upload 50776523625；Merge pull request #19 from MING10891113/fix/held-item-hands；Merge remote-tracking branch 'origin/main' into feature/clearer-fire-steps](docs/team-activity/pushes/50778538754.md) |
| 2026-12-21 18:05:31 +08:00 | xym0116 | [開門時貓先跑到門口正前方，再從門中間打開的地方穿出去（不會穿過旁邊的玻璃）](docs/team-activity/pushes/50776523625.md) |
| 2026-12-21 17:51:41 +08:00 | xym0116 | [抱貓改用新的手（手掌、手指、袖子）；蹲下時把貓橫抱在懷裡；濃煙改成 16 層、每層更透明；Merge remote-tracking branch 'origin/fix/held-item-hands' into fix/held-item-hands](docs/team-activity/pushes/50774163972.md) |
| 2026-12-21 17:39:18 +08:00 | xym0116 | [手臂接到手腕、手指變細；蹲下抱貓不會穿到地板下；濃煙眼睛高度的層變淡（去掉橫線）；開門時救出的貓跑出門外；Merge remote-tracking branch 'origin/fix/held-item-hands' into fix/held-item-hands](docs/team-activity/pushes/50772033161.md) |
| 2026-12-21 17:27:30 +08:00 | xym0116 | [拿東西的手改成真人比例：手掌從下面托住、大拇指壓在盤緣上、深色袖子加白色袖口](docs/team-activity/pushes/50769969778.md) |
| 2026-12-21 04:23:17 +08:00 | xym0116 | [README：待辦清單更新到 12/21、補上手動擺設與不要重跑裝潢的警告、準備室標題與 H 面板說明，修正畫的區域說明；docs: record team upload 50674742803；README 待辦清單：已完成只留 12/21；Merge remote-tracking branch 'origin/docs/readme-update-1221' into docs/readme-update-1221；docs: record team upload 50675008283；README 待辦清單：日期後加（最新更動）；Merge remote-tracking branch 'origin/docs/readme-update-1221' into docs/readme-update-1221；docs: record team upload 50675074526；README 待辦清單：地圖和 Esc 選單的英文已檢查；Merge remote-tracking branch 'origin/docs/readme-update-1221' into docs/readme-update-1221；docs: record team upload 50675204109；README 待辦清單：拿掉倉庫、廁所、VIP；Merge remote-tracking branch 'origin/docs/readme-update-1221' into docs/readme-update-1221；docs: record team upload 50675282854；README 待辦清單：拿掉準備室；Merge remote-tracking branch 'origin/docs/readme-update-1221' into docs/readme-update-1221；docs: record team upload 50675338945；README 待辦清單：濃煙特效改成第一順位；Merge remote-tracking branch 'origin/docs/readme-update-1221' into docs/readme-update-1221；Merge pull request #18 from MING10891113/docs/readme-update-1221](docs/team-activity/pushes/50675432636.md) |
| 2026-12-21 04:22:23 +08:00 | xym0116 | [README 待辦清單：拿掉準備室；Merge remote-tracking branch 'origin/docs/readme-update-1221' into docs/readme-update-1221](docs/team-activity/pushes/50675338945.md) |
| 2026-12-21 04:21:53 +08:00 | xym0116 | [README 待辦清單：拿掉倉庫、廁所、VIP；Merge remote-tracking branch 'origin/docs/readme-update-1221' into docs/readme-update-1221](docs/team-activity/pushes/50675282854.md) |
| 2026-12-21 04:21:07 +08:00 | xym0116 | [README 待辦清單：地圖和 Esc 選單的英文已檢查；Merge remote-tracking branch 'origin/docs/readme-update-1221' into docs/readme-update-1221](docs/team-activity/pushes/50675204109.md) |
| 2026-12-21 04:19:59 +08:00 | xym0116 | [README 待辦清單：日期後加（最新更動）；Merge remote-tracking branch 'origin/docs/readme-update-1221' into docs/readme-update-1221](docs/team-activity/pushes/50675074526.md) |
| 2026-12-21 04:19:16 +08:00 | xym0116 | [README 待辦清單：已完成只留 12/21；Merge remote-tracking branch 'origin/docs/readme-update-1221' into docs/readme-update-1221](docs/team-activity/pushes/50675008283.md) |
| 2026-12-21 04:16:51 +08:00 | xym0116 | [README：待辦清單更新到 12/21、補上手動擺設與不要重跑裝潢的警告、準備室標題與 H 面板說明，修正畫的區域說明](docs/team-activity/pushes/50674742803.md) |
| 2026-12-21 04:11:16 +08:00 | xym0116 | [牆上的畫：貓咪海報不重複，加上 9 幅美術館名畫（金框、畫燈、名牌）；新工具 Rehang Wall Art 只換畫；docs: record team upload 50670303351；牆上的畫：櫃檯區也掛名畫並放大 1.5 倍；多 4 幅名畫（林布蘭、雷諾瓦、秀拉、高更）；裁黑邊不再裁到很暗的畫；Merge remote-tracking branch 'origin/feature/museum-paintings' into feature/museum-paintings；docs: record team upload 50671204079；重掛牆上的畫（名畫、櫃檯大畫）；docs: record team upload 50671640461；新工具：在櫃檯區靠廚房的書架左右加兩幅大名畫（不動其他畫）；多 2 幅名畫（塞尚、畢沙羅）；docs: record team upload 50672260660；add pic；新工具：在 Scene 視窗對準的牆上左右各加一幅大名畫（不動其他東西）；多 2 幅名畫（梵谷夾竹桃、馬奈）；docs: record team upload 50673026054；Merge branch 'feature/museum-paintings' of https://github.com/MING10891113/UnityGroupProject into feature/museum-paintings；docs: record team upload 50673144325；Rehang Wall Art 保留用 Add 工具加的畫（Painting_Aimed／Painting_Counter，可能手動調過），也不再重複掛同一幅；docs: record team upload 50673780360；書架左右加兩幅大畫（手動微調）；Merge branch 'feature/museum-paintings' of https://github.com/MING10891113/UnityGroupProject into feature/museum-paintings；Merge pull request #17 from MING10891113/feature/museum-paintings](docs/team-activity/pushes/50674136839.md) |
| 2026-12-21 04:07:48 +08:00 | xym0116 | [Rehang Wall Art 保留用 Add 工具加的畫（Painting_Aimed／Painting_Counter，可能手動調過），也不再重複掛同一幅](docs/team-activity/pushes/50673780360.md) |
| 2026-12-21 04:01:56 +08:00 | xym0116 | [add pic；Merge branch 'feature/museum-paintings' of https://github.com/MING10891113/UnityGroupProject into feature/museum-paintings](docs/team-activity/pushes/50673144325.md) |
| 2026-12-21 04:00:53 +08:00 | xym0116 | [新工具：在 Scene 視窗對準的牆上左右各加一幅大名畫（不動其他東西）；多 2 幅名畫（梵谷夾竹桃、馬奈）](docs/team-activity/pushes/50673026054.md) |
| 2026-12-21 03:53:29 +08:00 | xym0116 | [新工具：在櫃檯區靠廚房的書架左右加兩幅大名畫（不動其他畫）；多 2 幅名畫（塞尚、畢沙羅）](docs/team-activity/pushes/50672260660.md) |
| 2026-12-21 03:47:35 +08:00 | xym0116 | [重掛牆上的畫（名畫、櫃檯大畫）](docs/team-activity/pushes/50671640461.md) |
| 2026-12-21 03:42:43 +08:00 | xym0116 | [牆上的畫：櫃檯區也掛名畫並放大 1.5 倍；多 4 幅名畫（林布蘭、雷諾瓦、秀拉、高更）；裁黑邊不再裁到很暗的畫；Merge remote-tracking branch 'origin/feature/museum-paintings' into feature/museum-paintings](docs/team-activity/pushes/50671204079.md) |
| 2026-12-21 03:34:10 +08:00 | xym0116 | [牆上的畫：貓咪海報不重複，加上 9 幅美術館名畫（金框、畫燈、名牌）；新工具 Rehang Wall Art 只換畫](docs/team-activity/pushes/50670303351.md) |
| 2026-12-21 03:31:04 +08:00 | xym0116 | [docs: record team upload 50662528505；H 操作說明與準備室看板：文字太長時自動縮小，H 面板不超出畫面；docs: record team upload 50662712961；H 說明與看板：改成自己計算字的大小（中文不會被縮太小）；B→1 不再被拆成兩行；Merge remote-tracking branch 'origin/fix/text-overflow-and-others' into fix/text-overflow-and-others；docs: record team upload 50663935850；字的大小只試幾種、放得下就不動（避免字型貼圖塞滿變亂碼）；Merge remote-tracking branch 'origin/fix/text-overflow-and-others' into fix/text-overflow-and-others；docs: record team upload 50664868438；準備室 H text問題；Merge branch 'fix/text-overflow-and-others' of https://github.com/MING10891113/UnityGroupProject into fix/text-overflow-and-others；docs: record team upload 50665173629；H 說明面板打開時移到體力條等 HUD 的前面；docs: record team upload 50665678709；準備室標題改成黃銅框深色招牌，標題與副標題放大；Merge remote-tracking branch 'origin/fix/text-overflow-and-others' into fix/text-overflow-and-others；docs: record team upload 50666740560；準備室標題改成直接寫在牆上的海報字（金色加立體影子），副標題分兩行，往下移；Merge remote-tracking branch 'origin/fix/text-overflow-and-others' into fix/text-overflow-and-others；docs: record team upload 50667685339；title name fix position+design；Merge branch 'fix/text-overflow-and-others' of https://github.com/MING10891113/UnityGroupProject into fix/text-overflow-and-others；docs: record team upload 50667914903；準備室標題改成海報立體字；Merge branch 'fix/text-overflow-and-others' of https://github.com/MING10891113/UnityGroupProject into fix/text-overflow-and-others；docs: record team upload 50669506380；Merge pull request #16 from MING10891113/fix/text-overflow-and-others](docs/team-activity/pushes/50669961889.md) |
| 2026-12-21 03:26:40 +08:00 | xym0116 | [準備室標題改成海報立體字；Merge branch 'fix/text-overflow-and-others' of https://github.com/MING10891113/UnityGroupProject into fix/text-overflow-and-others](docs/team-activity/pushes/50669506380.md) |
| 2026-12-21 03:11:46 +08:00 | xym0116 | [title name fix position+design；Merge branch 'fix/text-overflow-and-others' of https://github.com/MING10891113/UnityGroupProject into fix/text-overflow-and-others](docs/team-activity/pushes/50667914903.md) |
| 2026-12-21 03:09:44 +08:00 | xym0116 | [準備室標題改成直接寫在牆上的海報字（金色加立體影子），副標題分兩行，往下移；Merge remote-tracking branch 'origin/fix/text-overflow-and-others' into fix/text-overflow-and-others](docs/team-activity/pushes/50667685339.md) |
| 2026-12-21 03:01:10 +08:00 | xym0116 | [準備室標題改成黃銅框深色招牌，標題與副標題放大；Merge remote-tracking branch 'origin/fix/text-overflow-and-others' into fix/text-overflow-and-others](docs/team-activity/pushes/50666740560.md) |
| 2026-12-21 02:51:12 +08:00 | xym0116 | [H 說明面板打開時移到體力條等 HUD 的前面](docs/team-activity/pushes/50665678709.md) |
| 2026-12-21 02:46:17 +08:00 | xym0116 | [準備室 H text問題；Merge branch 'fix/text-overflow-and-others' of https://github.com/MING10891113/UnityGroupProject into fix/text-overflow-and-others](docs/team-activity/pushes/50665173629.md) |
| 2026-12-21 02:43:25 +08:00 | xym0116 | [字的大小只試幾種、放得下就不動（避免字型貼圖塞滿變亂碼）；Merge remote-tracking branch 'origin/fix/text-overflow-and-others' into fix/text-overflow-and-others](docs/team-activity/pushes/50664868438.md) |
| 2026-12-21 02:34:39 +08:00 | xym0116 | [H 說明與看板：改成自己計算字的大小（中文不會被縮太小）；B→1 不再被拆成兩行；Merge remote-tracking branch 'origin/fix/text-overflow-and-others' into fix/text-overflow-and-others](docs/team-activity/pushes/50663935850.md) |
| 2026-12-21 02:23:20 +08:00 | xym0116 | [H 操作說明與準備室看板：文字太長時自動縮小，H 面板不超出畫面](docs/team-activity/pushes/50662712961.md) |
| 2026-12-21 02:21:37 +08:00 | xym0116 | [docs: record team upload 50660231135](docs/team-activity/pushes/50662528505.md) |
| 2026-12-21 02:00:44 +08:00 | xym0116 | [加入 AddEquipment 分支的場景改動（牆面貓跳台、書架、座位地毯、廁所格局、吧台區）；docs: record team upload 50659263729；Merge pull request #15 from MING10891113/claude/add-equipment-review-1797789081](docs/team-activity/pushes/50660231135.md) |
| 2026-12-21 01:51:26 +08:00 | xym0116 | [加入 AddEquipment 分支的場景改動（牆面貓跳台、書架、座位地毯、廁所格局、吧台區）](docs/team-activity/pushes/50659263729.md) |
| 2026-12-19 18:13:32 +08:00 | xym0116 | [README：修正過時內容、補上缺的腳本與工具、重建順序、素材來源；docs: record team upload 50474710564；Merge pull request #14 from MING10891113/claude/readme-cleanup-1797674988](docs/team-activity/pushes/50474958992.md) |
| 2026-12-19 18:10:55 +08:00 | xym0116 | [README：修正過時內容、補上缺的腳本與工具、重建順序、素材來源](docs/team-activity/pushes/50474710564.md) |
| 2026-12-19 17:36:18 +08:00 | xym0116 | [README: 待辦清單（12/19 更新）；HANDOFF 的舊待辦改成指向 README；docs: record team upload 50471495155；Merge pull request #13 from MING10891113/claude/todo-list-179767290027093](docs/team-activity/pushes/50471568783.md) |
| 2026-12-19 17:35:30 +08:00 | xym0116 | [README: 待辦清單（12/19 更新）；HANDOFF 的舊待辦改成指向 README](docs/team-activity/pushes/50471495155.md) |
| 2026-12-19 17:07:15 +08:00 | ccalice07 | [修改桌面布置；Merge branch 'main' of https://github.com/MING10891113/UnityGroupProject](docs/team-activity/pushes/50468864617.md) |
| 2026-12-19 17:06:08 +08:00 | ccalice07 | [Put a glass of water on every customer's table](docs/team-activity/pushes/50468759968.md) |
| 2026-12-19 17:02:08 +08:00 | ccalice07 | [Lay two unused place settings on every empty café table](docs/team-activity/pushes/50468382345.md) |
| 2026-12-19 16:53:02 +08:00 | ccalice07 | [Update group.unity；Merge branch 'main' of https://github.com/MING10891113/UnityGroupProject](docs/team-activity/pushes/50467581630.md) |
| 2026-12-19 16:51:29 +08:00 | ccalice07 | [Evacuating customers step out of the booth and avoid tables; rescue cats get an animated body](docs/team-activity/pushes/50467447980.md) |
| 2026-12-19 16:39:29 +08:00 | ccalice07 | [蟑螂：營業中只待在廚房（各難度都是），困難模式失火後才從廚房跑到餐廳各處；更新看板與 README](docs/team-activity/pushes/50466381295.md) |
| 2026-12-19 16:35:19 +08:00 | ccalice07 | [調整建模穿模；Merge branch 'main' of https://github.com/MING10891113/UnityGroupProject](docs/team-activity/pushes/50466010616.md) |
| 2026-12-19 16:33:15 +08:00 | ccalice07 | [貓雕像臉朝前；書架拿掉側躺的盆栽只放書；廚師手腕拉直、平底鍋保持水平；客人坐在坐墊上不陷進去、移到卡座中間、依桌高放大](docs/team-activity/pushes/50465819067.md) |
| 2026-12-19 16:20:25 +08:00 | ccalice07 | [改善顧客穿模與動作問題；Merge branch 'main' of https://github.com/MING10891113/UnityGroupProject](docs/team-activity/pushes/50464639700.md) |
| 2026-12-19 16:18:57 +08:00 | ccalice07 | [廚師左手拿平底鍋；坐姿改成往後找座位前緣和椅背（Ch06 不再站在卡座裡穿模），腳踩地板、腳掌放平](docs/team-activity/pushes/50464500629.md) |
| 2026-12-19 16:11:24 +08:00 | ccalice07 | [加上人物道具、改善皮膚 人物穿模問題；Merge branch 'main' of https://github.com/MING10891113/UnityGroupProject](docs/team-activity/pushes/50463790698.md) |
| 2026-12-19 16:08:31 +08:00 | ccalice07 | [NPC 道具：吃飯的客人桌上放餐點、左手碗右手湯匙；喝水的客人右手拿杯子；Ch03 改坐著（站著腿會穿進卡座），桌上加餐點和筆電；逃生時放下手上的東西](docs/team-activity/pushes/50463524743.md) |
| 2026-12-19 15:55:46 +08:00 | ccalice07 | [人物皮膚；Merge branch 'main' of https://github.com/MING10891113/UnityGroupProject](docs/team-activity/pushes/50462360456.md) |
| 2026-12-19 15:54:03 +08:00 | ccalice07 | [廚師改用 Ch13（白色廚師服），Ch03 改當站著喝水的客人；人物身體和衣服換成從 FBX 抽出的貼圖材質（原本在 Unity 全白）](docs/team-activity/pushes/50462209481.md) |
| 2026-12-19 15:39:45 +08:00 | ccalice07 | [NPC 換上 Mixamo 人物：廚師 Ch03、客人 Remy/Ch13/Ch22/Ch33/Ch06（Tools → Team12 → Apply NPC Skins，Setup Fire Scenario 也會自動套用）](docs/team-activity/pushes/50460945619.md) |
| 2026-12-19 12:52:45 +08:00 | xym0116 | [Medium mode: map open when entering the restaurant；docs: record team upload 50445562962；Merge pull request #12 from MING10891113/claude/dreamy-feynman-ubd950](docs/team-activity/pushes/50445677130.md) |
| 2026-12-19 12:51:29 +08:00 | xym0116 | [Merge pull request #11 from MING10891113/claude/dreamy-feynman-ubd950；docs: record team upload 50339417760；Medium mode: map open when entering the restaurant](docs/team-activity/pushes/50445562962.md) |
| 2026-12-19 00:34:02 +08:00 | xym0116 | [docs: record team upload 50318652248；準備室改成三個高科技發光平台（取代開始門與難度按鈕）、中英文切換的底層；Merge branch 'claude/dreamy-feynman-ubd950' of https://github.com/MING10891113/UnityGroupProject into claude/dreamy-feynman-ubd950；docs: record team upload 50320374124；準備室改回原本的難度按鈕（不要發光平台），按下去直接開始，排在北牆前；docs: record team upload 50321350761；Add Chinese / English language switch (L key or Esc menu)；Merge branch 'claude/dreamy-feynman-ubd950' of https://github.com/MING10891113/UnityGroupProject into claude/dreamy-feynman-ubd950；docs: record team upload 50323067244；Fit English text on screen: shorter objectives, wrap + move checklist, short map names；Merge branch 'claude/dreamy-feynman-ubd950' of https://github.com/MING10891113/UnityGroupProject into claude/dreamy-feynman-ubd950；docs: record team upload 50324266659；Map guide line, nicer plates, decorate storage / toilets / VIP；Merge branch 'claude/dreamy-feynman-ubd950' of https://github.com/MING10891113/UnityGroupProject into claude/dreamy-feynman-ubd950；docs: record team upload 50326205324；Fuller storage and toilets, VIP lounge in the open, bigger plates, arms when holding items；Merge branch 'claude/dreamy-feynman-ubd950' of https://github.com/MING10891113/UnityGroupProject into claude/dreamy-feynman-ubd950；docs: record team upload 50328803805；VIP: armchairs face the sofa, champagne tower with velvet ropes and chandelier; direction signs；Merge branch 'claude/dreamy-feynman-ubd950' of https://github.com/MING10891113/UnityGroupProject into claude/dreamy-feynman-ubd950；docs: record team upload 50335785390；^^；Merge branch 'claude/dreamy-feynman-ubd950' of https://github.com/MING10891113/UnityGroupProject into claude/dreamy-feynman-ubd950；docs: record team upload 50336095261；VIP: sofa faces the room, armchairs face the sofa, upmarket wall sets; remove direction signs；Merge branch 'claude/dreamy-feynman-ubd950' of https://github.com/MING10891113/UnityGroupProject into claude/dreamy-feynman-ubd950；docs: record team upload 50337573031；VIP 擺設、香檳塔材質+更多^^；docs: record team upload 50339245356；Merge pull request #11 from MING10891113/claude/dreamy-feynman-ubd950](docs/team-activity/pushes/50339417760.md) |
| 2026-12-19 00:33:08 +08:00 | xym0116 | [VIP 擺設、香檳塔材質+更多^^](docs/team-activity/pushes/50339245356.md) |
| 2026-12-19 00:24:32 +08:00 | xym0116 | [VIP: sofa faces the room, armchairs face the sofa, upmarket wall sets; remove direction signs；Merge branch 'claude/dreamy-feynman-ubd950' of https://github.com/MING10891113/UnityGroupProject into claude/dreamy-feynman-ubd950](docs/team-activity/pushes/50337573031.md) |
| 2026-12-19 00:16:59 +08:00 | xym0116 | [^^；Merge branch 'claude/dreamy-feynman-ubd950' of https://github.com/MING10891113/UnityGroupProject into claude/dreamy-feynman-ubd950](docs/team-activity/pushes/50336095261.md) |
| 2026-12-19 00:15:24 +08:00 | xym0116 | [VIP: armchairs face the sofa, champagne tower with velvet ropes and chandelier; direction signs；Merge branch 'claude/dreamy-feynman-ubd950' of https://github.com/MING10891113/UnityGroupProject into claude/dreamy-feynman-ubd950](docs/team-activity/pushes/50335785390.md) |
| 2026-12-18 23:38:45 +08:00 | xym0116 | [Fuller storage and toilets, VIP lounge in the open, bigger plates, arms when holding items；Merge branch 'claude/dreamy-feynman-ubd950' of https://github.com/MING10891113/UnityGroupProject into claude/dreamy-feynman-ubd950](docs/team-activity/pushes/50328803805.md) |
| 2026-12-18 23:25:09 +08:00 | xym0116 | [Map guide line, nicer plates, decorate storage / toilets / VIP；Merge branch 'claude/dreamy-feynman-ubd950' of https://github.com/MING10891113/UnityGroupProject into claude/dreamy-feynman-ubd950](docs/team-activity/pushes/50326205324.md) |
| 2026-12-18 23:15:03 +08:00 | xym0116 | [Fit English text on screen: shorter objectives, wrap + move checklist, short map names；Merge branch 'claude/dreamy-feynman-ubd950' of https://github.com/MING10891113/UnityGroupProject into claude/dreamy-feynman-ubd950](docs/team-activity/pushes/50324266659.md) |
| 2026-12-18 23:08:46 +08:00 | xym0116 | [Add Chinese / English language switch (L key or Esc menu)；Merge branch 'claude/dreamy-feynman-ubd950' of https://github.com/MING10891113/UnityGroupProject into claude/dreamy-feynman-ubd950](docs/team-activity/pushes/50323067244.md) |
| 2026-12-18 22:59:53 +08:00 | xym0116 | [準備室改回原本的難度按鈕（不要發光平台），按下去直接開始，排在北牆前](docs/team-activity/pushes/50321350761.md) |
| 2026-12-18 22:54:20 +08:00 | xym0116 | [準備室改成三個高科技發光平台（取代開始門與難度按鈕）、中英文切換的底層；Merge branch 'claude/dreamy-feynman-ubd950' of https://github.com/MING10891113/UnityGroupProject into claude/dreamy-feynman-ubd950](docs/team-activity/pushes/50320374124.md) |
| 2026-12-18 22:45:00 +08:00 | xym0116 | [Merge pull request #10 from MING10891113/claude/dreamy-feynman-ubd950；docs: record team upload 50318480109](docs/team-activity/pushes/50318652248.md) |
| 2026-12-18 22:44:02 +08:00 | xym0116 | [docs: record team upload 48754936279；同步 main（衝突只在自動上傳紀錄，採用 main 的版本）；docs: record team upload 49471357197；同步 main（分支只是落後，保留 main 的內容）；docs: record team upload 50313130345；Esc 暫停選單、結算畫面按鈕、準備室按 B 不開背包；Merge branch 'claude/dreamy-feynman-ubd950' of https://github.com/MING10891113/UnityGroupProject into claude/dreamy-feynman-ubd950；docs: record team upload 50314720528；測試快捷鍵：F9 立刻起火、F10 直接失敗（只在 Unity 編輯器）；docs: record team upload 50317351529；Merge pull request #10 from MING10891113/claude/dreamy-feynman-ubd950](docs/team-activity/pushes/50318480109.md) |
| 2026-12-18 22:37:50 +08:00 | xym0116 | [測試快捷鍵：F9 立刻起火、F10 直接失敗（只在 Unity 編輯器）](docs/team-activity/pushes/50317351529.md) |
| 2026-12-18 22:23:35 +08:00 | xym0116 | [Esc 暫停選單、結算畫面按鈕、準備室按 B 不開背包；Merge branch 'claude/dreamy-feynman-ubd950' of https://github.com/MING10891113/UnityGroupProject into claude/dreamy-feynman-ubd950](docs/team-activity/pushes/50314720528.md) |
| 2026-12-18 22:14:51 +08:00 | xym0116 | [玩家重力加重、膠囊碰撞體（不再穿桌面/花盆）、盆栽加擋塊、蹲下改切換、盤子改按 E 放進綠框；docs: record team upload 50061089321；白色厚重分層濃煙、防火裝改到櫃檯拿、開大門才過關、簡單模式盤子範圍加大、困難模式巨大亂竄蟑螂、補地板與牆的空隙；docs: record team upload 50067100702；補地板空隙、大門可推開、盆栽擋塊、更新看板；Merge branch 'feature/gravity-hitbox-crouch-place' of https://github.com/MING10891113/UnityGroupProject into feature/gravity-hitbox-crouch-place；docs: record team upload 50067810700；營業中陪伴貓咪、困難模式蟑螂到處跑、起火點遠離出餐台、濃煙條半滿變慢滿了扣心、新增中等難度；docs: record team upload 50073931230；移除第 1 段貓叫聲（是人聲），只保留 CatMeow_2、_3；docs: record team upload 50074326817；更新準備室：中等難度按鈕與看板；docs: record team upload 50075024174；陪伴貓咪改到前方視野左右兩側並隨機換位置；修正貓咪掙脫後浮在空中；docs: record team upload 50077949320；貓咪；Merge branch 'feature/gravity-hitbox-crouch-place' of https://github.com/MING10891113/UnityGroupProject into feature/gravity-hitbox-crouch-place；docs: record team upload 50078586381；陪伴貓咪不再穿過出餐台、爐子與桌子（整個身體檢查空間，卡住會換位置）；docs: record team upload 50079298038；陪伴貓咪改用有骨架動畫的貓模型：走路、跑步、坐下都有動作，腳步速度配合移動速度；docs: record team upload 50079818619；陪伴貓咪；Merge branch 'feature/gravity-hitbox-crouch-place' of https://github.com/MING10891113/UnityGroupProject into feature/gravity-hitbox-crouch-place；陪伴貓咪換成組員家藍灰色英短的毛色（只改陪伴貓的材質複本）；docs: record team upload 50081680394；Update group.unity；Merge branch 'feature/gravity-hitbox-crouch-place' of https://github.com/MING10891113/UnityGroupProject into feature/gravity-hitbox-crouch-place；docs: record team upload 50082794744；修正陪伴貓咪毛色沒換到：覆蓋全身的毛片材質（名為 Whiskers）也要換色；docs: record team upload 50083703855；陪伴貓咪毛色修正；Merge branch 'feature/gravity-hitbox-crouch-place' of https://github.com/MING10891113/UnityGroupProject into feature/gravity-hitbox-crouch-place；docs: record team upload 50084678385；陪伴貓咪換毛色更穩：用同一張貼圖辨認身體材質、找不到就改用藍灰倍率，Console 列出每個材質；docs: record team upload 50086092201；修平穿過牆凸出幾公分的牆角（Fix Walls 工具），廚房牆角兩個設備不再重疊（裝潢工具）；docs: record team upload 50088165669；吧台茶具重新擺放：杯子放在小碟上、兩個大盤疊起來、茶壺和糖罐放在杯子後面；docs: record team upload 50088670211；修正找不到陪伴貓咪毛色貼圖：補完整的貼圖匯入設定，編輯器裡另外直接讀檔；docs: record team upload 50089698814；Fix Walls修牆角、廚房模具重疊、茶具擺放；Merge branch 'feature/gravity-hitbox-crouch-place' of https://github.com/MING10891113/UnityGroupProject into feature/gravity-hitbox-crouch-place；docs: record team upload 50092483111；docs: record team upload 50093681034；同步 main（分支只是落後，保留 main 的內容）](docs/team-activity/pushes/50313130345.md) |
| 2026-12-17 23:51:24 +08:00 | ccalice07 | [玩家重力加重、膠囊碰撞體（不再穿桌面/花盆）、盆栽加擋塊、蹲下改切換、盤子改按 E 放進綠框；docs: record team upload 50061089321；白色厚重分層濃煙、防火裝改到櫃檯拿、開大門才過關、簡單模式盤子範圍加大、困難模式巨大亂竄蟑螂、補地板與牆的空隙；docs: record team upload 50067100702；補地板空隙、大門可推開、盆栽擋塊、更新看板；Merge branch 'feature/gravity-hitbox-crouch-place' of https://github.com/MING10891113/UnityGroupProject into feature/gravity-hitbox-crouch-place；docs: record team upload 50067810700；營業中陪伴貓咪、困難模式蟑螂到處跑、起火點遠離出餐台、濃煙條半滿變慢滿了扣心、新增中等難度；docs: record team upload 50073931230；移除第 1 段貓叫聲（是人聲），只保留 CatMeow_2、_3；docs: record team upload 50074326817；更新準備室：中等難度按鈕與看板；docs: record team upload 50075024174；陪伴貓咪改到前方視野左右兩側並隨機換位置；修正貓咪掙脫後浮在空中；docs: record team upload 50077949320；貓咪；Merge branch 'feature/gravity-hitbox-crouch-place' of https://github.com/MING10891113/UnityGroupProject into feature/gravity-hitbox-crouch-place；docs: record team upload 50078586381；陪伴貓咪不再穿過出餐台、爐子與桌子（整個身體檢查空間，卡住會換位置）；docs: record team upload 50079298038；陪伴貓咪改用有骨架動畫的貓模型：走路、跑步、坐下都有動作，腳步速度配合移動速度；docs: record team upload 50079818619；陪伴貓咪；Merge branch 'feature/gravity-hitbox-crouch-place' of https://github.com/MING10891113/UnityGroupProject into feature/gravity-hitbox-crouch-place；陪伴貓咪換成組員家藍灰色英短的毛色（只改陪伴貓的材質複本）；docs: record team upload 50081680394；Update group.unity；Merge branch 'feature/gravity-hitbox-crouch-place' of https://github.com/MING10891113/UnityGroupProject into feature/gravity-hitbox-crouch-place；docs: record team upload 50082794744；修正陪伴貓咪毛色沒換到：覆蓋全身的毛片材質（名為 Whiskers）也要換色；docs: record team upload 50083703855；陪伴貓咪毛色修正；Merge branch 'feature/gravity-hitbox-crouch-place' of https://github.com/MING10891113/UnityGroupProject into feature/gravity-hitbox-crouch-place；docs: record team upload 50084678385；陪伴貓咪換毛色更穩：用同一張貼圖辨認身體材質、找不到就改用藍灰倍率，Console 列出每個材質；docs: record team upload 50086092201；修平穿過牆凸出幾公分的牆角（Fix Walls 工具），廚房牆角兩個設備不再重疊（裝潢工具）；docs: record team upload 50088165669；吧台茶具重新擺放：杯子放在小碟上、兩個大盤疊起來、茶壺和糖罐放在杯子後面；docs: record team upload 50088670211；修正找不到陪伴貓咪毛色貼圖：補完整的貼圖匯入設定，編輯器裡另外直接讀檔；docs: record team upload 50089698814；Fix Walls修牆角、廚房模具重疊、茶具擺放；Merge branch 'feature/gravity-hitbox-crouch-place' of https://github.com/MING10891113/UnityGroupProject into feature/gravity-hitbox-crouch-place；docs: record team upload 50092483111](docs/team-activity/pushes/50093681034.md) |
| 2026-12-17 23:45:49 +08:00 | ccalice07 | [Fix Walls修牆角、廚房模具重疊、茶具擺放；Merge branch 'feature/gravity-hitbox-crouch-place' of https://github.com/MING10891113/UnityGroupProject into feature/gravity-hitbox-crouch-place](docs/team-activity/pushes/50092483111.md) |
<!-- team-activity:end -->
