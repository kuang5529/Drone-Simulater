
using UnityEngine;

public class DroneRaycastDetector : MonoBehaviour
{
    public Transform FPVcamera;
    public float shortRange = 0.15f; // 15 公分
    public float longRange = 0.30f;  // 30 公分
    private OutofRangeLogger logger;

    // 狀態紀錄
    private bool isInShortRange = false;
    private bool isInLongRange = false;

    void Start()
    {
        logger = FindObjectOfType<OutofRangeLogger>();
    }

    void Update()
    {
        bool shortHit = false;
        bool longHit = false;

        // === 短距離檢測（半徑 shortRange 的球體） ===
        Collider[] shortColliders = Physics.OverlapSphere(transform.position, shortRange);
        foreach (var col in shortColliders)
        {
            if (col.CompareTag("obstacle"))
            {
                shortHit = true;
                break;
            }
        }

        // === 長距離檢測（半徑 longRange 的球體，但要排除短距離範圍） ===
        Collider[] longColliders = Physics.OverlapSphere(transform.position, longRange);
        foreach (var col in longColliders)
        {
            if (col.CompareTag("obstacle"))
            {
                // 檢查是不是已經在 shortRange 內
                if (Vector3.Distance(transform.position, col.ClosestPoint(transform.position)) > shortRange)
                {
                    longHit = true;
                    break;
                }
            }
        }

        // === 狀態變化檢查 ===

        // 15cm 進入
        if (shortHit && !isInShortRange)
        {
            isInShortRange = true;
            logger?.LogPositionAndRotation(FPVcamera.position, FPVcamera.rotation, "Enter15cm");
            Debug.Log("Enter 15cm zone");
        }
        // 15cm 離開
        else if (!shortHit && isInShortRange)
        {
            isInShortRange = false;
            logger?.LogPositionAndRotation(FPVcamera.position, FPVcamera.rotation, "Exit15cm");
            Debug.Log("Exit 15cm zone");
        }

        // 30cm 進入（前提：不在 15cm 內）
        if (longHit && !isInLongRange && !shortHit)
        {
            isInLongRange = true;
            logger?.LogPositionAndRotation(FPVcamera.position, FPVcamera.rotation, "Enter30cm");
            Debug.Log("Enter 30cm zone");
        }
        // 30cm 離開（前提：不在 15cm 內）
        else if (!longHit && isInLongRange && !shortHit)
        {
            isInLongRange = false;
            logger?.LogPositionAndRotation(FPVcamera.position, FPVcamera.rotation, "Exit30cm");
            Debug.Log("Exit 30cm zone");
        }
    }

    private void OnDrawGizmosSelected()
    {
        // 畫出檢測球體範圍方便 Debug
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, shortRange);

        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, longRange);
    }
}

