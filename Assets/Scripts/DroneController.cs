using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(Rigidbody))]
public class DroneController : MonoBehaviour
{
    [Header("Movement / Hover")]
    [SerializeField] private float horizontalSpeed = 0.23f;
    [SerializeField] private float rotationSpeed = 30f;
    [SerializeField] private float originalHoverHeight = 0.9f;
    [SerializeField] private float verticalStep = 0.2f;
    [SerializeField] private float maxHoverHeight = 2f;
    [SerializeField] private float maxDescentHeight = 0.3f;
    [SerializeField] private float liftForce = 9.81f;
    [SerializeField] private float hoverStrength = 15f;

    [Header("Hold / Input")]
    [SerializeField] private float minHoldTime = 0f;
    [SerializeField] private float maxHoldTime = 5.0f;
    [SerializeField] private float axisDeadzone = 0.25f;

    private Rigidbody rb;
    private PlayerControls controls;

    public bool isFlying = false;
    public bool isHeldTooLong = false;
    private bool isHovering = false;

    private Vector3 inputMove = Vector3.zero;
    private float hoverHeight = 0f;
    private bool hasTakenOff = false;

    private readonly Dictionary<string, float> inputTimers = new Dictionary<string, float>();
    private readonly Dictionary<string, int> lastArrowDir = new Dictionary<string, int> { { "Arrow_X", 0 }, { "Arrow_Y", 0 } };
    private readonly Dictionary<string, int> lastWASDDir = new Dictionary<string, int> { { "WASD_X", 0 }, { "WASD_Y", 0 } };

    void Awake()
    {
        rb = GetComponent<Rigidbody>();
        rb.useGravity = true;
        rb.drag = 1f;
        rb.angularDrag = 1f;

        controls = new PlayerControls();
        controls.player.takeoff.performed += ctx => TryTakeOff();
        controls.player.land.performed += ctx => TryLand();
    }

    void OnEnable() => controls.Enable();
    void OnDisable() => controls.Disable();

    void Update()
    {
        HandleInput();
        UpdateHeldTooLongStatus();

        if (isFlying)
        {
            hoverHeight -= 0.001f * Time.deltaTime;
            hoverHeight = Mathf.Clamp(hoverHeight, maxDescentHeight, maxHoverHeight);
        }
    }

    void FixedUpdate()
    {
        if (!isFlying && !hasTakenOff)
        {
            rb.velocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
            rb.position = Vector3.zero;
            rb.rotation = Quaternion.identity;
            return;
        }

        rb.angularVelocity = Vector3.zero;
        ApplyHover();

        if (isHovering) // 只有在穩定飛行中才微小擾動
        {
            MaintainHover();
        }

        ApplyMovement();

        if (isFlying) hasTakenOff = true;
    }

    private void TryTakeOff()
    {
        if (!isFlying)
        {
            isFlying = true;
            hoverHeight = transform.position.y + originalHoverHeight;
            isHovering = true; // 起飛後進入穩定懸浮
        }
    }

    private void TryLand()
    {
        if (isFlying)
        {
            isFlying = false;
            inputMove = Vector3.zero;
            isHovering = false; // 降落階段不使用MaintainHover
        }
    }

    // ===================== Input Handling =====================
    private void HandleInput()
    {
        if (!isFlying) return;

        Vector2 wasdRaw = controls.player.WASD.ReadValue<Vector2>();
        Vector2 arrowRaw = controls.player.Arrow.ReadValue<Vector2>();

        int dirX = (wasdRaw.x > axisDeadzone) ? 1 : (wasdRaw.x < -axisDeadzone ? -1 : 0);
        int dirY = (wasdRaw.y > axisDeadzone) ? 1 : (wasdRaw.y < -axisDeadzone ? -1 : 0);

        int validX, validY;
        ProcessWASDAxis("WASD_X", dirX, out validX);
        ProcessWASDAxis("WASD_Y", dirY, out validY);

        float verticalInput = 0f;
        float yawInput = 0f;

        if (Mathf.Abs(wasdRaw.y) > Mathf.Abs(wasdRaw.x))
        {
            if (validY != 0) verticalInput = validY * 2f;
        }
        else
        {
            if (validX != 0) yawInput = validX * 1f;
        }

        hoverHeight += verticalInput * verticalStep * Time.deltaTime;
        hoverHeight = Mathf.Clamp(hoverHeight, maxDescentHeight, maxHoverHeight);
        transform.Rotate(0f, yawInput * rotationSpeed * Time.deltaTime, 0f, Space.Self);

        int arrowXDir, arrowYDir;
        bool xValidArrow = ProcessArrowAxis("Arrow_X", arrowRaw.x, out arrowXDir);
        bool yValidArrow = ProcessArrowAxis("Arrow_Y", arrowRaw.y, out arrowYDir);

        inputMove = Vector3.zero;
        if (Mathf.Abs(arrowRaw.y) > Mathf.Abs(arrowRaw.x))
        {
            if (arrowYDir != 0 && yValidArrow) inputMove = arrowYDir > 0 ? transform.forward : -transform.forward;
        }
        else
        {
            if (arrowXDir != 0 && xValidArrow) inputMove = arrowXDir > 0 ? transform.right : -transform.right;
        }
    }

