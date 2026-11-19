# 無人機 AR 條件整合版 v3

使用 Unity 2022.3.23f1 開啟專案，開啟 `Assets/Scenes/AR_Conditions.unity`，按 Play。

畫面上方是 AR 條件選單，原本左側 Test / Layout 選單仍控制障礙配置。

| 條件 | FPV 提示 | TPV 提示 |
| --- | --- | --- |
| Basic | 關 | 關 |
| FPVAR | 開 | 關 |
| TPVAR | 關 | 開 |
| BothAR | 開 | 開 |

初始為 Basic。條件選單可反覆切換，不重設飛行狀態。兩個相機畫面持續保留。

## 遮擋與半透明圓環

這一版將第一版的永遠置頂顯示，改成保留深度的兩次繪製：

- 未被遮住：正常白色／紅色線條，不透明度 100%。
- 被場景遮住：同色線條，不透明度預設 25%。
- 依每一小段線條實際的深度判定，不是整個圓環一起淡化。
- 白色外圈警戒加粗、紅色內圈危險加粗，及 15/30 cm 半徑均保留。

可在 `ConcentricCircleManager` 的 `ConcentricCirclesManager` 元件調整 `Occluded Opacity`；0 代表完全隱藏遮擋部分、1 代表遮擋部分仍全不透明。

`ARConditionController` 統一控制兩個相機的 AR 圖層遮罩。圓環在各自相機中與環境一起渲染，使用環境已有的深度；已移除會清除深度的額外 FPVAR / TPVAR 相機。`TPV_AR` 保留為共用 AR 圖層名稱。`CurrentCondition`、`SetCondition()` 與 `ConditionChanged` 仍可供後續功能使用。

Shader 為 `Assets/Resources/AR/OcclusionAwareRing.shader`：可見部分 `ZTest LEqual`、遮擋部分 `ZTest Greater`，兩者不寫入深度。遮擋依可寫入深度的場景幾何判定；目前 Standard 不透明障礙物受支援。

影片連結未能讀取；此效果根據需求描述實作，未宣稱已逐格比對影片。

## 近距離障礙表面修正

相機偏移為機體上方 8.5 cm、前方 5 cm；機體碰撞球世界半徑約 5.6 cm，因此相機可能先於機體碰撞球進入障礙。新增 `CameraGeometryGuard`，在原相機跟隨器之後執行：

1. 用涵蓋近裁切面四角的球體檢查相機淨空。
2. 從機體位置到預期相機位置進行球體掃描，避免偏移跨過實體表面。
3. 若已進入表面，使用 `ComputePenetration` 的最小分離方向修正相機。
4. 排除觸發區域、機體自身與相機自身，只修正相機位置，不推動無人機。

此修正也加在練習場景。參數 `Minimum Clearance` 預設 0.015 m、`Skin` 為 0.002 m。極窄且無法容納相機淨空球的空間，可能無法同時滿足所有表面的分離約束；迭代上限預設 8 次。

障礙物網格增加反向三角面及對應內側法線，避免從內側觀看時因背面剔除而出現整片消失。原 BoxCollider、障礙尺寸與紋理保留。所有障礙共用雙面網格和材質，並於結束時釋放。

FPV / TPV 的遠裁切面改為 100 m，足以覆蓋目前任務空間；FPV 近裁切面仍為 0.01 m。正常的近距離透視放大與視野外裁切不會被移除。

注意：相機防穿入會在接近表面時局部修正 FPV 位置，既有 CSV 記錄的是修正後的實際 FPV 相機位置。距離警示本來就以地面附近 Y=0.01 m 判定，此規則仍保留。

## 場景整理

僅保留：

- `Assets/Scenes/AR_Conditions.unity`：正式整合場景，Build Settings 第一個場景。
- `Assets/Scenes/0_Practice.unity`：練習場景，Build Settings 第二個場景。

已刪除工作副本中的 Scene 1–6、舊 Demo Scene 及相應 meta；原始 D 槽專案未修改。原 Scene 7 改名為 AR_Conditions，保留其 GUID。沒有刪除其他材質、模型或資料檔。

舊 C 鍵切換相機功能在正式整合場景停用，以確保雙畫面持續顯示。

## 毫秒時間與逐 frame 飛行紀錄（v3）

正式與練習場景均已啟用逐 frame 記錄。從場景開始執行記到停止 Play Mode／離開場景，包括任務前和任務後；不是只在事件發生時取樣。

記錄目錄預設為 `C:\Drone\Simulator_outofRangeLogger\yyyyMMdd`，可在 OutofRangeLogger 的 Base Folder Path 調整。每次啟用產生一組不同名檔案，避免同一毫秒啟動時覆寫：

