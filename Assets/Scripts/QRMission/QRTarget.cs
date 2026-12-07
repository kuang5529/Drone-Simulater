using UnityEngine;

/// <summary>
/// 一個 QR 偵搜目標。物件的 +Z（藍色箭頭）= QR 面向的方向（朝走道）。
/// qrSize：QR 邊長；detectRadius：偵測球半徑（看不到，只用距離判定，Scene 視窗選取時會畫出黃色球）。
/// 子物件 QR / Backing 的位置與大小只在 qrSize 或 backingMargin 改變時才會重設；
/// 進出 Play mode、重新載入場景都不會動到你手動調整的子物件。
/// </summary>
[ExecuteAlways]
[DisallowMultipleComponent]
public class QRTarget : MonoBehaviour
{
    [Min(1)] public int id = 1;                       // QR 內容（數字）
    public Texture2D qrTexture;

    [Header("尺寸 (公尺)")]
    [Min(0.01f)] public float qrSize = 0.10f;          // 10cm x 10cm
    [Min(0f)] public float backingMargin = 0.01f;      // 白色底板外框
    [Min(0.05f)] public float detectRadius = 0.30f;    // 偵測球半徑

    [Header("子物件（自動建立）")]
    public Renderer qrRenderer;
    public Transform backing;

    public bool IsScanned { get; private set; }
    [SerializeField, HideInInspector] private string appliedSignature = "";

    private static readonly int MainTexId = Shader.PropertyToID("_MainTex");
    private MaterialPropertyBlock block;

    private string Signature() =>
        qrSize.ToString("R", System.Globalization.CultureInfo.InvariantCulture) + "|" +
        backingMargin.ToString("R", System.Globalization.CultureInfo.InvariantCulture);

    // 貼圖用 MaterialPropertyBlock（不會被存檔），每次啟用都要重新套用；子物件的 Transform 不動
    private void OnEnable() => ApplyTexture();

    private void OnValidate()
    {
        ApplyTexture();
        string sig = Signature();
        if (string.IsNullOrEmpty(appliedSignature)) { appliedSignature = sig; return; } // 舊版建立的：沿用現有子物件
        if (sig != appliedSignature) Apply();                                          // 只有 qrSize / backingMargin 改了才重設
    }

    private void ApplyTexture()
    {
        if (qrRenderer == null) return;
        if (block == null) block = new MaterialPropertyBlock();
        qrRenderer.GetPropertyBlock(block);
        if (qrTexture != null) block.SetTexture(MainTexId, qrTexture);
        qrRenderer.SetPropertyBlock(block);
    }

    public void Apply()
    {
        if (qrRenderer != null)
        {
            qrRenderer.transform.localPosition = Vector3.zero;
            qrRenderer.transform.localRotation = Quaternion.Euler(0f, 180f, 0f); // Quad 正面朝父物件 +Z
            qrRenderer.transform.localScale = new Vector3(qrSize, qrSize, 1f);
            if (block == null) block = new MaterialPropertyBlock();
            qrRenderer.GetPropertyBlock(block);
            if (qrTexture != null) block.SetTexture(MainTexId, qrTexture);
            qrRenderer.SetPropertyBlock(block);
        }
        if (backing != null)
        {
            float s = qrSize + backingMargin * 2f;
            backing.localPosition = new Vector3(0f, 0f, -0.004f);
            backing.localRotation = Quaternion.identity;
            backing.localScale = new Vector3(s, s, 0.006f);
        }
        appliedSignature = Signature();
    }

    /// <summary>無人機球形碰撞體（中心、半徑）是否碰到偵測球。</summary>
    public bool Touches(Vector3 point, float radius)
    {
        float r = detectRadius * MaxScale(transform.lossyScale) + radius;
        return (point - transform.position).sqrMagnitude <= r * r;
    }

    public void ResetScan() => IsScanned = false;
    public void MarkScanned() => IsScanned = true;

    private static float MaxScale(Vector3 s) => Mathf.Max(Mathf.Abs(s.x), Mathf.Abs(s.y), Mathf.Abs(s.z));

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.85f, 0f, 0.6f);
        Gizmos.DrawWireSphere(transform.position, detectRadius * MaxScale(transform.lossyScale));
        Gizmos.color = Color.cyan;
        Gizmos.DrawLine(transform.position, transform.position + transform.forward * 0.15f);
    }
}
