using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

public class SoundManager : MonoBehaviour
{
    [Header("音效設定")]
    public AudioClip takeOffClip;   // 起飛音效
    public AudioClip hoverClip;     // 懸停音效 (同時用於移動，透過 pitch 調整)
    public AudioClip landClip;      // 降落音效

    [Header("輸入動作 (從 InputActionAsset 拖進來)")]
    public InputActionReference takeOffAction;  // 起飛 (例：A鍵)
    public InputActionReference landAction;     // 降落 (例：B鍵)
    public InputActionReference moveAction;     // 移動 (例：右搖桿)
    public InputActionReference strafeAction;   // 上升下降旋轉 (例：左搖桿)

    [Header("Drone Transform")]
    public Transform drone;   // 綁定無人機的 Transform，用來判斷 y=0
    private DroneController droneController; // 綁定無人機的 DroneController，用來判斷是否飛行中
    private bool hasTakenOffOnce = false;

    private enum DroneState { Idle, TakeOff, Hover, Move, Land }
    private DroneState currentState = DroneState.Idle;

    // 各種 AudioSource
    private AudioSource takeOffSource;
    private AudioSource hoverSource;  // 懸停 + 移動共用
    private AudioSource landSource;

    private void Awake()
    {
        // 取得 DroneController
        if (drone != null)
            droneController = drone.GetComponent<DroneController>();

        // 初始化音效
        takeOffSource = CreateAudioSource(takeOffClip, false);
        hoverSource = CreateAudioSource(hoverClip, true);
        landSource = CreateAudioSource(landClip, false);
    }

    private AudioSource CreateAudioSource(AudioClip clip, bool loop)
    {
        AudioSource src = gameObject.AddComponent<AudioSource>();
        src.clip = clip;
        src.loop = loop;
        src.playOnAwake = false;
        src.spatialBlend = 1f;   // VR 用 3D 音效
        src.volume = 10f;        // 正常音量 (建議 0~1)
        return src;
    }

    private void OnEnable()
    {
        takeOffAction.action.Enable();
        landAction.action.Enable();
        moveAction.action.Enable();
        strafeAction.action.Enable(); // 啟用左搖桿
        takeOffAction.action.performed += OnTakeOff;
        landAction.action.performed += OnLand;
    }

    private void OnDisable()
    {
        takeOffAction.action.performed -= OnTakeOff;
        landAction.action.performed -= OnLand;

        takeOffAction.action.Disable();
        landAction.action.Disable();
        moveAction.action.Disable();
        strafeAction.action.Disable();
    }

    private void Update()
    {
        if (droneController != null)
        {
            // 監測起飛狀態
            if (droneController.isFlying)
                hasTakenOffOnce = true;

            // 起飛過且現在降落 → 播 Land 音效
            if (hasTakenOffOnce && !droneController.isFlying)
            {
                if (currentState != DroneState.Land)
                {
                    SwitchState(DroneState.Land);
                }
            }
        }

        // Idle → 無音效
        if (currentState == DroneState.Idle) return;

        // Land → 播放完才靜音
        if (currentState == DroneState.Land)
        {
            if (!landSource.isPlaying)
                landSource.volume = 0f;
            return;
        }

        // 讀取搖桿輸入
        Vector2 moveInput = moveAction.action.ReadValue<Vector2>();
        Vector2 strafeInput = strafeAction.action.ReadValue<Vector2>();
        bool isMoving = (moveInput.sqrMagnitude > 0.01f) || (strafeInput.sqrMagnitude > 0.01f);

        if (currentState == DroneState.TakeOff)
        {
            if (!takeOffSource.isPlaying)
                SwitchState(DroneState.Hover);
        }
        else if (isMoving)
        {
            SwitchState(DroneState.Move);
        }
        else
        {
            SwitchState(DroneState.Hover);
        }
    }


    private void OnTakeOff(InputAction.CallbackContext ctx)
    {
        SwitchState(DroneState.TakeOff);
    }

    private void OnLand(InputAction.CallbackContext ctx)
    {
        SwitchState(DroneState.Land);
    }

    private void SwitchState(DroneState newState)
    {
        if (currentState == newState) return;
        currentState = newState;

        // 特殊處理：Hover/Move 共用同一個 hoverSource
        if (newState == DroneState.Hover || newState == DroneState.Move)
        {
            if (!hoverSource.isPlaying)
                hoverSource.Play();

            // 懸停 pitch = 1, 移動 pitch = 1.1
            hoverSource.pitch = (newState == DroneState.Move) ? 1.1f : 1f;
            return;
        }

        // 停掉所有音效，避免重疊
        takeOffSource.Stop();
        landSource.Stop();

        switch (newState)
        {
            case DroneState.Idle:
                hoverSource.Stop(); // Idle 時也關掉 Hover 聲音
                break;

            case DroneState.TakeOff:
                takeOffSource.volume = 10f;
                //Debug.Log("播放音效: " + newState);
                takeOffSource.Play();
                break;

            case DroneState.Land:
                hoverSource.Stop(); // 降落時先停懸停聲音
                landSource.volume = 10f;
                //Debug.Log("播放音效: " + newState);
                landSource.Play();
                StartCoroutine(WaitForLandEnd());
                break;
        }
    }

    private IEnumerator WaitForLandEnd()
    {
        yield return new WaitWhile(() => landSource.isPlaying);
        landSource.volume = 0f;
    }
}
