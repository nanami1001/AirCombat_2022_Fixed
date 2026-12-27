# AirCombat — Unity 2022.3.62f3

## 開啟方式
1. 解壓縮整個資料夾。
2. 使用 Unity Hub 選擇「Add / Open」，指定 `AirCombat_2022_Fixed` 資料夾。
3. 使用 Unity **2022.3.62f3** 開啟。第一次開啟會解析套件並匯入資產。
4. 若 Unity 提示重新啟動，請依提示重啟 Editor。
5. 開啟 `Assets/AirCombat/AirCombat.unity`（Build Settings 內的啟動場景），按 Play。

## 必要輸入設定
本專案使用 `UnityEngine.InputSystem`。已在 `Packages/manifest.json` 宣告 Input System 1.14.0。
首次開啟後，至 `Edit > Project Settings > Player > Other Settings > Active Input Handling` 設為 **Both**（或 Input System Package），依提示重新啟動 Unity。

## 操作
W/S 俯仰、A/D 滾轉、Q/E 偏航、左 Shift/Ctrl 加減速、滑鼠轉視角、左鍵機砲、右鍵或 Space 導彈、1/2 切換武器、C 釋放誘導彈、Esc 暫停、R 重新開始。

## 已實作
- 主選單、操作說明、難度、21 架戰機目錄選擇、武器配置、暫停與結算流程；國家／地區、機型、3D 預覽與性能資料在同一頁同步更新。
- 選機、戰鬥及結算共用依 ID 對應的戰機 Prefab；目錄包含美國 7 架、中國 5 架、俄羅斯 5 架及歐洲 4 架，舊版 11 架資產保留作為尚未完成目錄時的 fallback。
- 三種機砲與三種導彈；導彈彈體使用 AIM-9 模型，保留負載上限、飛行性能懲罰與發射後減重。
- 機砲以實際飛行中的彈體計算碰撞，具彈藥、鎖定、提前量準星與過熱；導彈具鎖定、追蹤、脫鎖、機率命中及冷卻。
- 固定三枚誘導彈，釋放後 8 秒提高我方導彈命中率；戰鬥 HUD 顯示剩餘數量，僅在實際可發射時顯示「釋放導彈」提示。
- 三種調低敵方攻擊壓力的難度、敵機閃避、戰鬥 HUD、雷達、命中率與戰鬥時間結算；低血量受擊時有低機率進入短暫漏油狀態。
- 已匯入 `Sound Effects` 資料夾中的 MP3，包含戰鬥音樂、引擎／後燃器、機砲、鎖定／來襲提示與勝敗音樂。
- 設定畫面提供音樂／音效音量、滑鼠靈敏度、解析度及全螢幕切換。
- 外部素材來源與授權待核對，見 [ASSET_CREDITS.md](Assets/AirCombat/ASSET_CREDITS.md)；未確認授權前不應對外散布相關素材。

## 專案整理
- 補上 Unity 專案必要的 `Packages` 與 `ProjectSettings` 基本檔案。
- 從原始 `.unitypackage` 還原場景與原始資產 GUID，避免場景的 MonoBehaviour 腳本引用遺失。
- 補上 Input System 套件宣告。
- 場景沒有 Main Camera 時，GameManager 會建立相機，避免 `Camera.main` 為 null 導致 Play 時發生例外。

## 戰鬥畫面需求 v3（已修改，Unity 中未測試）
- 敵機每場從目前載入的戰機隨機挑選；模型最大邊長 10。
- 模型軸向統一在 `Scripts/AircraftSpecs.cs` 的 `ModelRotation`（`FighterData.ModelForwardYaw` 執行時不再使用）。
- 依機型鎖定角度（同一檔案），保留難度倍率；鎖定圈顯示實際角度。
- 曳光彈放大；AIM-9 長度 4，白色尾煙 1.2 秒。
- HUD 面板底色 alpha .35、邊框 .6；移除全螢幕戰鬥背景圖、敵機縮圖。
- 移除蘋果、炸彈與其音效。
- 起飛／勝敗 Timeline、跑道、完整飛行特效與 LOD 仍未製作。缺少的部分提示音由 AudioManager 合成。