- `Simulator_yyyyMMdd_HHmmss_fff_隨機碼.csv`：原有事件紀錄，Timestamp 改成毫秒。
- `Simulator_yyyyMMdd_HHmmss_fff_隨機碼_Trajectory.csv`：逐 frame 的 FPV 世界位置與姿態。

兩種檔案的 Timestamp 均使用含時區的 ISO 8601 格式，例如 `2026-11-19T10:20:30.123+08:00`。毫秒格式不等於硬體時間同步精度；不同 frame 可能有相同的毫秒時間，但仍會完整保留，請搭配 Frame、ElapsedSeconds 排序與計算間隔。

| 軌跡欄位 | 意義 |
| --- | --- |
| Timestamp | 系統時間，含毫秒與時區 |
| ElapsedSeconds | 此次記錄開始後經過的秒數，使用不受 timeScale 影響的 realtimeSinceStartupAsDouble |
| Frame | Unity 的 frameCount |
| PositionX / PositionY / PositionZ | FPV 相機世界座標，單位 m，可繪製飛行軌跡 |
| RotationX / RotationY / RotationZ / RotationW | FPV 相機世界旋轉四元數，順序 x,y,z,w |
| EulerX / EulerY / EulerZ | Unity 世界旋轉歐拉角，單位度；可能在 0/360° 跳變 |
| ARCondition | Basic / FPVAR / TPVAR / BothAR；練習場景為 Practice |
| MissionPhase | BeforeStart / Running / Finished；練習場景為 Practice |
| IsFlying | 1 表示飛行狀態，0 表示非飛行 |
| CameraAdjusted | 1 表示此 frame 相機被防穿入程式修正 |

逐 frame 紀錄在 LateUpdate、執行順序 2000 取樣，晚於相機跟隨與相機防穿入，記錄最終實際顯示的相機位置／姿態，不是 FixedUpdate 的物理更新頻率。採樣率取決於實際 FPS，沒有另外限為固定 Hz。

如只分析正式任務，篩選 `MissionPhase == Running`；若只分析飛行中的部分，可再篩選 `IsFlying == 1`。軌跡先依 Frame 或 ElapsedSeconds 排序，以 Position 三欄繪圖；需要方向時優先使用四元數，避免歐拉角的 0/360° 跳變。座標與四元數保留 Unity 世界座標定義，匯入其他座標系時需自行做一致的軸與旋轉轉換。

ARCondition 記錄在每筆軌跡資料中，切換條件後的後續 frame 會帶新條件；原事件檔保留 9 個欄位，沒有另加條件欄位。測試 CSV 為合成資料，不是實際實驗記錄。

檔案持續開啟並緩衝寫入，預設每 1 秒 Flush；事件發生、失去焦點、暫停、停用與結束時亦會 Flush 或關閉。正常結束會寫出最後的緩衝資料；若程式或電腦異常中止，尚未 Flush 的尾端資料仍可能遺失。寫入錯誤會在 Console 顯示，該 logger 停止繼續寫入，避免每 frame 重複報錯。

CSV 使用固定小數點與 UTF-8，已測試法文小數逗號環境、毫秒／時區、同毫秒多 frame、四元數欄位順序、CSV 引號、Flush、結束時寫出、重複 Dispose，以及同毫秒 session 不覆寫。全部 C# 腳本重新編譯通過；尚未在 Unity Play Mode 驗證實際逐 frame 更新。

## 驗證與使用限制

- 使用 Unity 2022.3.23f1 的 Roslyn 編譯器，配合 Unity 引擎與原套件 DLL，編譯全部 C# 與 Editor 腳本通過。
- 正式場景 348 個、練習場景 291 個序列化物件的本地 fileID 引用已檢查。
- 場景與 Build Settings 引用、Shader 資源路徑、四種條件與相機圖層切換已靜態檢查。
- 自動啟動 Unity 的授權 IPC 連線失敗，尚未完成 Unity 匯入、Shader 實際編譯、Play Mode 與目視驗證。請首次開啟後檢查 Console 及畫面。

可從 Unity 選單執行 `Drone/Validate AR scene (enters Play Mode)`，檢查四種條件、雙面網格、相機被實體包住時的分離，以及條件選單重新展開。驗證會進入 Play Mode 並暫時改動測試物件，結束後退出，不儲存測試變動；執行前會提示儲存未儲存場景。命令列入口為 `-executeMethod ARUnifiedSetup.Validate`。

Build Settings 雖已整理，原障礙 CSV 仍透過 Assets 相對路徑讀取，因此這份交付以 Unity Editor 使用為主，尚未處理獨立執行檔的 CSV 打包。
