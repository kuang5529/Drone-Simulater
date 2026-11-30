using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEngine;

/// <summary>
/// 把一次 session 的分析資料寫進 OutofRangeLogger 建立的 session 資料夾：
///   warning_zones.csv     警戒區（與圓環提示同一判定）每段停留，毫秒
///   collisions.csv        無人機機身實際碰到 obstacle（貨架、柱子、牆）
///   qr_search_segments.csv 每段找 QR 的耗時與路徑長
///   scans.csv             每次進出 QR 掃描區一列；該次造訪掃描成功時，同一列附上
///                         方框出現（＝圓環隱藏）→ 解碼 → 成功的時間；是否重複偵搜
///   session_info.json / summary.json
/// 時間欄位 *_t_ms = 距離 session 開始的毫秒數（與 trajectory.csv 的 ElapsedSeconds 同一時間基準）。
/// 不更動任何無人機控制程式；碰撞是透過執行時掛在無人機上的 DroneCollisionRelay 監聽。
/// </summary>
[DefaultExecutionOrder(2100)]
public class SessionMetricsRecorder : MonoBehaviour
{
    [Header("場景參照（留空會自動尋找）")]
    public OutofRangeLogger logger;
    public Main mission;
    public DroneController droneController;
    public QRScanMissionManager qrMission;
    public ConcentricCirclesManager ringManager;

    [Header("警戒區（與圓環提示相同的判定）")]
    public string obstacleTag = "obstacle";
    public float outerRadius = 0.30f;
    public float innerRadius = 0.15f;
    [Tooltip("開啟時從 ConcentricCirclesManager 讀取圓環半徑，確保與畫面提示一致")]
    public bool syncRadiiFromRingManager = true;

    [Header("碰撞")]
    [Tooltip("同一物件離開後這段時間內又接觸，視為同一次碰撞（避免物理抖動重複計數）")]
    [Min(0f)] public float collisionMergeMs = 100f;

    [Header("輸出")]
    public bool writeEventsToEventCsv = true;
    [Min(0.1f)] public float flushIntervalSeconds = 1f;

    // ---------------- 資料結構 ----------------
    private class WarnInterval { public int episode, level, segment; public double start, end = -1; public string phase, cond, nearest; public Vector3 pos; }
    private class CollisionRec { public int id, contacts, segment; public string obj, part, phase, cond; public double start, end = -1; public float speed; public Vector3 point; }
    private class Segment { public int index, qrId = -1, samples, collisions, warnEpisodes, zoneEntries; public bool completed, hasLast; public double start, end = -1, len3d, lenXZ; public Vector3 endPos; }
    private class ZoneVisit { public int qrId, visitIndex, segment; public double enter, exit = -1; public bool duplicate, scannedDuring; public ScanRow scan; }
    private class ScanRow { public QRScanMissionManager.ScanRecord rec; public int segment, entriesBefore; }

    private readonly List<WarnInterval> warnIntervals = new List<WarnInterval>();
    private readonly List<CollisionRec> collisions = new List<CollisionRec>();
    private readonly Dictionary<string, CollisionRec> activeCollisions = new Dictionary<string, CollisionRec>();
    private readonly List<double> boundaryMs = new List<double>();
    private readonly List<string> boundaryPhase = new List<string>();
    private readonly List<Segment> segments = new List<Segment>();
    private readonly List<ZoneVisit> zoneVisits = new List<ZoneVisit>();
    private readonly Dictionary<QRTarget, ZoneVisit> openVisits = new Dictionary<QRTarget, ZoneVisit>();
    private readonly Dictionary<int, int> visitCounter = new Dictionary<int, int>();
    private readonly List<ScanRow> scans = new List<ScanRow>();
    private readonly Collider[] overlapBuf = new Collider[64];

    // 資料夾在按空白鍵開始任務時才決定；在那之前內容暫存在記憶體
    private DeferredTextFile warnW, colW;
    private string dir;
    private double t0;
    private bool opened, finalized;
    private WarnInterval currentWarn;
    private int warnLevel, warnEpisode;
    private Segment currentSeg;
    private double missionStartMs = -1, missionEndMs = -1;
    private bool missionCompleted;
    private string conditionAtMissionStart = "", layoutName = "";
    private int layoutIndex = -1;
    private DroneCollisionRelay relay;
    private Transform ringOrigin;
    private float nextFlush;

    private static readonly CultureInfo IC = CultureInfo.InvariantCulture;

    public string SessionDirectory => dir;

