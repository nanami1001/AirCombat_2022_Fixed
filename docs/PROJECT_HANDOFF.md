# 專案交接指南

## 專案結構與權威來源

| 路徑 | 用途 | 維護原則 |
|---|---|---|
| `Assets/` | Unity 執行時素材、場景、模型來源及編輯器建置結果 | Unity 唯一的執行時素材入口；不要移動或改名已被場景、Prefab 或程式引用的檔案。 |
| `Packages/`、`ProjectSettings/` | Unity 套件鎖定及專案設定 | 納入版本控制；依賴版本以 `packages-lock.json` 為準。 |
| `AirCombat-Unity-Export/AssetPipeline/source/` | 音樂、UI 圖片、向量圖及預覽圖原始媒體 | 原始來源；不要以重新繪製或重新合成的檔案取代。 |
| `AirCombat-Unity-Export/AssetPipeline/assets/` | 供素材包使用的檔案配置 | 由單一建置指令從 `source/` 複製，不在此手動修改。 |
| `AirCombat-Unity-Export/AssetPipeline/docs/ASSET_REQUIREMENTS_v1.4.md` | 素材需求書 v1.4 | 清單章節引用及素材意圖的權威來源。 |
| `AirCombat-Unity-Export/AssetPipeline/config/` | 素材包版本、音訊規格、UI 比例及色盤 | 參數的唯一維護位置。 |
| `AirCombat-Unity-Export/AssetPipeline/tools/` | 媒體檢查及素材包建置程式 | 依職責拆分；建置程式只複製與驗證，不合成媒體。 |
| `Assets/AirCombat/Resources/Data/` | 遊戲設定資料 | `settings_defaults.json`、`maneuver_tuning.json`、`vfx_presets.json` 與 `weapons.json` 是對應遊戲參數的資料來源。 |
| `Assets/AirCombat/Resources/Fighters/Data/fighters.json` | 戰機目錄、機型資料及模型來源路徑 | 修改機型或模型對應時同步更新並在 Unity 重建資產。 |
| `Assets/ExportTools/Editor/WindowsPlayerBuild.cs` | Windows Player 建置入口 | 與 Unity 專案同版控；由 `AirCombat-Unity-Export/BuildTools/build_windows.ps1` 呼叫。 |
| `SourceAssets/YamatoAudio/` | 大和號主砲／艦艏砲原始 WAV 音效 | 保留原始檔；目前遊戲仍使用程序合成音效，這些 WAV 未接入執行時。 |
| `SourceAssets/LegacyUnitySnapshot/` | 原始 Unity 資產樹中與目前專案內容不同的歷史來源 | 唯讀參考，不載入 Unity；只保留獨有內容，逐位元組重複檔已移除。 |
| `SourceAssets/OriginalBundles/` | 原始素材包與模型套件封存 | 唯讀輸入；不手動解壓複製到遊戲資料夾。 |
| `docs/` | 專案規範及變更紀錄 | 文件不得混放於原始媒體或建置輸出目錄。 |

儲存庫根目錄是唯一 Unity 開發專案。原本重複的 `AirCombat-Unity-Export/UnityProject/` 已移除；其 Windows 建置入口已移至 `Assets/ExportTools/Editor/`，建置腳本改以儲存庫根目錄為專案路徑。

## 命名與版本

- 保持所有已由 Unity、場景、Prefab、程式或外部工具引用的檔名與大小寫；檔名變更先搜尋引用並在本指南記錄新舊對照。
- 新增 Python、設定及文件檔使用小寫 `snake_case`；C# 檔名使用其主要類別的 `PascalCase`。新增音樂沿用兩位數曲序加用途名稱，例如 `07_new_track.wav`。
- 素材包目前沿用既有版本 `1.4` 與封存名稱 `AirCombat-Assets-v1.4.zip`。將 `1.4` 視為 `1.4.0` 的相容舊版表示；後續版本使用 `MAJOR.MINOR.PATCH`。新增相容素材或修正文檔／封裝用 PATCH，新增功能或向後相容變更用 MINOR，不相容的素材結構或欄位變更用 MAJOR。
- 每次發佈同步更新 `asset-settings.json` 的版本與封存名稱、生成的 `manifest.json`／`ASSET_INVENTORY.csv`，並在 `docs/CHANGELOG.md` 記錄日期、版本、變更及驗證結果。封存名稱沿用既有版本時不得覆寫成不同版本內容。

