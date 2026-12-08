using System.Collections;
using System.Collections.Generic;
using SmallHedge.SoundManager;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.UI;

public partial class PlayerController : MonoBehaviour
{
    // =================================================================================================================
    // 1. FIELDS & SETTINGS
    // =================================================================================================================
    #region 1. FIELDS & SETTINGS

    #region 1.1 Debug & General State
    [Header("EnemysDebug")]
    [SerializeField] public bool isDamaged = false;
    [SerializeField] private bool usePlayerController = true;
    [SerializeField] public CharacterController controller;
    public Vector3 velocity;
    private Vector3 originalScale;
    private float previousYPosition;
    private float inputH;
    private float inputV;
    #endregion

    #region 1.2 Camera & View Settings
    [Header("Camera Settings")]
    [SerializeField] private Camera mainCamera;
    [SerializeField] private Camera additionalCamera;
    [SerializeField] private float sens = 5f;
    [SerializeField] private float maxYAngle = 80f;
    [SerializeField] private Vector3 cameraStartRotation = Vector3.zero;
    [SerializeField] public float tiltAmount = 5f;
    [SerializeField] private float tiltSpeedThreshold = 1f;
    [SerializeField] private float tiltSmoothTime = 0.1f;
    [SerializeField] private bool canMoveCamera = true;

    [Header("Landing Camera Shake")]
    [SerializeField] private bool enableLandingShake = true;
    [SerializeField, Min(0f)] private float landingShakeMagnitude = 2f;
    [SerializeField, Min(0.01f)] private float landingShakeDuration = 0.3f;
    [SerializeField, Min(0f)] private float landingShakeMinFallSpeed = 3f;
    [SerializeField, Min(0.01f)] private float landingShakeMaxFallSpeed = 16f;
    [SerializeField, Min(1f)] private float landingShakeFrequency = 16f;

    private float landingShakeTimer;
    private float landingShakeStrength;
    private float landingShakeSeed;
    private float currentTilt;
    private float tiltVelocity;
    private float rotationX;
    private float externalMouseX;
    private float externalMouseY;
    #endregion

    #region 1.3 Head Bob Settings
    [Header("Head Bob Settings")]
    [SerializeField] private bool enableHeadBob = true;
    [SerializeField] private float walkBobSpeed = 12f;
    [SerializeField] private float walkBobAmount = 0.05f;
    [SerializeField] private float walkBobAmountX = 0.03f;
    [SerializeField] private float walkBobAmountY = 0.02f;
    [SerializeField] private float runBobSpeed = 20f;
    [SerializeField] private float runBobAmount = 0.12f;
    [SerializeField] private float runBobAmountX = 0.06f;
    [SerializeField] private float runBobAmountY = 0.04f;

    private float defaultHeadBobY;
    private float defaultHeadBobX;
    private float headBobTimer;
    private Vector3 headBobTargetPos;
    #endregion

    #region 1.4 Speed FOV, VFX & Audio Settings
    [Header("Speed FOV & VFX Settings")]
    [SerializeField] public float normalFOV = 80f;
    [SerializeField] public float minFOV = 40f;
    [SerializeField] public float speedThreshold = 20f;
    [SerializeField] public float shrinkMultiplier = 0.5f;
    [SerializeField] public float fovSmoothTime = 0.2f;
    [SerializeField] public GameObject vfxGameobject;

    [Header("Sound Effects")]
    [SerializeField] private SoundType jumpSound = SoundType.JUMP;
    [SerializeField] private SoundType slideSound = SoundType.SLIDE;
    [SerializeField] private SoundType wingSound = SoundType.WING;
    [SerializeField] private SoundType vaultSound = SoundType.VAULTING;
    [SerializeField] public AudioSource wingAudioSource;
    [SerializeField] public float audioSpeedThreshold = 15f;
    [SerializeField] public float maxVolume = 0.8f;
    [SerializeField] public float audioSmoothTime = 0.3f;

    [Header("Footsteps & Fall")]
    [SerializeField] private float baseFootstepInterval = 0.5f;
    [SerializeField] private float footstepSpeedMultiplier = 0.6f;
    [SerializeField] private float footstepMinInterval = 0.2f;

    private float footstepTimer;
    private GroundMaterialData currentGroundData;

    private float targetSpeedFOV;
    private float speedFovVelocity;
    private bool vfxWasActive;
    private float audioVolumeVelocity;
    #endregion

    #region 1.5 Core Movement & Gravity Settings
    [Header("Movement")]
    [SerializeField] private float _currentSpeedDisplay;
    [Header("Speed UI")]
    [SerializeField] private TMP_Text speedText;
    [SerializeField] private TMP_Text speedTextUI;
    [SerializeField, Min(0.1f)] private float speedTextFadeSpeed = 5f;
    private float speedTextAlpha;
    [SerializeField] private Image speedFillBar;
    [SerializeField] private float speedFillMax = 40f;
    [SerializeField] public float walkSpeed = 6f;
    [SerializeField] public float runSpeed = 12f;
    [SerializeField] public float gravity = -9.81f;
    [SerializeField] private float airControlStrength = 2f;
    public float airControlMultiplier = 1f;
    [SerializeField] private float initialAirVelocity = -5f;

    [Header("Acceleration")]
    [SerializeField] private float idleToWalkAccel = 15f;
    [SerializeField] private float walkToRunAccel = 10f;
    [SerializeField] private float runToSprintAccel = 8f;
    [SerializeField] private float deceleration = 12f;
    [SerializeField, Min(0f), Tooltip("How fast speed above run speed bleeds off on the ground while a direction is held (after a slide, slide-jump or wall-jump). Lower = momentum lasts longer.")]
    private float overspeedDeceleration = 6f;

    public bool isGrounded;
    public bool isOnAir = false;
    public bool isSafeFromRunner = false;
    private bool wasGrounded;
    private bool wasOnRamp;
    private float smoothMoveSpeed;
    private Vector3 lastMoveVelocity;

    [Header("Object Pushing")]
    [SerializeField] private bool canPushObjects = true;
    [SerializeField, Min(0f), Tooltip("Push force at walking speed. Scales up with player speed, capped at running speed.")] private float pushForce = 15f;
    [SerializeField, Min(0f), Tooltip("One-shot impulse applied to rigidbodies when running into them.")] private float bumpForce = 10f;
    [SerializeField, Min(0f), Tooltip("Minimum seconds between bumps on the same rigidbody.")] private float bumpCooldown = 0.5f;

    private readonly Dictionary<Rigidbody, float> lastBumpTimes = new Dictionary<Rigidbody, float>();
    #endregion

    #region 1.6 Jump & Vault Settings
    [Header("Jump")]
    [SerializeField] public float jumpHeight = 2f;
    [SerializeField] private float slideJumpHeight = 2.5f;
    [SerializeField] private float slideJumpGravity = -15f;
    public bool isJumping;

    [Header("Coyote Rule")]
    [SerializeField] private float coyoteTimeDuration = 0.15f;
    [SerializeField] private float jumpBufferDuration = 0.2f;
    private float coyoteTimer;
    private float jumpBufferTimer;

    [Header("Vaulting")]
    [SerializeField] private bool vaultEnabled = true;
    [SerializeField, Tooltip("Automatically vault ledges while airborne and moving forward.")] private bool autoVault = true;
    [SerializeField, Min(0f), Tooltip("Minimum horizontal speed required to trigger an automatic vault.")] private float autoVaultMinSpeed = 2f;
    [SerializeField] private LayerMask vaultLayers = Physics.DefaultRaycastLayers;
    [SerializeField, Min(0.1f)] private float vaultReach = 1f;
    [SerializeField, Min(0.1f)] private float vaultDuration = 0.3f;

    [Header("Vault Camera Animation")]
    [SerializeField, Min(0f)] private float vaultCameraPitch = 4f;
    [SerializeField, Min(0f)] private float vaultCameraRoll = 2.5f;
    [SerializeField, Min(0.01f), Tooltip("How quickly the vault camera effect blends in and out.")] private float vaultCameraSmoothTime = 0.06f;
    private float vaultCameraCurve;
    private float vaultCameraCurveVelocity;
    private bool isVaulting;
    private float vaultTime;
    private Vector3 vaultStart, vaultEnd, vaultVelocity;
    private Collider vaultSurface;
    private Matrix4x4 vaultSurfaceMatrix;
    #endregion

    #region 1.7 Keybinds & Input
    [Header("Keybinds")]
    private KeyCode slideKey = KeyCode.LeftControl;
    private KeyCode runKey = KeyCode.LeftShift;
    private KeyCode jumpKey = KeyCode.Space;

    [Header("Input Actions")]
    [SerializeField] private InputActionAsset inputActions;
    private InputAction moveAction;
    private InputAction jumpAction;
    private InputAction crouchAction;
    private InputAction interactAction;
    #endregion

    #region 1.8 Sprint & Sprint Hold Settings
    [Header("Sprint Hold System")]
    [SerializeField] private bool sprintHoldEnabled = true;
    [SerializeField] private float sprintHoldDuration = 2f;
    [SerializeField] private float sprintSpeedBonus = 5f;
    [SerializeField] private float sprintFovIncrease = 20f;
    [SerializeField] private Image sprintFillImage;
    [SerializeField] private GameObject sprintFillContainer;

    private float sprintHoldTimer = 0f;
    private bool isSprintHolding = false;
    private bool isSprintActive = false;
    private float originalRunSpeed;
    #endregion

    #region 1.9 Slide & Crouch Settings
    [Header("Slide")]
    [Tooltip("Slide layer: minimum speed when a slide starts on a Slide-layer surface.")]
    [SerializeField] public float slideSpeed = 14f;
    [Tooltip("Slide layer: constant speed gain per second (gravity on slopes is added on top).")]
    [SerializeField] public float slideAcceleration = 5f;
    [Tooltip("Slide layer: speed cap.")]
    [SerializeField] public float maxSlideSpeed = 22f;
    [SerializeField] private float crouchScale = 0.5f;
    [SerializeField] private float crouchSpeed = 3f;
    [SerializeField] private float slideCooldown = 1f;
    [SerializeField, Min(0f), Tooltip("Normal ground: speed lost per second for a slide started from a normal run.")]
    private float slideDecayRate = 8f;
    [SerializeField, Min(0f), Tooltip("Normal ground: speed lost per second for a slide started from the speed boost (sprint). Lower = it goes further.")]
    private float sprintSlideDecayRate = 5f;
    [SerializeField, Min(0f), Tooltip("Normal ground: when the slide drops below this speed it turns into a crouch.")]
    private float slideMinSpeed = 4f;
    [SerializeField, Min(0f), Tooltip("Slide layer only: instant speed added when a slide starts on a Slide-layer surface.")] private float slideBoost = 4f;
    [SerializeField, Min(0f), Tooltip("The boost never pushes speed above this value (speed already above it is kept as is).")] private float slideBoostSpeedCap = 20f;
    [SerializeField, Min(0f), Tooltip("Seconds before the next slide can give a boost again.")] private float slideBoostCooldown = 1f;
    [SerializeField, Min(0f), Tooltip("How strongly gravity speeds the slide up going downhill (and slows it uphill).")] private float slopeSlideGravity = 1f;
    [SerializeField, Range(0f, 90f), Tooltip("Slide hits a wall at a bigger angle to its surface: the speed into the wall is lost (on normal ground the slide ends). Smaller angles slide along the wall at full speed.")] private float slideCrashAngle = 30f;

    public float currentSlideSpeed;
    public bool isSliding;
    private bool isSprintSlide;
    // Slide direction relative to the view yaw, so the mouse turns it and it can point back or sideways.
    private Vector3 slideDirLocal = Vector3.forward;
    private bool isCrouching;
    private bool wantsToStandUp;
    private bool wantsToSlide;
    private bool isOnSlideLayer;
    private float slideCooldownTimer;
    private float slideBoostTimer;
    private bool onSlideSurface;
    private Vector3 slideSurfaceNormal = Vector3.up;
    private float originalStepOffset;
    private int lastSlideContactFrame = -10;
    private Vector3 lastSlideContactNormal = Vector3.up;
    private Collider lastSlideContactCollider;
    #endregion

    #region 1.10 Ground Check & Surface Alignment Settings
    [Header("Ground Check")]
    [SerializeField] private float groundCheckDistance = 0.2f;
    [SerializeField] private float groundCheckRadius = 0.9f;
    [SerializeField] private LayerMask groundLayer;
    [SerializeField] private LayerMask slideLayer;
    [SerializeField] private LayerMask rampLayer;

    [Header("Surface Alignment")]
    [SerializeField] private bool enableSurfaceAlignment = true;
    [SerializeField] private float alignmentSmoothness = 8f;
    [SerializeField] private float maxSlopeAngle = 60f;
    [SerializeField] private LayerMask alignmentLayers;

    private Vector3 currentSurfaceNormal = Vector3.up;
    private Vector3 targetSurfaceNormal = Vector3.up;
    #endregion

    #region 1.11 Wall Running Settings
    [Header("Wall Running Settings")]
    [SerializeField] private LayerMask wallLayer;
    [SerializeField, Min(0f), Tooltip("How far past the body (capsule radius) walls are detected. Keep small: a big value grabs walls through the air.")]
    private float wallCheckMargin = 0.1f;
    [SerializeField] private float wallRunSpeed = 12f;
    [SerializeField] private float wallRunAcceleration = 15f;

    [Header("Wall Run Motion")]
    [Tooltip("Доля обычной гравитации, действующая на стене. Меньше — свободнее бег по стене.")]
    [SerializeField, Range(0f, 1f)] private float wallRunGravityScale = 0.25f;
    [Tooltip("Максимальная скорость соскальзывания вниз по стене.")]
    [SerializeField] private float wallRunMaxFallSpeed = 6f;
    [Tooltip("Минимальная скорость вдоль стены, ниже которой игрок отлипает.")]
    [SerializeField] private float wallRunMinSpeed = 1.5f;