    // ---------------- 生命週期 ----------------
    private void Start()
    {
        if (!logger) logger = FindObjectOfType<OutofRangeLogger>();
        if (logger)
        {
            if (!mission) mission = logger.mission;
            if (!droneController) droneController = logger.droneController;
        }
        if (!qrMission) qrMission = FindObjectOfType<QRScanMissionManager>();
        if (!ringManager) ringManager = FindObjectOfType<ConcentricCirclesManager>();

        ringOrigin = ringManager && ringManager.FPVcamera ? ringManager.FPVcamera
                   : droneController ? droneController.transform : null;

        if (syncRadiiFromRingManager && ringManager)
        {
            var f = typeof(ConcentricCirclesManager).GetField("radii", BindingFlags.NonPublic | BindingFlags.Instance);
            if (f != null && f.GetValue(ringManager) is float[] r && r.Length >= 2) { outerRadius = r[0]; innerRadius = r[1]; }
        }

        if (droneController)
        {
            relay = droneController.GetComponent<DroneCollisionRelay>();
            if (!relay) relay = droneController.gameObject.AddComponent<DroneCollisionRelay>();
            relay.hideFlags = HideFlags.DontSave;
            relay.CollisionEntered += OnCollisionEntered;
            relay.CollisionExited += OnCollisionExited;
        }

        if (qrMission)
        {
            qrMission.MissionBegan += OnMissionBegan;
            qrMission.SquareShown += OnSquareShown;
            qrMission.SquareHidden += OnSquareHidden;
            qrMission.TargetScanned += OnTargetScanned;
            qrMission.MissionEnded += OnMissionEnded;
        }

        TryOpen();
    }

    private bool TryOpen()
    {
        if (opened) return true;
        if (finalized || !logger || !logger.TryEnsureSession()) return false;
        t0 = logger.SessionStartRealtime;
        warnW = new DeferredTextFile("warning_zones.csv", "episode_id,level,enter_t_ms,exit_t_ms,duration_ms,enter_time,mission_phase,ar_condition,qr_search_segment,enter_x,enter_y,enter_z,nearest_obstacle");
        colW = new DeferredTextFile("collisions.csv", "collision_id,object,part,start_t_ms,end_t_ms,contact_duration_ms,start_time,impact_speed_mps,contact_x,contact_y,contact_z,mission_phase,ar_condition,qr_search_segment");
        logger.PoseRecorded += OnPose;
        logger.EventLogged += OnLoggerEvent;
        logger.SessionClosing += FinalizeSession;
        opened = true;
        return true;
    }

