# AirCombat — Unity 2022.3.62f3

## 開啟方式
1. 解壓縮整個資料夾。
2. 使用 Unity Hub 選擇「Add / Open」，指定 `AirCombat_2022_Fixed` 資料夾。
3. 使用 Unity **2022.3.62f3** 開啟。第一次開啟會解析套件並匯入資產。
4. 若 Unity 提示重新啟動，請依提示重啟 Editor。
5. 開啟 `Assets/AirCombat.unity`（Build Settings 內的啟動場景），按 Play。

## 必要輸入設定
本專案使用 `UnityEngine.InputSystem`。已在 `Packages/manifest.json` 宣告 Input System 1.14.0。
首次開啟後，至 `Edit > Project Settings > Player > Other Settings > Active Input Handling` 設為 **Both**（或 Input System Package），依提示重新啟動 Unity。

## 操作
W/S 俯仰、A/D 滾轉、Q/E 偏航、左 Shift/Ctrl 加減速、滑鼠轉視角、左鍵機砲、右鍵或 Space 導彈、1/2 切換武器、C 釋放誘導彈、Esc 暫停、R 重新開始。

## 已實作
- 主選單、操作說明、難度、戰機選擇、武器配置、暫停與結算流程，選擇頁可返回。
- 十一種戰機（F-4、F-14、F/A-18、Typhoon、F-15、F-16、F-22、Su-27、Su-30、Su-33、Su-35）、三種機砲與三種導彈；導彈彈體使用 AIM-9 模型，保留負載上限、飛行性能懲罰與發射後減重。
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
- 敵機每場從 11 架隨機挑選；模型最大邊長 10。
- 模型軸向統一在 `Scripts/AircraftSpecs.cs` 的 `ModelRotation`（`FighterData.ModelForwardYaw` 執行時不再使用）。
- 依機型鎖定角度（同一檔案），保留難度倍率；鎖定圈顯示實際角度。
- 曳光彈放大；AIM-9 長度 4，白色尾煙 1.2 秒。
- HUD 面板底色 alpha .35、邊框 .6；移除全螢幕戰鬥背景圖、敵機縮圖。
- 移除蘋果、炸彈與其音效。
- 起飛／勝敗 Timeline、跑道、完整飛行特效與 LOD 仍未製作。缺少的部分提示音由 AudioManager 合成。

## 測試步驟（尚未執行）
1. 開啟專案，確認 Console 沒有編譯錯誤。
2. 選機畫面逐一切換 11 架：機背朝上、機頭方向一致（可拖曳旋轉檢查）。
3. 逐一進入戰鬥：模型與選擇一致、機頭朝飛行方向；平飛不動滑鼠時，機身水平置中、約在由上往下 70% 處。
4. 按 R 重開數次：敵機機型會改變，名稱與模型相符，被擊落才消失。
5. 左鍵看曳光彈；鎖定後對橫向飛行的敵機發射導彈，尾煙應彎向目標，敵機急轉時可脫鎖。
6. 比較 F-4、F-22 的鎖定圈大小；簡單難度的圈會更大。
7. Game 視窗切 16:9 與 21:9：面板不重疊。
8. 打包 Windows 版，確認尾煙不是洋紅色。