## 素材重建與相依套件

從儲存庫根目錄執行以下單一命令：

```powershell
python AirCombat-Unity-Export\AssetPipeline\tools\build.py
```

執行環境為 Python **3.14.2**，不需第三方 Python 套件。命令會按固定排序複製 166 個媒體來源、檢查成對 SVG/PNG 尺寸及六組 WAV/OGG 音訊規格，並更新：

- `AirCombat-Unity-Export/AssetPipeline/assets/`
- `AirCombat-Unity-Export/AssetPipeline/manifest.json`
- `AirCombat-Unity-Export/AssetPipeline/ASSET_INVENTORY.csv`
- `AirCombat-Assets-v1.4.zip`

建置不轉碼、不繪圖、不改變曲目內容；來源以位元組複製，ZIP 項目採固定排序與時間戳。需求書提到曲目由程式合成，但原始產生器與隨機種子均未找到；封裝器不產生音樂，素材清單會如實列出此限制。Unity 執行時資產的匯入與 `.meta`／Prefab 更新仍由 Unity 2022.3.62f3 負責，不屬於上述素材包命令。

## 清單與來源缺口

逐檔用途、尺寸／長度、來源檔、來源程式、需求章節及 SHA-256 見 `AirCombat-Unity-Export/AssetPipeline/ASSET_INVENTORY.csv`；機器可讀版本見同目錄的 `manifest.json`。

素材需求書為 `AirCombat-Unity-Export/AssetPipeline/docs/ASSET_REQUIREMENTS_v1.4.md`，清單對應其中 `音樂 music/` 或 `UI ui/` 段落。音樂、點陣圖與預覽圖的原始媒體檔存在於 `AirCombat-Unity-Export/AssetPipeline/source/`，但需求書所述程式合成音樂的原始產生器，以及點陣圖／預覽圖的原始繪製或輸出程式未找到；SVG 向量原始檔存在。現有程式只能重建素材包，不能重建原始音樂或點陣圖。不可用新內容替代這些缺失的原始產生器。

Unity 3D 模型、貼圖及音效的來源／授權待核對項目，見 `Assets/AirCombat/ASSET_CREDITS.md`。目前 F-14、F-4、F/A-18E、F-15、F-16、F-22、Typhoon、Su-27、Su-30、Su-33、Su-35 與 AIM-9 的原始 `fighter_game_models` ZIP 未在保留封存中找到；原先記錄的 `Sound Effects` 來源資料夾亦缺失。模型與遊戲音效現有成品仍保留於 Unity 資產樹，來源／授權未核實，不可自行補造或宣稱可重製。`new_models-source.7z` 已保留，但其內部 ZIP 清單尚未驗證。

`SourceAssets/YamatoAudio/` 保留原本 `yamato_fix/audio/` 中四個獨有 WAV：`main_gun.wav`、`bow_charge.wav`、`bow_fire.wav`、`impact.wav`。同一暫存資料夾內重複的 Yamato 模型、貼圖與設定已由正式 Unity 素材路徑取代；四個 WAV 未被執行時程式引用，且沒有找到其產生程式。

| 檔名 | 用途 | 長度／格式 | 原始來源 | 產生程式 | 需求書章節 |
|---|---|---|---|---|---|
| `main_gun.wav` | 大和號主砲 | 3.800 秒；44.1 kHz；單聲道 | `SourceAssets/YamatoAudio/`（原 `yamato_fix/audio/`） | 未找到 | 未提供 Yamato 需求書；`yamato_config.json` 的 `mainGun.sound` 有設定引用，未接入執行時 |
| `bow_charge.wav` | 艦艏砲蓄力 | 2.300 秒；44.1 kHz；單聲道 | `SourceAssets/YamatoAudio/`（原 `yamato_fix/audio/`） | 未找到 | 未提供 Yamato 需求書；`yamato_config.json` 的 `bowCannon.chargeSound` 有設定引用，未接入執行時 |
| `bow_fire.wav` | 艦艏砲發射 | 8.000 秒；44.1 kHz；單聲道 | `SourceAssets/YamatoAudio/`（原 `yamato_fix/audio/`） | 未找到 | 未提供 Yamato 需求書；`yamato_config.json` 的 `bowCannon.sound` 有設定引用，未接入執行時 |
| `impact.wav` | 大和號武器命中 | 4.200 秒；44.1 kHz；單聲道 | `SourceAssets/YamatoAudio/`（原 `yamato_fix/audio/`） | 未找到 | 未提供 Yamato 需求書；`yamato_config.json` 的 `mainGun.impactSound`、`bowCannon.impactSound` 有設定引用，未接入執行時 |

