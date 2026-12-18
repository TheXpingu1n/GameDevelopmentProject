using UnityEngine;
using UnityEngine.Events;

public class PlayerController : MonoBehaviour
{
    [Header("Movement & Jump")]
    [SerializeField] private CharacterController controller;
    [SerializeField] private float moveSpeed = 4f;
    [SerializeField] private float hidingSpeed = 2f;
    [SerializeField] private float jumpHeight = 1.5f;
    [SerializeField] private float gravity = -19.62f;

    [Header("First-Person Camera & Look Back")]
    [SerializeField] private Transform playerCamera;
    [SerializeField] private float mouseSensitivity = 150f;
    [SerializeField] private float minPitch = -80f;
    [SerializeField] private float maxPitch = 80f;
    [SerializeField] private KeyCode lookBackKey = KeyCode.Q;
    [SerializeField] private bool holdToLookBack = true;
    [SerializeField] private float lookBackTurnSpeed = 720f;
    [SerializeField] private float standingEyeY = 0.65f;
    [SerializeField] private float hidingEyeY = 0.1f;
    [SerializeField] private float crouchSmoothSpeed = 10f;

    [Header("Stealth & Torch")]
    [SerializeField] private Light torchLight;
    [SerializeField] private float maxLampOil = 100f;
    [SerializeField] private float lampOilDrainPerSec = 2f;
    [SerializeField] private bool requireCoverZoneToHide = false;
    [SerializeField] private Transform visualBody;

    [Header("Chisel Strikes")]
    [SerializeField] private int startingStrikes = 9;

    [Header("Events")]
    public UnityEvent<float> onLampOilChanged;
    public UnityEvent<bool> onTorchChanged;
    public UnityEvent<bool> onHidingChanged;
    public UnityEvent<int> onStrikesChanged;
    public UnityEvent onOutOfStrikes;

    public bool IsHiding { get; private set; }
    public bool TorchOn { get; private set; }
    public bool InCoverZone { get; private set; }
    public bool IsLookingBack { get; private set; }
    public bool IsCarvingLocked { get; private set; }
    public float LampOil { get; private set; }
    public int RemainingStrikes { get; private set; }
    public bool HasStrikesRemaining => RemainingStrikes > 0;

    private float verticalSpeed;
    private float cameraPitch;
    private float currentLookBackYaw;
    private Vector3 defaultBodyScale = Vector3.one;

    public void SetCarvingLocked(bool locked)
    {
        IsCarvingLocked = locked;
    }
    private void Awake()
    {
        if (controller == null)
            controller = GetComponent<CharacterController>();

        if (playerCamera == null && Camera.main != null)
            playerCamera = Camera.main.transform;

        if (visualBody != null)
            defaultBodyScale = visualBody.localScale;
    }

    private void Start()
    {
        LampOil = maxLampOil;
        RemainingStrikes = startingStrikes;

        if (playerCamera != null)
            cameraPitch = NormalizeAngle(playerCamera.localEulerAngles.x);

        SetCursorLocked(true);
        SetTorch(false);
        SetHiding(false);
        onLampOilChanged?.Invoke(LampOil);
        onStrikesChanged?.Invoke(RemainingStrikes);
    }

    private void Update()
    {
        if (PauseMenu.IsPaused)
        {
            SetCursorLocked(false);
            return;
        }

        SetCursorLocked(true);

        if (controller == null)
            return;

        //Skip Look And Movment While Carving
        if (IsCarvingLocked)
            return;
        UpdateLookBackInput();
        LookAround();

        //Debug and test lines
        //if (Input.GetKeyDown(KeyCode.H))
        //{
        //    if (!requireCoverZoneToHide || InCoverZone || IsHiding)
        //        SetHiding(!IsHiding);
        //}

        if (Input.GetKeyDown(KeyCode.T))
        {
            if (TorchOn || LampOil > 0f)
                SetTorch(!TorchOn);
        }

        UpdateCameraHeight();
        UpdateTorchOil();
        MovePlayer();
    }