    [Header("Wall Jump Settings")]
    [Tooltip("Вертикальная скорость прыжка от стены.")]
    [SerializeField] private float wallJumpHeight = 6f;
    [Tooltip("Скорость отталкивания от стены (в сторону от неё).")]
    [SerializeField] private float wallJumpForce = 5f;
    [Tooltip("Минимальная пауза перед повторным зацепом после прыжка.")]
    [SerializeField] private float wallJumpCooldown = 0.2f;
    [SerializeField] private float wallToWallBoost = 2f;
    [SerializeField] private float wallToWallWindow = 0.9f;

    [Header("Wall Slide Detach")]
    [SerializeField] private float slideDetachCooldown = 0.5f;

    [Header("Wall Tilt Settings")]
    [SerializeField] private float wallTiltAngle = 15f;
    [SerializeField] private float wallTiltSpeed = 5f;

    public bool wallRunning;
    private bool justWallJumped;
    private bool wallJumpedThisFrame;
    private Vector3 wallNormal;
    private Vector3 wallFaceNormal;
    private Vector3 wallForward;
    private bool isActivelyWallRunning;
    private float wallJumpTimer;
    private float slideDetachTimer;
    private float currentWallRunSpeed;
    private Collider lastWall;
    private Collider currentWall;
    private float lastWallJumpTime;
    private static readonly Collider[] wallBuffer = new Collider[16];
    #endregion

    #region 1.12 Grappling Hook Settings
    [Header("Grapple Settings")]
    [SerializeField] private Transform grappleGunTip;
    [SerializeField] public LayerMask whatIsGrappleable;
    [SerializeField] private LayerMask nodeLayer;
    [SerializeField] public LineRenderer grappleLr;
    [SerializeField] private KeyCode grappleKey = KeyCode.Mouse0;
    [SerializeField] public float maxGrappleDistance = 25f;
    [SerializeField] private float grappleSpeed = 20f;
    [SerializeField] private float grapplingCd = 0.5f;
    public bool canPickupNode;
    [SerializeField] private bool grapplingEnabled = false;

    [Header("Grapple Rope Animation")]
    [SerializeField] private int grappleRopeSegments = 25;
    [SerializeField] private float grappleRopeWaveSpeed = 20f;
    [SerializeField] private float grappleRopeWaveHeight = 0.5f;
    [SerializeField] private float currentGrappleSpeed;

    private Vector3 currentGrapplePosition;
    private Vector3 grapplePoint;
    private bool grappling;
    private bool pulling;
    private float grapplingCdTimer;
    private bool hookFlying;
    private float hookFlyProgress;
    private Transform carriedNode;
    private Rigidbody carriedNodeRb;
    #endregion

    #region 1.13 Swinging Hook Settings
    [Header("Swing Settings")]
    [SerializeField] private Transform swingGunTip;
    [SerializeField] public LineRenderer swingLr;
    [SerializeField] private KeyCode swingKey = KeyCode.Mouse1;
    [SerializeField] public float maxSwingDistance = 25f;
    [SerializeField] private float swingForce = 15f;
    [SerializeField] private float swingSpeedBonus = 25f;
    [SerializeField] private int swingRopeSegments = 25;
    [SerializeField] private float swingRopeWaveSpeed = 10f;
    [SerializeField] private float swingRopeWaveHeight = 0.5f;
    [SerializeField] private bool swingingEnabled = false;
    public float currentSwingSpeed;
    public float swingAngle;
    public float currentRopeLengthDebug;
    [HideInInspector] public bool bypassLayerCheck = false;

    private Vector3 swingPoint;
    private Vector3 currentSwingPosition;
    private bool swinging;
    private float currentRopeLength;
    private bool swingHookFlying;
    private float swingHookFlyProgress;
    #endregion

    #region 1.14 Rope Visuals
    [Header("Rope Visuals")]
    [SerializeField, Tooltip("Материал верёвки. Пусто — создаётся простой unlit-материал автоматически.")]
    private Material ropeMaterial;
    [SerializeField, Min(0.001f)] private float ropeWidth = 0.05f;
    [SerializeField] private Color ropeColor = Color.white;
    #endregion

    // Item pickup is handled elsewhere now (PlayerRaycast); hooks only need to know
    // whether something is held.
    [HideInInspector] public bool isHolding;
    private bool wasLookingAtGrappleable;
    private CrosshairSwitcher hookCrosshair;

    public bool activeGrappling;
    public Vector3 grappleForce;

    #region 1.15 Public Properties & Getters
    public bool grounded => isGrounded;
    public bool IsSprintPressed => Input.GetKey(runKey);
    public bool HasSpeedBoost => isSprintActive;
    public bool CanWallRun => true;
    public bool IsWallRunning => wallRunning;
    public bool IsActivelyWallRunning => isActivelyWallRunning;
    public Vector3 horizontalVelocity
    {
        get
        {
            return new Vector3(velocity.x, 0f, velocity.z);
        }
        set
        {
            velocity.x = value.x;
            velocity.z = value.z;
        }
    }
    public float verticalVelocity
    {
        get
        {
            return velocity.y;
        }
        set
        {
            velocity.y = value;
        }
    }
    public float currentSpeed => horizontalVelocity.magnitude;
    public float movementVectorSpeed => horizontalVelocity.magnitude;
    public bool isStuck
    {
        get
        {
            if (!isGrounded)
            {
                return false;
            }
            // Main move only: the slide snap moves straight down and would look like a stop.
            Vector3 actual = new Vector3(lastMoveVelocity.x, 0f, lastMoveVelocity.z);
            return actual.sqrMagnitude < 0.1f && horizontalVelocity.sqrMagnitude > 1f;
        }
    }
    public float maxSpeed => runSpeed;
    private bool HasMoveInput => Mathf.Abs(inputH) > 0.1f || Mathf.Abs(inputV) > 0.1f;

    public bool IsMoving()
    {
        return horizontalVelocity.sqrMagnitude > 0.01f && isGrounded && !isSliding;
    }

    public bool IsRunning()
    {
        return horizontalVelocity.sqrMagnitude > (runSpeed * 0.7f) * (runSpeed * 0.7f);
    }
    #endregion

    #region 1.16 Ladder State
    private Ladder currentLadder;
    private Vector3 ladderNormal;
    private float ladderCooldownTimer;
    private float ladderEntrySpeed;
    #endregion

    #endregion // 1. FIELDS & SETTINGS

    // =================================================================================================================
    // 2. UNITY LIFECYCLE
    // =================================================================================================================
    #region 2. UNITY LIFECYCLE

    private void OnEnable()
    {
        if (inputActions == null)
        {
            inputActions = InputSystem.actions;
        }
        if (inputActions == null)
        {
            return;
        }
        moveAction = inputActions.FindAction("Move");
        jumpAction = inputActions.FindAction("Jump");
        crouchAction = inputActions.FindAction("Crouch");
        interactAction = inputActions.FindAction("Interact");
        moveAction?.Enable();
        jumpAction?.Enable();
        crouchAction?.Enable();
        interactAction?.Enable();
    }

    private void OnDisable()
    {
        isVaulting = false;
        currentLadder = null;
        moveAction?.Disable();
        jumpAction?.Disable();
        crouchAction?.Disable();
        interactAction?.Disable();
    }

    private void Start()
    {
        string currentScene = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
        if ((currentScene == "Intro4" || currentScene == "Hub") && PlayerPrefs.GetInt("HubReached", 0) == 0)
        {
            PlayerPrefs.SetInt("HubReached", 1);
            PlayerPrefs.Save();
        }

        originalScale = transform.localScale;
        originalRunSpeed = runSpeed;
        if (controller != null)
        {
            originalStepOffset = controller.stepOffset;
        }

        // SpeedTextUI can be assigned in the Inspector; otherwise find it
        // by name so each scene's HUD text works without manual setup.
        if (speedTextUI == null)
        {
            GameObject speedTextUIObject = GameObject.Find("SpeedTextUI");
            if (speedTextUIObject != null)
            {
                speedTextUI = speedTextUIObject.GetComponent<TMP_Text>();
            }
        }

        if (mainCamera != null)
        {
            targetSpeedFOV = normalFOV;
            rotationX = Mathf.Clamp(NormalizeAngle(mainCamera.transform.localEulerAngles.x), -maxYAngle, maxYAngle);

            defaultHeadBobY = mainCamera.transform.localPosition.y;
            defaultHeadBobX = mainCamera.transform.localPosition.x;
            headBobTargetPos = mainCamera.transform.localPosition;
        }

        if (vfxGameobject != null)
        {
            vfxGameobject.SetActive(false);
            vfxWasActive = false;
        }

        InitializeWingAudio();

        if (sprintFillContainer != null)
        {
            sprintFillContainer.SetActive(false);
        }

        SetupRopeRenderers();
        SetCameraMovementEnabled(canMoveCamera);
    }

    private void FixedUpdate()
    {
        if (usePlayerController && !isVaulting && currentLadder == null)
        {
            CheckForWalls();
        }
    }

    private void Update()
    {
        if (isVaulting)
        {
            HandleCameraLook();
            UpdateVault();
            HandleVaultCamera();
            return;
        }

        if (currentLadder != null)
        {
            HandleCameraLook();
            HandleSpeedFovAndVfx();
            UpdateLadder();
            UpdateSpeedUI();
            return;
        }

        bool inputBlocked = !usePlayerController;

        TickTimer(ref wallJumpTimer);
        TickTimer(ref slideDetachTimer);
        TickTimer(ref slideCooldownTimer);
        TickTimer(ref slideBoostTimer);
        TickTimer(ref ladderCooldownTimer);

        if (wallRunning)
        {
            if (!inputBlocked && crouchAction != null && crouchAction.WasPressedThisFrame())
            {
                DetachWallRun(slideDetachCooldown);
            }
            else if (!inputBlocked && jumpAction != null && jumpAction.WasPressedThisFrame())
            {
                WallJump();
            }
            else
            {
                HandleWallRun();
            }
        }
        else
        {
            isActivelyWallRunning = false;
        }

        HandleCameraLook();
        HandleVaultCamera();
        HandleSpeedFovAndVfx();
        HandleHeadBob();

        if (!inputBlocked && moveAction != null)
        {
            Vector2 move = moveAction.ReadValue<Vector2>();
            inputH = move.x;
            inputV = move.y;
        }

        bool previouslyGrounded = wasGrounded;
        bool previouslyOnRamp = wasOnRamp;
        CheckGround();

        HandleAirTransitions(previouslyOnRamp);

        bool justLanded = !previouslyGrounded && isGrounded;
        wasGrounded = isGrounded;
        GetRampRay(out Vector3 rampOrigin, out float rampDist);
        wasOnRamp = Physics.Raycast(rampOrigin, Vector3.down, rampDist, rampLayer, QueryTriggerInteraction.Ignore);

        if (previouslyGrounded && !isGrounded)
        {
            if (!isJumping)
            {
                coyoteTimer = coyoteTimeDuration;
            }
            if (isSliding)
            {
                SoundManager.StopSound(slideSound);
            }
        }

        TickTimer(ref coyoteTimer);
        TickTimer(ref jumpBufferTimer);

        if (justWallJumped && isGrounded)
        {
            justWallJumped = false;
        }

        bool isTryingToMove = inputH != 0f || inputV != 0f;

        if (!inputBlocked)
        {
            HandleSprintInput();
            HandleMovement();
            HandleGrapplingInput();
            HandleSwingingInput();
            UpdateHookCrosshair();
        }

        if (grappleForce.sqrMagnitude > 0.001f)
        {
            velocity += grappleForce;
            grappleForce = Vector3.zero;
        }

        if (!inputBlocked)
        {
            if (TryAutoVault())
            {
                return;
            }

            HandleJump();
            if (isVaulting)
            {
                return;
            }

            if (isSprintActive && isGrounded && !isTryingToMove && !isSliding)
            {
                ResetSprint();
            }

            if (justLanded && isSliding && !wantsToSlide)
            {
                CaptureSlideDirection();
                currentSlideSpeed = Mathf.Max(horizontalVelocity.magnitude, currentSlideSpeed);
                if (onSlideSurface && !IsMovingUphill(slideSurfaceNormal))
                {
                    currentSlideSpeed = Mathf.Max(currentSlideSpeed, slideSpeed);
                }
            }

            bool wasOnSlideLayer = isOnSlideLayer;
            HandleSlide(justLanded);

            if (wasOnSlideLayer && !isOnSlideLayer && !isGrounded && velocity.y < initialAirVelocity)
            {
                velocity.y = initialAirVelocity;
            }

            if (justLanded)
            {
                HandleLanding();
            }
        }

        AlignToSurface();

        previousYPosition = transform.position.y;
        ApplyMovement();

        UpdateSpeedUI();
        HandleFootsteps();

        wallJumpedThisFrame = false;
    }

    private void LateUpdate()
    {
        DrawGrappleRope();
        DrawSwingRope();
        HandleLandingShake();
        SyncAdditionalCamera();
    }

    private static void TickTimer(ref float timer)
    {
        if (timer > 0f)
        {
            timer -= Time.deltaTime;
        }
    }

    private void HandleLanding()
    {
        if (!isSliding && !wantsToSlide)
        {
            currentSlideSpeed = 0f;
        }

        if (currentGroundData != null)
        {
            SoundType landSound = currentGroundData.landSound == SoundType.FALL
                ? currentGroundData.fallSound
                : currentGroundData.landSound;
            SoundManager.PlaySound(landSound);
        }

        if (isSliding)
        {
            SoundManager.PlaySound(slideSound);
        }

        TriggerLandingShake(-velocity.y);
    }