原始來源包保留於 `SourceAssets/OriginalBundles/AirCombat-Assets-Source-v1.4.zip`。其展開副本 `files/` 已移除，因其中的原始套件及 166 個素材與 ZIP／封裝來源重複；另外兩張 1440 × 810 排版預覽只存在於外層來源 ZIP，未納入 v1.4 素材包，仍保留在該 ZIP 內：

| ZIP 內檔名 | 用途 | 尺寸 | 產生程式 | 需求書章節 |
|---|---|---|---|---|
| `preview_hud.png` | HUD 排版示意（來源包額外版本） | 1440 × 810 px | 未找到 | 素材需求書 v1.4：UI |
| `preview_room.png` | 房間排版示意（來源包額外版本） | 1440 × 810 px | 未找到 | 素材需求書 v1.4：UI |

`SourceAssets/OriginalBundles/new_models-source.7z` 是保留的原始模型套件；不清除或取代尚未驗證其完整提取內容的原始封存檔。`SourceAssets/LegacyUnitySnapshot/` 原有 370 個 Unity 資產快照檔案（含根目錄 `Assets.meta`），已移出混雜的來源封裝資料夾；移除 246 個與現行 `Assets/` 位元組相同的副本、一份重複戰機目錄及 69 個失去對應資產／資料夾的 `.meta` sidecar，僅保留 54 個非重複來源／有效 sidecar（含舊模型、貼圖、程式與設定）供參考，且不會被 Unity 匯入。

## 程式與設定維護

- 遊戲 C# 維持一個主要職責一個類別，依功能放在 `Assets/AirCombat/Scripts/`、`Editor/` 或對應素材資料夾；修改前搜尋呼叫端與 Unity 序列化引用。
- 音訊規格、UI 尺寸倍率及色盤集中在 `AirCombat-Unity-Export/AssetPipeline/config/asset-settings.json`。戰機速度／規格及遊戲戰鬥數值分別維護於 `fighters.json`、`maneuver_tuning.json`、`weapons.json`、`vfx_presets.json` 等既有資料檔，不在不同程式重複硬編碼。
- 註解只說明不明顯的設計原因；不要用註解重述程式步驟。
- 改動素材來源或設定後，執行上方建置命令，確認清單尺寸／時長正確且檔案雜湊與來源一致；修改 Unity 專案後，另以指定 Unity 版本重新匯入並檢查 Console。

## 路徑與檔名對照

未執行引擎引用檔名改名。下列為路徑整理，檔名與 WAV 位元組內容均未改變：

| 舊路徑 | 新路徑 | 相依更新 |
|---|---|---|
| `AirCombat-Unity-Export/UnityProject/Assets/ExportTools/Editor/WindowsPlayerBuild.cs` | `Assets/ExportTools/Editor/WindowsPlayerBuild.cs` | 同時保留 `.meta` GUID，並將 Windows 建置腳本指向儲存庫根目錄。 |
| `yamato_fix/audio/*.wav` | `SourceAssets/YamatoAudio/*.wav` | 無遊戲執行時引用；文件保留來源用途及限制。 |
| `空戰遊戲_素材包_來源/Assets/` | `SourceAssets/LegacyUnitySnapshot/` | 唯讀舊版來源；移除經雜湊驗證的重複檔，不由 Unity 載入。 |
| `空戰遊戲_素材包_來源/files.zip` | `SourceAssets/OriginalBundles/AirCombat-Assets-Source-v1.4.zip` | 只移動並採一致封存名稱；內容未變。 |
| `空戰遊戲_素材包_來源/new_models (1).7z` | `SourceAssets/OriginalBundles/new_models-source.7z` | 只移動並去除下載副本編號；封存內容未變。 |
