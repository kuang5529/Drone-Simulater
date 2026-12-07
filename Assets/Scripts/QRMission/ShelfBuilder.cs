using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
#endif

/// <summary>
/// 參數化貨架。原點 = 貨架「背面」底部中心；本地 +X 朝走道（深度方向），+Y 往上，Z 為長度方向。
/// 只有在 Inspector 改了「本元件的參數」時，_Generated 底下的零件才會自動重建；
/// 進出 Play mode、重新載入場景、重新編譯都不會重建，手動修改 _Generated 內的零件會被保留
///（但之後若再改本元件的參數，零件會依參數重建，手動修改會被覆蓋）。
/// 所有零件都會套用 partTag（預設 obstacle），因此 15/30cm 警告、圓環提示與 logger 都會生效。
/// </summary>
[ExecuteAlways]
[DisallowMultipleComponent]
public class ShelfBuilder : MonoBehaviour
{
    [Header("整體尺寸 (公尺)")]
    [Min(0.1f)] public float length = 4.2f;     // 沿 Z
    [Min(0.05f)] public float depth = 0.35f;    // 沿 +X（朝走道）
    [Min(0.1f)] public float height = 2.0f;     // 沿 +Y，請保持 < 2.75（牆頂）
    [Min(1)] public int levels = 4;             // 層數（隔間數）

    [Header("零件尺寸 (公尺)")]
    [Min(0.005f)] public float boardThickness = 0.03f;
    [Min(0f)] public float bottomClearance = 0.08f;
    [Min(0.01f)] public float postSize = 0.05f;
    [Min(0.2f)] public float maxPostSpacing = 1.1f;
    public bool backPanel = true;
    [Min(0.005f)] public float backPanelThickness = 0.02f;

    [Header("層板外露 (公尺)")]
    [Tooltip("層板比貨架深度多出的量（前後各一半）")]
    [Min(0f)] public float boardExtraDepth = 0f;
    [Tooltip("層板比貨架長度多出的量（兩端各一半）")]
    [Min(0f)] public float boardExtraLength = 0f;

    [Header("自動重建")]
    [Tooltip("開啟：改本元件參數時自動重建零件。關閉：永不自動重建，只能用右上角選單 Rebuild Shelf 手動重建。")]
    public bool autoRebuild = true;
    [SerializeField, HideInInspector] private string builtSignature = "";

    [Header("外觀與標記")]
    public Material frameMaterial;
    public Material boardMaterial;
    public Material backMaterial;
    public string partTag = "obstacle";

    private const string GeneratedName = "_Generated";

    // 參數指紋：只有指紋改變（= 參數真的被改）才重建
    private string Signature() => string.Join("|",
        length.ToString("R", System.Globalization.CultureInfo.InvariantCulture),
        depth.ToString("R", System.Globalization.CultureInfo.InvariantCulture),
        height.ToString("R", System.Globalization.CultureInfo.InvariantCulture),
        levels.ToString(System.Globalization.CultureInfo.InvariantCulture),
        boardThickness.ToString("R", System.Globalization.CultureInfo.InvariantCulture),
        bottomClearance.ToString("R", System.Globalization.CultureInfo.InvariantCulture),
        postSize.ToString("R", System.Globalization.CultureInfo.InvariantCulture),
        maxPostSpacing.ToString("R", System.Globalization.CultureInfo.InvariantCulture),
        backPanel ? "1" : "0",
        backPanelThickness.ToString("R", System.Globalization.CultureInfo.InvariantCulture),
        boardExtraDepth.ToString("R", System.Globalization.CultureInfo.InvariantCulture),
        boardExtraLength.ToString("R", System.Globalization.CultureInfo.InvariantCulture),
        frameMaterial ? frameMaterial.name : "", boardMaterial ? boardMaterial.name : "", backMaterial ? backMaterial.name : "",
        partTag ?? "");

#if UNITY_EDITOR
    private void OnValidate()
    {
        if (Application.isPlaying || !autoRebuild) return;
        EditorApplication.delayCall -= DelayedRebuild;
        EditorApplication.delayCall += DelayedRebuild;
    }

    private void DelayedRebuild()
    {
        if (this == null || Application.isPlaying || !autoRebuild) return;
        bool hasParts = transform.Find(GeneratedName) != null;
        string sig = Signature();
        if (hasParts && string.IsNullOrEmpty(builtSignature))
        {
            // 舊版建立的貨架：沿用現有零件，不重建
            builtSignature = sig;
            EditorUtility.SetDirty(this);
            return;
        }
        if (hasParts && sig == builtSignature) return;   // 參數沒變（進出 Play、重新載入等）→ 不動零件
        Rebuild();
    }
#endif

    [ContextMenu("Rebuild Shelf")]
    public void Rebuild()
    {
        Transform old = transform.Find(GeneratedName);
        if (old != null) DestroyImmediate(old.gameObject);

        Transform gen = new GameObject(GeneratedName).transform;
        gen.SetParent(transform, false);
        ApplyTag(gen.gameObject);

        float h = Mathf.Max(height, bottomClearance + boardThickness * 2f);

        // 立柱
        int bays = Mathf.Max(1, Mathf.CeilToInt(length / maxPostSpacing));
        for (int i = 0; i <= bays; i++)
        {
            float z = -length / 2f + length * i / bays;
            z = Mathf.Clamp(z, -length / 2f + postSize / 2f, length / 2f - postSize / 2f);
            MakePart(gen, "Post_Front_" + i, new Vector3(depth - postSize / 2f, h / 2f, z),
                new Vector3(postSize, h, postSize), frameMaterial);
            MakePart(gen, "Post_Back_" + i, new Vector3(postSize / 2f, h / 2f, z),
                new Vector3(postSize, h, postSize), frameMaterial);
        }

        // 層板：levels+1 片（最下層到頂板）；可設定外露量
        float bottomY = bottomClearance + boardThickness / 2f;
        float topY = h - boardThickness / 2f;
        for (int i = 0; i <= levels; i++)
        {
            float y = Mathf.Lerp(bottomY, topY, (float)i / levels);
            MakePart(gen, "Board_" + i, new Vector3(depth / 2f, y, 0f),
                new Vector3(depth + boardExtraDepth, boardThickness, length + boardExtraLength), boardMaterial);
        }

        if (backPanel)
        {
            MakePart(gen, "BackPanel", new Vector3(backPanelThickness / 2f, h / 2f, 0f),
                new Vector3(backPanelThickness, h, length), backMaterial);
        }

        builtSignature = Signature();
#if UNITY_EDITOR
        if (!Application.isPlaying && gameObject.scene.IsValid())
        {
            EditorUtility.SetDirty(this);
            EditorSceneManager.MarkSceneDirty(gameObject.scene);
        }
#endif
    }

    private void MakePart(Transform parent, string name, Vector3 localPos, Vector3 localScale, Material mat)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localRotation = Quaternion.identity;
        go.transform.localScale = localScale;
        ApplyTag(go);
        go.layer = gameObject.layer;
        if (mat != null) go.GetComponent<Renderer>().sharedMaterial = mat;
    }

    private void ApplyTag(GameObject go)
    {
        if (string.IsNullOrEmpty(partTag)) return;
        try { go.tag = partTag; }
        catch (UnityException) { Debug.LogWarning("ShelfBuilder: tag '" + partTag + "' does not exist.", this); }
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.matrix = transform.localToWorldMatrix;
        Gizmos.color = new Color(1f, 0.6f, 0f, 0.8f);
        Gizmos.DrawWireCube(new Vector3(depth / 2f, height / 2f, 0f), new Vector3(depth, height, length));
    }
}
