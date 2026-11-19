using UnityEngine;

public class DetectionTrigger : MonoBehaviour
{
    public FPVARManager manager;

    void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag("obstacle"))
        {
            //Debug.Log("撞到了！");

            // 計算障礙物相對於攝影機的位置
            Vector3 toOther = other.transform.position - manager.FPVcamera.position;
            toOther.Normalize();

            float rightDot = Vector3.Dot(toOther, manager.FPVcamera.right);

            if (rightDot > 0)
            {
                //Debug.Log("撞到在：右邊");
                manager.SetUI(false, true, true);
            }
            else
            {
                //Debug.Log("撞到在：左邊");
                manager.SetUI(true, false, true);
            }
        }
    }

    void OnTriggerExit(Collider other)
    {
        if (other.CompareTag("obstacle"))
        {
            manager.ResetUI();
        }
    }
}