    private void UpdateSpeedUI()
    {
        float speed = movementVectorSpeed;
        _currentSpeedDisplay = speed;

        // SpeedText: two decimals shifted into whole digits (14.54 -> "1454").
        // SpeedTextUI: first two digits of that number + " units" (14.54 -> "14 units").
        int detailedSpeed = Mathf.RoundToInt(speed * 100f);
        if (speedTextUI != null)
        {
            speedTextUI.text = (detailedSpeed / 100) + " units";
        }

        // Fade SpeedText out when standing still and back in when moving.
        speedTextAlpha = Mathf.MoveTowards(speedTextAlpha, speed > 0f ? 1f : 0f, speedTextFadeSpeed * Time.deltaTime);
        if (speedText != null)
        {
            speedText.text = detailedSpeed.ToString();
            Color c = speedText.color;
            c.a = speedTextAlpha;
            speedText.color = c;
        }

        if (speedFillBar != null)
        {
            speedFillBar.fillAmount = Mathf.Clamp01(speed / speedFillMax);
        }
    }

    private void SyncAdditionalCamera()
    {
        if (mainCamera == null || additionalCamera == null)
        {
            return;
        }
        additionalCamera.fieldOfView = mainCamera.fieldOfView;
    }

    #endregion // 2. UNITY LIFECYCLE


    // =================================================================================================================
    // 3. CORE MOVEMENT SYSTEMS
    // =================================================================================================================
    #region 3. CORE MOVEMENT SYSTEMS

    // -----------------------------------------------------------------------------------------------------------------
    #region 3.1 Ground & Air Locomotion
    // -----------------------------------------------------------------------------------------------------------------

    public void SetMovementEnabled(bool value)
    {
        usePlayerController = value;
        if (!value)
        {
            velocity = Vector3.zero;
        }
    }

    private void HandleMovement()
    {
        Vector3 inputDir = GetInputDirection();

        if (isSliding && !isGrounded)
        {
            HandleAirMovement(inputDir);
            return;
        }

        if (isSliding || wallRunning || activeGrappling)
        {
            return;
        }

        if (!isGrounded)
        {
            HandleAirMovement(inputDir);
            return;
        }

        if (wantsToSlide)
        {
            return;
        }

        float speed = GetMovementSpeed();
        velocity.x = inputDir.x * speed;
        velocity.z = inputDir.z * speed;
    }

    private Vector3 GetInputDirection()
    {
        // Flatten the basis: the body can be tilted by surface alignment, and a tilted
        // forward vector used to shave horizontal speed off on slopes.
        Vector3 fwd = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
        Vector3 right = Vector3.ProjectOnPlane(transform.right, Vector3.up).normalized;
        return (right * inputH + fwd * inputV).normalized;
    }

    private void HandleAirMovement(Vector3 inputDir)
    {
        if (inputDir.sqrMagnitude <= 0.1f)
        {
            return;
        }

        Vector3 currentHorizontal = horizontalVelocity;
        float currentMagnitude = currentHorizontal.magnitude;
        float control = airControlStrength * airControlMultiplier * Time.deltaTime;

        if (currentMagnitude < walkSpeed * 0.5f)
        {
            velocity.x += inputDir.x * control;
            velocity.z += inputDir.z * control;

            Vector3 newHorizontal = horizontalVelocity;
            if (newHorizontal.magnitude > walkSpeed)
            {
                horizontalVelocity = newHorizontal.normalized * walkSpeed;
            }
        }
        else
        {
            Vector3 newDir = (currentHorizontal + inputDir * control).normalized;
            horizontalVelocity = newDir * currentMagnitude;
        }
    }

    private float GetMovementSpeed()
    {
        bool hasInput = HasMoveInput;

        float targetSpeed;
        if (!hasInput || isStuck)
        {
            targetSpeed = 0f;
        }
        else if (isCrouching)
        {
            targetSpeed = crouchSpeed;
        }
        else if (Input.GetKey(runKey) || isSprintActive)
        {
            targetSpeed = runSpeed;
        }
        else
        {
            targetSpeed = walkSpeed;
        }

        // Carry real momentum (after slides, slide-jumps, wall-jumps, landings)
        // instead of snapping back to the last ground speed.
        float actualSpeed = horizontalVelocity.magnitude;
        if (hasInput && !isStuck && actualSpeed > smoothMoveSpeed)
        {
            smoothMoveSpeed = actualSpeed;
        }

        float accel;
        if (targetSpeed > smoothMoveSpeed)
        {
            if (smoothMoveSpeed < walkSpeed - 0.1f)
            {
                accel = idleToWalkAccel;
            }
            else if (smoothMoveSpeed < runSpeed - 0.1f)
            {
                accel = walkToRunAccel;
            }
            else
            {
                accel = runToSprintAccel;
            }
        }
        else if (hasInput && targetSpeed > 0f)
        {
            accel = overspeedDeceleration;
        }
        else
        {
            accel = deceleration;
        }

        smoothMoveSpeed = Mathf.MoveTowards(smoothMoveSpeed, targetSpeed, accel * Time.deltaTime);
        return smoothMoveSpeed;
    }

    private void ApplyMovement()
    {
        if (wallRunning)
        {
            velocity.y += gravity * wallRunGravityScale * Time.deltaTime;
            velocity.y = Mathf.Max(velocity.y, -wallRunMaxFallSpeed);
        }
        else if (!(swinging && activeGrappling)) // a taut swing integrates its own gravity in UpdateSwing
        {
            velocity.y += gravity * Time.deltaTime;
            velocity.y = Mathf.Max(velocity.y, gravity);
        }

        bool snapToSlide = false;
        bool followSlope = false;
        float slopeFollowY = 0f;
        if (isGrounded && velocity.y <= 0)
        {
            if (onSlideSurface)
            {
                float slopeVy = slideSurfaceNormal.y > 0.25f
                    ? -(velocity.x * slideSurfaceNormal.x + velocity.z * slideSurfaceNormal.z) / slideSurfaceNormal.y
                    : -8f;
                velocity.y = Mathf.Clamp(Mathf.Min(slopeVy - 2f, -2f), -45f, -2f);

                // Going up, move along the slope. Slide surfaces have no step offset, so
                // pushing down into the slope stalls the controller at low speed.
                followSlope = slopeVy > 0f;
                slopeFollowY = slopeVy;
                snapToSlide = !followSlope;
            }
            else if (enableSurfaceAlignment && !isJumping && Vector3.Angle(Vector3.up, currentSurfaceNormal) > 5f && currentSpeed > walkSpeed * 0.8f)
            {
                velocity.y = -10f;
            }
            else
            {
                velocity.y = -2f;
            }
            isJumping = false;
        }

        if (controller != null)
        {
            controller.stepOffset = (!isGrounded || isSliding || onSlideSurface || wantsToSlide) ? 0f : originalStepOffset;
        }

        // velocity.y stays as set above so the ground and jump checks work as before.
        Vector3 move = velocity;
        if (followSlope)
        {
            move.y = slopeFollowY;
        }

        CollisionFlags collisionFlags = controller.Move(move * Time.deltaTime);
        lastMoveVelocity = controller.velocity;
        if ((collisionFlags & CollisionFlags.Above) != 0 && velocity.y > 0)
        {
            velocity.y = 0f;
            isJumping = false;
        }

        if (snapToSlide && !isJumping && velocity.y <= 0f)
        {
            SnapToSlideSurface();
        }
    }

    private void SnapToSlideSurface()
    {
        if (controller == null || !controller.enabled)
        {
            return;
        }
        GetVaultCapsule(transform.position, out Vector3 bottom, out _, out float r);
        float probeR = Mathf.Max(0.05f, r * 0.85f);
        if (Physics.SphereCast(bottom + Vector3.up * 0.05f, probeR, Vector3.down, out RaycastHit hit, 0.65f, slideLayer, QueryTriggerInteraction.Ignore) && hit.normal.y > 0.15f)
        {
            float gap = (hit.distance - 0.05f) - (r + controller.skinWidth - probeR) / Mathf.Max(hit.normal.y, 0.25f);
            if (gap > 0.002f && gap <= 0.6f)
            {
                controller.Move(Vector3.down * gap);
            }
        }
    }

    private void OnControllerColliderHit(ControllerColliderHit hit)
    {
        if (IsInLayerMask(hit.collider, slideLayer) && hit.normal.y > 0.15f)
        {
            if (lastSlideContactFrame != Time.frameCount || hit.normal.y > lastSlideContactNormal.y)
            {
                lastSlideContactFrame = Time.frameCount;
                lastSlideContactNormal = hit.normal;
                lastSlideContactCollider = hit.collider;
            }
        }

        if (currentLadder != null || TryGrabLadder(hit))
        {
            return;
        }

        if (isSliding && isGrounded && IsSlideCrash(hit))
        {
            // On a Slide surface ending the slide restarts it downhill at full speed, so only the speed into the wall is lost.
            if (onSlideSurface)
            {
                LoseSlideSpeedIntoWall(hit);
            }
            else
            {
                EndSlide();
            }
            return;
        }

        if (isSliding && isGrounded)
        {
            SlideAlongWall(hit);
        }

        if (!isGrounded && !wallRunning && IsCrashWall(hit))
        {
            if (TryWallRunOnHit(hit))
            {
                return;
            }
            CrashAirSpeed();
            return;
        }

        PushRigidbody(hit);
    }

    private void PushRigidbody(ControllerColliderHit hit)
    {
        if (!canPushObjects)
        {
            return;
        }

        Rigidbody body = hit.collider.attachedRigidbody;
        if (body == null || body.isKinematic || hit.collider.transform.IsChildOf(transform) || hit.moveDirection.y < -0.3f)
        {
            return;
        }

        Vector3 pushDir = new Vector3(hit.moveDirection.x, 0f, hit.moveDirection.z);
        if (pushDir.sqrMagnitude < 0.001f)
        {
            return;
        }
        pushDir.Normalize();

        if (IsRunning())
        {
            if (!lastBumpTimes.TryGetValue(body, out float lastBumpTime) || Time.time - lastBumpTime >= bumpCooldown)
            {
                body.AddForce(pushDir * bumpForce, ForceMode.Impulse);
                lastBumpTimes[body] = Time.time;
                CleanupBumpTimestamps();
            }
            return;
        }

        float walk = Mathf.Max(walkSpeed, 0.01f);
        float speedFactor = Mathf.Clamp(currentSpeed / walk, 0f, Mathf.Max(1f, runSpeed / walk));
        body.AddForce(pushDir * (pushForce * speedFactor), ForceMode.Force);
    }

    private void CleanupBumpTimestamps()
    {
        if (lastBumpTimes.Count < 64)
        {
            return;
        }

        List<Rigidbody> expired = new List<Rigidbody>();
        foreach (KeyValuePair<Rigidbody, float> entry in lastBumpTimes)
        {
            if (entry.Key == null || Time.time - entry.Value >= bumpCooldown)
            {
                expired.Add(entry.Key);
            }
        }

        foreach (Rigidbody body in expired)
        {
            lastBumpTimes.Remove(body);
        }
    }

    #endregion // 3.1 Ground & Air Locomotion


    // -----------------------------------------------------------------------------------------------------------------
    #region 3.2 Sprint & Hold Sprint System
    // -----------------------------------------------------------------------------------------------------------------

    public void EnableSprintHold(bool enabled)
    {
        sprintHoldEnabled = enabled;
    }

    private void HandleSprintInput()
    {
        if (!sprintHoldEnabled || isSprintActive)
        {
            return;
        }

        bool isRunning = Input.GetKey(runKey)
            && (isGrounded || isSprintHolding)
            && horizontalVelocity.magnitude > walkSpeed + 0.1f;

        if (isRunning && !isSprintHolding)
        {
            StartCoroutine(HoldSprintRoutine());
        }
        else if (!isRunning && isSprintHolding)
        {
            StopAllCoroutines();
            CancelSprintHold();
        }
    }

    private IEnumerator HoldSprintRoutine()
    {
        isSprintHolding = true;

        if (sprintFillContainer != null)
        {
            sprintFillContainer.SetActive(true);
        }

        while (sprintHoldTimer < sprintHoldDuration)
        {
            if (!HasMoveInput && horizontalVelocity.sqrMagnitude < 0.01f)
            {
                CancelSprintHold();
                yield break;
            }

            sprintHoldTimer += Time.deltaTime;

            if (sprintFillImage != null)
            {
                sprintFillImage.fillAmount = sprintHoldTimer / sprintHoldDuration;
            }

            yield return null;
        }

        ActivateSprint();
    }

    private void CancelSprintHold()
    {
        isSprintHolding = false;
        sprintHoldTimer = 0f;

        if (sprintFillContainer != null)
        {
            sprintFillContainer.SetActive(false);
        }
        if (sprintFillImage != null)
        {
            sprintFillImage.fillAmount = 0f;
        }
    }

    private void ActivateSprint()
    {
        isSprintActive = true;
        runSpeed += sprintSpeedBonus;

        if (sprintFillContainer != null)
        {
            sprintFillContainer.SetActive(false);
        }

        SoundManager.PlaySound(SoundType.UICONFIRM);
    }

    private void ResetSprint()
    {
        if (isSliding)
        {
            return;
        }

        isSprintActive = false;
        runSpeed = originalRunSpeed;
        CancelSprintHold();
    }

    #endregion // 3.2 Sprint & Hold Sprint System


    // -----------------------------------------------------------------------------------------------------------------
    #region 3.3 Jump & Vault System
    // -----------------------------------------------------------------------------------------------------------------

    private void HandleJump()
    {
        if (wallJumpedThisFrame)
        {
            return;
        }

        if (jumpAction != null && jumpAction.WasPressedThisFrame())
        {
            if (isGrounded || coyoteTimer > 0f)
            {
                ExecuteJump();
            }
            else
            {
                jumpBufferTimer = jumpBufferDuration;
            }
            return;
        }

        if (jumpBufferTimer > 0f && isGrounded)
        {
            ExecuteJump();
        }
    }

