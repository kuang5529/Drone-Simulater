using System.Collections;
using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using ZXing;

/// <summary>
/// QR 偵搜任務：按空白鍵（Main 的 MissionStart）後顯示選定配置的 QR；
/// 無人機碰到 QR 的偵測球 → 顯示 FPV 中央方框並暫時隱藏圓環提示 → 方框內解碼成功並持續 requiredDetectTime 秒
/// → 計數，顯示 "Scan successful! X targets remaining" → 掃完全部後結束任務（交給 Main 的既有結束流程）。
/// 不更動任何無人機控制程式。
/// </summary>
[DefaultExecutionOrder(1500)]
public class QRScanMissionManager : MonoBehaviour
{
    [Header("受測者與資料夾")]
    [Tooltip("必填，未填寫時無法按空白鍵開始任務。資料夾：<Logs Root Folder>/<受測者>/<AR條件>_<QR配置>/Trial_NN/")]
    public string participantName = "";
    [Tooltip("相對於專案根目錄（Build 版為執行檔所在資料夾的上一層）；也可填絕對路徑")]
    public string logsRootFolder = "Logs";
    [Tooltip("任務開始後鎖定並隱藏的 AR 條件選單（不會停用物件，AR 顯示不受影響）")]
    public TMP_Dropdown arConditionDropdown;
    public string missingNameMessage = "Participant name is not set";

    [Header("場景參照")]
    public Main mission;
    public DroneController droneController;
    public ConcentricCirclesManager ringManager;

    [Header("QR 配置（每組底下放 QRTarget）")]
    public List<GameObject> layouts = new List<GameObject>();
    [Min(0)] public int selectedLayout = 0;

    [Header("偵搜 UI")]
    public RawImage fpvScreen;                 // 顯示 FPV RenderTexture 的 RawImage
    public RectTransform scanSquare;           // 250px 方框（放在 fpvScreen 底下、置中）
    public TMP_Text successText;
    public TMP_Text targetsLeftText;

    [Header("偵測設定（參考 VR 專案）")]
    [Min(0.1f)] public float requiredDetectTime = 2f;   // QR 需在方框內持續的秒數
    [Min(0.02f)] public float decodeInterval = 0.1f;
    [Min(0.1f)] public float lostTolerance = 0.5f;      // 解碼中斷超過此秒數就重新計時
    [Min(0.5f)] public float successMessageSeconds = 2f;
    public string successFormat = "Scan successful! {0} targets remaining";
    public string successFormatSingular = "Scan successful! {0} target remaining";
    public string targetsLeftFormat = "Targets left: {0}";

    [Header("任務結束")]
    [Tooltip("開啟時，任務結束改為「掃完全部 QR」，不再以 Main.EndLine 判定。")]
    public bool finishWhenAllScanned = true;

    /// <summary>一次成功掃描的時間資訊（時間皆為 Time.realtimeSinceStartupAsDouble）。</summary>
    public struct ScanRecord
    {
        public QRTarget target;
        public int order;                    // 第幾個被掃到（1 起算）
        public int triggerTargetId;          // 觸發方框的掃描區所屬 QR
        public double squareShownTime;       // 方框出現 = 圓環提示隱藏
        public double firstAnyDecodeTime;    // 方框出現後第一次解出任何 QR（-1 = 無）
        public double streakStartTime;       // 成功那次連續解碼的起點
        public double successTime;
        public int wrongDecodes;             // 方框內解到「已掃過／不在本配置」的 QR 次數
        public int streakResets;             // 對準後又中斷、重新計時的次數
    }

    public event System.Action MissionBegan;
    public event System.Action<int, double> SquareShown;     // (triggerTargetId, realtime)
    public event System.Action<double> SquareHidden;
    public event System.Action<ScanRecord> TargetScanned;
    public event System.Action<bool> MissionEnded;           // true = 全部掃完

    public IReadOnlyList<QRTarget> ActiveTargets => activeTargets;
    private bool endAnnounced;
    public bool IsStarted { get; private set; }
    public bool IsCompleted { get; private set; }
    public bool IsScanning => scanSquare != null && scanSquare.gameObject.activeSelf;
    public int ScannedCount { get; private set; }
    public int TotalTargets => activeTargets.Count;