## 測試步驟（尚未執行）
1. 開啟專案，確認 Console 沒有編譯錯誤。
2. 完成下方目錄建置後，選機畫面逐一切換 21 架：機背朝上、機頭方向一致；確認 F/A-18E 使用精細 F/A-18 模型、F-35 使用 `F35_LightningII.fbx`，以及中國五架機型的機頭已水平右轉 90 度。
3. 逐一進入戰鬥：模型與選擇一致、機頭朝飛行方向；平飛不動滑鼠時，機身水平置中、約在由上往下 70% 處。
4. 按 R 重開數次：敵機機型會改變，名稱與模型相符，被擊落才消失。
5. 左鍵看曳光彈；鎖定後對橫向飛行的敵機發射導彈，尾煙應彎向目標，敵機急轉時可脫鎖。
6. 比較 F-4、F-22 的鎖定圈大小；簡單難度的圈會更大。
7. Game 視窗切 16:9 與 21:9：面板不重疊。
8. 打包 Windows 版，確  認尾煙不是洋紅色。

## 21 架戰機目錄與新版模型整合

主遊戲仍使用單一 `Assets/AirCombat/AirCombat.unity` 場景；選機頁已接入現有遊戲狀態，不需要切換到獨立選機場景。`Assets/AirCombat/Models/new models/` 是新版模型來源，已同步到 `Assets/AirCombat/Models/Fighters/` 的同名機型資料夾。FA18E 現在使用較精細的 `FA18.obj`；F35 使用原 F38 模型，並統一命名為 `F35_LightningII.fbx` 及 `F35_LightningII-*` 貼圖。中國五架機型的模型修正為水平右轉 90 度。目錄 JSON 會優先指向新版模型；舊模型只保留作為備份，不再由 21 架主目錄使用。

若要替換模型，請將完整模型資料夾（FBX、材質與貼圖）放入 `Assets/AirCombat/Models/Fighters/{機型資料夾}/`，再更新 `Assets/AirCombat/Resources/Fighters/Data/fighters.json` 的 `model` 路徑。Unity 偵測到模型路徑或 Prefab 依賴變更後，會自動重建該目錄的 Prefab 與 `FighterData`；也可手動執行 `空戰 > 從 fighters.json 建立 21 架戰機資產`。

第一次整理舊專案或更新目錄時，請在 Unity 2022.3.62f3 依序執行：

1. `空戰 > 整理選機與資料檔路徑`：以 Unity `AssetDatabase.MoveAsset` 搬移選機腳本與 `fighters.json`，保留既有 GUID。
2. 等待 Unity 重新匯入後執行 `空戰 > 整理 21 架模型與材質`：按國家／地區及機型 ID 建立模型資料夾，搬移模型所參照的 `.mtl`／貼圖，並更新 OBJ 材質路徑及 JSON。
3. 執行 `空戰 > 從 fighters.json 建立 21 架戰機資產`：建立共用於預覽、戰鬥及結算畫面的 Prefab 與 `FighterData`；新版 FBX 會在此步驟取代舊 OBJ。
4. 開啟 `Assets/AirCombat/AirCombat.unity` 並按 Play。選擇機型後可直接「出擊」；「掛載設定」仍可進入原有武器配置頁。

Prefab 放在 `Assets/AirCombat/Resources/Fighters/Prefabs/{ID}.prefab`；模型放在 `Assets/AirCombat/Models/Fighters/{機型資料夾}/`；`FighterData` 與目錄 JSON 位於 `Assets/AirCombat/Resources/Fighters/Data/`。速度直接讀取 JSON；耐久度作為最大生命值；機動性換算為滾轉 `50 + 0.75 × agility`、俯仰 `35 + 0.55 × agility`；鎖定距離以每公里 8 個遊戲單位換算並限制在 400–1440，以符合現有街機戰場範圍。舊版模型與 11 架舊資產不會被刪除；`F38_StealthFighter` 目前保留為額外模型，尚未加入 21 架主目錄。若 21 架目錄未完整建置，遊戲會明確記錄錯誤並暫用舊目錄。

獨立模型展示測試場景可用 `空戰 > 建立選機模型展示測試場景` 建立；它不是主遊戲流程。整合後請另外確認 F-14 Prefab 含 `Wing_L`、`Wing_R` 節點，否則 Console 會提示且機翼切換按鈕停用。