    private void ExecuteJump()
    {
        coyoteTimer = 0f;
        jumpBufferTimer = 0f;
        lastSlideContactFrame = -10;

        // A jump out of a slide uses its own height and gravity.
        float height = isSliding ? slideJumpHeight : jumpHeight;
        float jumpGravity = isSliding ? slideJumpGravity : gravity;
        velocity.y = Mathf.Sqrt(height * -2f * jumpGravity);
        isJumping = true;
        SoundManager.PlaySound(jumpSound);
    }

    private bool TryAutoVault()
    {
        if (!autoVault || isVaulting || controller == null || !controller.enabled)
        {
            return false;
        }

        if (controller.isGrounded || currentSpeed < autoVaultMinSpeed)
        {
            return false;
        }

        Vector3 moveDir = horizontalVelocity;
        if (moveDir.sqrMagnitude < 0.01f)
        {
            return false;
        }

        Vector3 forward = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
        if (Vector3.Dot(moveDir.normalized, forward) < 0.3f)
        {
            return false;
        }

        return TryStartVault();
    }

    private bool TryStartVault()
    {
        bool crouchHeld = crouchAction != null && crouchAction.IsPressed();
        if (!vaultEnabled || controller == null || !controller.enabled || controller.isGrounded ||
            wallRunning || justWallJumped || activeGrappling || isSliding || isCrouching || wantsToSlide || crouchHeld)
        {
            return false;
        }

        GetVaultCapsule(transform.position, out Vector3 bottom, out Vector3 top, out float radius);
        float feet = bottom.y - radius;
        float bodyMiddle = (bottom.y + top.y) * 0.5f;
        Vector3 direction = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
        Vector3 probe = new Vector3(bottom.x, feet + 0.1f, bottom.z);
        if (VaultRaycast(probe, Vector3.down, 0.13f, out _) ||
            !VaultRaycast(probe, direction, radius + vaultReach, out RaycastHit wall) ||
            Mathf.Abs(wall.normal.y) > 0.3f ||
            IsInLayerMask(wall.collider, slideLayer))
        {
            return false;
        }

        Vector3 inset = Vector3.ProjectOnPlane(-wall.normal, Vector3.up).normalized;
        probe = wall.point + inset * (radius + 0.08f);
        probe.y = bodyMiddle + 0.05f;
        if (!VaultRaycast(probe, Vector3.down, bodyMiddle - feet + 0.05f, out RaycastHit ledge) ||
            IsInLayerMask(ledge.collider, slideLayer) ||
            ledge.point.y - feet < 0.15f || ledge.point.y > bodyMiddle ||
            ledge.normal.y < Mathf.Cos(controller.slopeLimit * Mathf.Deg2Rad))
        {
            return false;
        }

        Vector3 end = ledge.point + Vector3.up * (transform.position.y - feet + 0.03f);
        Vector3 raised = new Vector3(transform.position.x, end.y, transform.position.z);
        if (!VaultPathClear(transform.position, raised) || !VaultPathClear(raised, end))
        {
            return false;
        }

        vaultStart = transform.position;
        vaultEnd = end;
        vaultVelocity = horizontalVelocity;
        vaultSurface = ledge.collider;
        vaultSurfaceMatrix = vaultSurface.transform.localToWorldMatrix;
        vaultTime = coyoteTimer = jumpBufferTimer = 0f;
        velocity = Vector3.zero;
        isGrounded = isJumping = false;
        isVaulting = true;
        SoundManager.PlaySound(vaultSound);
        return true;
    }

    private void UpdateVault()
    {
        if (!vaultEnabled || !usePlayerController || !controller.enabled || activeGrappling ||
            vaultSurface == null || !vaultSurface.enabled || !vaultSurface.gameObject.activeInHierarchy ||
            vaultSurface.transform.localToWorldMatrix != vaultSurfaceMatrix)
        {
            FinishVault();
            return;
        }

        vaultTime += Time.deltaTime;
        float t = VaultProgress;
        Vector3 raised = new Vector3(vaultStart.x, vaultEnd.y, vaultStart.z);
        Vector3 next = t < 0.5f
            ? Vector3.Lerp(vaultStart, raised, t * 2f)
            : Vector3.Lerp(raised, vaultEnd, (t - 0.5f) * 2f);

        if (t >= 0.5f && transform.position.y < raised.y - 0.001f && !MoveVault(raised))
        {
            FinishVault();
            return;
        }
        if (!MoveVault(next) || t >= 1f)
        {
            FinishVault();
        }
    }

    private float VaultProgress => Mathf.Clamp01(vaultTime / Mathf.Max(0.1f, vaultDuration));

    private void HandleVaultCamera()
    {
        if (mainCamera == null)
        {
            return;
        }

        float targetCurve = isVaulting ? Mathf.Sin(VaultProgress * Mathf.PI) : 0f;
        vaultCameraCurve = Mathf.SmoothDamp(vaultCameraCurve, targetCurve, ref vaultCameraCurveVelocity, Mathf.Max(0.01f, vaultCameraSmoothTime));

        if (Mathf.Abs(vaultCameraCurve) < 0.0001f && Mathf.Abs(vaultCameraCurveVelocity) < 0.0001f)
        {
            vaultCameraCurve = 0f;
            vaultCameraCurveVelocity = 0f;
            return;
        }

        Vector3 flatVelocity = Vector3.ProjectOnPlane(vaultVelocity, Vector3.up);
        float rollDirection = 1f;
        if (flatVelocity.sqrMagnitude > 0.0001f)
        {
            float side = Vector3.Dot(flatVelocity.normalized, transform.right);
            if (Mathf.Abs(side) > 0.05f)
            {
                rollDirection = Mathf.Sign(side);
            }
        }

        Vector3 vaultRotation = new Vector3(
            rotationX + vaultCameraPitch * vaultCameraCurve,
            0f,
            currentTilt + rollDirection * vaultCameraRoll * vaultCameraCurve);

        if (IsValidRotation(vaultRotation))
        {
            mainCamera.transform.localRotation = Quaternion.Euler(vaultRotation);
        }
    }

    private bool MoveVault(Vector3 target)
    {
        if (!VaultPathClear(transform.position, target))
        {
            return false;
        }
        controller.Move(target - transform.position);
        return (transform.position - target).sqrMagnitude < 0.0004f;
    }

    private void FinishVault()
    {
        isVaulting = false;
        velocity = vaultVelocity + Vector3.down * 2f;
    }