    /// <summary>決定 session 資料夾：logger 的 trajectory/events 與本元件的檔案一起寫進去。</summary>
    private bool BindFolder(string folder)
    {
        if (string.IsNullOrEmpty(folder) || !string.IsNullOrEmpty(dir)) return !string.IsNullOrEmpty(dir);
        try
        {
            if (!logger.BindSessionDirectory(folder)) return false;
            warnW?.Bind(folder);
            colW?.Bind(folder);
            dir = folder;
            return true;
        }
        catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is ArgumentException || e is NotSupportedException)
        {
            Debug.LogError("SessionMetricsRecorder: cannot create session folder '" + folder + "': " + e.Message, this);
            return false;
        }
    }

    private string FallbackFolder()
    {
        try
        {
            if (qrMission) return qrMission.CreateNotStartedFolder(logger ? logger.SessionId : DateTime.Now.ToString("yyyyMMdd_HHmmss", IC));
        }
        catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is ArgumentException || e is NotSupportedException)
        { Debug.LogError("SessionMetricsRecorder: " + e.Message, this); }
        return Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Logs", "_Unassigned", "Session_" + (logger ? logger.SessionId : "unknown")));
    }

    private void Update()
    {
        if (finalized || !TryOpen()) return;
        UpdateWarning();
        UpdateScanZones();
        FlushMergedCollisions(false);

        if (mission && mission.IsMissionFinished && missionStartMs >= 0 && missionEndMs < 0)
        {
            missionEndMs = NowMs;
            if (currentSeg != null) CloseSegment(false, -1);
            CloseOpenVisits(missionEndMs);   // 掃描區停留只算到任務結束
        }

        if (Time.unscaledTime >= nextFlush)
        {
            nextFlush = Time.unscaledTime + flushIntervalSeconds;
            FlushWriters();
        }
    }

    private void OnDisable() => FinalizeSession();
    private void OnApplicationQuit() => FinalizeSession();
    private void OnDestroy() => FinalizeSession();

    // ---------------- 1. 警戒區 ----------------
    private void UpdateWarning()
    {
        if (!ringOrigin) return;
        int level = InsideRing(innerRadius, out string nearest) ? 2 : InsideRing(outerRadius, out nearest) ? 1 : 0;
        if (level == warnLevel) return;

        double now = NowMs;
        if (currentWarn != null) { currentWarn.end = now; WriteWarn(currentWarn); currentWarn = null; }
        if (level != 0)
        {
            bool newEpisode = warnLevel == 0;
            if (newEpisode)
            {
                warnEpisode++;
                if (currentSeg != null) currentSeg.warnEpisodes++;
            }
            currentWarn = new WarnInterval
            {
                episode = warnEpisode, level = level, start = now, phase = Phase, cond = Cond,
                nearest = nearest, segment = SegIndex, pos = ringOrigin.position
            };
            warnIntervals.Add(currentWarn);
            LogEvent((newEpisode ? "WarningZoneEnter: " : "WarningZoneChange: ") + LevelName(level));
        }
        else
        {
            LogEvent("WarningZoneExit");
        }
        warnLevel = level;
    }

    // 與 ConcentricCirclesManager.IsInsideRing 相同：無人機位置投影到 y = 0.01 的水平距離
    private bool InsideRing(float radius, out string nearest)
    {
        nearest = "";
        Vector3 p = ringOrigin.position;
        p.y = 0.01f;
        int n = Physics.OverlapSphereNonAlloc(p, radius, overlapBuf);
        bool hit = false;
        float best = float.MaxValue;
        for (int i = 0; i < n; i++)
        {
            Collider c = overlapBuf[i];
            if (!c || !c.CompareTag(obstacleTag)) continue;
            hit = true;
            Vector3 cp = (c is MeshCollider mc && !mc.convex) ? c.bounds.ClosestPoint(p) : c.ClosestPoint(p);
            float d = (cp - p).sqrMagnitude;
            if (d < best) { best = d; nearest = GroupName(c); }
        }
        return hit;
    }

    private static string LevelName(int level) => level == 2 ? "15cm" : "30cm";

    // ---------------- 2. 碰撞 ----------------
    private void OnCollisionEntered(Collision c)
    {
        if (!opened || finalized || c.collider == null || !c.collider.CompareTag(obstacleTag)) return;
        string obj = GroupName(c.collider);
        if (activeCollisions.TryGetValue(obj, out CollisionRec rec))
        {
            rec.contacts++;
            rec.end = -1;            // 合併視窗內再次接觸 → 同一次碰撞
            return;
        }
        rec = new CollisionRec
        {
            id = collisions.Count + 1, obj = obj, part = c.collider.name, start = NowMs, contacts = 1,
            speed = c.relativeVelocity.magnitude,
            point = c.contactCount > 0 ? c.GetContact(0).point : droneController.transform.position,
            phase = Phase, cond = Cond, segment = SegIndex
        };
        collisions.Add(rec);
        activeCollisions[obj] = rec;
        if (currentSeg != null) currentSeg.collisions++;
        LogEvent("Collision: " + obj);
    }

    private void OnCollisionExited(Collision c)
    {
        if (!opened || finalized || c.collider == null) return;
        if (!activeCollisions.TryGetValue(GroupName(c.collider), out CollisionRec rec)) return;
        rec.contacts = Mathf.Max(0, rec.contacts - 1);
        if (rec.contacts == 0) rec.end = NowMs;
    }

    private void FlushMergedCollisions(bool all)
    {
        if (activeCollisions.Count == 0) return;
        double now = NowMs;
        List<string> done = null;
        foreach (var kv in activeCollisions)
        {
            if (all && kv.Value.end < 0) kv.Value.end = now;
            if (kv.Value.end >= 0 && (all || now - kv.Value.end > collisionMergeMs))
                (done ??= new List<string>()).Add(kv.Key);
        }
        if (done == null) return;
        foreach (string k in done)
        {
            WriteCollision(activeCollisions[k]);
            activeCollisions.Remove(k);
        }
    }

    private void OnLoggerEvent(string classification, double elapsedMs)
    {
        if (classification == "BoundaryCollision")
        {
            boundaryMs.Add(elapsedMs);
            boundaryPhase.Add(Phase);
        }
    }

    // ---------------- 3. 找 QR 的軌跡與路徑長 ----------------
    private void OnMissionBegan()
    {
        if (!TryOpen()) return;
        missionStartMs = NowMs;
        conditionAtMissionStart = Cond;
        if (qrMission)
        {
            layoutIndex = qrMission.selectedLayout;
            if (layoutIndex >= 0 && layoutIndex < qrMission.layouts.Count && qrMission.layouts[layoutIndex])
                layoutName = qrMission.layouts[layoutIndex].name;
        }
        // 依 QRScanMissionManager 的欄位決定資料夾：<root>/<受測者>/<AR條件>_<QR配置>/Trial_NN
        string folder = null;
        try { folder = qrMission ? qrMission.CreateTrialFolder(conditionAtMissionStart) : null; }
        catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is ArgumentException || e is NotSupportedException)
        { Debug.LogError("SessionMetricsRecorder: cannot create trial folder: " + e.Message, this); }
        if (!BindFolder(folder)) BindFolder(FallbackFolder());
        StartSegment();
        WriteSessionInfo();
    }

    private void StartSegment()
    {
        currentSeg = new Segment { index = segments.Count + 1, start = NowMs };
        segments.Add(currentSeg);
        if (logger) logger.QRSearchSegment = currentSeg.index;   // trajectory.csv 的 QRSearchSegment 欄
        LogEvent("QRSearchSegmentStart: " + currentSeg.index);
    }

    private void CloseSegment(bool completed, int qrId)
    {
        if (currentSeg == null) return;
        currentSeg.end = NowMs;
        currentSeg.completed = completed;
        currentSeg.qrId = qrId;
        currentSeg = null;
        if (logger) logger.QRSearchSegment = 0;
    }

    private void OnPose(CameraPoseSample s)
    {
        if (currentSeg == null) return;
        var p = new Vector3(s.PositionX, s.PositionY, s.PositionZ);
        if (!currentSeg.hasLast) currentSeg.hasLast = true;
        else
        {
            Vector3 d = p - currentSeg.endPos;
            currentSeg.len3d += d.magnitude;
            currentSeg.lenXZ += new Vector2(d.x, d.z).magnitude;
        }
        currentSeg.endPos = p;
        currentSeg.samples++;
    }

    // ---------------- 5. 掃描 ----------------
    private void OnSquareShown(int triggerId, double realtime) => LogEvent("ScanSquareShown(RingsHidden): QR" + triggerId);
    private void OnSquareHidden(double realtime) => LogEvent("ScanSquareHidden(RingsRestored)");

    private void OnTargetScanned(QRScanMissionManager.ScanRecord rec)
    {
        if (!opened || finalized) return;
        int id = rec.target ? rec.target.id : -1;
        scans.Add(new ScanRow
        {
            rec = rec, segment = SegIndex,
            entriesBefore = zoneVisits.Count(v => v.qrId == id && !v.duplicate && v.enter >= 0)
        });
        // 掃描結果併入「掃到它的那次造訪」；若已離開掃描區，併入該 QR 最近一次尚未配對的造訪；
        // 若從未進入該 QR 的掃描區（例如在別的掃描區觸發方框後對準它），另外新增一列（visit_index = 0）。
        ZoneVisit visit = null;
        if (rec.target && openVisits.TryGetValue(rec.target, out ZoneVisit open)) { open.scannedDuring = true; visit = open; }
        else visit = zoneVisits.Where(v => v.qrId == id && v.scan == null && !v.duplicate && v.enter >= 0)
                               .OrderByDescending(v => v.enter).FirstOrDefault();
        if (visit == null)
        {
            visit = new ZoneVisit { qrId = id, visitIndex = 0, enter = -1, exit = -1, segment = SegIndex };
            zoneVisits.Add(visit);
        }
        visit.scan = scans[scans.Count - 1];
        LogEvent("QRScanned: QR" + id);
        CloseSegment(true, id);
        if (qrMission && qrMission.ScannedCount < qrMission.TotalTargets) StartSegment();
    }

    private void OnMissionEnded(bool completed)
    {
        if (completed) missionCompleted = true;
    }

    // ---------------- 6. 掃描區進出 ----------------
    private void UpdateScanZones()
    {
        if (!qrMission || !qrMission.IsStarted || missionEndMs >= 0) return;
        if (!qrMission.TryGetDroneSphere(out Vector3 c, out float r)) return;
        foreach (QRTarget t in qrMission.ActiveTargets)
        {
            if (!t) continue;
            bool inside = t.gameObject.activeInHierarchy && t.Touches(c, r);
            bool isOpen = openVisits.TryGetValue(t, out ZoneVisit v);
            if (inside && !isOpen)
            {
                int idx = visitCounter.TryGetValue(t.id, out int k) ? k + 1 : 1;
                visitCounter[t.id] = idx;
                v = new ZoneVisit { qrId = t.id, visitIndex = idx, enter = NowMs, duplicate = t.IsScanned, segment = SegIndex };
                openVisits[t] = v;
                zoneVisits.Add(v);
                if (currentSeg != null) currentSeg.zoneEntries++;
                LogEvent((v.duplicate ? "DuplicateScanZoneEnter: QR" : "ScanZoneEnter: QR") + t.id);
            }
            else if (!inside && isOpen)
            {
                v.exit = NowMs;
                openVisits.Remove(t);
                LogEvent("ScanZoneExit: QR" + t.id);
            }
        }
    }

    private void CloseOpenVisits(double exitMs)
    {
        foreach (var kv in openVisits.ToList())
        {
            kv.Value.exit = exitMs;
        }
        openVisits.Clear();
    }

    // ---------------- 收尾 ----------------
    private void FinalizeSession()
    {
        if (!opened || finalized) return;
        finalized = true;
        double now = NowMs;
        try
        {
            if (currentWarn != null) { currentWarn.end = now; WriteWarn(currentWarn); currentWarn = null; }
            CloseOpenVisits(now);
            FlushMergedCollisions(true);
            if (currentSeg != null) CloseSegment(false, -1);
            if (missionStartMs >= 0 && missionEndMs < 0 && mission && mission.IsMissionFinished) missionEndMs = now;

            // 沒有開始任務就結束 → <root>/<受測者>/_NotStarted/Session_<id>
            if (string.IsNullOrEmpty(dir)) BindFolder(FallbackFolder());
            if (string.IsNullOrEmpty(dir)) throw new IOException("no session folder");

            WriteSegments();
            WriteScans();
            WriteSessionInfo(now);
            WriteSummary(now);
            Debug.Log("[SessionMetrics] written to " + dir, this);
        }
        catch (Exception e) { Debug.LogException(e, this); }
        finally
        {
            CloseWriters();
            Unsubscribe();
        }
    }

    private void Unsubscribe()
    {
        if (logger)
        {
            logger.PoseRecorded -= OnPose;
            logger.EventLogged -= OnLoggerEvent;
            logger.SessionClosing -= FinalizeSession;
        }
        if (relay)
        {
            relay.CollisionEntered -= OnCollisionEntered;
            relay.CollisionExited -= OnCollisionExited;
        }
        if (qrMission)
        {
            qrMission.MissionBegan -= OnMissionBegan;
            qrMission.SquareShown -= OnSquareShown;
            qrMission.SquareHidden -= OnSquareHidden;
            qrMission.TargetScanned -= OnTargetScanned;
            qrMission.MissionEnded -= OnMissionEnded;
        }
    }

    private void FlushWriters()
    {
        try { warnW?.Flush(); colW?.Flush(); }
        catch (Exception e) when (e is IOException || e is ObjectDisposedException) { Debug.LogWarning(e.Message, this); }
    }

    private void CloseWriters()
    {
        foreach (var w in new[] { warnW, colW })
        {
            try { w?.Dispose(); } catch (Exception) { }
        }
        warnW = colW = null;
    }

    // ---------------- 寫檔 ----------------
    private void WriteWarn(WarnInterval w)
    {
        warnW?.WriteLine(string.Join(",",
            w.episode.ToString(IC), LevelName(w.level), Ms(w.start), Ms(w.end), Ms(w.end - w.start), Wall(w.start),
            E(w.phase), E(w.cond), w.segment.ToString(IC), P(w.pos.x), P(w.pos.y), P(w.pos.z), E(w.nearest)));
    }

    private void WriteCollision(CollisionRec c)
    {
        colW?.WriteLine(string.Join(",",
            c.id.ToString(IC), E(c.obj), E(c.part), Ms(c.start), Ms(c.end), Ms(c.end - c.start), Wall(c.start),
            c.speed.ToString("F3", IC), P(c.point.x), P(c.point.y), P(c.point.z), E(c.phase), E(c.cond), c.segment.ToString(IC)));
    }


    private void WriteSegments()
    {
        var sb = new StringBuilder();
        sb.AppendLine("segment,qr_id,completed,start_t_ms,end_t_ms,duration_ms,path_length_3d_m,path_length_xz_m,samples,collisions,warning_episodes,scan_zone_entries");
        foreach (Segment s in segments)
            sb.AppendLine(string.Join(",",
                s.index.ToString(IC), s.qrId >= 0 ? s.qrId.ToString(IC) : "", s.completed ? "1" : "0",
                Ms(s.start), Ms(s.end), Ms(s.end - s.start), s.len3d.ToString("F4", IC), s.lenXZ.ToString("F4", IC),
                s.samples.ToString(IC), s.collisions.ToString(IC), s.warnEpisodes.ToString(IC), s.zoneEntries.ToString(IC)));
        File.WriteAllText(Path.Combine(dir, "qr_search_segments.csv"), sb.ToString(), new UTF8Encoding(false));
    }

    private void WriteScans()
    {
        var sb = new StringBuilder();
        sb.AppendLine("qr_id,visit_index,enter_t_ms,exit_t_ms,dwell_ms,enter_time,is_duplicate_visit,qr_search_segment," +
                      "scanned,scan_order,trigger_zone_qr_id,square_shown_t_ms,rings_hidden_t_ms,first_decode_t_ms,align_start_t_ms,success_t_ms," +
                      "scan_duration_ms,shown_to_first_decode_ms,align_hold_ms,wrong_decodes,align_resets,repeated_search");
        var rows = zoneVisits.OrderBy(v => v.enter >= 0 ? v.enter : (v.scan != null ? RtMs(v.scan.rec.successTime) : double.MaxValue)).ToList();
        foreach (ZoneVisit v in rows)
        {
            bool repeated = zoneVisits.Any(z => z.qrId == v.qrId && z.duplicate);
            string visitCols = string.Join(",",
                v.qrId.ToString(IC), v.visitIndex.ToString(IC), Ms(v.enter), Ms(v.exit), Ms(Diff(v.exit, v.enter)), Wall(v.enter),
                v.duplicate ? "1" : "0", v.segment.ToString(IC));
            string scanCols;
            if (v.scan != null)
            {
                var r = v.scan.rec;
                double shown = RtMs(r.squareShownTime), first = RtMs(r.firstAnyDecodeTime), align = RtMs(r.streakStartTime), ok = RtMs(r.successTime);
                scanCols = string.Join(",",
                    "1", r.order.ToString(IC), r.triggerTargetId.ToString(IC), Ms(shown), Ms(shown), Ms(first), Ms(align), Ms(ok),
                    Ms(Diff(ok, shown)), Ms(Diff(first, shown)), Ms(Diff(ok, align)), r.wrongDecodes.ToString(IC), r.streakResets.ToString(IC));
            }
            else
            {
                scanCols = "0" + new string(',', 12);
            }
            sb.AppendLine(visitCols + "," + scanCols + "," + (repeated ? "1" : "0"));
        }
        File.WriteAllText(Path.Combine(dir, "scans.csv"), sb.ToString(), new UTF8Encoding(false));
    }

    private void WriteSessionInfo(double nowMs = -1)
    {
        if (string.IsNullOrEmpty(dir)) return;
        var targets = new List<string>();
        float detectR = -1f, qrSize = -1f, reqTime = -1f;
        if (qrMission)
        {
            reqTime = qrMission.requiredDetectTime;
            IEnumerable<QRTarget> list = qrMission.ActiveTargets.Count > 0 ? qrMission.ActiveTargets
                : (qrMission.selectedLayout >= 0 && qrMission.selectedLayout < qrMission.layouts.Count && qrMission.layouts[qrMission.selectedLayout]
                    ? qrMission.layouts[qrMission.selectedLayout].GetComponentsInChildren<QRTarget>(true) : new QRTarget[0]);
            foreach (QRTarget t in list)
            {
                if (!t) continue;
                if (detectR < 0) { detectR = t.detectRadius; qrSize = t.qrSize; }
                Vector3 p = t.transform.position;
                targets.Add(Obj(KV("qr_id", N(t.id)), KV("x", N(p.x)), KV("y", N(p.y)), KV("z", N(p.z)), KV("detect_radius_m", N(t.detectRadius)), KV("qr_size_m", N(t.qrSize))));
            }
        }
        string json = ObjPretty(
            KV("session_id", J(logger ? logger.SessionId : "")),
            KV("participant", J(qrMission ? qrMission.participantName : "")),
            KV("session_folder", J(dir ?? "")),
            KV("start_time", J(logger ? FlightCsvWriter.FormatTimestamp(logger.SessionStartTime) : "")),
            KV("scene", J(UnityEngine.SceneManagement.SceneManager.GetActiveScene().name)),
            KV("unity_version", J(Application.unityVersion)),
            KV("session_duration_ms", nowMs >= 0 ? N(nowMs) : "null"),
            KV("qr_layout_index", N(qrMission ? qrMission.selectedLayout + 1 : -1)),
            KV("qr_layout_name", J(!string.IsNullOrEmpty(layoutName) ? layoutName : LayoutNameNow())),
            KV("ar_condition_at_mission_start", J(conditionAtMissionStart)),
            KV("ar_condition_now", J(Cond)),
            KV("settings", Obj(
                KV("warning_outer_radius_m", N(outerRadius)), KV("warning_inner_radius_m", N(innerRadius)),
                KV("warning_definition", J("same as ring cue: drone position projected to y=0.01, any collider tagged '" + obstacleTag + "'")),
                KV("qr_detect_radius_m", N(detectR)), KV("qr_size_m", N(qrSize)), KV("scan_required_hold_s", N(reqTime)),
                KV("collision_definition", J("drone body physically contacts a collider tagged '" + obstacleTag + "' (shelves, pillar, walls); boundary violations counted separately")),
                KV("collision_merge_ms", N(collisionMergeMs)))),
            KV("qr_targets", Arr(targets)),
            KV("time_base", J("*_t_ms = milliseconds since session start (same base as trajectory.csv ElapsedSeconds)")));
        File.WriteAllText(Path.Combine(dir, "session_info.json"), json, new UTF8Encoding(false));
    }

    private string LayoutNameNow()
    {
        if (!qrMission) return "";
        int i = qrMission.selectedLayout;
        return i >= 0 && i < qrMission.layouts.Count && qrMission.layouts[i] ? qrMission.layouts[i].name : "";
    }

    private void WriteSummary(double nowMs)
    {
        // collisions
        var byObj = collisions.GroupBy(c => c.obj).Select(g => KV(g.Key, N(g.Count()))).ToList();
        string collisionsJson = Obj(
            KV("total", N(collisions.Count)),
            KV("during_mission", N(collisions.Count(c => c.phase == "Running"))),
            KV("total_contact_ms", N(collisions.Sum(c => Math.Max(0, c.end - c.start)))),
            KV("by_object", Obj(byObj.ToArray())));
        string boundaryJson = Obj(KV("total", N(boundaryMs.Count)), KV("during_mission", N(boundaryPhase.Count(p => p == "Running"))));

        // warning zones
        string WarnStats(Func<WarnInterval, bool> filter)
        {
            var list = warnIntervals.Where(w => w.end >= 0).Where(filter).ToList();
            var episodes = list.GroupBy(w => w.episode).Select(g => g.Max(w => w.end) - g.Min(w => w.start)).ToList();
            string Level(int lv)
            {
                var l = list.Where(w => w.level == lv).Select(w => w.end - w.start).ToList();
                return Obj(KV("count", N(l.Count)), KV("total_ms", N(l.Sum())), KV("mean_ms", l.Count > 0 ? N(l.Average()) : "null"), KV("max_ms", l.Count > 0 ? N(l.Max()) : "null"));
            }
            return Obj(
                KV("episodes", N(episodes.Count)),
                KV("total_ms", N(episodes.Sum())),
                KV("mean_episode_ms", episodes.Count > 0 ? N(episodes.Average()) : "null"),
                KV("zone_30cm_only", Level(1)),
                KV("zone_15cm", Level(2)));
        }
        string warningJson = Obj(
            KV("definition", J("ring cue state; zone_30cm_only = outer ring warning (between 15 and 30 cm), zone_15cm = inner red ring; an episode = from first entering 30 cm until leaving all warning zones")),
            KV("all_session", WarnStats(w => true)),
            KV("during_mission", WarnStats(w => w.phase == "Running")));

        // qr search
        var segJson = segments.Select(s => Obj(
            KV("segment", N(s.index)), KV("qr_id", s.qrId >= 0 ? N(s.qrId) : "null"), KV("completed", s.completed ? "true" : "false"),
            KV("duration_ms", N(Diff(s.end, s.start))), KV("path_length_3d_m", N(s.len3d)), KV("path_length_xz_m", N(s.lenXZ)),
            KV("collisions", N(s.collisions)), KV("warning_episodes", N(s.warnEpisodes)), KV("scan_zone_entries", N(s.zoneEntries)))).ToList();
        string qrSearchJson = Obj(
            KV("segments_completed", N(segments.Count(s => s.completed))),
            KV("total_path_length_3d_m", N(segments.Sum(s => s.len3d))),
            KV("total_path_length_xz_m", N(segments.Sum(s => s.lenXZ))),
            KV("segments", Arr(segJson)));

        // scans
        var scanItems = scans.Select(s =>
        {
            int id = s.rec.target ? s.rec.target.id : -1;
            int dup = zoneVisits.Count(v => v.qrId == id && v.duplicate);
            return Obj(KV("order", N(s.rec.order)), KV("qr_id", N(id)),
                KV("scan_duration_ms", N(Diff(RtMs(s.rec.successTime), RtMs(s.rec.squareShownTime)))),
                KV("align_hold_ms", N(Diff(RtMs(s.rec.successTime), RtMs(s.rec.streakStartTime)))),
                KV("duplicate_zone_entries", N(dup)), KV("repeated_search", dup > 0 ? "true" : "false"));
        }).ToList();
        var durations = scans.Select(s => Diff(RtMs(s.rec.successTime), RtMs(s.rec.squareShownTime))).Where(d => d >= 0).ToList();
        string scansJson = Obj(
            KV("count", N(scans.Count)),
            KV("mean_scan_duration_ms", durations.Count > 0 ? N(durations.Average()) : "null"),
            KV("total_scan_duration_ms", N(durations.Sum())),
            KV("targets_with_repeated_search", N(zoneVisits.Where(v => v.duplicate).Select(v => v.qrId).Distinct().Count())),
            KV("items", Arr(scanItems)));

        // scan zones
        var perQr = zoneVisits.Where(v => v.exit >= 0).GroupBy(v => v.qrId).OrderBy(g => g.Key).Select(g =>
        {
            var d = g.Select(v => v.exit - v.enter).ToList();
            return Obj(KV("qr_id", N(g.Key)), KV("entries_total", N(g.Count())),
                KV("entries_before_scanned", N(g.Count(v => !v.duplicate))), KV("duplicate_entries", N(g.Count(v => v.duplicate))),
                KV("mean_dwell_ms", N(d.Average())), KV("total_dwell_ms", N(d.Sum())), KV("max_dwell_ms", N(d.Max())));
        }).ToList();
        var allD = zoneVisits.Where(v => v.exit >= 0).Select(v => v.exit - v.enter).ToList();
        string zonesJson = Obj(
            KV("entries_total", N(allD.Count)),
            KV("mean_dwell_ms", allD.Count > 0 ? N(allD.Average()) : "null"),
            KV("per_qr", Arr(perQr)));

        string json = ObjPretty(
            KV("session_id", J(logger ? logger.SessionId : "")),
            KV("participant", J(qrMission ? qrMission.participantName : "")),
            KV("session_folder", J(dir ?? "")),
            KV("session_duration_ms", N(nowMs)),
            KV("mission", Obj(
                KV("qr_layout", J(!string.IsNullOrEmpty(layoutName) ? layoutName : LayoutNameNow())),
                KV("ar_condition_at_start", J(conditionAtMissionStart)),
                KV("start_t_ms", missionStartMs >= 0 ? N(missionStartMs) : "null"),
                KV("end_t_ms", missionEndMs >= 0 ? N(missionEndMs) : "null"),
                KV("duration_ms", missionStartMs >= 0 && missionEndMs >= 0 ? N(missionEndMs - missionStartMs) : "null"),
                KV("completed", missionCompleted ? "true" : "false"),
                KV("targets_total", N(qrMission ? qrMission.TotalTargets : 0)),
                KV("targets_scanned", N(qrMission ? qrMission.ScannedCount : 0)))),
            KV("collisions", collisionsJson),
            KV("boundary_violations", boundaryJson),
            KV("warning_zones", warningJson),
            KV("qr_search", qrSearchJson),
            KV("scans", scansJson),
            KV("scan_zones", zonesJson));
        File.WriteAllText(Path.Combine(dir, "summary.json"), json, new UTF8Encoding(false));
    }

    // ---------------- 小工具 ----------------
    private double NowMs => (Time.realtimeSinceStartupAsDouble - t0) * 1000.0;
    private double RtMs(double realtime) => realtime < 0 ? -1 : (realtime - t0) * 1000.0;
    private static double Diff(double a, double b) => a < 0 || b < 0 ? -1 : a - b;
    private int SegIndex => currentSeg != null ? currentSeg.index : 0;
    private string Phase => logger ? logger.CurrentMissionPhase : "";
    private string Cond => logger ? logger.CurrentARCondition : "";
    private string Wall(double ms) => logger && ms >= 0 ? FlightCsvWriter.FormatTimestamp(logger.SessionStartTime.AddMilliseconds(ms)) : "";
    private static string Ms(double v) => v < 0 ? "" : v.ToString("F1", IC);
    private static string P(float v) => v.ToString("F4", IC);
    private static string E(string s) => FlightCsvWriter.EscapeCsv(s);

    private static string GroupName(Collider c)
    {
        var shelf = c.GetComponentInParent<ShelfBuilder>();
        return shelf ? shelf.name : c.gameObject.name;
    }

    private void LogEvent(string classification)
    {
        if (!writeEventsToEventCsv || !logger || !logger.FPVcamera) return;
        logger.LogPositionAndRotation(logger.FPVcamera.position, logger.FPVcamera.rotation, classification);
    }

    private static string J(string s) => "\"" + (s ?? "").Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";
    private static string N(double v) => double.IsNaN(v) || double.IsInfinity(v) ? "null" : v.ToString("0.###", IC);
    private static string KV(string k, string v) => J(k) + ": " + v;
    private static string Obj(params string[] kv) => "{" + string.Join(", ", kv) + "}";
    private static string ObjPretty(params string[] kv) => "{\n  " + string.Join(",\n  ", kv) + "\n}\n";
    private static string Arr(IEnumerable<string> items) => "[" + string.Join(", ", items) + "]";
}
