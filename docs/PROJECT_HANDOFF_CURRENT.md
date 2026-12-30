# AirCombat 專案交接指南（目前結構）

## 唯一專案根目錄

目前資料夾本身就是唯一 Unity 專案；不存在也不應建立第二份 `AirCombat-Unity-Export/UnityProject/`。正式內容分為：

- `Assets/`：Unity 執行資產、場景、程式與 Editor 工具。
- `Packages/`、`ProjectSettings/`：Unity 版本與套件設定。
- `SourceAssets/`：原始音效、原始封存包與舊版快照，Unity 不會將它當作第二份遊戲資產。
- `docs/`：交接文件、素材清單、缺失來源與改名對照。
- `tools/`：可重複執行的重建與清單工具。

詳細規範請讀 [`ASSET_PIPELINE.md`](ASSET_PIPELINE.md)；缺少或不可重現的來源請讀 [`MISSING_SOURCES.md`](MISSING_SOURCES.md)。

## 開始開發

1. 使用 Unity `2022.3.62f3` 開啟專案根目錄。
2. 等待匯入完成，確認 Console 沒有編譯錯誤。
3. 執行：

   ```powershell
   .\tools\Rebuild-Assets.ps1 -UnityPath "C:\Program Files\Unity\Hub\Editor\2022.3.62f3\Editor\Unity.exe"
   ```

4. 確認 `docs/ASSET_INVENTORY.csv` 的路徑仍存在，再開啟 `Assets/AirCombat.unity` 測試。

## 參數與重建責任

- 機型順序、來源模型與規格：`Assets/AirCombat/Resources/Fighters/Data/fighters.json`。
- 武器、機動、VFX 與預設設定：`Assets/AirCombat/Resources/Data/`。
- Prefab 與 `FighterData`：`Assets/AirCombat/Resources/Fighters/`，由 `FighterAssetBuilder.BuildCatalogAssets` 產生。
- Unity Windows Player：`Assets/ExportTools/Editor/WindowsPlayerBuild.cs`。
- 資產來源與授權：`Assets/AirCombat/ASSET_CREDITS.md`。

重建不轉碼、不繪圖、不合成曲目；既有曲目與圖像只會被保留。原始音樂/圖像產生器與隨機種子找不到，因此不可聲稱能重現原始媒體，也不可自行替換。

## 版本控制與檢查

- 提交 Unity 資產時，資產與同名 `.meta` 必須一起提交。
- 不提交 `Library/`、`Temp/`、`Logs/`、`UserSettings/`、`Builds/` 或 IDE 快取。
- 改名先更新 [`ASSET_RENAME_MAP.csv`](ASSET_RENAME_MAP.csv)，再讓 Unity 匯入並檢查 Prefab 依賴與 Console。
- 每次整理或重建都更新 [`CHANGELOG.md`](CHANGELOG.md)。
