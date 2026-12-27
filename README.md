# AirCombat — Unity 2022.3.62f3

## 開啟方式
1. 解壓縮整個資料夾。
2. 使用 Unity Hub 選擇「Add / Open」，指定 `AirCombat_2022_Fixed` 資料夾。
3. 使用 Unity **2022.3.62f3** 開啟。第一次開啟會解析套件並匯入資產。
4. 若 Unity 提示重新啟動，請依提示重啟 Editor。
5. 開啟 `Assets/AirCombat.unity`（Build Settings 唯一啟動場景），按 Play。

## 必要輸入設定
本專案使用 `UnityEngine.InputSystem`。已在 `Packages/manifest.json` 宣告 Input System 1.14.0。
首次開啟後，至 `Edit > Project Settings > Player > Other Settings > Active Input Handling` 設為 **Both**（或 Input System Package），依提示重新啟動 Unity。

## 操作
W/S 俯仰、A/D 滾轉、Q/E 偏航、左 Shift/Ctrl 加減速、滑鼠滾輪調整並保持目標速度、滑鼠轉視角、左鍵機砲、右鍵或 Space 導彈、1/2 切換武器、C 釋放誘導彈、F-14 按 Tab 切換機翼、Esc 暫停、R 重新開始。

## 已實作
- 主選單、操作說明、難度、21 架戰機目錄選擇、武器配置、暫停與結算流程；國家／地區、機型、3D 預覽與性能資料在同一頁同步更新。
- 選機、戰鬥及結算共用依 ID 對應的戰機 Prefab；目錄包含美國 7 架、中國 5 架、俄羅斯 5 架及歐洲 4 架，舊版 11 架資產保留作為尚未完成目錄時的 fallback。
- 三種機砲與三種導彈；導彈彈體使用 AIM-9 模型，保留負載上限、飛行性能懲罰與發射後減重。
- 機砲以實際飛行中的彈體計算碰撞，具彈藥、鎖定、提前量準星與過熱；導彈具鎖定、追蹤、脫鎖、機率命中及冷卻。
- 機砲、導彈命中與機體相撞會播放小型爆炸粒子效果。
- 依機體耐久度配置 3–6 枚誘導彈，重型戰機數量較多、輕型戰機較少；釋放後 8 秒提高我方導彈命中率，並顯示白色核心與黃色光暈粒子。戰鬥 HUD 顯示機型對應的剩餘數量。
- F-14 機翼可在展開（20°）與後掠（68°）間切換；展開時可降至更低速度且機動性較高，後掠時最高速度較高。
- 三種調低敵方攻擊壓力的難度、敵機閃避、戰鬥 HUD、雷達、命中率與戰鬥時間結算；低血量漏油時會沿飛行路徑產生煙霧粒子。
- `weapons.json` 載入機砲／飛彈數值與 21 架戰機相容表；固定機砲機型不顯示選擇按鈕，F-4、F-16、J-10、MiG-29 可切換較弱勢機型的機砲配置，J-20／J-35 顯示無機砲。各機掛載存於 `Application.persistentDataPath/loadouts.json`。
- 遊戲掛載限值採用 1,000 kg（低於機型資料中的真實掛載值），讓超重配置可測；超重仍可出擊，速度懲罰封頂 25%、機動懲罰封頂 35%。
- 出擊後顯示含雙方戰機模型的 VS 資料 5 秒，展示期間戰機保持靜止；接著另行播放 3 秒倒數，機體只向前飛且玩家不能操作，倒數期間不顯示設定／返回封面按鈕。正式開戰後敵機延遲 3 秒才可開火，減少開場遭掃射。
- 擊毀後鎖定勝敗並停用飛行操作，播放閃光、序列爆炸與煙霧，效果結束後才顯示既有結算畫面。
- 已匯入 `Sound Effects` 資料夾中的 MP3，包含戰鬥音樂、引擎／後燃器、機砲、鎖定／來襲提示與勝敗音樂。
- 設定畫面提供主音量／音樂／音效、滑鼠靈敏度與反轉、解析度、全螢幕、畫質、煙霧品質及 HUD 縮放；設定可恢復 JSON 預設值。開始流程各非戰鬥頁面可直接開啟設定或返回封面；戰鬥中按 Esc 開啟暫停選單。
- 戰鬥字幕開關會顯示目前警告／鎖定狀態；色彩辨識開關會將敵我與警告色改為較易區分的色盤。動態光照、後燃器音效及煙霧品質會依設定套用。
- 需求素材包已合併至 `Assets/AirCombat/Resources` 和 `Assets/JetFighterUI/Resources/JetFighterUI`；原始素材包來源放在專案根目錄 `空戰遊戲_素材包_來源/`，不會被 Unity 當成第二份遊戲腳本匯入。
- 外部素材來源與授權待核對，見 [ASSET_CREDITS.md](Assets/AirCombat/ASSET_CREDITS.md)；未確認授權前不應對外散布相關素材。

## 專案整理
- 補上 Unity 專案必要的 `Packages` 與 `ProjectSettings` 基本檔案。
- 從原始 `.unitypackage` 還原場景與原始資產 GUID，避免場景的 MonoBehaviour 腳本引用遺失。
- 補上 Input System 套件宣告。
- 場景沒有 Main Camera 時，GameManager 會建立相機，避免 `Camera.main` 為 null 導致 Play 時發生例外。

