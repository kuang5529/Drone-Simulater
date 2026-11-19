using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
public class DroneTestInput : MonoBehaviour
{
    private Rigidbody rb;
    private bool isFlying = false;
    public float liftForce = 5f;

    void Awake()
    {
        rb = GetComponent<Rigidbody>();
        rb.useGravity = true;
    }

    void Update()
    {
        // 測試按鍵是否有偵測到
        if (Input.GetKeyDown(KeyCode.Q) && !isFlying)
        {
            isFlying = true;
            Debug.Log("Q pressed: Takeoff");
        }

        if (Input.GetKeyDown(KeyCode.E) && isFlying)
        {
            isFlying = false;
            Debug.Log("E pressed: Land");
        }
    }

    void FixedUpdate()
    {
        // 如果起飛，簡單施加向上力
        if (isFlying)
        {
            rb.AddForce(Vector3.up * liftForce, ForceMode.Force);
        }
    }
}
