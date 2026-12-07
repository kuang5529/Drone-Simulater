using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
#endif

/// <summary>
/// 參數化貨架。原點 = 貨架「背面」底部中心；本地 +X 朝走道（深度方向），+Y 往上，Z 為長度方向。
/// 在 Inspector 改任何數值，_Generated 底下的零件會自動重建（請不要手動改 _Generated 內的物件）。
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

    [Header("外觀與標記")]
    public Material frameMaterial;
    public Material boardMaterial;
    public Material backMaterial;
    public string partTag = "obstacle";

    private const string GeneratedName = "_Generated";

#if UNITY_EDITOR
    private void OnValidate()
    {
        if (Application.isPlaying) return;
        EditorApplication.delayCall -= DelayedRebuild;
        EditorApplication.delayCall += DelayedRebuild;
    }

    private void DelayedRebuild()
    {
        if (this == null || Application.isPlaying) return;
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

        // 層板：levels+1 片（最下層到頂板）
        float bottomY = bottomClearance + boardThickness / 2f;
        float topY = h - boardThickness / 2f;
        for (int i = 0; i <= levels; i++)
        {
            float y = Mathf.Lerp(bottomY, topY, (float)i / levels);
            MakePart(gen, "Board_" + i, new Vector3(depth / 2f, y, 0f),
                new Vector3(depth, boardThickness, length), boardMaterial);
        }

        if (backPanel)
        {
            MakePart(gen, "BackPanel", new Vector3(backPanelThickness / 2f, h / 2f, 0f),
                new Vector3(backPanelThickness, h, length), backMaterial);
        }

#if UNITY_EDITOR
        if (!Application.isPlaying && gameObject.scene.IsValid())
            EditorSceneManager.MarkSceneDirty(gameObject.scene);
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