    private readonly List<QRTarget> activeTargets = new List<QRTarget>();
    private readonly List<GameObject> hiddenRings = new List<GameObject>();
    private IBarcodeReader reader;
    private Texture2D readTex;
    private SphereCollider droneSphere;
    // 掃描判定用真實時間（不受幀率影響），受測者實際需對準 requiredDetectTime 秒
    private double nextDecodeTime;
    private int candidateId = -1;
    private double candidateSince;
    private double candidateLastSeen;
    private static double Now => Time.realtimeSinceStartupAsDouble;
    private Coroutine messageRoutine;
    private double squareShownRealtime = -1, firstAnyDecodeRealtime = -1, streakStartRealtime = -1;
    private int triggerTargetId = -1, wrongDecodes, streakResets;

    /// <summary>無人機機身球形碰撞體（世界座標中心、半徑）。</summary>
    public bool TryGetDroneSphere(out Vector3 center, out float radius)
    {
        center = Vector3.zero; radius = 0f;
        if (!droneController) return false;
        if (!droneSphere) droneSphere = droneController.GetComponent<SphereCollider>();
        center = droneSphere ? droneSphere.bounds.center : droneController.transform.position;
        radius = droneSphere ? droneSphere.bounds.extents.x : 0.05f;
        return true;
    }

    private void Start()
    {
        var r = new BarcodeReader { AutoRotate = true };
        r.Options.TryInverted = true;
        r.Options.TryHarder = true;
        r.Options.PossibleFormats = new List<BarcodeFormat> { BarcodeFormat.QR_CODE };
        reader = r;
        if (droneController) droneSphere = droneController.GetComponent<SphereCollider>();
        foreach (var l in layouts) if (l) l.SetActive(false);
        SetUI(false);
        if (finishWhenAllScanned && mission) mission.EndLine = float.PositiveInfinity;
        if (mission) mission.CanStartMission = CanStartMission;
        if (!HasParticipantName) Debug.LogWarning("[QRMission] Participant name is empty: the mission cannot be started until it is filled in.", this);
    }

    // ---------------- 受測者與資料夾 ----------------
    public bool HasParticipantName => !string.IsNullOrWhiteSpace(participantName);
    public string ParticipantFolderName => HasParticipantName ? SanitizeFolderName(participantName) : "Unnamed";
    public string SelectedLayoutName =>
        selectedLayout >= 0 && selectedLayout < layouts.Count && layouts[selectedLayout] ? layouts[selectedLayout].name : "QRLayout_" + (selectedLayout + 1);
    public string LogsRootPath => Path.GetFullPath(Path.IsPathRooted(logsRootFolder)
        ? logsRootFolder : Path.Combine(Application.dataPath, "..", string.IsNullOrWhiteSpace(logsRootFolder) ? "Logs" : logsRootFolder));
    public string ConditionFolderName(string arCondition) => SanitizeFolderName(arCondition) + "_" + SanitizeFolderName(SelectedLayoutName);

    /// <summary>已按下空白鍵且通過檢查（任務將在 Start 畫面後開始）；此時條件已鎖定。</summary>
    public bool IsStartRequested { get; private set; }

    private bool CanStartMission()
    {
        if (HasParticipantName)
        {
            // 按下空白鍵的當下就鎖定條件：AR 條件與 QR 配置選單立即消失、不可再更改
            IsStartRequested = true;
            LockARConditionDropdown();
            return true;
        }
        Debug.LogError("[QRMission] Cannot start: set 'Participant Name' on QRScanMissionManager first.", this);
        if (successText)
        {
            if (messageRoutine != null) StopCoroutine(messageRoutine);
            messageRoutine = StartCoroutine(ShowMessage(missingNameMessage));
        }
        return false;
    }

    /// <summary>建立 &lt;root&gt;/&lt;受測者&gt;/&lt;AR條件&gt;_&lt;QR配置&gt;/Trial_NN（NN 接續該條件已有的最大編號）。</summary>
    public string CreateTrialFolder(string arCondition)
    {
        string condDir = Path.Combine(LogsRootPath, ParticipantFolderName, ConditionFolderName(arCondition));
        Directory.CreateDirectory(condDir);
        int max = 0;
        foreach (string d in Directory.GetDirectories(condDir, "Trial_*"))
            if (int.TryParse(Path.GetFileName(d).Substring("Trial_".Length), out int n) && n > max) max = n;
        string trial = Path.Combine(condDir, "Trial_" + (max + 1).ToString("00"));
        Directory.CreateDirectory(trial);
        return trial;
    }

    /// <summary>沒有開始任務就結束時的存放位置：&lt;root&gt;/&lt;受測者&gt;/_NotStarted/Session_&lt;id&gt;。</summary>
    public string CreateNotStartedFolder(string sessionId)
    {
        string dir = Path.Combine(LogsRootPath, ParticipantFolderName, "_NotStarted", "Session_" + sessionId);
        Directory.CreateDirectory(dir);
        return dir;
    }