    private void GetVaultCapsule(Vector3 position, out Vector3 bottom, out Vector3 top, out float radius)
    {
        Vector3 scale = controller.transform.lossyScale;
        radius = controller.radius * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.z));
        float halfSegment = Mathf.Max(0f, controller.height * Mathf.Abs(scale.y) * 0.5f - radius);
        Vector3 center = controller.transform.TransformPoint(controller.center) + position - transform.position;
        bottom = center - Vector3.up * halfSegment;
        top = center + Vector3.up * halfSegment;
    }

    private bool VaultRaycast(Vector3 origin, Vector3 direction, float distance, out RaycastHit hit)
    {
        hit = default;
        float nearest = float.PositiveInfinity;
        foreach (RaycastHit candidate in Physics.RaycastAll(origin, direction, distance, vaultLayers, QueryTriggerInteraction.Ignore))
        {
            if (candidate.transform.IsChildOf(transform) || candidate.distance >= nearest)
            {
                continue;
            }
            hit = candidate;
            nearest = candidate.distance;
        }
        return hit.collider != null;
    }

    private bool VaultPathClear(Vector3 from, Vector3 to)
    {
        GetVaultCapsule(from, out Vector3 bottom, out Vector3 top, out float radius);
        Vector3 scale = controller.transform.lossyScale;
        radius = Mathf.Max(0.01f, radius - controller.skinWidth * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.z)) - 0.005f);
        Vector3 delta = to - from;
        foreach (Collider other in Physics.OverlapCapsule(bottom + delta, top + delta, radius, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            if (!other.transform.IsChildOf(transform))
            {
                return false;
            }
        }
        if (delta.sqrMagnitude < 0.000001f)
        {
            return true;
        }
        foreach (RaycastHit hit in Physics.CapsuleCastAll(bottom, top, radius, delta.normalized, delta.magnitude, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            if (!hit.transform.IsChildOf(transform))
            {
                return false;
            }
        }
        return true;
    }

    #endregion // 3.3 Jump & Vault System


    // -----------------------------------------------------------------------------------------------------------------
    #region 3.4 Slide & Crouch System
    // -----------------------------------------------------------------------------------------------------------------

    private void HandleSlide(bool justLanded = false)
    {
        bool crouchPressed = crouchAction != null && crouchAction.WasPressedThisFrame();
        bool crouchReleased = crouchAction != null && crouchAction.WasReleasedThisFrame();
        bool crouchHeld = crouchAction != null && crouchAction.IsPressed();

        if (crouchPressed)
        {
            HandleSlideInput();
        }
        if (crouchReleased)
        {
            wantsToStandUp = true;
        }

        if (wantsToStandUp && CanStandUp())
        {
            StandUp();
        }

        if (wantsToSlide && isGrounded)
        {
            if (Mathf.Max(currentSpeed, currentSlideSpeed) >= 7f || onSlideSurface)
            {
                StartSlide();
            }
            else
            {
                StartCrouch();
            }
            wantsToSlide = false;
        }
        else if (isGrounded && !isSliding && onSlideSurface && crouchHeld)
        {
            isCrouching = false;
            StartSlide();
        }

        if (isSliding && isGrounded)
        {
            UpdateSlide(justLanded);
        }
        else if (!isGrounded)
        {
            isOnSlideLayer = false;
        }
    }

    private void HandleSlideInput()
    {
        if (!isGrounded)
        {
            wantsToSlide = true;
            jumpBufferTimer = 0f;
        }
        else if (CanStartSlide() || onSlideSurface)
        {
            isCrouching = false;
            StartSlide();
        }
        else
        {
            StartCrouch();
        }
    }

    private bool CanStartSlide()
    {
        return currentSpeed >= 7f && HasMoveInput && slideCooldownTimer <= 0f;
    }

    private bool CanStandUp()
    {
        if (controller == null || !GetStandUpProbe(out Vector3 origin, out float probe, out float dist))
        {
            return true;
        }
        int mask = Physics.DefaultRaycastLayers & ~(1 << gameObject.layer);
        return !Physics.SphereCast(origin, probe, Vector3.up, out _, dist, mask, QueryTriggerInteraction.Ignore);
    }

    private void StandUp()
    {
        isSliding = false;
        isCrouching = false;
        currentSlideSpeed = 0f;
        isOnSlideLayer = false;
        slideCooldownTimer = slideCooldown;
        wantsToStandUp = false;
        wantsToSlide = false;

        SetVerticalScale(originalScale.y);
        SoundManager.StopSound(slideSound);
    }

    private void StartCrouch()
    {
        isCrouching = true;
        SetCrouchScale();
    }

    private void SetCrouchScale()
    {
        SetVerticalScale(originalScale.y * crouchScale);
    }

    private void SetVerticalScale(float targetScaleY)
    {
        float delta = controller != null ? controller.height * 0.5f * (targetScaleY - transform.localScale.y) : 0f;
        bool canMove = controller != null && controller.enabled && isGrounded;
        if (delta > 0.0001f && canMove)
        {
            controller.Move(Vector3.up * delta);
        }
        transform.localScale = new Vector3(originalScale.x, targetScaleY, originalScale.z);
        if (delta < -0.0001f && canMove)
        {
            controller.Move(Vector3.up * delta);
        }
    }

    private void StartSlide()
    {
        isSliding = true;
        isSprintSlide = isSprintActive;
        CaptureSlideDirection();

        // Normal ground: the slide starts with exactly the speed you had and then
        // loses it (friction). Only a Slide-layer surface gives speed.
        currentSlideSpeed = Mathf.Max(horizontalVelocity.magnitude, currentSlideSpeed);
        // Going up keeps the speed the player had, the minimum and the boost are for going down.
        if (onSlideSurface && !IsMovingUphill(slideSurfaceNormal))
        {
            currentSlideSpeed = Mathf.Max(currentSlideSpeed, slideSpeed);
            if (slideBoostTimer <= 0f && slideBoost > 0f)
            {
                currentSlideSpeed = Mathf.Max(currentSlideSpeed, Mathf.Min(currentSlideSpeed + slideBoost, slideBoostSpeedCap));
                slideBoostTimer = slideBoostCooldown;
            }
        }
        SetCrouchScale();

        SoundManager.PlaySound(slideSound);
    }

    // Slide ran out of speed on normal ground: keep crouching and keep the remaining
    // speed (it eases down to crouch speed) instead of stopping dead.
    private void SlideToCrouch()
    {
        smoothMoveSpeed = currentSlideSpeed;
        StopSlideState();
    }

    private void EndSlide()
    {
        horizontalVelocity = Vector3.zero;
        smoothMoveSpeed = 0f;
        StopSlideState();
    }

    private void StopSlideState()
    {
        isSliding = false;
        isCrouching = true;
        currentSlideSpeed = 0f;
        slideCooldownTimer = slideCooldown;
        SoundManager.StopSound(slideSound);
    }

    private void CrashAirSpeed()
    {
        if (isSliding)
        {
            EndSlide();
            return;
        }

        horizontalVelocity = Vector3.zero;
        smoothMoveSpeed = 0f;
    }

    private bool IsCrashWall(ControllerColliderHit hit)
    {
        if (!IsWallHit(hit))
        {
            return false;
        }

        Vector3 horizontal = horizontalVelocity;
        if (horizontal.sqrMagnitude < 0.01f)
        {
            return false;
        }

        // Only count surfaces the player is driving into; grazing a wall
        // sideways keeps the speed.
        return Vector3.Dot(horizontal.normalized, hit.normal) < -0.5f;
    }

    private bool IsWallHit(ControllerColliderHit hit)
    {
        if (hit.collider.attachedRigidbody != null)
        {
            return false;
        }

        return IsInLayerMask(hit.collider, wallLayer) ||
               (Mathf.Abs(hit.normal.y) < 0.3f && !IsInLayerMask(hit.collider, slideLayer | rampLayer));
    }

    // For the slide a wall is any face the controller can not stand on, steep and overhanging
    // ones included. Tilted obstacles have almost no vertical faces, and without this the
    // controller rides up a steep face and gets pushed back off it.
    private bool IsSlideBlocker(ControllerColliderHit hit)
    {
        Vector3 n = hit.normal;
        if (hit.collider.attachedRigidbody != null || n.y >= Mathf.Cos(controller.slopeLimit * Mathf.Deg2Rad))
        {
            return false;
        }

        // Ceilings have no side to slide along.
        if (n.x * n.x + n.z * n.z < 0.1f)
        {
            return false;
        }

        if (IsInLayerMask(hit.collider, wallLayer))
        {
            return true;
        }
        if (IsInLayerMask(hit.collider, slideLayer | rampLayer))
        {
            return false;
        }

        // A floor seam touches the feet with a steep normal too. A steep face of an
        // obstacle is touched higher up the capsule, so only that one counts.
        return Mathf.Abs(n.y) < 0.3f || hit.point.y - controller.bounds.min.y > 0.1f;
    }

    private bool IsSlideCrash(ControllerColliderHit hit)
    {
        Vector3 horizontal = horizontalVelocity;
        if (horizontal.sqrMagnitude < 0.01f || !IsSlideBlocker(hit))
        {
            return false;
        }

        Vector3 wallN = new Vector3(hit.normal.x, 0f, hit.normal.z).normalized;
        return Vector3.Dot(horizontal.normalized, wallN) < -Mathf.Sin(slideCrashAngle * Mathf.Deg2Rad);
    }

    // Grazing a wall turns the slide along it. Otherwise slope gravity keeps turning
    // the stored direction into the wall until it counts as a crash.
    private void SlideAlongWall(ControllerColliderHit hit)
    {
        if (!IsSlideBlocker(hit))
        {
            return;
        }

        Vector3 wallN = new Vector3(hit.normal.x, 0f, hit.normal.z).normalized;
        Vector3 dir = SlideDirToWorld();
        float into = Vector3.Dot(dir, wallN);
        if (into < 0f)
        {
            SetSlideDirFromWorld(dir - wallN * into);
        }
    }

    private void LoseSlideSpeedIntoWall(ControllerColliderHit hit)
    {
        Vector3 wallN = new Vector3(hit.normal.x, 0f, hit.normal.z);
        if (wallN.sqrMagnitude < 0.0001f)
        {
            return;
        }
        wallN.Normalize();

        Vector3 dir = SlideDirToWorld();
        Vector3 slideVelocity = dir * currentSlideSpeed;
        float into = Vector3.Dot(slideVelocity, wallN);
        if (into >= 0f)
        {
            return;
        }

        slideVelocity -= wallN * into;
        currentSlideSpeed = slideVelocity.magnitude;
        if (currentSlideSpeed > 0.01f)
        {
            dir = slideVelocity / currentSlideSpeed;
            SetSlideDirFromWorld(dir);
        }
        ApplySlideVelocity(dir);
    }

    private void UpdateSlide(bool justLanded = false)
    {
        isOnSlideLayer = onSlideSurface;

        if (onSlideSurface)
        {
            HandleSlopeSliding(slideSurfaceNormal, justLanded);
        }
        else if (CastGroundSphere(groundLayer, out _))
        {
            HandleGroundSliding();
        }
    }

    private void HandleSlopeSliding(Vector3 n, bool justLanded = false)
    {
        // Horizontal part of the normal points downhill and its length is sin of the slope.
        // Gravity pulls the slide velocity along it, so going up it slows down and then
        // turns back down on its own, whatever the camera does.
        Vector3 flatN = new Vector3(n.x, 0f, n.z);
        Vector3 dir = SlideDirToWorld();
        Vector3 slideVelocity = dir * currentSlideSpeed;

        Vector3 accel = flatN * (-gravity * slopeSlideGravity);
        // Slide layer pushes forward, but not while going up. Checked by direction, so a slide
        // stopped by a wall uphill is not pushed back into it.
        if (Vector3.Dot(dir, flatN) >= 0f)
        {
            accel += dir * slideAcceleration;
        }

        // Speed already above the max is kept, it just can not grow.
        slideVelocity = Vector3.ClampMagnitude(slideVelocity + accel * Time.deltaTime, Mathf.Max(maxSlideSpeed, currentSlideSpeed));
        currentSlideSpeed = slideVelocity.magnitude;
        if (currentSlideSpeed > 0.01f)
        {
            dir = slideVelocity / currentSlideSpeed;
            SetSlideDirFromWorld(dir);
        }

        // currentSlideSpeed is horizontal speed (what the HUD shows). The vertical part
        // is produced by ApplyMovement from the surface normal.
        ApplySlideVelocity(dir);

        // On a slope gravity always gets it moving again, so only flat ground can stop it.
        if (currentSlideSpeed <= 0.5f && flatN.sqrMagnitude < 0.0001f)
        {
            EndSlide();
        }
    }

    // Takes the slide direction from the current movement, so a slide can go back or sideways.
    private void CaptureSlideDirection()
    {
        Vector3 moveDir = new Vector3(horizontalVelocity.x, 0f, horizontalVelocity.z);
        Vector3 flatN = new Vector3(slideSurfaceNormal.x, 0f, slideSurfaceNormal.z);
        if (moveDir.sqrMagnitude > 1f)
        {
            SetSlideDirFromWorld(moveDir);
        }
        else if (onSlideSurface && flatN.sqrMagnitude > 0.0001f)
        {
            SetSlideDirFromWorld(flatN);
        }
        else
        {
            slideDirLocal = Vector3.forward;
        }
    }

    private Vector3 SlideDirToWorld()
    {
        return Quaternion.Euler(0f, transform.eulerAngles.y, 0f) * slideDirLocal;
    }

    private void SetSlideDirFromWorld(Vector3 worldDir)
    {
        worldDir.y = 0f;
        if (worldDir.sqrMagnitude > 0.0001f)
        {
            slideDirLocal = Quaternion.Euler(0f, -transform.eulerAngles.y, 0f) * worldDir.normalized;
        }
    }

    private bool IsMovingUphill(Vector3 n)
    {
        Vector3 flatN = new Vector3(n.x, 0f, n.z);
        return flatN.sqrMagnitude > 0.0001f && Vector3.Dot(horizontalVelocity, -flatN.normalized) > 1f;
    }

    private void HandleGroundSliding()
    {
        // Normal ground: friction from the first frame. A slide started from the
        // speed boost loses speed slower than one started from a normal run.
        float friction = isSprintSlide ? sprintSlideDecayRate : slideDecayRate;
        currentSlideSpeed = Mathf.Max(currentSlideSpeed - friction * Time.deltaTime, 0f);

        ApplySlideVelocity(SlideDirToWorld());

        if (currentSlideSpeed <= slideMinSpeed)
        {
            SlideToCrouch();
        }
    }

    private void ApplySlideVelocity(Vector3 direction)
    {
        velocity.x = direction.x * currentSlideSpeed;
        velocity.z = direction.z * currentSlideSpeed;
    }

    #endregion // 3.4 Slide & Crouch System


    // -----------------------------------------------------------------------------------------------------------------
    #region 3.5 Wall Running System
    // -----------------------------------------------------------------------------------------------------------------

    public void SetWallRunning(bool value)
    {
        wallRunning = value;
    }

    public void SetWallJumped()
    {
        justWallJumped = true;
    }

    public void SetWallRunningKey(KeyCode newKey)
    {
        jumpKey = newKey;
    }

    public void SetSlideKey(KeyCode newKey)
    {
        slideKey = newKey;
    }

    private void CheckForWalls()
    {
        if (activeGrappling || wallJumpTimer > 0f || slideDetachTimer > 0f)
        {
            if (wallRunning)
            {
                StopWallRun();
            }
            return;
        }

        if (isGrounded)
        {
            if (wallRunning)
            {
                StopWallRun();
            }
            lastWall = null;
            return;
        }

        Vector3 origin = transform.position;
        float probeRadius = WallProbeRadius;

        if (wallRunning)
        {
            if (Physics.Raycast(origin, -wallFaceNormal, out RaycastHit sideHit, probeRadius + 0.05f, wallLayer, QueryTriggerInteraction.Ignore)
                && Mathf.Abs(Vector3.Dot(sideHit.normal, Vector3.up)) < 0.3f)
            {
                wallNormal = sideHit.normal;
                wallFaceNormal = sideHit.normal;
                currentWall = sideHit.collider;
                return;
            }

            lastWall = currentWall;
            slideDetachTimer = 0.2f;
            StopWallRun();
            return;
        }

        int hitCount = Physics.OverlapSphereNonAlloc(origin, probeRadius, wallBuffer, wallLayer, QueryTriggerInteraction.Ignore);
        Collider chosenWall = null;
        Vector3 directionToWall = Vector3.zero;
        float closestDist = float.MaxValue;

        for (int i = 0; i < hitCount; i++)
        {
            Collider wallCollider = wallBuffer[i];
            if (wallCollider == null)
            {
                continue;
            }

            Vector3 dir = SafeClosestPoint(wallCollider, origin) - origin;
            float distSqr = dir.sqrMagnitude;
            Vector3 dirNorm = dir.normalized;
            if (Mathf.Abs(Vector3.Dot(dirNorm, Vector3.up)) < 0.3f && distSqr < closestDist)
            {
                closestDist = distSqr;
                chosenWall = wallCollider;
                directionToWall = dirNorm;
            }
        }

        if (chosenWall == null)
        {
            return;
        }

        if (Physics.Raycast(origin - directionToWall * 0.1f, directionToWall, out RaycastHit hit, probeRadius + 0.1f, wallLayer, QueryTriggerInteraction.Ignore))
        {
            wallNormal = hit.normal;
            wallFaceNormal = hit.normal;
            currentWall = chosenWall;

            if (CanStartWallRun())
            {
                StartWallRun();
            }
        }
    }

    // Move in Update usually touches the wall before CheckForWalls in FixedUpdate sees it.
    // Grab the wall right on contact, otherwise the air crash eats all the speed.
    private bool TryWallRunOnHit(ControllerColliderHit hit)
    {
        if (activeGrappling || !IsInLayerMask(hit.collider, wallLayer) || Mathf.Abs(hit.normal.y) >= 0.3f)
        {
            return false;
        }

        wallNormal = hit.normal;
        wallFaceNormal = hit.normal;
        if (!CanStartWallRun())
        {
            return false;
        }

        // On cooldown just keep the speed. CheckForWalls grabs the wall when it ends.
        if (wallJumpTimer > 0f || slideDetachTimer > 0f)
        {
            return true;
        }

        currentWall = hit.collider;
        StartWallRun();
        return true;
    }

    // Collider.ClosestPoint only works for primitives and convex meshes; level
    // geometry made of concave MeshColliders spammed a console warning every frame.
    private static Vector3 SafeClosestPoint(Collider col, Vector3 point)
    {
        if (col is BoxCollider || col is SphereCollider || col is CapsuleCollider || (col is MeshCollider mc && mc.convex))
        {
            return col.ClosestPoint(point);
        }
        return col.ClosestPointOnBounds(point);
    }

    // Camera-relative move input, flattened (raw input action, not the blocked inputH/inputV).
    private Vector3 GetCameraMoveInput()
    {
        Vector2 moveInput = moveAction != null ? moveAction.ReadValue<Vector2>() : Vector2.zero;
        Transform view = mainCamera != null ? mainCamera.transform : transform;
        Vector3 inputDir = view.forward * moveInput.y + view.right * moveInput.x;
        inputDir.y = 0f;
        return inputDir;
    }

    // Called right after wallFaceNormal is set to the candidate wall's normal.
    private bool CanStartWallRun()
    {
        Vector3 inputDir = GetCameraMoveInput();
        Vector3 movementDir = inputDir.sqrMagnitude >= 0.01f ? inputDir : horizontalVelocity;
        if (movementDir.sqrMagnitude < 0.01f)
        {
            return false;
        }
        return Vector3.Dot(movementDir.normalized, GetWallForward()) > 0.1f;
    }

    private void StartWallRun()
    {
        wallRunning = true;
        isActivelyWallRunning = true;

        wallForward = GetWallForward();
        currentWallRunSpeed = horizontalVelocity.magnitude;

        if (lastWall != null && lastWall != currentWall && Time.time - lastWallJumpTime < wallToWallWindow)
        {
            currentWallRunSpeed += wallToWallBoost;
        }

        if (currentWallRunSpeed < 2f && moveAction != null && moveAction.ReadValue<Vector2>().y > 0.1f)
        {
            currentWallRunSpeed = 2f;
        }
        velocity.y = Mathf.Clamp(velocity.y, -wallRunMaxFallSpeed, 0f);
    }

    public void StopWallRun()
    {
        if (wallRunning)
        {
            horizontalVelocity = wallForward * currentWallRunSpeed;
        }

        wallRunning = false;
        isActivelyWallRunning = false;
        currentWallRunSpeed = 0f;
    }

    private void DetachWallRun(float cooldown = 0.2f)
    {
        lastWall = currentWall;
        slideDetachTimer = Mathf.Max(slideDetachTimer, cooldown);
        StopWallRun();
    }

    private Vector3 GetWallForward()
    {
        Vector3 wallTangent = Vector3.Cross(wallFaceNormal, Vector3.up).normalized;
        Vector3 lookDir = mainCamera != null ? mainCamera.transform.forward : transform.forward;
        lookDir.y = 0f;
        lookDir.Normalize();
        return Vector3.Dot(lookDir, wallTangent) < 0f ? -wallTangent : wallTangent;
    }

    private void HandleWallRun()
    {
        Vector3 inputDir = GetCameraMoveInput();
        wallForward = GetWallForward();

        if (Physics.SphereCast(transform.position, 0.15f, wallForward, out RaycastHit forwardHit, BodyRadius + 0.15f, wallLayer, QueryTriggerInteraction.Ignore)
            && Vector3.Dot(forwardHit.normal, wallForward) < -0.2f)
        {
            DetachWallRun();
            return;
        }

        bool hasInput = inputDir.sqrMagnitude > 0.01f;
        float forwardInput;
        if (hasInput)
        {
            forwardInput = Vector3.Dot(inputDir.normalized, wallForward);
        }
        else
        {
            // Carry the saved momentum along the wall when no key is held.
            forwardInput = currentWallRunSpeed > wallRunMinSpeed * 0.5f ? 1f : 0f;
        }

        // Let go immediately when the player stops, turns back, or stops moving
        // along the wall. Wall running should never keep the player glued there.
        if (forwardInput <= 0.05f || (!hasInput && currentWallRunSpeed <= wallRunMinSpeed))
        {
            DetachWallRun();
            return;
        }

        float targetSpeed = Mathf.Max(wallRunSpeed, currentWallRunSpeed);
        currentWallRunSpeed = Mathf.Max(Mathf.MoveTowards(currentWallRunSpeed, targetSpeed, wallRunAcceleration * Time.deltaTime), 0f);

        if (currentWallRunSpeed < wallRunMinSpeed)
        {
            DetachWallRun();
            return;
        }

        isActivelyWallRunning = currentWallRunSpeed > 0.5f;
        horizontalVelocity = wallForward * currentWallRunSpeed;
    }

    private void WallJump()
    {
        Vector3 awayDir = wallNormal;
        awayDir.y = 0f;
        if (awayDir.sqrMagnitude < 0.001f)
        {
            awayDir = transform.forward;
        }
        awayDir.Normalize();

        Vector3 alongDir = wallForward;
        alongDir.y = 0f;
        if (alongDir.sqrMagnitude < 0.001f)
        {
            alongDir = Vector3.Cross(awayDir, Vector3.up).normalized;
        }
        alongDir.Normalize();

        horizontalVelocity = alongDir * Mathf.Max(currentWallRunSpeed, wallRunSpeed) + awayDir * wallJumpForce;
        verticalVelocity = wallJumpHeight;
        isJumping = true;
        lastSlideContactFrame = -10;

        wallJumpTimer = wallJumpCooldown;
        wallJumpedThisFrame = true;
        lastWall = currentWall;
        lastWallJumpTime = Time.time;
        justWallJumped = true;

        wallRunning = false;
        isActivelyWallRunning = false;
        currentWallRunSpeed = 0f;

        SoundManager.PlaySound(jumpSound);
    }

    #endregion // 3.5 Wall Running System


    // -----------------------------------------------------------------------------------------------------------------
    #region 3.6 Ladder Climbing
    // -----------------------------------------------------------------------------------------------------------------

    private bool TryGrabLadder(ControllerColliderHit hit)
    {
        if (!usePlayerController || ladderCooldownTimer > 0f || isVaulting || isSliding || wantsToSlide || activeGrappling ||
            Mathf.Abs(hit.normal.y) >= 0.3f || !Ladder.TryGetLadder(hit.collider, out Ladder ladder))
        {
            return false;
        }

        Vector3 normal = new Vector3(hit.normal.x, 0f, hit.normal.z).normalized;
        Vector3 inputDir = GetCameraMoveInput();
        Vector3 moveDir = inputDir.sqrMagnitude >= 0.01f ? inputDir : horizontalVelocity;
        if (moveDir.sqrMagnitude < 0.01f || Vector3.Dot(moveDir.normalized, -normal) < 0.5f)
        {
            return false;
        }

        // Already above the top, grabbing would push the player off right away.
        if (LadderFeetY() >= ladder.TopY)
        {
            return false;
        }

        if (wallRunning)
        {
            StopWallRun();
        }

        currentLadder = ladder;
        ladderNormal = normal;
        ladderEntrySpeed = horizontalVelocity.magnitude;
        velocity = Vector3.zero;
        smoothMoveSpeed = 0f;
        isGrounded = wasGrounded = false;
        isJumping = false;
        coyoteTimer = jumpBufferTimer = 0f;
        return true;
    }

    private void UpdateLadder()
    {
        if (!usePlayerController || !currentLadder.isActiveAndEnabled || controller == null || !controller.enabled)
        {
            LeaveLadder();
            return;
        }

        if (crouchAction != null && crouchAction.WasPressedThisFrame())
        {
            LeaveLadder();
            return;
        }

        if (jumpAction != null && jumpAction.WasPressedThisFrame())
        {
            PushOffLadder(false);
            return;
        }

        float moveY = moveAction != null ? moveAction.ReadValue<Vector2>().y : 0f;
        float climb = 0f;
        if (moveY > 0.1f)
        {
            climb = moveY * currentLadder.ClimbUpSpeed;
        }
        else if (moveY < -0.1f)
        {
            climb = moveY * currentLadder.ClimbDownSpeed;
        }

        velocity = new Vector3(0f, climb, 0f);
        CollisionFlags flags = controller.Move(velocity * Time.deltaTime);

        if (climb < 0f && (flags & CollisionFlags.Below) != 0)
        {
            LeaveLadder();
            return;
        }

        if (climb > 0f && LadderFeetY() >= currentLadder.TopY)
        {
            PushOffLadder(true);
        }
    }

    private void LeaveLadder()
    {
        if (currentLadder != null)
        {
            ladderCooldownTimer = currentLadder.RegrabCooldown;
        }
        currentLadder = null;
    }

    private void PushOffLadder(bool fromTop)
    {
        Ladder ladder = currentLadder;
        LeaveLadder();

        Transform view = mainCamera != null ? mainCamera.transform : transform;
        Vector3 dir = view.forward;
        dir.y = 0f;
        dir = dir.sqrMagnitude > 0.0001f ? dir.normalized : Vector3.zero;

        // A jump can't go into the ladder, so that part is dropped. At the top it
        // is kept, it carries the player over the edge.
        float into = Vector3.Dot(dir, -ladderNormal);
        if (!fromTop && into > 0f)
        {
            dir += ladderNormal * into;
        }

        horizontalVelocity = dir * ladder.PushForce;
        velocity.y = ladder.PushUpForce;
        isJumping = true;

        if (ladder.KeepEntrySpeed && dir.sqrMagnitude > 0.01f && horizontalVelocity.magnitude < ladderEntrySpeed)
        {
            horizontalVelocity = dir.normalized * ladderEntrySpeed;
            smoothMoveSpeed = Mathf.Max(smoothMoveSpeed, ladderEntrySpeed);
        }

        if (ladder.GiveSprint)
        {
            GrantSprint(dir);
        }

        SoundManager.PlaySound(jumpSound);
    }

    // Turns the sprint on without the hold and makes sure the player has sprint speed.
    private void GrantSprint(Vector3 direction)
    {
        if (!isSprintActive)
        {
            StopAllCoroutines();
            CancelSprintHold();
            ActivateSprint();
        }

        smoothMoveSpeed = Mathf.Max(smoothMoveSpeed, runSpeed);
        // Looking straight at the ladder leaves almost no direction, then only the mode is given.
        if (direction.sqrMagnitude > 0.01f && horizontalVelocity.magnitude < runSpeed)
        {
            horizontalVelocity = direction.normalized * runSpeed;
        }
    }

    private float LadderFeetY()
    {
        GetVaultCapsule(transform.position, out Vector3 bottom, out _, out float radius);
        return bottom.y - radius;
    }

    #endregion // 3.6 Ladder Climbing

    #endregion // 3. CORE MOVEMENT SYSTEMS


    // =================================================================================================================
    // 4. HOOK & ROPE SYSTEMS
    // =================================================================================================================
    #region 4. HOOK & ROPE SYSTEMS

    // -----------------------------------------------------------------------------------------------------------------
    #region 4.1 Rope Rendering (shared by grapple and swing)
    // -----------------------------------------------------------------------------------------------------------------

    // Grapple and swing each get their own LineRenderer. A renderer that is missing,
    // shared between both hooks, has no material or sits on a layer the main camera
    // does not draw is fixed here, otherwise the rope is invisible.
    private void SetupRopeRenderers()
    {
        grappleLr = PrepareRopeRenderer(grappleLr, "GrappleRope");
        if (swingLr == grappleLr)
        {
            swingLr = null;
        }
        swingLr = PrepareRopeRenderer(swingLr, "SwingRope");
    }

    private LineRenderer PrepareRopeRenderer(LineRenderer lr, string ropeName)
    {
        if (lr == null)
        {
            GameObject ropeObject = new GameObject(ropeName);
            ropeObject.transform.SetParent(transform, false);
            lr = ropeObject.AddComponent<LineRenderer>();
            lr.widthMultiplier = ropeWidth;
            lr.numCapVertices = 2;
            lr.startColor = ropeColor;
            lr.endColor = ropeColor;
        }

        if (mainCamera != null && (mainCamera.cullingMask & (1 << lr.gameObject.layer)) == 0)
        {
            lr.gameObject.layer = 0; // Default: drawn by the main camera
        }

        if (lr.sharedMaterial == null)
        {
            lr.sharedMaterial = GetRopeMaterial();
        }

        lr.useWorldSpace = true;
        lr.shadowCastingMode = ShadowCastingMode.Off;
        lr.receiveShadows = false;
        lr.positionCount = 0;
        lr.enabled = false;
        return lr;
    }

    private Material GetRopeMaterial()
    {
        if (ropeMaterial != null)
        {
            return ropeMaterial;
        }

        Shader shader = Shader.Find("Sprites/Default");
        if (shader == null)
        {
            shader = Shader.Find("Universal Render Pipeline/Unlit");
        }
        if (shader == null)
        {
            Debug.LogWarning("PlayerController: no shader found for the hook rope. Assign Rope Material in the Inspector.", this);
            return null;
        }

        ropeMaterial = new Material(shader);
        ropeMaterial.name = "HookRope (runtime)";
        ropeMaterial.color = ropeColor;
        if (ropeMaterial.HasProperty("_BaseColor"))
        {
            ropeMaterial.SetColor("_BaseColor", ropeColor);
        }
        return ropeMaterial;
    }

    private Vector3 RopeStart(Transform tip)
    {
        return tip != null ? tip.position : transform.position;
    }

    private static void ShowRope(LineRenderer lr, int segments)
    {
        if (lr != null)
        {
            lr.positionCount = segments;
            lr.enabled = true;
        }
    }

    private static void HideRope(LineRenderer lr)
    {
        if (lr != null)
        {
            lr.enabled = false;
            lr.positionCount = 0;
        }
    }

    // Flies the hook tip from the gun to the target, then draws a straight rope.
    // While the hook is flying the rope wobbles in a sine wave.
    private void DrawRope(LineRenderer lr, Vector3 startPos, Vector3 endPos, ref bool flying, ref float flyProgress,
        ref Vector3 tipPosition, float waveSpeed, float waveHeight)
    {
        if (!IsValidVector(startPos) || !IsValidVector(endPos))
        {
            return;
        }

        if (flying)
        {
            flyProgress += Time.deltaTime * 8f;
            if (flyProgress >= 1f)
            {
                flyProgress = 1f;
                flying = false;
            }
            tipPosition = Vector3.Lerp(startPos, endPos, flyProgress);
        }
        else
        {
            tipPosition = endPos;
        }

        if (!IsValidVector(tipPosition))
        {
            tipPosition = endPos;
        }

        int segments = lr.positionCount;
        Vector3 perpendicular = Vector3.zero;
        bool wave = flying && segments > 2 && TryGetRopePerpendicular(tipPosition - startPos, out perpendicular);
        float intensity = Mathf.Clamp01(flyProgress * 2f);

        for (int i = 0; i < segments; i++)
        {
            float t = segments > 1 ? (float)i / (segments - 1) : 0f;
            Vector3 point = Vector3.Lerp(startPos, tipPosition, t);

            if (wave)
            {
                float wave1 = Mathf.Sin(t * Mathf.PI * 2f + Time.time * waveSpeed) * waveHeight;
                float wave2 = Mathf.Sin(t * Mathf.PI * 3f + Time.time * waveSpeed * 1.5f) * waveHeight * 0.3f;
                float fadeOut = Mathf.Pow(Mathf.Sin(t * Mathf.PI), 0.5f);
                Vector3 waveOffset = perpendicular * ((wave1 + wave2) * fadeOut * intensity);
                if (IsValidVector(waveOffset))
                {
                    point += waveOffset;
                }
            }

            lr.SetPosition(i, point);
        }
    }

    private static bool TryGetRopePerpendicular(Vector3 ropeDirection, out Vector3 perpendicular)
    {
        perpendicular = Vector3.zero;
        if (ropeDirection.magnitude <= 0.01f)
        {
            return false;
        }

        ropeDirection.Normalize();
        perpendicular = Vector3.Cross(ropeDirection, Vector3.up);
        if (perpendicular.magnitude < 0.1f)
        {
            perpendicular = Vector3.Cross(ropeDirection, Vector3.right);
        }
        if (perpendicular.magnitude <= 0.01f)
        {
            return false;
        }

        perpendicular.Normalize();
        return true;
    }

    // Shows the "switch" crosshair while a grapple/swing target is under the crosshair.
    private void UpdateHookCrosshair()
    {
        bool canHook = false;
        if ((grapplingEnabled || swingingEnabled) && !grappling && !swinging && mainCamera != null)
        {
            canHook = HookTracker.GetPriorityTracker() != null ||
                (Physics.Raycast(mainCamera.transform.position, mainCamera.transform.forward, out RaycastHit hit, Mathf.Max(maxGrappleDistance, maxSwingDistance))
                 && IsInLayerMask(hit.collider, whatIsGrappleable));
        }

        if (canHook == wasLookingAtGrappleable)
        {
            return;
        }
        wasLookingAtGrappleable = canHook;

        if (hookCrosshair == null)
        {
            hookCrosshair = FindFirstObjectByType<CrosshairSwitcher>();
        }
        if (hookCrosshair == null)
        {
            return;
        }

        if (canHook)
        {
            hookCrosshair.ShowSwitchCrosshair();
        }
        else
        {
            hookCrosshair.HideSwitchCrosshair();
        }
    }

    #endregion // 4.1 Rope Rendering


    // -----------------------------------------------------------------------------------------------------------------
    #region 4.2 Grappling Hook System
    // -----------------------------------------------------------------------------------------------------------------

    private void HandleGrapplingInput()
    {
        if (!grapplingEnabled)
        {
            return;
        }

        if (Input.GetKeyDown(grappleKey))
        {
            StartGrapple();
        }
        if (Input.GetKeyUp(grappleKey) && grappling)
        {
            StopGrapple();
        }
        TickTimer(ref grapplingCdTimer);
        if (pulling)
        {
            UpdateGrapplePull();
        }
        if (carriedNode != null)
        {
            UpdateCarriedNode();
        }
    }

    private void UpdateGrapplePull()
    {
        if (Vector3.Distance(transform.position, grapplePoint) < 1f)
        {
            StopGrapple();
            return;
        }

        Vector3 dir = (grapplePoint - transform.position).normalized;
        horizontalVelocity = new Vector3(dir.x, 0f, dir.z) * grappleSpeed;
        verticalVelocity = dir.y * grappleSpeed + Mathf.Abs(gravity) * Time.deltaTime;
        currentGrappleSpeed = velocity.magnitude;
    }

    private void StartGrapple()
    {
        if (isHolding || mainCamera == null || grapplingCdTimer > 0 || grappling)
        {
            return;
        }

        if (swinging)
        {
            StopSwing();
        }

        grappling = true;

        HookTracker priorityTracker = HookTracker.GetPriorityTracker();
        if (priorityTracker != null)
        {
            grapplePoint = priorityTracker.GetTargetPosition();
            activeGrappling = true;
            pulling = true;
            LaunchGrappleHook();
            return;
        }

        Transform view = mainCamera.transform;
        bool hit = Physics.Raycast(view.position, view.forward, out RaycastHit hitInfo, maxGrappleDistance);
        grapplePoint = hit ? hitInfo.point : view.position + view.forward * maxGrappleDistance;
        LaunchGrappleHook();

        if (hit && canPickupNode && IsInLayerMask(hitInfo.collider, nodeLayer))
        {
            StartCarryNode(hitInfo.collider.transform);
        }
        else if (hit && IsInLayerMask(hitInfo.collider, whatIsGrappleable))
        {
            activeGrappling = true;
            pulling = true;
        }
        else
        {
            Invoke(nameof(StopGrapple), 0.5f);
        }
    }

    private void LaunchGrappleHook()
    {
        ShowRope(grappleLr, grappleRopeSegments);
        currentGrapplePosition = RopeStart(grappleGunTip);
        hookFlying = true;
        hookFlyProgress = 0f;
    }

    public void StopGrapple()
    {
        if (!grappling)
        {
            return;
        }
        CancelInvoke(nameof(StopGrapple));

        if (pulling)
        {
            currentSlideSpeed = currentGrappleSpeed;
        }
        if (carriedNodeRb != null)
        {
            carriedNodeRb.isKinematic = false;
            carriedNodeRb.useGravity = true;
        }

        pulling = false;
        carriedNode = null;
        carriedNodeRb = null;
        if (!swinging)
        {
            activeGrappling = false;
        }
        grappling = false;
        grapplingCdTimer = grapplingCd;
        hookFlying = false;
        HideRope(grappleLr);
    }

    private void DrawGrappleRope()
    {
        if (!grappling || grappleLr == null || grappleLr.positionCount < 2)
        {
            return;
        }

        Vector3 endPos = carriedNode != null ? carriedNode.position : grapplePoint;
        DrawRope(grappleLr, RopeStart(grappleGunTip), endPos, ref hookFlying, ref hookFlyProgress,
            ref currentGrapplePosition, grappleRopeWaveSpeed, grappleRopeWaveHeight);
    }

    private void StartCarryNode(Transform nodeTransform)
    {
        carriedNode = nodeTransform;
        carriedNodeRb = carriedNode != null ? carriedNode.GetComponent<Rigidbody>() : null;
        if (carriedNodeRb != null)
        {
            carriedNodeRb.isKinematic = true;
            carriedNodeRb.useGravity = false;
        }
        hookFlying = false;
        if (carriedNode != null)
        {
            currentGrapplePosition = carriedNode.position;
        }
    }

    private void UpdateCarriedNode()
    {
        if (carriedNode == null)
        {
            return;
        }

        Vector3 targetPos = transform.position;
        if (Vector3.Distance(carriedNode.position, targetPos) < 1f)
        {
            // Node arrived: StopGrapple releases it back to physics.
            StopGrapple();
            return;
        }

        carriedNode.position += (targetPos - carriedNode.position).normalized * grappleSpeed * Time.deltaTime;
    }

    public void SetGrappleKey(KeyCode newKey)
    {
        grappleKey = newKey;
    }

    public void SetGrapplingEnabled(bool enabled)
    {
        grapplingEnabled = enabled;
        if (!enabled && grappling)
        {
            StopGrapple();
        }
    }

    public bool IsGrapplingEnabled()
    {
        return grapplingEnabled;
    }

    public bool IsGrapplingActive()
    {
        return grappling;
    }

    public void SetGrapplePoint(Vector3 point)
    {
        grapplePoint = point;
    }

    public void ForceActivatePulling()
    {
        if (grappling)
        {
            pulling = true;
            activeGrappling = true;
        }
    }

    #endregion // 4.2 Grappling Hook System


    // -----------------------------------------------------------------------------------------------------------------
    #region 4.3 Swinging Hook System
    // -----------------------------------------------------------------------------------------------------------------

    private void HandleSwingingInput()
    {
        if (!swingingEnabled)
        {
            return;
        }

        if (Input.GetKeyDown(swingKey))
        {
            StartSwing();
        }
        if (Input.GetKeyUp(swingKey) && swinging)
        {
            StopSwing();
        }
        if (swinging)
        {
            UpdateSwing();
        }
    }

    private void UpdateSwing()
    {
        float currentDist = Vector3.Distance(transform.position, swingPoint);

        // Rope is slack while the player is inside its length: normal movement and
        // gravity apply; the swing only takes over once the rope is taut.
        if (currentDist < currentRopeLength - 0.05f)
        {
            activeGrappling = false;
            return;
        }
        activeGrappling = true;

        // Keep the player on the rope (numerical drift would slowly lengthen it).
        if (currentDist > currentRopeLength + 0.01f && controller != null && controller.enabled)
        {
            controller.Move((swingPoint - transform.position).normalized * (currentDist - currentRopeLength));
            currentDist = currentRopeLength;
        }

        Vector3 ropeDir = (swingPoint - transform.position).normalized;
        Vector3 vel = velocity;

        if (currentDist > currentRopeLength)
        {
            float radialVel = Vector3.Dot(vel, ropeDir);
            if (radialVel < 0)
            {
                vel -= ropeDir * radialVel;
            }
        }

        Vector2 input = moveAction != null ? moveAction.ReadValue<Vector2>() : Vector2.zero;
        if (input.magnitude > 0.1f && mainCamera != null)
        {
            Vector3 inputDir = mainCamera.transform.right * input.x + mainCamera.transform.forward * input.y;
            inputDir.y = 0;
            inputDir.Normalize();
            Vector3 tangInput = Vector3.ProjectOnPlane(inputDir, ropeDir);

            float swingSpeedRatio = Mathf.Clamp01(vel.magnitude / 30f);
            float force = swingForce + swingSpeedRatio * swingSpeedBonus;
            vel += tangInput * force * Time.deltaTime;
        }

        vel += Vector3.down * Mathf.Abs(gravity) * Time.deltaTime;
        velocity = Vector3.ProjectOnPlane(vel, ropeDir);

        currentSwingSpeed = velocity.magnitude;
        swingAngle = Vector3.Angle(Vector3.down, transform.position - swingPoint);
        currentRopeLengthDebug = currentRopeLength;
    }

    private void StartSwing()
    {
        if (isHolding || mainCamera == null || swinging)
        {
            return;
        }

        HookTracker priorityTracker = HookTracker.GetPriorityTracker();
        if (priorityTracker != null)
        {
            swingPoint = priorityTracker.GetTargetPosition();
        }
        else
        {
            if (bypassLayerCheck)
            {
                return;
            }

            Transform view = mainCamera.transform;
            if (!Physics.Raycast(view.position, view.forward, out RaycastHit hit, maxSwingDistance) || !IsInLayerMask(hit.collider, whatIsGrappleable))
            {
                return;
            }
            swingPoint = hit.point;
        }

        if (grappling)
        {
            StopGrapple();
        }

        swinging = true;
        activeGrappling = true;
        currentRopeLength = Vector3.Distance(transform.position, swingPoint);

        // Keep the current speed but redirect it along the swing circle.
        float initialSpeed = horizontalVelocity.magnitude;
        Vector3 ropeDir = (swingPoint - transform.position).normalized;
        Vector3 currentVel = Vector3.ProjectOnPlane(velocity, ropeDir);

        float projectedMagnitude = currentVel.magnitude;
        if (projectedMagnitude > 0.1f && initialSpeed > 0.1f)
        {
            currentVel = currentVel.normalized * Mathf.Max(initialSpeed, projectedMagnitude);
        }
        velocity = currentVel;

        ShowRope(swingLr, swingRopeSegments);
        currentSwingPosition = RopeStart(swingGunTip);
        swingHookFlying = true;
        swingHookFlyProgress = 0f;
    }

    public void StopSwing()
    {
        if (!swinging)
        {
            return;
        }

        currentSlideSpeed = currentSwingSpeed;

        swinging = false;
        if (!grappling)
        {
            activeGrappling = false;
        }
        swingHookFlying = false;
        HideRope(swingLr);
    }

    private void DrawSwingRope()
    {
        if (!swinging || swingLr == null || swingLr.positionCount < 2)
        {
            return;
        }

        DrawRope(swingLr, RopeStart(swingGunTip), swingPoint, ref swingHookFlying, ref swingHookFlyProgress,
            ref currentSwingPosition, swingRopeWaveSpeed, swingRopeWaveHeight);
    }

    public bool IsSwinging()
    {
        return swinging;
    }

    public void SetSwingKey(KeyCode newKey)
    {
        swingKey = newKey;
    }

    public void SetSwingingEnabled(bool enabled)
    {
        swingingEnabled = enabled;
        if (!enabled && swinging)
        {
            StopSwing();
        }
    }

    public bool IsSwingingEnabled()
    {
        return swingingEnabled;
    }

    public void SetSwingPoint(Vector3 point)
    {
        swingPoint = point;
    }

    public void ForceActivateSwinging()
    {
        if (swinging)
        {
            activeGrappling = true;
        }
    }

    #endregion // 4.3 Swinging Hook System

    #endregion // 4. HOOK & ROPE SYSTEMS


    // =================================================================================================================
    // 5. CAMERA & IMMERSION SYSTEMS
    // =================================================================================================================
    #region 5. CAMERA & IMMERSION SYSTEMS

    // -----------------------------------------------------------------------------------------------------------------
    #region 5.1 Camera Look & View Control
    // -----------------------------------------------------------------------------------------------------------------

    public void SetSensitivity(float value)
    {
        sens = value;
    }

    public void AddExternalRotation(float x, float y)
    {
        externalMouseX += x;
        externalMouseY += y;
    }

    public void SetCameraMovementEnabled(bool value)
    {
        canMoveCamera = value;

        if (canMoveCamera)
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
            return;
        }

        currentTilt = Mathf.SmoothDamp(currentTilt, 0, ref tiltVelocity, tiltSmoothTime);
        if (mainCamera != null)
        {
            mainCamera.transform.localRotation = Quaternion.Euler(rotationX, 0f, currentTilt);
        }
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    private void HandleCameraLook()
    {
        float mouseX = 0f;
        float mouseY = 0f;

        if (canMoveCamera)
        {
            mouseX = Input.GetAxis("Mouse X") + externalMouseX;
            mouseY = Input.GetAxis("Mouse Y") + externalMouseY;
            externalMouseX = 0f;
            externalMouseY = 0f;
        }

        transform.Rotate(Vector3.up * (mouseX * sens));

        if (!float.IsNaN(mouseY) && !float.IsInfinity(mouseY))
        {
            rotationX = Mathf.Clamp(rotationX - mouseY * sens, -maxYAngle, maxYAngle);
        }

        float rotationSpeed = canMoveCamera ? Mathf.Abs(Input.GetAxis("Mouse X")) : 0f;

        if (wallRunning)
        {
            float targetTilt = Vector3.Dot(transform.right, wallNormal) > 0 ? -wallTiltAngle : wallTiltAngle;
            currentTilt = Mathf.Lerp(currentTilt, targetTilt, wallTiltSpeed * Time.deltaTime);
        }
        else if (rotationSpeed > tiltSpeedThreshold && Mathf.Abs(mouseX) > 0.01f)
        {
            float tiltDirection = mouseX > 0 ? -tiltAmount : tiltAmount;
            currentTilt = Mathf.SmoothDamp(currentTilt, tiltDirection, ref tiltVelocity, tiltSmoothTime);
        }
        else
        {
            currentTilt = Mathf.SmoothDamp(currentTilt, 0, ref tiltVelocity, tiltSmoothTime);
        }

        if (mainCamera == null)
        {
            return;
        }

        Vector3 finalRotation = new Vector3(rotationX, 0f, currentTilt);
        if (IsValidRotation(finalRotation))
        {
            mainCamera.transform.localRotation = Quaternion.Euler(finalRotation);
        }
        else
        {
            rotationX = 0f;
            currentTilt = 0f;
            mainCamera.transform.localRotation = Quaternion.Euler(cameraStartRotation);
        }
    }

    private void TriggerLandingShake(float fallSpeed)
    {
        if (!enableLandingShake || fallSpeed < landingShakeMinFallSpeed)
        {
            return;
        }

        float impact = Mathf.InverseLerp(landingShakeMinFallSpeed, landingShakeMaxFallSpeed, fallSpeed);
        landingShakeStrength = Mathf.Lerp(0.4f, 1f, impact);
        landingShakeTimer = landingShakeDuration;
        landingShakeSeed = Random.value * 100f;
    }

    private void HandleLandingShake()
    {
        if (landingShakeTimer <= 0f)
        {
            return;
        }

        landingShakeTimer = Mathf.Max(0f, landingShakeTimer - Time.deltaTime);

        if (mainCamera == null)
        {
            return;
        }

        float duration = Mathf.Max(0.01f, landingShakeDuration);
        float normalized = Mathf.Clamp01((duration - landingShakeTimer) / duration);

        float attack = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(normalized / 0.3f));
        float decay = 1f - Mathf.SmoothStep(0f, 1f, normalized);
        float envelope = attack * decay;

        if (envelope <= 0f)
        {
            return;
        }

        float shakeTime = Time.time * landingShakeFrequency;
        float amplitude = landingShakeMagnitude * landingShakeStrength * envelope;
        float pitch = (Mathf.PerlinNoise(landingShakeSeed, shakeTime) * 2f - 1f) * amplitude;
        float yaw = (Mathf.PerlinNoise(landingShakeSeed + 17.3f, shakeTime) * 2f - 1f) * amplitude * 0.5f;
        float roll = (Mathf.PerlinNoise(landingShakeSeed + 41.9f, shakeTime) * 2f - 1f) * amplitude * 0.7f;

        mainCamera.transform.localRotation *= Quaternion.Euler(pitch, yaw, roll);
    }

    private static float NormalizeAngle(float angle)
    {
        return Mathf.DeltaAngle(0f, angle);
    }

    private static bool IsValidRotation(Vector3 eulerAngles)
    {
        return IsValidVector(eulerAngles) && Mathf.Abs(eulerAngles.x) <= 90f && Mathf.Abs(eulerAngles.z) <= 90f;
    }

    private static bool IsValidVector(Vector3 vector)
    {
        return !float.IsNaN(vector.x) && !float.IsNaN(vector.y) && !float.IsNaN(vector.z) &&
               !float.IsInfinity(vector.x) && !float.IsInfinity(vector.y) && !float.IsInfinity(vector.z);
    }

    private static bool IsInLayerMask(Collider collider, LayerMask mask)
    {
        return ((1 << collider.gameObject.layer) & mask) != 0;
    }

    #endregion // 5.1 Camera Look & View Control


    // -----------------------------------------------------------------------------------------------------------------
    #region 5.2 Speed FOV, VFX, Wind Audio & Footsteps
    // -----------------------------------------------------------------------------------------------------------------

    private void HandleSpeedFovAndVfx()
    {
        if (mainCamera == null)
        {
            return;
        }

        float speed = currentSpeed;

        targetSpeedFOV = speed <= speedThreshold
            ? normalFOV
            : Mathf.Max(normalFOV - (speed - speedThreshold) * shrinkMultiplier, minFOV);

        if (isSprintActive)
        {
            targetSpeedFOV += sprintFovIncrease;
        }

        mainCamera.fieldOfView = Mathf.SmoothDamp(mainCamera.fieldOfView, targetSpeedFOV, ref speedFovVelocity, fovSmoothTime);

        bool vfxActive = speed > speedThreshold;
        if (vfxGameobject != null && vfxActive != vfxWasActive)
        {
            vfxGameobject.SetActive(vfxActive);
            vfxWasActive = vfxActive;
        }

        if (wingAudioSource == null)
        {
            return;
        }

        float targetVolume = 0f;
        if (speed > audioSpeedThreshold)
        {
            float volumeRange = Mathf.Max(speedThreshold - audioSpeedThreshold, 1f);
            targetVolume = Mathf.Clamp01((speed - audioSpeedThreshold) / volumeRange) * maxVolume;
        }
        wingAudioSource.volume = Mathf.SmoothDamp(wingAudioSource.volume, targetVolume, ref audioVolumeVelocity, audioSmoothTime);
        if (wingAudioSource.volume < 0.01f && wingAudioSource.volume > 0f)
        {
            wingAudioSource.volume = 0f;
        }
    }

    private void InitializeWingAudio()
    {
        if (wingAudioSource == null)
        {
            return;
        }

        wingAudioSource.volume = 0f;
        wingAudioSource.loop = true;
        wingAudioSource.playOnAwake = false;
        SoundManager.PlaySound(wingSound, wingAudioSource);
    }

    private void HandleFootsteps()
    {
        if ((!isGrounded || isSliding) && !wallRunning)
        {
            footstepTimer = 0f;
            return;
        }

        if (wallRunning && currentGroundData == null && currentWall != null)
        {
            Surface surface = currentWall.GetComponent<Surface>();
            currentGroundData = surface != null ? surface.GroundData : null;
        }

        if (currentGroundData == null)
        {
            return;
        }

        if (!HasMoveInput || isStuck)
        {
            footstepTimer = 0f;
            return;
        }

        float interval = Mathf.Max(baseFootstepInterval - currentSpeed * footstepSpeedMultiplier, footstepMinInterval);
        footstepTimer += Time.deltaTime;
        if (footstepTimer >= interval)
        {
            footstepTimer = 0f;
            SoundManager.PlaySound(currentGroundData.footstepSound);
        }
    }

    #endregion // 5.2 Speed FOV, VFX, Wind Audio & Footsteps


    // -----------------------------------------------------------------------------------------------------------------
    #region 5.3 Head Bobbing System
    // -----------------------------------------------------------------------------------------------------------------

    private void HandleHeadBob()
    {
        if (!enableHeadBob || mainCamera == null)
        {
            return;
        }

        bool isMoving = horizontalVelocity.sqrMagnitude > 0.01f && isGrounded && !isStuck;
        float targetX = defaultHeadBobX;
        float targetY = defaultHeadBobY;

        if (isMoving && !isSliding)
        {
            bool isRunning = IsRunning();
            float bobSpeed = isRunning ? runBobSpeed : walkBobSpeed;
            float bobAmount = isRunning ? runBobAmount : walkBobAmount;
            float bobAmountX = isRunning ? runBobAmountX : walkBobAmountX;
            float bobAmountY = isRunning ? runBobAmountY : walkBobAmountY;

            headBobTimer += Time.deltaTime * bobSpeed;
            targetY += Mathf.Sin(headBobTimer) * bobAmount + Mathf.Cos(headBobTimer * 0.8f) * bobAmountY;
            targetX += Mathf.Cos(headBobTimer * 0.5f) * bobAmountX;
        }
        else
        {
            headBobTimer = 0f;
        }

        Vector3 localPos = mainCamera.transform.localPosition;
        headBobTargetPos.x = Mathf.Lerp(localPos.x, targetX, Time.deltaTime * 10f);
        headBobTargetPos.y = Mathf.Lerp(localPos.y, targetY, Time.deltaTime * 10f);
        headBobTargetPos.z = localPos.z;
        mainCamera.transform.localPosition = headBobTargetPos;
    }

    #endregion // 5.3 Head Bobbing System

    #endregion // 5. CAMERA & IMMERSION SYSTEMS


    // =================================================================================================================
    // 6. AUXILIARY & UTILITY SYSTEMS
    // =================================================================================================================
    #region 6. AUXILIARY & UTILITY SYSTEMS

    // -----------------------------------------------------------------------------------------------------------------
    #region 6.1 Ground Check & Surface Alignment
    // -----------------------------------------------------------------------------------------------------------------

    // ---- Shared probe shapes (also drawn by PlayerController.Gizmos.cs) ----
    private float BodyRadius
    {
        get
        {
            if (controller == null)
            {
                return 0.35f;
            }
            GetVaultCapsule(transform.position, out _, out _, out float r);
            return r;
        }
    }

    private float WallProbeRadius => BodyRadius + wallCheckMargin;

    private float HorizontalScale => Mathf.Max(Mathf.Abs(transform.lossyScale.x), Mathf.Abs(transform.lossyScale.z));

    private void GetGroundProbe(out Vector3 origin, out float sphereRadius, out float checkDist)
    {
        // Built from the real (world-scaled) capsule: the probe sphere is a bit narrower
        // than the body so walls next to the player are never read as ground, and it
        // reaches exactly groundCheckDistance below the feet (+ skin width).
        GetVaultCapsule(transform.position, out Vector3 bottom, out _, out float radius);
        float skin = controller.skinWidth * HorizontalScale;
        sphereRadius = Mathf.Max(0.02f, radius * Mathf.Clamp(groundCheckRadius, 0.1f, 0.98f));
        origin = bottom + Vector3.up * 0.1f;
        checkDist = 0.1f + (radius - sphereRadius) + skin + groundCheckDistance;
    }

    private void GetRampRay(out Vector3 origin, out float dist)
    {
        GetVaultCapsule(transform.position, out Vector3 bottom, out _, out float radius);
        origin = bottom;
        dist = radius + controller.skinWidth * HorizontalScale + groundCheckDistance;
    }

    private bool GetStandUpProbe(out Vector3 origin, out float probeRadius, out float dist)
    {
        GetVaultCapsule(transform.position, out _, out Vector3 top, out float radius);
        float parentScaleY = transform.parent != null ? Mathf.Abs(transform.parent.lossyScale.y) : 1f;
        float baseScaleY = Application.isPlaying ? Mathf.Abs(originalScale.y) : Mathf.Abs(transform.localScale.y);
        float standHeight = controller.height * baseScaleY * parentScaleY;
        float currentHeight = controller.height * Mathf.Abs(transform.lossyScale.y);
        origin = top;
        probeRadius = Mathf.Max(0.05f, radius * 0.9f);
        dist = standHeight - currentHeight + 0.05f;
        return dist > 0.06f;
    }

    private bool CastGroundSphere(LayerMask layers, out RaycastHit hit)
    {
        GetGroundProbe(out Vector3 origin, out float sphereRadius, out float checkDist);
        return Physics.SphereCast(origin, sphereRadius, Vector3.down, out hit, checkDist, layers, QueryTriggerInteraction.Ignore);
    }

    private void CheckGround()
    {
        bool hitGround = CastGroundSphere(groundLayer | slideLayer | rampLayer | wallLayer, out RaycastHit hit);
        bool recentSlide = velocity.y <= 0.1f && Time.frameCount - lastSlideContactFrame <= 1 && lastSlideContactCollider != null;

        if (hitGround && IsInLayerMask(hit.collider, slideLayer) && hit.normal.y > 0.15f)
        {
            onSlideSurface = true;
            slideSurfaceNormal = hit.normal;
        }
        else if (hitGround && CastGroundSphere(slideLayer, out RaycastHit slideHit) && slideHit.normal.y > 0.15f)
        {
            onSlideSurface = true;
            slideSurfaceNormal = slideHit.normal;
        }
        else if (recentSlide)
        {
            onSlideSurface = true;
            slideSurfaceNormal = lastSlideContactNormal;
        }
        else
        {
            onSlideSurface = false;
            slideSurfaceNormal = Vector3.up;
        }

        isGrounded = hitGround || onSlideSurface;
        Collider groundCol = hitGround ? hit.collider : (onSlideSurface ? lastSlideContactCollider : null);
        Surface surface = groundCol != null ? groundCol.GetComponent<Surface>() : null;
        currentGroundData = isGrounded && surface != null ? surface.GroundData : null;

        if (enableSurfaceAlignment)
        {
            bool align = hitGround && IsInLayerMask(hit.collider, alignmentLayers);
            targetSurfaceNormal = align ? ClampNormal(hit.normal) : Vector3.up;
        }
    }

    private void HandleAirTransitions(bool previouslyOnRamp)
    {
        if (isJumping || velocity.y >= 0)
        {
            return;
        }

        if (previouslyOnRamp && !isGrounded && isSliding)
        {
            velocity.y = initialAirVelocity;
        }
    }

    private void AlignToSurface()
    {
        if (!enableSurfaceAlignment || wallRunning || justWallJumped)
        {
            return;
        }

        currentSurfaceNormal = Vector3.Slerp(currentSurfaceNormal, targetSurfaceNormal, alignmentSmoothness * Time.deltaTime);

        Vector3 forward = Vector3.ProjectOnPlane(transform.forward, currentSurfaceNormal).normalized;
        Vector3 euler = Quaternion.LookRotation(forward, currentSurfaceNormal).eulerAngles;
        euler.y = transform.eulerAngles.y;
        transform.rotation = Quaternion.Euler(euler);
    }

    private Vector3 ClampNormal(Vector3 normal)
    {
        float angle = Vector3.Angle(Vector3.up, normal);
        return angle > maxSlopeAngle ? Vector3.Slerp(Vector3.up, normal, maxSlopeAngle / angle) : normal;
    }

    #endregion // 6.1 Ground Check & Surface Alignment


    // -----------------------------------------------------------------------------------------------------------------
    #region 6.2 Keybinds
    // -----------------------------------------------------------------------------------------------------------------

    public void SetKeybinds(KeyCode crouch, KeyCode run, KeyCode jump)
    {
        slideKey = crouch;
        runKey = run;
        jumpKey = jump;
    }

    #endregion // 6.2 Keybinds

    #endregion // 6. AUXILIARY & UTILITY SYSTEMS
}
