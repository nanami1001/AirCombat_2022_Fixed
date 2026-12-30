# 變更紀錄

## 2026-12-30 — 交接整理

- 新增專案目錄、命名、版本、設定維護及單指令素材重建規範。
- 將來源包 v1.4 需求書整理至文件目錄；素材封裝器新增逐檔 CSV 清單、來源檔／產生器欄位及需求段落對照。
- 明確標記「原始媒體可封裝、原始產生器不可重現」；保留所有曲目、圖像及原始封存檔內容。
- 將封裝輸出固定為既有 `AirCombat-Assets-v1.4.zip` 名稱，避免產生另一份相同版本封存檔。
- 將唯一 Windows 建置工具遷回根目錄 Unity 專案，保留其 `.meta` GUID 並更新建置路徑；移除重複的匯出 Unity 專案及過期專案 ZIP。
- 將四個獨有 Yamato WAV 原始音效移至 `SourceAssets/YamatoAudio/`，保留位元組內容並補上長度／用途清單。
- 將原始 ZIP／7z 移至 `SourceAssets/OriginalBundles/`，SHA-256 保持不變；移除素材 ZIP 的展開副本並保留其中未納入 v1.4 的兩張額外預覽圖。
- 將已追蹤的舊 Unity `Assets` 快照移至 `SourceAssets/LegacyUnitySnapshot/`；移除 246 個與現行資產完全相同的副本、一份重複 JSON 及 69 個孤立 `.meta`，保留 54 個有用途來源檔案／sidecar。
- 清除 Unity 可重建的 `Library/`、`Logs/` 與 `UserSettings/` 本機資料夾。
- 更新素材授權登錄與舊路徑；標明 fighter_game_models 原始 ZIP、Sound Effects 來源資料夾、音樂產生器與種子均未找到。
- 驗證素材來源與輸出 166/166 SHA-256 相同；重複建置輸出封存雜湊一致。Windows 建置腳本語法及專案路徑已驗證；Unity 重新匯入／Play Mode 未執行。
- 未改動 Unity 場景、曲目、圖像或引擎引用檔名。