    private bool ProcessArrowAxis(string axisKey, float axisValue, out int dir)
    {
        dir = 0;
        if (axisValue > axisDeadzone) dir = +1;
        else if (axisValue < -axisDeadzone) dir = -1;

        if (!inputTimers.ContainsKey(axisKey)) inputTimers[axisKey] = -1f;
        if (!lastArrowDir.ContainsKey(axisKey)) lastArrowDir[axisKey] = 0;

        int lastDirValue = lastArrowDir[axisKey];

        if (dir != 0 && lastDirValue == 0) inputTimers[axisKey] = 0f;
        else if (dir != 0 && lastDirValue == dir) inputTimers[axisKey] += Time.deltaTime;
        else if (dir != 0 && lastDirValue != 0 && lastDirValue != dir) inputTimers[axisKey] = 0f;
        else if (dir == 0 && lastDirValue != 0) inputTimers[axisKey] = -1f;

        lastArrowDir[axisKey] = dir;

        bool isValid = dir != 0 && inputTimers[axisKey] >= minHoldTime;
        if (isValid && inputTimers[axisKey] > maxHoldTime)
        {
            isHeldTooLong = true;
            return false;
        }

        return isValid;
    }

    private bool ProcessWASDAxis(string axisKey, int dir, out int validDir)
    {
        validDir = 0;

        if (!inputTimers.ContainsKey(axisKey)) inputTimers[axisKey] = -1f;
        if (!lastWASDDir.ContainsKey(axisKey)) lastWASDDir[axisKey] = 0;

        int lastDirValue = lastWASDDir[axisKey];

        if (dir != 0 && lastDirValue == 0) inputTimers[axisKey] = 0f;
        else if (dir != 0 && lastDirValue == dir) inputTimers[axisKey] += Time.deltaTime;
        else if (dir != 0 && lastDirValue != 0 && lastDirValue != dir) inputTimers[axisKey] = 0f;
        else if (dir == 0 && lastDirValue != 0) inputTimers[axisKey] = -1f;

        lastWASDDir[axisKey] = dir;

        bool isValid = dir != 0 && inputTimers[axisKey] >= minHoldTime;
        if (isValid && inputTimers[axisKey] > maxHoldTime)
        {
            isHeldTooLong = true;
            validDir = 0;
        }
        else if (isValid)
        {
            validDir = dir;
        }

        return validDir != 0;
    }

    private void UpdateHeldTooLongStatus()
    {
        isHeldTooLong = false;
        foreach (var kvp in inputTimers)
        {
            if (kvp.Value > maxHoldTime)
            {
                isHeldTooLong = true;
                break;
            }
        }
    }

    // ===================== Physics =====================
    private void ApplyHover()
    {
        float heightError = (isFlying ? hoverHeight : 0f) - transform.position.y;
        float verticalVelocity = rb.velocity.y;

        // isFlying 表示懸浮中，否則降落階段
        float verticalForce = liftForce + (heightError * hoverStrength * (isFlying ? 1f : 0.2f)) - (verticalVelocity * (isFlying ? 5f : 1f));

        verticalForce = Mathf.Clamp(verticalForce, -liftForce, liftForce * 2f);

        rb.AddForce(Vector3.up * verticalForce, ForceMode.Force);
    }


    private void ApplyMovement()
    {
        if (inputMove != Vector3.zero)
            rb.AddForce(inputMove.normalized * horizontalSpeed, ForceMode.Force);
    }

    private void MaintainHover()
    {
        // 水平微小擾動
        Vector3[] directions = { Vector3.left, Vector3.right, Vector3.forward, Vector3.back };
        Vector3 randomDirection = directions[Random.Range(0, directions.Length)];
        //rb.AddForce(randomDirection * 0.1f, ForceMode.Acceleration);
        rb.AddForce(randomDirection * 0.2f, ForceMode.Acceleration);

        // 上下微小抖動
        //rb.AddForce(Vector3.up * Random.Range(-0.05f, 0.05f), ForceMode.Acceleration);
        rb.AddForce(Vector3.up * Random.Range(-0.1f, 0.1f), ForceMode.Acceleration);
    }
}