    public static string SanitizeFolderName(string name)
    {
        if (string.IsNullOrWhiteSpace(name)) return "_";
        var invalid = Path.GetInvalidFileNameChars();
        var chars = name.Trim().ToCharArray();
        for (int i = 0; i < chars.Length; i++)
            if (System.Array.IndexOf(invalid, chars[i]) >= 0) chars[i] = '_';
        string result = new string(chars).TrimEnd('.', ' ');
        return result.Length == 0 ? "_" : result;
    }

    private void LockARConditionDropdown()
    {
        if (!arConditionDropdown) return;
        arConditionDropdown.Hide();
        arConditionDropdown.interactable = false;
        var group = arConditionDropdown.GetComponent<CanvasGroup>();
        if (!group) group = arConditionDropdown.gameObject.AddComponent<CanvasGroup>();
        group.alpha = 0f;
        group.interactable = false;
        group.blocksRaycasts = false;
    }

    public void SelectLayout(int index)
    {
        if (IsStarted || IsStartRequested) return;   // 按下空白鍵後配置已鎖定
        selectedLayout = Mathf.Clamp(index, 0, Mathf.Max(0, layouts.Count - 1));
    }

    private void Update()
    {
        if (!mission || IsCompleted) return;

        if (!IsStarted)
        {
            if (mission.IsMissionStarted) BeginMission();
            else return;
        }

        if (mission.IsMissionFinished)
        {
            if (IsScanning) HideSquare();
            if (!endAnnounced) { endAnnounced = true; MissionEnded?.Invoke(false); }
            return;
        }

        if (!IsScanning)
        {
            QRTarget touched = FirstTouchedTarget();
            if (touched != null) ShowSquare(touched.id);
            return;
        }

        if (Now < nextDecodeTime) return;
        nextDecodeTime = Now + decodeInterval;

        bool decoded = TryDecode(out int id);
        if (decoded && firstAnyDecodeRealtime < 0) firstAnyDecodeRealtime = Now;
        if (decoded && FindUnscanned(id) != null)
        {
            // 只有「解碼失敗持續超過 lostTolerance」才算中斷（在下方 else 分支處理），
            // 幀與幀之間的空檔（低幀率）不會打斷對準計時。
            if (id != candidateId)
            {
                if (candidateId != -1) streakResets++;
                candidateId = id;
                candidateSince = Now;
                streakStartRealtime = candidateSince;
            }
            candidateLastSeen = Now;
            if (Now - candidateSince >= requiredDetectTime) OnScanSuccess(FindUnscanned(id));
        }
        else
        {
            if (decoded) wrongDecodes++;
            if (candidateId != -1 && Now - candidateLastSeen > lostTolerance)
            {
                candidateId = -1;      // 對準中斷 → 重新計時
                streakResets++;
            }
        }
    }

    private void BeginMission()
    {
        IsStarted = true;
        activeTargets.Clear();
        for (int i = 0; i < layouts.Count; i++)
        {
            if (!layouts[i]) continue;
            bool on = i == selectedLayout;
            layouts[i].SetActive(on);
            if (on)
                foreach (var t in layouts[i].GetComponentsInChildren<QRTarget>(true))
                {
                    t.ResetScan();
                    activeTargets.Add(t);
                }
        }
        ScannedCount = 0;
        if (targetsLeftText)
        {
            targetsLeftText.gameObject.SetActive(true);
            targetsLeftText.text = string.Format(targetsLeftFormat, activeTargets.Count);
        }
        Debug.Log("[QRMission] Started layout " + (selectedLayout + 1) + " with " + activeTargets.Count + " targets.");
        LockARConditionDropdown();
        MissionBegan?.Invoke();
    }

    private QRTarget FirstTouchedTarget()
    {
        if (!TryGetDroneSphere(out Vector3 c, out float r)) return null;
        foreach (var t in activeTargets)
            if (t && !t.IsScanned && t.gameObject.activeInHierarchy && t.Touches(c, r)) return t;
        return null;
    }

    private QRTarget FindUnscanned(int id)
    {
        foreach (var t in activeTargets)
            if (t && !t.IsScanned && t.id == id) return t;
        return null;
    }

