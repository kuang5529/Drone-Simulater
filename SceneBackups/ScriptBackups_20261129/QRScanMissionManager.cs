using System.Collections;
using System.Collections.Generic;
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
    private float nextDecodeTime;
    private int candidateId = -1;
    private float candidateSince;
    private float candidateLastSeen;
    private Coroutine messageRoutine;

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
    }

    public void SelectLayout(int index)
    {
        if (IsStarted) return;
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
            return;
        }

        if (!IsScanning)
        {
            if (AnyTargetTouched()) ShowSquare();
            return;
        }

        if (Time.time < nextDecodeTime) return;
        nextDecodeTime = Time.time + decodeInterval;

        if (TryDecode(out int id) && FindUnscanned(id) != null)
        {
            if (id != candidateId || Time.time - candidateLastSeen > lostTolerance)
            {
                candidateId = id;
                candidateSince = Time.time;
            }
            candidateLastSeen = Time.time;
            if (Time.time - candidateSince >= requiredDetectTime) OnScanSuccess(FindUnscanned(id));
        }
        else if (Time.time - candidateLastSeen > lostTolerance)
        {
            candidateId = -1;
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
    }

    private bool AnyTargetTouched()
    {
        if (!droneController) return false;
        Vector3 c = droneSphere ? droneSphere.bounds.center : droneController.transform.position;
        float r = droneSphere ? droneSphere.bounds.extents.x : 0.05f;
        foreach (var t in activeTargets)
            if (t && !t.IsScanned && t.gameObject.activeInHierarchy && t.Touches(c, r)) return true;
        return false;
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

    private void ShowSquare()
    {
        candidateId = -1;
        candidateLastSeen = -999f;
        scanSquare.gameObject.SetActive(true);
        SetRingsVisible(false);
    }

    private void HideSquare()
    {
        candidateId = -1;
        if (scanSquare) scanSquare.gameObject.SetActive(false);
        SetRingsVisible(true);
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
