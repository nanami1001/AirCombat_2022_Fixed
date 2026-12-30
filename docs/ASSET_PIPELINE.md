# 素材專案規範與重建流程

本文件是交接時的單一規範來源。所有路徑以專案根目錄為基準。

## 1. 固定資料夾結構

```text
Assets/                 Unity 會載入的正式執行資產與程式
  AirCombat/            遊戲場景、程式、模型、Resources 與 Editor 工具
  JetFighterUI/         UI 套件資產
  ExportTools/          Unity Editor 產出工具
Packages/               UPM 套件版本
ProjectSettings/        Unity 版本與專案設定
SourceAssets/           不直接載入的原始檔、封存包與舊版快照
docs/                   交接、需求對照、清單與變更紀錄
tools/                  可重複執行的專案外部工具
```

`Library/`、`Temp/`、`Logs/`、`UserSettings/`、`Builds/` 與 IDE 快取均為產出或暫存，不納入版本控制。`SourceAssets/` 只能放原始來源或查核所需封存；不可把執行時素材再複製一份進去。

## 2. 命名與版本規則

- C# 類別、方法、Prefab、`FighterData`：`PascalCase`；機型 ID 使用 `fighters.json` 的既有 ID，不任意改名。
- JSON 設定鍵：`camelCase`；檔名使用小寫 `snake_case`。
- 來源模型放在 `Assets/AirCombat/Models/Fighters/{FACTION}/{ID}/`；模型、貼圖與材質必須同屬一個機型資料夾。
- 執行時資料放在 `Assets/AirCombat/Resources/`；工具程式放在 `Editor/`，不可把 Editor-only 程式放進執行時資料夾。
- 素材封存版本使用 `MAJOR.MINOR.PATCH`。PATCH 是內容不變的重封裝或修正文檔；MINOR 是新增素材/欄位且保持相容；MAJOR 是破壞檔名、格式或重建流程。
- Unity 的 `.meta` 必須與其資產同時移動或提交；不要手動重建 GUID。

## 3. 參數與隨機性

- 可調數值集中於 `Assets/AirCombat/Resources/Data/`（武器、機動、VFX、預設設定）與 `fighters.json`；程式不得複製同一份平衡常數。
- 目錄產生順序固定為 `fighters.json` 中 `fighters` 陣列順序；`FighterAssetBuilder` 不得以未排序的檔案系統列舉取代它。
- 目前找到的素材建置程式沒有音樂/圖像產生器，也沒有可驗證的原始隨機種子。現有曲目與圖像是以位元組原樣保留，不可用新產物替代；缺失項目見 `ASSET_CREDITS.md` 與 `PROJECT_HANDOFF.md`。
- 遊戲執行中的戰鬥隨機性不是素材重建的一部分；不要為了素材整理修改遊戲邏輯的 `Random` 呼叫。

## 4. 單一重建指令

```powershell
.\tools\Rebuild-Assets.ps1 -UnityPath "C:\Program Files\Unity\Hub\Editor\2022.3.62f3\Editor\Unity.exe"
```

此指令依序執行 `FighterAssetBuilder.BuildCatalogAssets`，再產生 `docs/ASSET_INVENTORY.csv`。若要同時產生 Windows Player：

```powershell
.\tools\Rebuild-Assets.ps1 -UnityPath "...\Unity.exe" -BuildWindowsPlayer -OutputPath ".\Builds\Windows\AirCombat_2022_Fixed.exe"
```

必要工具與版本：Unity `2022.3.62f3`、PowerShell 5.1+；Unity 套件版本以 `Packages/manifest.json` 與 `Packages/packages-lock.json` 為準，包含 Input System `1.14.0`、Netcode for GameObjects `1.15.1`、Unity Transport `1.5.0`、TextMeshPro `3.0.6`。

## 5. 素材清單與來源

逐檔清單在 `ASSET_INVENTORY.csv`，欄位包含檔名、用途類型、位元組大小、來源、產出程式與需求章節分類。尺寸或音長若未由工具量測，會明確標示 `not measured`，不得猜填。

來源與授權以 `Assets/AirCombat/ASSET_CREDITS.md` 為準；找不到原始來源的項目維持 `Unknown`，未經確認不得重新散布。

## 6. 重新命名對照

引擎引用以 GUID、`fighters.json` 的 `model` 路徑及 `Resources` 路徑為準。任何檔名或資料夾變更都必須先更新 `docs/ASSET_RENAME_MAP.csv`，再由 Unity 重新匯入並檢查 Console。不得只在檔案系統中直接改名。

## 7. 完成檢查

1. 版本控制只包含 `Assets/`、`Packages/`、`ProjectSettings/`、`SourceAssets/`、`docs/`、`tools/` 與根目錄必要文件。
2. `Rebuild-Assets.ps1` 可在乾淨 Unity 快取環境完成，且輸出錯誤時以非零碼停止。
3. `ASSET_INVENTORY.csv` 的路徑都存在；沒有重複的執行時資產副本。
4. Unity Console 無編譯錯誤；場景、Prefab、模型、曲目與圖像內容與整理前一致。