## 戰鬥畫面需求 v3（已修改，Unity 中未測試）
- 敵機每場從目前載入的戰機隨機挑選；模型最大邊長 10。
- 模型軸向由 `FighterData.ModelForward`／`ModelUp` 與 `ModelForwardYaw` 一併修正；F-35 額外水平右轉 90 度，讓選機、VS 預覽與戰鬥中的機頭方向一致。
- 依機型鎖定角度（同一檔案），保留難度倍率；鎖定圈顯示實際角度。
- 曳光彈放大；AIM-9 長度 4，白色尾煙 1.2 秒。
- HUD 面板底色 alpha .35、邊框 .6；移除全螢幕戰鬥背景圖、敵機縮圖。
- 移除蘋果、炸彈與其音效。
- 起飛／勝敗 Timeline、跑道、完整飛行特效與 LOD 仍未製作。缺少的部分提示音由 AudioManager 合成。
- 簡報 P3 尚未完整實作：自由練習場景選項、HUD 各元件位置／顯示資料／準星樣式自訂、掛載預設匯出入，以及戰機收藏／搜尋／比較仍待後續開發；尾翼凝結雲開關也尚未接入飛行狀態特效。

## 測試步驟（尚未執行）
1. 開啟專案，確認 Console 沒有編譯錯誤。
2. 完成下方目錄建置後，選機畫面逐一切換 21 架：機背朝上、機頭方向一致；確認 F/A-18E 使用精細 F/A-18 模型、F-35 使用 `F35_LightningII.fbx` 且機頭已水平右轉 90 度，以及中國五架機型方向正確。
3. 逐一進入戰鬥：模型與選擇一致、機頭朝飛行方向；平飛不動滑鼠時，機身水平置中、約在由上往下 70% 處。
4. 按 R 重開數次：敵機機型會改變，名稱與模型相符，被擊落才消失。
5. 左鍵看曳光彈；鎖定後對橫向飛行的敵機發射導彈，尾煙應彎向目標，敵機急轉時可脫鎖。
6. 比較 F-4、F-22 的鎖定圈大小；簡單難度的圈會更大。
7. Game 視窗切 16:9 與 21:9：面板不重疊。
8. 打包 Windows 版，確  認尾煙不是洋紅色。

## 21 架戰機目錄與新版模型整合

主遊戲只使用 Build Settings 中的 `Assets/AirCombat.unity` 場景。選機 UI 由 `GameManager` 在 21 架戰機模型資料完整時建立，選擇會同步到遊戲掛載資料；「出擊」直接啟動該機型，「掛載設定」回到相同的戰鬥流程。舊的獨立選機場景與只有 GameManager 的重複場景已移除。`Assets/AirCombat/Models/new models/` 是新版模型來源，已同步到 `Assets/AirCombat/Models/Fighters/` 的同名機型資料夾。FA18E 現在使用較精細的 `FA18.obj`；F35 使用原 F38 模型，並統一命名為 `F35_LightningII.fbx` 及 `F35_LightningII-*` 貼圖。中國五架機型的模型修正為水平右轉 90 度。目錄 JSON 會優先指向新版模型；舊模型只保留作為備份，不再由 21 架主目錄使用。

若要替換模型，請將完整模型資料夾（FBX、材質與貼圖）放入 `Assets/AirCombat/Models/Fighters/{機型資料夾}/`，再更新 `Assets/AirCombat/Resources/Fighters/Data/fighters.json` 的 `model` 路徑。Unity 偵測到模型路徑或 Prefab 依賴變更後，會自動重建該目錄的 Prefab 與 `FighterData`；也可手動執行 `空戰 > 從 fighters.json 建立 21 架戰機資產`。

第一次整理舊專案或更新目錄時，請在 Unity 2022.3.62f3 依序執行：

1. `空戰 > 整理選機與資料檔路徑`：以 Unity `AssetDatabase.MoveAsset` 搬移選機腳本與 `fighters.json`，保留既有 GUID。
2. 等待 Unity 重新匯入後執行 `空戰 > 整理 21 架模型與材質`：按國家／地區及機型 ID 建立模型資料夾，搬移模型所參照的 `.mtl`／貼圖，並更新 OBJ 材質路徑及 JSON。
3. 執行 `空戰 > 從 fighters.json 建立 21 架戰機資產`：建立共用於預覽、戰鬥及結算畫面的 Prefab 與 `FighterData`；新版 FBX 會在此步驟取代舊 OBJ。
4. 開啟 `Assets/AirCombat.unity` 並按 Play。選擇機型後可直接「出擊」；「掛載設定」仍可進入原有武器配置頁。

Prefab 放在 `Assets/AirCombat/Resources/Fighters/Prefabs/{ID}.prefab`；模型放在 `Assets/AirCombat/Models/Fighters/{機型資料夾}/`；`FighterData` 與目錄 JSON 位於 `Assets/AirCombat/Resources/Fighters/Data/`。速度直接讀取 JSON；耐久度作為最大生命值；機動性換算為滾轉 `50 + 0.75 × agility`、俯仰 `35 + 0.55 × agility`；鎖定距離以每公里 8 個遊戲單位換算並限制在 400–1440，以符合現有街機戰場範圍。舊版模型與 11 架舊資產不會被刪除；`F38_StealthFighter` 目前保留為額外模型，尚未加入 21 架主目錄。若 21 架目錄未完整建置，遊戲會明確記錄錯誤並暫用舊目錄。

選機預覽直接使用 21 架目錄所引用的戰機 Prefab；請確認 F-14 Prefab 含 `Wing_L`、`Wing_R` 節點，否則 Console 會提示且機翼切換按鈕停用。
