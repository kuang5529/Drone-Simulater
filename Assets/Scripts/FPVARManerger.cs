using UnityEngine;

public class FPVARManager : MonoBehaviour
{
    [Header("Camera / UI")]
    public Transform FPVcamera;
    public GameObject rightFPVARUI;
    public GameObject leftFPVARUI;

    [Header("Detection Settings")]
    public float radius = 0.3f;

    private GameObject detectionSphere;

    void Start()
    {
        // 建立透明球體
        detectionSphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        detectionSphere.transform.localScale = Vector3.one * radius * 2f;

        Material transparentMat = new Material(Shader.Find("Standard"));
        transparentMat.color = new UnityEngine.Color(1f, 0f, 0f, 0.3f);
        transparentMat.SetFloat("_Mode", 3);
        transparentMat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
        transparentMat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        transparentMat.SetInt("_ZWrite", 0);
        transparentMat.DisableKeyword("_ALPHATEST_ON");
        transparentMat.EnableKeyword("_ALPHABLEND_ON");
        transparentMat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
        transparentMat.renderQueue = 3000;
        detectionSphere.GetComponent<Renderer>().material = transparentMat;

        detectionSphere.GetComponent<Renderer>().enabled = false; // 隱藏外觀

        Rigidbody rb = detectionSphere.AddComponent<Rigidbody>();
        rb.isKinematic = true;

        SphereCollider col = detectionSphere.GetComponent<SphereCollider>();
        col.isTrigger = true;

        // 初始化 UI
        leftFPVARUI.SetActive(false);
        rightFPVARUI.SetActive(false);

        // 把 DetectionTrigger 掛在大球上
        DetectionTrigger dt = detectionSphere.AddComponent<DetectionTrigger>();
        dt.manager = this;
    }

    void Update()
    {
        // 球體跟隨攝影機
        detectionSphere.transform.position = FPVcamera.position;
    }

    // UI 控制
    public void SetUI(bool isLeft, bool isRight, bool active)
    {
        if (isLeft)
        {
            leftFPVARUI.SetActive(active);
            rightFPVARUI.SetActive(false);
        }
        else if(isRight)
        {
            rightFPVARUI.SetActive(active);
            leftFPVARUI.SetActive(false);
        }
        else
        {
            leftFPVARUI.SetActive(false);
            rightFPVARUI.SetActive(false);
        }
    }

    // UI 全關
    public void ResetUI()
    {
        leftFPVARUI.SetActive(false);
        rightFPVARUI.SetActive(false);
    }
}