    private bool TryDecode(out int id)
    {
        id = -1;
        if (!fpvScreen || !(fpvScreen.texture is RenderTexture rt) || !scanSquare) return false;

        float uiToTex = rt.width / Mathf.Max(1f, fpvScreen.rectTransform.rect.width);
        int size = Mathf.Clamp(Mathf.RoundToInt(scanSquare.rect.width * uiToTex), 16, Mathf.Min(rt.width, rt.height));
        Vector2 offset = scanSquare.anchoredPosition * uiToTex;
        int x = Mathf.Clamp(Mathf.RoundToInt(rt.width / 2f + offset.x - size / 2f), 0, rt.width - size);
        int y = Mathf.Clamp(Mathf.RoundToInt(rt.height / 2f + offset.y - size / 2f), 0, rt.height - size);

        if (readTex == null || readTex.width != size)
        {
            if (readTex) Destroy(readTex);
            readTex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        }

        RenderTexture prev = RenderTexture.active;
        RenderTexture.active = rt;
        readTex.ReadPixels(new Rect(x, y, size, size), 0, 0, false);
        readTex.Apply(false);
        RenderTexture.active = prev;

        try
        {
            var result = reader.Decode(readTex.GetPixels32(), size, size);
            return result != null && int.TryParse(result.Text.Trim(), out id);
        }
        catch (System.Exception e)
        {
            Debug.LogWarning("[QRMission] decode failed: " + e.Message);
            return false;
        }
    }

    private void OnScanSuccess(QRTarget target)
    {
        target.MarkScanned();
        ScannedCount++;
        var record = new ScanRecord
        {
            target = target,
            order = ScannedCount,
            triggerTargetId = triggerTargetId,
            squareShownTime = squareShownRealtime,
            firstAnyDecodeTime = firstAnyDecodeRealtime,
            streakStartTime = streakStartRealtime,
            successTime = Time.realtimeSinceStartupAsDouble,
            wrongDecodes = wrongDecodes,
            streakResets = streakResets
        };
        TargetScanned?.Invoke(record);
        int left = Mathf.Max(0, activeTargets.Count - ScannedCount);
        Debug.Log("[QRMission] Scanned QR " + target.id + ", " + left + " left.");
        HideSquare();

        if (targetsLeftText) targetsLeftText.text = string.Format(targetsLeftFormat, left);
        if (successText)
        {
            if (messageRoutine != null) StopCoroutine(messageRoutine);
            messageRoutine = StartCoroutine(ShowMessage(string.Format(left == 1 ? successFormatSingular : successFormat, left)));
        }

        if (left == 0)
        {
            IsCompleted = true;
            if (!endAnnounced) { endAnnounced = true; MissionEnded?.Invoke(true); }
            // 交給 Main 既有的結束流程（降落、Task1FinishedUI、logger 的 Landing: MissionEnd）
            if (finishWhenAllScanned && mission) mission.EndLine = float.NegativeInfinity;
        }
    }

    private IEnumerator ShowMessage(string msg)
    {
        successText.text = msg;
        successText.gameObject.SetActive(true);
        yield return new WaitForSeconds(successMessageSeconds);
        successText.gameObject.SetActive(false);
        messageRoutine = null;
    }

    private void ShowSquare(int triggerId)
    {
        candidateId = -1;
        candidateLastSeen = -999.0;
        triggerTargetId = triggerId;
        squareShownRealtime = Time.realtimeSinceStartupAsDouble;
        firstAnyDecodeRealtime = -1; streakStartRealtime = -1;
        wrongDecodes = 0; streakResets = 0;
        scanSquare.gameObject.SetActive(true);
        SetRingsVisible(false);
        SquareShown?.Invoke(triggerId, squareShownRealtime);
    }

    private void HideSquare()
    {
        candidateId = -1;
        bool wasShown = scanSquare && scanSquare.gameObject.activeSelf;
        if (scanSquare) scanSquare.gameObject.SetActive(false);
        SetRingsVisible(true);
        if (wasShown) SquareHidden?.Invoke(Time.realtimeSinceStartupAsDouble);
    }

    private void SetRingsVisible(bool visible)
    {
        if (!visible)
        {
            hiddenRings.Clear();
            if (!ringManager || !ringManager.FPVcamera) return;
            foreach (Transform ch in ringManager.FPVcamera)
                if (ch.name.StartsWith("Ring_") && ch.gameObject.activeSelf)
                {
                    ch.gameObject.SetActive(false);
                    hiddenRings.Add(ch.gameObject);
                }
        }
        else
        {
            foreach (var g in hiddenRings) if (g) g.SetActive(true);
            hiddenRings.Clear();
        }
    }

    private void SetUI(bool on)
    {
        if (scanSquare) scanSquare.gameObject.SetActive(on);
        if (successText) successText.gameObject.SetActive(on);
        if (targetsLeftText) targetsLeftText.gameObject.SetActive(on);
    }

    private void OnDestroy()
    {
        if (readTex) Destroy(readTex);
    }
}