    private void UpdateLookBackInput()
    {
        if (holdToLookBack)
            IsLookingBack = Input.GetKey(lookBackKey);
        else if (Input.GetKeyDown(lookBackKey))
            IsLookingBack = !IsLookingBack;

        float targetYaw = IsLookingBack ? 180f : 0f;
        currentLookBackYaw = Mathf.MoveTowards(currentLookBackYaw, targetYaw, lookBackTurnSpeed * Time.deltaTime);
    }

    private void LookAround()
    {
        float mouseX = Input.GetAxis("Mouse X") * mouseSensitivity * Time.deltaTime;
        float mouseY = Input.GetAxis("Mouse Y") * mouseSensitivity * Time.deltaTime;

        transform.Rotate(Vector3.up * mouseX);

        cameraPitch = Mathf.Clamp(cameraPitch - mouseY, minPitch, maxPitch);
        if (playerCamera != null)
            playerCamera.localRotation = Quaternion.Euler(cameraPitch, currentLookBackYaw, 0f);
    }

    private void UpdateCameraHeight()
    {
        if (playerCamera == null) return;

        float targetY = IsHiding ? hidingEyeY : standingEyeY;
        Vector3 pos = playerCamera.localPosition;
        pos.y = Mathf.Lerp(pos.y, targetY, crouchSmoothSpeed * Time.deltaTime);
        playerCamera.localPosition = pos;
    }

    private void MovePlayer()
    {
        float horizontal = Input.GetAxisRaw("Horizontal");
        float vertical = Input.GetAxisRaw("Vertical");

        Vector3 direction = (transform.right * horizontal + transform.forward * vertical);
        direction = Vector3.ClampMagnitude(direction, 1f);

        if (controller.isGrounded && verticalSpeed < 0f)
            verticalSpeed = -2f;

        if (Input.GetButtonDown("Jump") && controller.isGrounded)
            verticalSpeed = Mathf.Sqrt(jumpHeight * -2f * gravity);

        verticalSpeed += gravity * Time.deltaTime;

        float speed = IsHiding ? hidingSpeed : moveSpeed;
        Vector3 movement = direction * speed;
        movement.y = verticalSpeed;

        controller.Move(movement * Time.deltaTime);
    }

    private void UpdateTorchOil()
    {
        if (!TorchOn) return;

        LampOil = Mathf.Max(0f, LampOil - lampOilDrainPerSec * Time.deltaTime);
        onLampOilChanged?.Invoke(LampOil);

        if (LampOil <= 0f)
            SetTorch(false);
    }

    public void ConsumeStrikes(int amount)
    {
        if (RemainingStrikes <= 0) return;

        RemainingStrikes = Mathf.Max(0, RemainingStrikes - amount);
        onStrikesChanged?.Invoke(RemainingStrikes);

        if (RemainingStrikes <= 0)
            onOutOfStrikes?.Invoke();
    }

    private void SetTorch(bool active)
    {
        TorchOn = active;
        if (torchLight != null)
            torchLight.enabled = active;
        onTorchChanged?.Invoke(active);
    }

    private void SetHiding(bool hiding)
    {
        IsHiding = hiding;
        if (visualBody != null)
            visualBody.localScale = hiding
                ? new Vector3(defaultBodyScale.x, defaultBodyScale.y * 0.6f, defaultBodyScale.z)
                : defaultBodyScale;
        onHidingChanged?.Invoke(hiding);
    }

    private void SetCursorLocked(bool locked)
    {
        Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !locked;
    }

    private static float NormalizeAngle(float angle)
    {
        if (angle > 180f) angle -= 360f;
        return angle;
    }

    private void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag("Cover"))
        {
            InCoverZone = true;
            SetHiding(true);
        }
    }

    private void OnTriggerExit(Collider other)
    {
        if (other.CompareTag("Cover"))
        {
            InCoverZone = false;
            SetHiding(false);
        }
    }
}