# 無法重現或待查核來源

以下項目是檢查目前專案與 `SourceAssets/` 後仍無法確認的內容。它們被列出而不是以新內容替代。

| 項目 | 現況 | 交接處理 |
|---|---|---|
| 原始音樂/曲目產生器 | 找不到產生程式與隨機種子 | 保留現有 MP3/OGG 位元組；不可重新合成或改變曲目順序。 |
| 原始點陣圖/預覽圖繪製程式 | 找不到產生程式 | 保留現有 PNG/JPG/DDS；不可以新圖替代。 |
| `fighter_game_models/*.zip` | 原始外部 ZIP 不在保留來源中 | 目前 Unity 模型可使用，但作者/授權與原始封存內容待確認。 |
| `Sound Effects` 原始資料夾 | 原始相鄰資料夾不在保留來源中 | 目前保留的執行音效僅能追溯到 `ASSET_CREDITS.md` 的原始註記。 |
| 舊版 Unity 素材快照 | 保留於 `SourceAssets/LegacyUnitySnapshot/` | 僅供比對與復原；不得當作第二份執行資產載入。 |
| `SourceAssets/OriginalBundles/new_models-source.7z` 內部項目 | 封存檔在，但未以工具驗證所有內部路徑 | 使用已匯入的 Unity 資產；需要追溯時先解壓到外部暫存位置並記錄雜湊。 |

## 不可推定的資訊

- 作者、授權、原始網址與再散布限制未知時，一律記為 `Unknown`。
- 檔案尺寸可以由 `ASSET_INVENTORY.csv` 的 `bytes` 欄位確認；Unity 匯入後的貼圖尺寸與音訊長度若未量測，清單標示為 `not measured`，不可憑檔名猜測。
- 引擎引用改名必須先寫入 `ASSET_RENAME_MAP.csv`，並以 Unity Console / Prefab 依賴檢查確認，不能只依 Git 的 rename 偵測判定安全。
