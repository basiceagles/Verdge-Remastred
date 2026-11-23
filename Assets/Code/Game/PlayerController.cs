using System.Collections;
using System.Collections.Generic;
using SmallHedge.SoundManager;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public partial class PlayerController : MonoBehaviour
{
    // =================================================================================================================
    // 1. FIELDS & SETTINGS
    // ================================================================================================================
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
    private bool wasGroundedPrevFrame;

    private float targetSpeedFOV;
    private float speedFovVelocity;
    private bool vfxWasActive;
    private float audioVolumeVelocity;
    #endregion

    /*
    #region 1.5 Scanner Settings
    [Header("Scanner Settings")]
    [SerializeField] private GameObject scannerPrefab;
    [SerializeField] private float growSpeed = 1f;
    [SerializeField] private float destroyDelay = 3f;
    [SerializeField] private int scanCount = 3;
    [SerializeField] private float spawnDelay = 0.1f;
    [SerializeField] private KeyCode scanKey = KeyCode.F;
    private bool isScanning;
    #endregion
    */

    #region 1.6 Core Movement & Gravity Settings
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

    public bool isGrounded;
    public bool isOnAir = false;
    public bool isSafeFromRunner = false;
    private bool wasGrounded;
    private bool wasOnRamp;
    private Vector3 airVelocity;
    private float smoothMoveSpeed;

    [Header("Object Pushing")]
    [SerializeField] private bool canPushObjects = true;
    [SerializeField, Min(0f), Tooltip("Push force at walking speed. Scales up with player speed, capped at running speed.")] private float pushForce = 15f;
    [SerializeField, Min(0f), Tooltip("One-shot impulse applied to rigidbodies when running into them.")] private float bumpForce = 10f;
    [SerializeField, Min(0f), Tooltip("Minimum seconds between bumps on the same rigidbody.")] private float bumpCooldown = 0.5f;

    private readonly Dictionary<Rigidbody, float> lastBumpTimes = new Dictionary<Rigidbody, float>();
    #endregion

    #region 1.7 Jump Settings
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
    #endregion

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

    #region 1.8 Keybinds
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

    #region 1.9 Sprint & Sprint Hold Settings
    [Header("Sprint Hold System")]
    [SerializeField] private bool sprintHoldEnabled = true;
    [SerializeField] private float sprintHoldDuration = 2f;
    [SerializeField] private float sprintSpeedBonus = 5f;
    [SerializeField] private float sprintSlideBonus = 5f;
    [SerializeField] private float sprintFovIncrease = 20f;
    [SerializeField] private float sprintFovSmoothTime = 1f;
    [SerializeField] private float speedBuffer = 2f;
    [SerializeField] private UnityEngine.UI.Image sprintFillImage;
    [SerializeField] private GameObject sprintFillContainer;

    private float sprintHoldTimer = 0f;
    private bool isSprintHolding = false;
    private bool isSprintActive = false;
    private float originalRunSpeed;
    private float originalFov;
    private float currentFov;
    private float fovVelocity;
    private bool wasMoving = false;
    #endregion

    #region 1.10 Slide & Crouch Settings
    [Header("Slide")]
    [SerializeField] public float slideSpeed = 14f;
    [SerializeField] public float slideAcceleration = 5f;
    [SerializeField] public float maxSlideSpeed = 22f;
    [SerializeField] private float crouchScale = 0.5f;
    [SerializeField] private float crouchSpeed = 3f;
    [SerializeField] private float slideDecayDelay = 3f;
    [SerializeField] private float slideCooldown = 1f;
    [SerializeField] private float slideDecayRate = 5f;

    public float currentSlideSpeed;
    public bool isSliding;
    private float slideTimer;
    private bool isSlowSlide;
    private bool isCrouching;
    private bool wantsToStandUp;
    private bool wantsToSlide;
    private bool isOnSlideLayer;
    private float slideCooldownTimer;
    #endregion

    #region 1.11 Ground Check & Surface Alignment Settings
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

    #region 1.12 Wall Running Settings
    [Header("Wall Running Settings")]
    [SerializeField] private LayerMask wallLayer;
    [SerializeField] private float wallSphereRadius = 0.4f;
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

    /*
    #region 1.13 Grappling Hook Settings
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

    public bool activeGrappling;
    private Vector3 currentGrapplePosition;
    private Vector3 grapplePoint;
    private bool grappling;
    private bool pulling;
    private float grapplingCdTimer;
    private bool hookFlying;
    private float hookFlyProgress;
    // private Lever targetLever;
    private Transform carriedNode;
    private Rigidbody carriedNodeRb;
    #endregion

    #region 1.14 Swinging Hook Settings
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

    #region 1.15 Item Pickup & Interaction Settings
    [Header("Item Pickup & Interaction")]
    [SerializeField] public Transform holdPoint;
    [SerializeField] public GameObject holdPointBuffer;
    [SerializeField] public float pickupRange = 3f;
    [SerializeField] public LayerMask interactableLayer;
    [SerializeField] public LayerMask grinderLayer;
    [SerializeField] public LayerMask leverLayer;
    [SerializeField] public LayerMask npcLayer;
    [SerializeField] public KeyCode interactKey = KeyCode.E;
    [SerializeField] private CrosshairSwitcher crosshairSwitcher;
    [SerializeField] public bool useInteraction = true;

    public bool isHolding;
    private GameObject heldItem;
    private Vector3 originalItemScale;
    private Collider itemCollider;
    private Grinder currentGrinder;
    private Grinder previousGrinder;
    private bool wasLookingAtGrinder = false;
    private bool isLookingAtGrinder;
    private bool isLookingAtLever;
    private bool wasLookingAtLever = false;
    private Lever currentLever;
    private Lever previousLever;
    private bool isCollected;
    private bool isLookingAtGrappleable;
    private bool wasLookingAtGrappleable = false;
    private bool isLookingAtNPC;
    private bool wasLookingAtNPC = false;
    private DialogueStarterByName currentDialogueStarterByName;
    private DialogueStarterByName previousDialogueStarterByName;
    #endregion
    */

    public bool activeGrappling;
    public Vector3 grappleForce;

    #region 1.16 Public Properties & Getters
    public bool grounded => isGrounded;
    public bool IsSprintPressed => Input.GetKey(runKey);
    public bool HasSpeedBoost => isSprintActive;
    public bool CanWallRun => true;
    public bool IsWallRunning => wallRunning;
    public bool IsActivelyWallRunning => isActivelyWallRunning;
    public Vector3 horizontalVelocity
    {
        get => new Vector3(velocity.x, 0f, velocity.z);
        set { velocity.x = value.x; velocity.z = value.z; }
    }
    public float verticalVelocity
    {
        get => velocity.y;
        set => velocity.y = value;
    }
    public float currentSpeed => horizontalVelocity.magnitude;
    public float movementVectorSpeed
    {
        get
        {
            // The CharacterController's measured velocity jitters by ~0.01
            // even at a perfectly constant speed, which made the HUD flicker
            // (600 <-> 601). The commanded velocity is exact instead: it is
            // smoothMoveSpeed while walking, the slide/wall-run speed while
            // sliding or wall running, and the real momentum while airborne.
            // Pushing into a wall still reads ~0 thanks to the isStuck check
            // zeroing the movement target when the player is blocked.
            Vector3 v = velocity;
            v.y = 0f;
            return v.magnitude;
        }
    }
    public bool isStuck
    {
        get
        {
            if (!isGrounded) return false;
            Vector3 actual = new Vector3(controller.velocity.x, 0f, controller.velocity.z);
            Vector3 intended = new Vector3(velocity.x, 0f, velocity.z);
            return actual.sqrMagnitude < 0.1f && intended.sqrMagnitude > 1f;
        }
    }
    public float maxSpeed => runSpeed;
    public bool IsMoving() => horizontalVelocity.sqrMagnitude > 0.01f && isGrounded && !isSliding;
    public bool IsRunning() => horizontalVelocity.sqrMagnitude > (runSpeed * 0.7f) * (runSpeed * 0.7f);
    #endregion

    #endregion // 1. FIELDS & SETTINGS

    // =================================================================================================================
    // 2. UNITY LIFECYCLE
    // =================================================================================================================
    #region 2. UNITY LIFECYCLE

    private void Awake()
    {
    }

    private void OnEnable()
    {
        if (inputActions == null) inputActions = InputSystem.actions;
        if (inputActions == null) return;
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
        moveAction?.Disable();
        jumpAction?.Disable();
        crouchAction?.Disable();
        interactAction?.Disable();
    }

    private void Start()
    {
        string currentScene = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
        if (currentScene == "Intro4" || currentScene == "Hub")
        {
            if (PlayerPrefs.GetInt("HubReached", 0) == 0)
            {
                PlayerPrefs.SetInt("HubReached", 1);
                PlayerPrefs.Save();
            }
        }

        originalScale = transform.localScale;
        originalRunSpeed = runSpeed;

        // SpeedTextUI can be assigned in the Inspector; otherwise find it
        // by name so each scene's HUD text works without manual setup.
        if (speedTextUI == null)
        {
            GameObject speedTextUIObject = GameObject.Find("SpeedTextUI");
            if (speedTextUIObject != null)
                speedTextUI = speedTextUIObject.GetComponent<TMP_Text>();
        }

        if (mainCamera != null)
        {
            originalFov = mainCamera.fieldOfView;
            currentFov = originalFov;
            targetSpeedFOV = normalFOV;
            
            Vector3 localEuler = mainCamera.transform.localEulerAngles;
            rotationX = NormalizeAngle(localEuler.x);
            rotationX = Mathf.Clamp(rotationX, -maxYAngle, maxYAngle);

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
            sprintFillContainer.SetActive(false);

        SetCameraMovementEnabled(canMoveCamera);
    }

    private void FixedUpdate()
    {
        if (usePlayerController && !isVaulting)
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

        bool inputBlocked = !usePlayerController;

        if (wallJumpTimer > 0f)
        {
            wallJumpTimer -= Time.deltaTime;
        }

        if (slideDetachTimer > 0f)
        {
            slideDetachTimer -= Time.deltaTime;
        }

        if (slideCooldownTimer > 0f)
        {
            slideCooldownTimer -= Time.deltaTime;
        }

        if (wallRunning)
        {
            if (!inputBlocked)
            {
                if (crouchAction != null && crouchAction.WasPressedThisFrame())
                {
                    DetachWithSlide();
                }
                else if (jumpAction != null && jumpAction.WasPressedThisFrame())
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
            inputH = moveAction.ReadValue<Vector2>().x;
            inputV = moveAction.ReadValue<Vector2>().y;
        }

        bool previouslyGrounded = wasGrounded;
        bool previouslyOnRamp = wasOnRamp;
        CheckGround();

        HandleAirTransitions(previouslyGrounded, previouslyOnRamp);

        bool justLanded = !previouslyGrounded && isGrounded;
        wasGrounded = isGrounded;
        wasOnRamp = Physics.Raycast(transform.position, Vector3.down, groundCheckDistance, rampLayer);

        if (previouslyGrounded && !isGrounded && !isJumping)
            coyoteTimer = coyoteTimeDuration;

        if (previouslyGrounded && !isGrounded && isSliding)
            SoundManager.StopSound(slideSound);

        if (coyoteTimer > 0f) coyoteTimer -= Time.deltaTime;
        if (jumpBufferTimer > 0f) jumpBufferTimer -= Time.deltaTime;

        if (justWallJumped && isGrounded)
        {
            justWallJumped = false;
        }

        bool isTryingToMove = (inputH != 0f || inputV != 0f);

        wasMoving = horizontalVelocity.sqrMagnitude > 0.01f;

        if (!inputBlocked)
        {
            HandleSprintInput();
            HandleMovement();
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

            bool wasOnSlideLayer = isOnSlideLayer;
            HandleSlide();

            if (wasOnSlideLayer && !isOnSlideLayer && velocity.y < -5f)
            {
                velocity.y = -2f;
            }

            if (justLanded)
            {
                if (!isSliding && !wantsToSlide)
                {
                    currentSlideSpeed = 0f;
                }
                else if (isSliding && !wantsToSlide)
                {
                    // Slide button held through the air: the slide never restarted,
                    // so currentSlideSpeed is stale from takeoff and touchdown would
                    // discard the momentum gained from wall jumps. Re-capture the
                    // landing speed exactly like StartSlide() does for a mid-air
                    // re-press, so holding the button behaves the same as re-pressing.
                    currentSlideSpeed = Mathf.Max(horizontalVelocity.magnitude, slideSpeed);
                    slideTimer = 0f;
                    isSlowSlide = horizontalVelocity.magnitude <= 11f;
                }

                if (currentGroundData != null)
                {
                    // Prefer the dedicated per-surface land sound; fall back to the
                    // fall sound when no unique land sound was assigned.
                    SoundType landSound = currentGroundData.landSound;
                    if (landSound == SoundType.FALL)
                    {
                        landSound = currentGroundData.fallSound;
                    }
                    SoundManager.PlaySound(landSound);
                }

                if (isSliding)
                    SoundManager.PlaySound(slideSound);

                TriggerLandingShake(-velocity.y);
            }
        }

        AlignToSurface();

        previousYPosition = transform.position.y;
        ApplyMovement();

        _currentSpeedDisplay = movementVectorSpeed;

        // SpeedText: two decimals shifted into whole digits (14.54 -> "1454").
        // SpeedTextUI: first two digits of that number + " units" (14.54 -> "14 units").
        int detailedSpeed = Mathf.RoundToInt(movementVectorSpeed * 100f);
        if (speedText != null)
            speedText.text = detailedSpeed.ToString();
        if (speedTextUI != null)
            speedTextUI.text = (detailedSpeed / 100) + " units";

        // Fade SpeedText out when standing still and back in when moving.
        float targetAlpha = movementVectorSpeed > 0f ? 1f : 0f;
        speedTextAlpha = Mathf.MoveTowards(speedTextAlpha, targetAlpha, speedTextFadeSpeed * Time.deltaTime);
        if (speedText != null)
        {
            Color c = speedText.color;
            c.a = speedTextAlpha;
            speedText.color = c;
        }

        if (speedFillBar != null)
            speedFillBar.fillAmount = Mathf.Clamp01(movementVectorSpeed / speedFillMax);

        HandleFootsteps();

        wallJumpedThisFrame = false;
        wasGroundedPrevFrame = isGrounded;
    }

    private void LateUpdate()
    {
        // DrawGrappleRope();
        // DrawSwingRope();

        /*
        if (isHolding && heldItem != null)
        {
            Transform targetHold = holdPoint != null ? holdPoint : (holdPointBuffer != null ? holdPointBuffer.transform : transform);
            heldItem.transform.position = targetHold.position;
            heldItem.transform.rotation = targetHold.rotation;
            heldItem.transform.localScale = originalItemScale;
        }
        */

        HandleLandingShake();
        SyncAdditionalCamera();
    }

    private void SyncAdditionalCamera()
    {
        if (mainCamera == null || additionalCamera == null) return;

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
        if (value)
        {
            usePlayerController = true;
        }
        else
        {
            usePlayerController = false;
            velocity = Vector3.zero;
        }
    }

    public void ClearAirVelocity()
    {
        airVelocity = Vector3.zero;
    }

    private void HandleMovement()
    {
        Vector3 inputDir = GetInputDirection();

        if (isSliding && !isGrounded)
        {
            HandleAirMovement(inputDir);
            return;
        }

        if (isSliding || wallRunning /*|| activeGrappling*/)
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
        airVelocity = horizontalVelocity;
    }

    private Vector3 GetInputDirection()
    {
        Vector3 inputDir = transform.right * inputH + transform.forward * inputV;
        return inputDir.normalized;
    }

    private void HandleAirMovement(Vector3 inputDir)
    {
        if (inputDir.sqrMagnitude > 0.1f)
        {
            Vector3 currentHorizontal = horizontalVelocity;
            float currentMagnitude = currentHorizontal.magnitude;

            if (currentMagnitude < walkSpeed * 0.5f)
            {
                velocity.x += inputDir.x * airControlStrength * airControlMultiplier * Time.deltaTime;
                velocity.z += inputDir.z * airControlStrength * airControlMultiplier * Time.deltaTime;

                Vector3 clampedHorizontal = horizontalVelocity;
                if (clampedHorizontal.magnitude > walkSpeed)
                {
                    clampedHorizontal = clampedHorizontal.normalized * walkSpeed;
                    velocity.x = clampedHorizontal.x;
                    velocity.z = clampedHorizontal.z;
                }
            }
            else
            {
                Vector3 newDir = (currentHorizontal + inputDir * airControlStrength * airControlMultiplier * Time.deltaTime).normalized;
                velocity.x = newDir.x * currentMagnitude;
                velocity.z = newDir.z * currentMagnitude;
            }
        }
    }

    private float GetMovementSpeed()
    {
        bool hasInput = Mathf.Abs(inputH) > 0.1f || Mathf.Abs(inputV) > 0.1f;

        float targetSpeed;
        if (!hasInput || isStuck)
            targetSpeed = 0f;
        else if (isCrouching)
            targetSpeed = crouchSpeed;
        else if (Input.GetKey(runKey) || isSprintActive)
            targetSpeed = runSpeed;
        else
            targetSpeed = walkSpeed;

        float accel;
        if (targetSpeed > smoothMoveSpeed)
        {
            if (smoothMoveSpeed < walkSpeed - 0.1f)
                accel = idleToWalkAccel;
            else if (smoothMoveSpeed < runSpeed - 0.1f)
                accel = walkToRunAccel;
            else
                accel = runToSprintAccel;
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
        if (wallRunning /*&& !activeGrappling*/)
        {
            // Wall running should feel like a guide, not glue: keep some gravity and
            // only cap the downward slide so the player can drop off naturally.
            velocity.y += gravity * wallRunGravityScale * Time.deltaTime;
            velocity.y = Mathf.Max(velocity.y, -wallRunMaxFallSpeed);
        }
        else
        {
            velocity.y += gravity * Time.deltaTime;
            velocity.y = Mathf.Max(velocity.y, gravity);
        }

        if (isGrounded && velocity.y <= 0)
        {
            if (isSliding && isOnSlideLayer)
            {
                velocity.y = -30f;
            }
            else
            {
                float scaleMultiplier = transform.localScale.y / originalScale.y;
                Vector3 origin = transform.position + Vector3.up * (controller.radius * 0.5f * scaleMultiplier);
                float checkDist = groundCheckDistance + controller.radius * 0.5f * scaleMultiplier;
                float sphereRadius = controller.radius * groundCheckRadius * scaleMultiplier;
                bool onSlideLayer = Physics.SphereCast(origin, sphereRadius, Vector3.down, out RaycastHit hit, checkDist, slideLayer);

                if (onSlideLayer)
                {
                    velocity.y = -30f;
                }
                else if (enableSurfaceAlignment && !isJumping && Vector3.Angle(Vector3.up, currentSurfaceNormal) > 5f && currentSpeed > walkSpeed * 0.8f)
                {
                    velocity.y = -10f;
                }
                else
                {
                    velocity.y = -2f;
                }
            }
            isJumping = false;
        }

        CollisionFlags collisionFlags = controller.Move(velocity * Time.deltaTime);
        CheckCeilingCollision(collisionFlags);
    }

    private void CheckCeilingCollision(CollisionFlags collisionFlags)
    {
        if ((collisionFlags & CollisionFlags.Above) != 0 && velocity.y > 0)
        {
            velocity.y = 0f;
            isJumping = false;
        }
    }

    private void OnControllerColliderHit(ControllerColliderHit hit)
    {
        // Crashing into a wall mid-slide ends the slide and all of its speed.
        if (isSliding && isGrounded && IsCrashWall(hit))
        {
            EndSlide();
            return;
        }

        // Smashing into a wall in mid-air kills the gained speed as well.
        // Active wall runs are exempt: their wall contact is tangent, never
        // a head-on stop, and a run engages before the capsule ever touches.
        if (!isGrounded && !wallRunning && IsCrashWall(hit))
        {
            CrashAirSpeed();
            return;
        }

        if (!canPushObjects)
            return;

        Rigidbody body = hit.collider.attachedRigidbody;
        if (body == null || body.isKinematic)
            return;

        if (hit.collider.transform.IsChildOf(transform))
            return;

        // Don't push objects we're standing on.
        if (hit.moveDirection.y < -0.3f)
            return;

        Vector3 pushDir = new Vector3(hit.moveDirection.x, 0f, hit.moveDirection.z);
        if (pushDir.sqrMagnitude < 0.001f)
            return;

        pushDir = pushDir.normalized;

        // Running into an object gives it a single bump instead of a continuous push.
        if (IsRunning())
        {
            if (!lastBumpTimes.TryGetValue(body, out float lastBumpTime) ||
                Time.time - lastBumpTime >= bumpCooldown)
            {
                body.AddForce(pushDir * bumpForce, ForceMode.Impulse);
                lastBumpTimes[body] = Time.time;
                CleanupBumpTimestamps();
            }
            return;
        }

        // Walking applies the base force; speed scales it up below the running threshold.
        float speedFactor = currentSpeed / Mathf.Max(walkSpeed, 0.01f);
        float maxSpeedFactor = Mathf.Max(1f, runSpeed / Mathf.Max(walkSpeed, 0.01f));
        speedFactor = Mathf.Clamp(speedFactor, 0f, maxSpeedFactor);

        body.AddForce(pushDir * (pushForce * speedFactor), ForceMode.Force);
    }

    private void CleanupBumpTimestamps()
    {
        if (lastBumpTimes.Count < 64)
            return;

        List<Rigidbody> expired = new List<Rigidbody>();
        foreach (KeyValuePair<Rigidbody, float> entry in lastBumpTimes)
        {
            if (entry.Key == null || Time.time - entry.Value >= bumpCooldown)
                expired.Add(entry.Key);
        }

        foreach (Rigidbody body in expired)
            lastBumpTimes.Remove(body);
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
        if (!sprintHoldEnabled || isSprintActive) return;

        float minRunSpeed = walkSpeed + 0.1f;

        bool isRunning = Input.GetKey(runKey) &&
                       (isGrounded || isSprintHolding) &&
                       horizontalVelocity.magnitude > minRunSpeed;

        if (isRunning && !isSprintHolding && !isSprintActive)
        {
            if (isSprintHolding)
            {
                StopAllCoroutines();
            }
            StartCoroutine(HoldSprintRoutine());
        }
        else if (!isRunning && isSprintHolding)
        {
            StopAllCoroutines();
            isSprintHolding = false;
            sprintHoldTimer = 0f;

            if (sprintFillContainer != null)
                sprintFillContainer.SetActive(false);

            if (sprintFillImage != null)
                sprintFillImage.fillAmount = 0f;
        }
    }

    private System.Collections.IEnumerator HoldSprintRoutine()
    {
        isSprintHolding = true;

        if (sprintFillContainer != null)
            sprintFillContainer.SetActive(true);

        while (sprintHoldTimer < sprintHoldDuration)
        {
            bool hasInput = Mathf.Abs(inputH) > 0.1f || Mathf.Abs(inputV) > 0.1f;
            if (!hasInput && horizontalVelocity.sqrMagnitude < 0.01f)
            {
                isSprintHolding = false;
                sprintHoldTimer = 0f;

                if (sprintFillContainer != null)
                    sprintFillContainer.SetActive(false);

                if (sprintFillImage != null)
                    sprintFillImage.fillAmount = 0f;

                yield break;
            }

            sprintHoldTimer += Time.deltaTime;

            if (sprintFillImage != null)
                sprintFillImage.fillAmount = sprintHoldTimer / sprintHoldDuration;

            yield return null;
        }

        ActivateSprint();
    }

    private void ActivateSprint()
    {
        isSprintActive = true;
        runSpeed += sprintSpeedBonus;

        if (mainCamera != null)
            currentFov = originalFov + sprintFovIncrease;

        if (sprintFillContainer != null)
            sprintFillContainer.SetActive(false);

        SoundManager.PlaySound(SoundType.UICONFIRM);
    }

    private void ResetSprint()
    {
        if (!isSliding)
        {
            isSprintActive = false;
            isSprintHolding = false;
            sprintHoldTimer = 0f;
            runSpeed = originalRunSpeed;

            if (mainCamera != null)
                currentFov = originalFov;

            if (sprintFillContainer != null)
                sprintFillContainer.SetActive(false);

            if (sprintFillImage != null)
                sprintFillImage.fillAmount = 0f;
        }
    }

    #endregion // 3.2 Sprint & Hold Sprint System


    // -----------------------------------------------------------------------------------------------------------------
    #region 3.3 Jump & Slide System
    // -----------------------------------------------------------------------------------------------------------------

    private void HandleJump()
    {
        // WallJump already consumed the jump press this frame; do not buffer it
        // as a ground jump as well.
        if (wallJumpedThisFrame) return;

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
            jumpBufferTimer = 0f;
            ExecuteJump();
        }
    }

    private bool TryAutoVault()
    {
        if (!autoVault || isVaulting || controller == null || !controller.enabled)
            return false;

        if (controller.isGrounded || currentSpeed < autoVaultMinSpeed)
            return false;

        Vector3 moveDir = Vector3.ProjectOnPlane(horizontalVelocity, Vector3.up);
        if (moveDir.sqrMagnitude < 0.01f)
            return false;

        moveDir.Normalize();
        Vector3 forward = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
        if (Vector3.Dot(moveDir, forward) < 0.3f)
            return false;

        return TryStartVault();
    }

    private bool TryStartVault()
    {
        if (!vaultEnabled || controller == null || !controller.enabled || controller.isGrounded ||
            wallRunning || justWallJumped || activeGrappling || isSliding || isCrouching)
        {
            return false;
        }

        GetVaultCapsule(transform.position, out Vector3 bottom, out Vector3 top, out float radius);
        float feet = bottom.y - radius;
        float bodyMiddle = (bottom.y + top.y) * 0.5f;
        Vector3 direction = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
        Vector3 probe = new Vector3(bottom.x, feet + 0.1f, bottom.z);
        // Use the capsule's feet: the existing ground probe can report ground too early.
        if (VaultRaycast(probe, Vector3.down, 0.13f, out _) ||
            !VaultRaycast(probe, direction, radius + vaultReach, out RaycastHit wall) ||
            Mathf.Abs(wall.normal.y) > 0.3f)
        {
            return false;
        }

        Vector3 inset = Vector3.ProjectOnPlane(-wall.normal, Vector3.up).normalized;
        probe = wall.point + inset * (radius + 0.08f);
        probe.y = bodyMiddle + 0.05f;
        if (!VaultRaycast(probe, Vector3.down, bodyMiddle - feet + 0.05f, out RaycastHit ledge) ||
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
        float t = Mathf.Clamp01(vaultTime / Mathf.Max(0.1f, vaultDuration));
        Vector3 raised = new Vector3(vaultStart.x, vaultEnd.y, vaultStart.z);
        // Lift first, then move over the edge; even a slow frame checks both segments.
        Vector3 next = t < 0.5f ? Vector3.Lerp(vaultStart, raised, t * 2f)
            : Vector3.Lerp(raised, vaultEnd, (t - 0.5f) * 2f);
        if (t >= 0.5f && transform.position.y < raised.y - 0.001f)
        {
            if (!MoveVault(raised))
            {
                FinishVault();
                return;
            }
        }
        if (!MoveVault(next) || t >= 1f)
        {
            FinishVault();
        }
    }

    private void HandleVaultCamera()
    {
        if (mainCamera == null)
            return;

        float targetCurve = 0f;
        if (isVaulting)
        {
            float t = Mathf.Clamp01(vaultTime / Mathf.Max(0.1f, vaultDuration));
            targetCurve = Mathf.Sin(t * Mathf.PI);
        }

        vaultCameraCurve = Mathf.SmoothDamp(
            vaultCameraCurve,
            targetCurve,
            ref vaultCameraCurveVelocity,
            Mathf.Max(0.01f, vaultCameraSmoothTime));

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
                rollDirection = Mathf.Sign(side);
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
        airVelocity = vaultVelocity;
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
        foreach (RaycastHit candidate in Physics.RaycastAll(origin, direction, distance, vaultLayers,
            QueryTriggerInteraction.Ignore))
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
        radius = Mathf.Max(0.01f, radius - controller.skinWidth *
            Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.z)) - 0.005f);
        Vector3 delta = to - from;
        foreach (Collider other in Physics.OverlapCapsule(bottom + delta, top + delta, radius,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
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
        foreach (RaycastHit hit in Physics.CapsuleCastAll(bottom, top, radius, delta.normalized,
            delta.magnitude, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            if (!hit.transform.IsChildOf(transform))
            {
                return false;
            }
        }
        return true;
    }

    private void ExecuteJump()
    {
        coyoteTimer = 0f;
        jumpBufferTimer = 0f;

        if (isSliding)
        {
            SlideJump();
        }
        else
        {
            NormalJump();
        }
    }

    private void NormalJump()
    {
        velocity.y = Mathf.Sqrt(jumpHeight * -2f * gravity);
        isJumping = true;
        SoundManager.PlaySound(jumpSound);
    }

    private void SlideJump()
    {
        velocity.y = Mathf.Sqrt(slideJumpHeight * -2f * slideJumpGravity);
        isJumping = true;
        SoundManager.PlaySound(jumpSound);
    }

    private void HandleSlide()
    {
        if (crouchAction != null && crouchAction.WasPressedThisFrame())
        {
            HandleSlideInput();
        }
        if (crouchAction != null && crouchAction.WasReleasedThisFrame())
        {
            wantsToStandUp = true;
        }

        if (wantsToStandUp && CanStandUp())
        {
            StandUp();
        }
        if (wantsToSlide && isGrounded)
        {
            float speed = Mathf.Max(currentSpeed, currentSlideSpeed);
            if (speed >= 7f)
            {
                StartSlide();
            }
            else
            {
                StartCrouch();
            }
            wantsToSlide = false;
        }
        if (isSliding && isGrounded)
        {
            UpdateSlide();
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
        }
        else if (CanStartSlide())
        {
            StartSlide();
        }
        else
        {
            StartCrouch();
        }
    }

    private bool CanStartSlide()
    {
        return currentSpeed >= 7f && inputV > 0.1f && slideCooldownTimer <= 0f;
    }

    private bool CanStandUp()
    {
        return !Physics.Raycast(transform.position, Vector3.up, 1f);
    }

    private void StandUp()
    {
        if (!isGrounded) airVelocity = horizontalVelocity;

        isSliding = false;
        isCrouching = false;
        currentSlideSpeed = 0f;
        isOnSlideLayer = false;
        slideCooldownTimer = slideCooldown;
        transform.localScale = originalScale;
        wantsToStandUp = false;
        wantsToSlide = false;

        SoundManager.StopSound(slideSound);
    }

    private void StartCrouch()
    {
        isCrouching = true;
        SetCrouchScale();
    }

    private void SetCrouchScale()
    {
        transform.localScale = new Vector3(originalScale.x, originalScale.y * crouchScale, originalScale.z);
    }

    private void StartSlide()
    {
        isSliding = true;
        slideTimer = 0f;

        isSlowSlide = horizontalVelocity.magnitude <= 11f;

        currentSlideSpeed = Mathf.Max(horizontalVelocity.magnitude, slideSpeed);
        SetCrouchScale();

        SoundManager.PlaySound(slideSound);
    }

    /// <summary>
    /// Ends the slide and discards every bit of momentum it had built up,
    /// the slide counterpart of ResetSprint(): the player drops into a
    /// crouch at a dead stop and the speed has to be earned again. Runs
    /// when the slide decays to a stop or crashes into a wall.
    /// </summary>
    private void EndSlide()
    {
        isSliding = false;
        isCrouching = true;
        currentSlideSpeed = 0f;
        horizontalVelocity = Vector3.zero;
        smoothMoveSpeed = 0f;
        slideCooldownTimer = slideCooldown;
        SoundManager.StopSound(slideSound);
    }

    /// <summary>
    /// Smashing into a wall in mid-air kills all gained speed, the airborne
    /// counterpart of EndSlide()/ResetSprint(): momentum is discarded and
    /// has to be rebuilt. A held-over slide dies with it so landing cannot
    /// resurrect the speed afterwards.
    /// </summary>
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

    /// <summary>
    /// A surface hit that should count as crashing into a wall: something
    /// steep the player is actively driving into, on the ground or in the
    /// air. Slide and ramp layers are excluded so steep sliding terrain and
    /// landings on steep ramps never count, and pushable objects are
    /// excluded so bumping them changes nothing.
    /// </summary>
    private bool IsCrashWall(ControllerColliderHit hit)
    {
        if (hit.collider.attachedRigidbody != null) return false;

        int layerBit = 1 << hit.collider.gameObject.layer;
        bool isWall = (layerBit & wallLayer) != 0 ||
                      (Mathf.Abs(hit.normal.y) < 0.3f && (layerBit & (slideLayer | rampLayer)) == 0);
        if (!isWall) return false;

        Vector3 horizontal = horizontalVelocity;
        if (horizontal.sqrMagnitude < 0.01f) return false;

        // Only count surfaces the player is driving into; grazing a wall
        // sideways keeps the speed.
        return Vector3.Dot(horizontal.normalized, hit.normal) < -0.5f;
    }

    private void UpdateSlide()
    {
        float scaleMultiplier = transform.localScale.y / originalScale.y;

        Vector3 origin = transform.position + Vector3.up * (controller.radius * 0.5f * scaleMultiplier);
        float checkDist = groundCheckDistance + controller.radius * 0.5f * scaleMultiplier;
        float sphereRadius = controller.radius * groundCheckRadius * scaleMultiplier;

        bool onSlope = Physics.SphereCast(origin, sphereRadius, Vector3.down, out RaycastHit slopeHit, checkDist, slideLayer);
        isOnSlideLayer = onSlope;

        if (onSlope)
        {
            HandleSlopeSliding(slopeHit);
        }
        else if (Physics.SphereCast(origin, sphereRadius, Vector3.down, out RaycastHit groundHit, checkDist, groundLayer))
        {
            HandleGroundSliding(groundHit);
        }
    }

    private void HandleSlopeSliding(RaycastHit hit)
    {
        if (transform.position.y > previousYPosition + 0.01f && !isJumping)
        {
            if (CanStandUp())
            {
                StandUp();
                return;
            }
        }

        Vector3 camDir = transform.forward;
        camDir.y = 0;
        Vector3 slopeDir = Vector3.ProjectOnPlane(camDir.normalized, hit.normal).normalized;

        // Slide decay: sliding too long drains speed, even on slopes.
        // The timer only advances here because UpdateSlide() runs solely while
        // grounded, so airtime (slide jumps, flying off ramps) pauses it.
        slideTimer += Time.deltaTime;

        if (slideTimer > slideDecayDelay)
        {
            currentSlideSpeed = Mathf.Max(currentSlideSpeed - slideDecayRate * Time.deltaTime, 0f);
        }
        else
        {
            currentSlideSpeed = Mathf.Min(currentSlideSpeed + slideAcceleration * Time.deltaTime, maxSlideSpeed);
        }

        ApplySlideVelocity(slopeDir);

        if (currentSlideSpeed <= 0.5f)
        {
            EndSlide();
        }
    }

    private void HandleGroundSliding(RaycastHit hit)
    {
        Vector3 camDir = transform.forward;
        camDir.y = 0;
        camDir.Normalize();

        slideTimer += Time.deltaTime;
        float appliedDecayDelay = isSlowSlide ? 0f : slideDecayDelay;
        float appliedDecayRate = isSlowSlide ? slideDecayRate * 1.5f : slideDecayRate;

        if (slideTimer > appliedDecayDelay)
        {
            currentSlideSpeed = Mathf.Max(currentSlideSpeed - appliedDecayRate * Time.deltaTime, 0f);
        }
        else
        {
            currentSlideSpeed = currentSlideSpeed > slideSpeed ? Mathf.Max(currentSlideSpeed - slideAcceleration * 0.5f * Time.deltaTime, slideSpeed) : currentSlideSpeed;
        }

        ApplySlideVelocity(camDir);

        if (currentSlideSpeed <= 0.5f)
        {
            EndSlide();
        }
    }

    private void ApplySlideVelocity(Vector3 direction)
    {
        velocity.x = direction.x * currentSlideSpeed;
        velocity.z = direction.z * currentSlideSpeed;
    }

    #endregion // 3.3 Jump & Slide System


    // -----------------------------------------------------------------------------------------------------------------
    #region 3.4 Wall Running System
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
        if (wallJumpTimer > 0f || slideDetachTimer > 0f)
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
        float currentRadius = wallSphereRadius;

        if (wallRunning)
        {
            if (Physics.Raycast(origin, -wallFaceNormal, out RaycastHit sideHit, wallSphereRadius + 0.6f, wallLayer))
            {
                if (Mathf.Abs(Vector3.Dot(sideHit.normal, Vector3.up)) < 0.3f)
                {
                    wallNormal = sideHit.normal;
                    wallFaceNormal = sideHit.normal;
                    currentWall = sideHit.collider;
                    return;
                }
            }

            lastWall = currentWall;
            slideDetachTimer = 0.2f;
            StopWallRun();
            return;
        }

        int hitCount = Physics.OverlapSphereNonAlloc(origin, currentRadius, wallBuffer, wallLayer);
        if (hitCount == 0) return;

        Collider chosenWall = null;
        float closestDist = float.MaxValue;

        for (int i = 0; i < hitCount; i++)
        {
            Collider wallCollider = wallBuffer[i];
            if (wallCollider == null) continue;

            Vector3 pt = wallCollider.ClosestPoint(origin);
            Vector3 dir = pt - origin;
            float distSqr = dir.sqrMagnitude;
            Vector3 dirNorm = dir.normalized;

            if (Mathf.Abs(Vector3.Dot(dirNorm, Vector3.up)) < 0.3f)
            {
                if (distSqr < closestDist)
                {
                    closestDist = distSqr;
                    chosenWall = wallCollider;
                }
            }
        }

        if (chosenWall != null)
        {
            Vector3 closestPoint = chosenWall.ClosestPoint(origin);
            Vector3 directionToWall = (closestPoint - origin).normalized;
            if (Mathf.Abs(Vector3.Dot(directionToWall, Vector3.up)) < 0.3f)
            {
                if (Physics.Raycast(origin - directionToWall * 0.1f, directionToWall, out RaycastHit hit, currentRadius + 0.6f, wallLayer))
                {
                    wallNormal = hit.normal;
                    wallFaceNormal = hit.normal;
                    currentWall = chosenWall;

                    if (CanStartWallRun(chosenWall, hit.normal))
                    {
                        StartWallRun();
                    }
                }
            }
        }
    }

    private bool CanStartWallRun(Collider wall, Vector3 normal)
    {
        if (isGrounded || slideDetachTimer > 0f || wallJumpTimer > 0f) return false;

        Vector2 moveInput = moveAction != null ? moveAction.ReadValue<Vector2>() : Vector2.zero;
        float vertical = moveInput.y;
        float horizontal = moveInput.x;

        Vector3 camFwd = mainCamera != null ? mainCamera.transform.forward : transform.forward;
        Vector3 camRight = mainCamera != null ? mainCamera.transform.right : transform.right;
        Vector3 inputDir = (camFwd * vertical + camRight * horizontal);
        inputDir.y = 0f;

        // Allow a wall run to start from saved momentum (for example after a
        // slide jump) even when no movement key is held.
        Vector3 movementDir = inputDir.sqrMagnitude >= 0.01f ? inputDir : horizontalVelocity;
        movementDir.y = 0f;

        if (movementDir.sqrMagnitude < 0.01f)
        {
            return false;
        }

        Vector3 wallTangent = Vector3.Cross(normal, Vector3.up).normalized;
        Vector3 lookDir = mainCamera != null ? mainCamera.transform.forward : transform.forward;
        lookDir.y = 0f;
        lookDir.Normalize();

        Vector3 forwardAlongWall = Vector3.Dot(lookDir, wallTangent) >= 0f ? wallTangent : -wallTangent;
        float forwardInput = Vector3.Dot(movementDir.normalized, forwardAlongWall);

        if (forwardInput <= 0.1f)
        {
            return false;
        }

        return true;
    }

    private void StartWallRun()
    {
        wallRunning = true;
        isActivelyWallRunning = true;

        wallForward = GetWallForward();

        // Save the player's full current speed. Projecting the velocity onto
        // the wall plane (the old approach) threw away the into-wall
        // component, so arriving at 15 left the run at ~12 (wallRunSpeed)
        // once HandleWallRun reeled the speed in. HandleWallRun keeps any
        // speed above wallRunSpeed, so the full momentum carries through
        // the run, the wall jump and the landing.
        currentWallRunSpeed = horizontalVelocity.magnitude;

        if (lastWall != null && lastWall != currentWall && Time.time - lastWallJumpTime < wallToWallWindow)
        {
            currentWallRunSpeed += wallToWallBoost;
        }

        if (currentWallRunSpeed < 2f && moveAction != null && moveAction.ReadValue<Vector2>().y > 0.1f)
        {
            currentWallRunSpeed = Mathf.Max(currentWallRunSpeed, 2f);
        }

        // Catch the wall without floating: cancel upward momentum and cap the
        // downward slide so the player keeps moving instead of being glued.
        velocity.y = Mathf.Clamp(velocity.y, -wallRunMaxFallSpeed, 0f);
    }

    public void StopWallRun()
    {
        if (wallRunning)
        {
            Vector3 cleanForward = wallForward * currentWallRunSpeed;
            horizontalVelocity = new Vector3(cleanForward.x, 0f, cleanForward.z);
        }

        wallRunning = false;
        isActivelyWallRunning = false;
        currentWallRunSpeed = 0f;
    }

    private void DetachWithSlide()
    {
        DetachWallRun(slideDetachCooldown);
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

        if (Vector3.Dot(lookDir, wallTangent) < 0f)
        {
            return -wallTangent;
        }
        return wallTangent;
    }

    private void HandleWallRun()
    {
        Vector2 moveInput = moveAction != null ? moveAction.ReadValue<Vector2>() : Vector2.zero;
        float vertical = moveInput.y;
        float horizontal = moveInput.x;

        Vector3 camFwd = mainCamera != null ? mainCamera.transform.forward : transform.forward;
        Vector3 camRight = mainCamera != null ? mainCamera.transform.right : transform.right;
        Vector3 inputDir = (camFwd * vertical + camRight * horizontal);
        inputDir.y = 0f;

        wallForward = GetWallForward();

        Vector3 rayOrigin = transform.position;
        float playerRadius = controller != null ? controller.radius : 0.5f;
        float forwardCheckDist = playerRadius + 0.3f;

        if (Physics.SphereCast(rayOrigin, 0.15f, wallForward, out RaycastHit forwardHit, forwardCheckDist, wallLayer))
        {
            if (Vector3.Dot(forwardHit.normal, wallForward) < -0.2f)
            {
                DetachWallRun();
                return;
            }
        }

        bool hasInput = inputDir.sqrMagnitude > 0.01f;
        float forwardInput = 0f;
        if (hasInput)
        {
            inputDir.Normalize();
            forwardInput = Vector3.Dot(inputDir, wallForward);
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
        currentWallRunSpeed = Mathf.MoveTowards(currentWallRunSpeed, targetSpeed, wallRunAcceleration * Time.deltaTime);
        currentWallRunSpeed = Mathf.Max(currentWallRunSpeed, 0f);

        if (currentWallRunSpeed < wallRunMinSpeed)
        {
            DetachWallRun();
            return;
        }

        isActivelyWallRunning = currentWallRunSpeed > 0.5f;

        Vector3 forwardVelocity = wallForward * currentWallRunSpeed;
        horizontalVelocity = new Vector3(forwardVelocity.x, 0f, forwardVelocity.z);
    }

    private void WallJump()
    {
        // Jump away from the wall, not in the camera direction. A wall on the
        // player's left therefore throws them to the right.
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

        // Keep the momentum along the wall and add a small outward push, so
        // chaining jumps gives a little speed and height every time.
        float alongSpeed = Mathf.Max(currentWallRunSpeed, wallRunSpeed);
        horizontalVelocity = alongDir * alongSpeed + awayDir * wallJumpForce;
        verticalVelocity = wallJumpHeight;
        isJumping = true;

        wallJumpTimer = wallJumpCooldown;
        wallJumpedThisFrame = true;
        lastWall = currentWall;
        lastWallJumpTime = Time.time;

        SetWallJumped();

        wallRunning = false;
        isActivelyWallRunning = false;
        currentWallRunSpeed = 0f;

        /*
        JumpFallSounds sounds = GetComponent<JumpFallSounds>();
        if (sounds != null)
        {
            sounds.CallJumpSoundMethod();
        }
        else
        {
        */
            SoundManager.PlaySound(jumpSound);
        // }
    }

    #endregion // 3.4 Wall Running System

    #endregion // 3. CORE MOVEMENT SYSTEMS


    /*
    // =================================================================================================================
    // 4. HOOK & ROPE SYSTEMS
    // =================================================================================================================
    #region 4. HOOK & ROPE SYSTEMS

    // -----------------------------------------------------------------------------------------------------------------
    #region 4.1 Grappling Hook System
    // -----------------------------------------------------------------------------------------------------------------

    private void HandleGrapplingInput()
    {
        if (!grapplingEnabled) return;

        if (Input.GetKeyDown(grappleKey))
        {
            StartGrapple();
        }
        if (Input.GetKeyUp(grappleKey) && grappling)
        {
            StopGrapple();
        }
        if (grapplingCdTimer > 0)
        {
            grapplingCdTimer -= Time.deltaTime;
        }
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
        float dist = Vector3.Distance(transform.position, grapplePoint);
        if (dist < 1f)
        {
            StopGrapple();
            return;
        }

        Vector3 dir = (grapplePoint - transform.position).normalized;
        float speed = grappleSpeed;
        float gravityCompensation = Mathf.Abs(gravity);

        horizontalVelocity = new Vector3(dir.x, 0f, dir.z) * speed;
        verticalVelocity = dir.y * speed + gravityCompensation * Time.deltaTime;

        currentGrappleSpeed = new Vector3(horizontalVelocity.x, verticalVelocity, horizontalVelocity.z).magnitude;
    }

    private void StartGrapple()
    {
        if (isHolding)
        {
            return;
        }

        if (mainCamera == null || grapplingCdTimer > 0 || grappling)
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

            if (grappleLr != null)
            {
                grappleLr.enabled = true;
                grappleLr.positionCount = grappleRopeSegments;
            }
            currentGrapplePosition = grappleGunTip != null ? grappleGunTip.position : transform.position;
            hookFlying = true;
            hookFlyProgress = 0f;
            return;
        }

        bool hit = Physics.Raycast(mainCamera.transform.position, mainCamera.transform.forward, out RaycastHit hitInfo, maxGrappleDistance);
        grapplePoint = hit ? hitInfo.point : mainCamera.transform.position + mainCamera.transform.forward * maxGrappleDistance;

        // targetLever = null;
        // if (hit)
        // {
        //     Lever lever = hitInfo.collider.GetComponent<Lever>();
        //     if (lever != null)
        //     {
        //         targetLever = lever;
        //     }
        // }

        if (grappleLr != null)
        {
            grappleLr.enabled = true;
            grappleLr.positionCount = grappleRopeSegments;
        }
        currentGrapplePosition = grappleGunTip != null ? grappleGunTip.position : transform.position;
        hookFlying = true;
        hookFlyProgress = 0f;

        // if (targetLever != null)
        // {
        //     Invoke(nameof(StopGrapple), 0.5f);
        // }
        if (hit && canPickupNode && ((1 << hitInfo.collider.gameObject.layer) & nodeLayer) != 0)
        {
            StartCarryNode(hitInfo.collider.transform);
        }
        else if (hit && ((1 << hitInfo.collider.gameObject.layer) & whatIsGrappleable) != 0)
        {
            activeGrappling = true;
            pulling = true;
        }
        else
        {
            Invoke(nameof(StopGrapple), 0.5f);
        }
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
        if (grappleLr != null)
        {
            grappleLr.enabled = false;
            grappleLr.positionCount = 0;
        }
    }

    private void DrawGrappleRope()
    {
        if (!grappling || grappleLr == null || grappleLr.positionCount < 2)
        {
            return;
        }

        Vector3 startPos = grappleGunTip != null ? grappleGunTip.position : transform.position;
        Vector3 endPos = grapplePoint;

        if (carriedNode != null)
        {
            endPos = carriedNode.position;
        }

        if (!IsValidVector(startPos) || !IsValidVector(endPos))
        {
            return;
        }

        if (hookFlying)
        {
            hookFlyProgress += Time.deltaTime * 8f;
            if (hookFlyProgress >= 1f)
            {
                hookFlyProgress = 1f;
                hookFlying = false;

                // if (targetLever != null)
                // {
                //     targetLever.Collect();
                //     targetLever = null;
                // }
            }
            currentGrapplePosition = Vector3.Lerp(startPos, endPos, hookFlyProgress);
        }
        else
        {
            currentGrapplePosition = endPos;
        }

        if (!IsValidVector(currentGrapplePosition))
        {
            currentGrapplePosition = endPos;
        }

        int segments = grappleLr.positionCount;
        for (int i = 0; i < segments; i++)
        {
            float t = segments > 1 ? (float)i / (segments - 1) : 0f;
            Vector3 point = Vector3.Lerp(startPos, currentGrapplePosition, t);

            if (hookFlying && segments > 2)
            {
                Vector3 ropeDirection = (currentGrapplePosition - startPos);
                if (ropeDirection.magnitude > 0.01f)
                {
                    ropeDirection = ropeDirection.normalized;
                    Vector3 perpendicular = Vector3.Cross(ropeDirection, Vector3.up);

                    if (perpendicular.magnitude < 0.1f)
                        perpendicular = Vector3.Cross(ropeDirection, Vector3.right);

                    if (perpendicular.magnitude > 0.01f)
                    {
                        perpendicular = perpendicular.normalized;

                        float wave1 = Mathf.Sin(t * Mathf.PI * 2f + Time.time * grappleRopeWaveSpeed) * grappleRopeWaveHeight;
                        float wave2 = Mathf.Sin(t * Mathf.PI * 3f + Time.time * grappleRopeWaveSpeed * 1.5f) * grappleRopeWaveHeight * 0.3f;
                        float combinedWave = wave1 + wave2;

                        float fadeOut = Mathf.Pow(Mathf.Sin(t * Mathf.PI), 0.5f);
                        combinedWave *= fadeOut;

                        float intensity = Mathf.Clamp01(hookFlyProgress * 2f);
                        combinedWave *= intensity;

                        Vector3 waveOffset = perpendicular * combinedWave;
                        if (IsValidVector(waveOffset))
                        {
                            point += waveOffset;
                        }
                    }
                }
            }

            grappleLr.SetPosition(i, point);
        }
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
        float dist = Vector3.Distance(carriedNode.position, targetPos);

        if (dist < 1f)
        {
            ForcePickup(carriedNode.gameObject);
            carriedNode = null;
            carriedNodeRb = null;
            StopGrapple();
            return;
        }

        float speed = grappleSpeed;
        Vector3 dir = (targetPos - carriedNode.position).normalized;
        carriedNode.position += dir * speed * Time.deltaTime;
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

    public bool IsGrapplingEnabled() => grapplingEnabled;
    public bool IsGrapplingActive() => grappling;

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

    #endregion // 4.1 Grappling Hook System


    // -----------------------------------------------------------------------------------------------------------------
    #region 4.2 Swinging Hook System
    // -----------------------------------------------------------------------------------------------------------------

    private void HandleSwingingInput()
    {
        if (!swingingEnabled) return;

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
        Vector3 ropeDir = (swingPoint - transform.position).normalized;
        Vector3 vel = horizontalVelocity + Vector3.up * verticalVelocity;

        float currentDist = Vector3.Distance(transform.position, swingPoint);
        if (currentDist > currentRopeLength)
        {
            Vector3 toSwingPoint = (swingPoint - transform.position).normalized;
            float radialVel = Vector3.Dot(vel, toSwingPoint);
            if (radialVel < 0)
            {
                vel -= toSwingPoint * radialVel;
            }
        }

        Vector2 input = moveAction != null ? moveAction.ReadValue<Vector2>() : Vector2.zero;
        if (input.magnitude > 0.1f && mainCamera != null)
        {
            Vector3 inputDir = (mainCamera.transform.right * input.x + mainCamera.transform.forward * input.y);
            inputDir.y = 0;
            inputDir.Normalize();
            Vector3 tangInput = Vector3.ProjectOnPlane(inputDir, ropeDir);

            float swingSpeedRatio = Mathf.Clamp01(vel.magnitude / 30f);
            float force = swingForce + (swingSpeedRatio * swingSpeedBonus);
            vel += tangInput * force * Time.deltaTime;
        }

        vel += Vector3.down * Mathf.Abs(gravity) * Time.deltaTime;
        vel = Vector3.ProjectOnPlane(vel, ropeDir);

        horizontalVelocity = new Vector3(vel.x, 0f, vel.z);
        verticalVelocity = vel.y;
        UpdateSwingDebugInfo();
    }

    private void UpdateSwingDebugInfo()
    {
        Vector3 vel = horizontalVelocity;
        vel.y = verticalVelocity;
        currentSwingSpeed = vel.magnitude;
        swingAngle = Vector3.Angle(Vector3.down, transform.position - swingPoint);
        currentRopeLengthDebug = currentRopeLength;
    }

    private void StartSwing()
    {
        if (isHolding)
        {
            return;
        }

        if (mainCamera == null || swinging)
        {
            return;
        }

        bool targetFound = false;

        HookTracker priorityTracker = HookTracker.GetPriorityTracker();
        if (priorityTracker != null)
        {
            swingPoint = priorityTracker.GetTargetPosition();
            targetFound = true;
        }

        if (!targetFound)
        {
            if (bypassLayerCheck)
            {
                return;
            }

            if (!Physics.Raycast(mainCamera.transform.position, mainCamera.transform.forward, out RaycastHit hit, maxSwingDistance))
            {
                return;
            }

            if (((1 << hit.collider.gameObject.layer) & whatIsGrappleable) == 0)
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

        Vector3 currentVel = horizontalVelocity;
        float initialSpeed = currentVel.magnitude;
        currentVel.y = verticalVelocity;

        Vector3 ropeDir = (swingPoint - transform.position).normalized;
        currentVel = Vector3.ProjectOnPlane(currentVel, ropeDir);

        float projectedMagnitude = currentVel.magnitude;
        if (projectedMagnitude > 0.1f && initialSpeed > 0.1f)
        {
            float finalSpeed = Mathf.Max(initialSpeed, projectedMagnitude);
            currentVel = currentVel.normalized * finalSpeed;
        }

        horizontalVelocity = new Vector3(currentVel.x, 0f, currentVel.z);
        verticalVelocity = currentVel.y;

        if (swingLr != null)
        {
            swingLr.positionCount = swingRopeSegments;
            swingLr.enabled = true;
        }
        currentSwingPosition = swingGunTip != null ? swingGunTip.position : transform.position;
        swingHookFlying = true;
        swingHookFlyProgress = 0f;
    }

    public void StopSwing()
    {
        if (!swinging)
        {
            return;
        }

        Vector3 horizontalVel = horizontalVelocity;
        float verticalSpeed = verticalVelocity;

        horizontalVelocity = horizontalVel;
        verticalVelocity = verticalSpeed;
        ClearAirVelocity();

        currentSlideSpeed = currentSwingSpeed;

        swinging = false;
        if (!grappling)
        {
            activeGrappling = false;
        }
        swingHookFlying = false;
        if (swingLr != null)
        {
            swingLr.positionCount = 0;
            swingLr.enabled = false;
        }
    }

    private void DrawSwingRope()
    {
        if (!swinging || swingLr == null || swingLr.positionCount < 2)
        {
            return;
        }

        Vector3 startPos = swingGunTip != null ? swingGunTip.position : transform.position;
        Vector3 endPos = swingPoint;

        if (!IsValidVector(startPos) || !IsValidVector(endPos))
        {
            return;
        }

        if (swingHookFlying)
        {
            swingHookFlyProgress += Time.deltaTime * 8f;
            if (swingHookFlyProgress >= 1f)
            {
                swingHookFlyProgress = 1f;
                swingHookFlying = false;
            }
            currentSwingPosition = Vector3.Lerp(startPos, endPos, swingHookFlyProgress);
        }
        else
        {
            currentSwingPosition = endPos;
        }

        if (!IsValidVector(currentSwingPosition))
        {
            currentSwingPosition = endPos;
        }

        int segments = swingLr.positionCount;
        for (int i = 0; i < segments; i++)
        {
            float t = segments > 1 ? (float)i / (segments - 1) : 0f;
            Vector3 point = Vector3.Lerp(startPos, currentSwingPosition, t);

            if (swingHookFlying && segments > 2)
            {
                Vector3 ropeDirection = (currentSwingPosition - startPos);
                if (ropeDirection.magnitude > 0.01f)
                {
                    ropeDirection = ropeDirection.normalized;
                    Vector3 perpendicular = Vector3.Cross(ropeDirection, Vector3.up);

                    if (perpendicular.magnitude < 0.1f)
                        perpendicular = Vector3.Cross(ropeDirection, Vector3.right);

                    if (perpendicular.magnitude > 0.01f)
                    {
                        perpendicular = perpendicular.normalized;

                        float wave1 = Mathf.Sin(t * Mathf.PI * 2f + Time.time * swingRopeWaveSpeed) * swingRopeWaveHeight;
                        float wave2 = Mathf.Sin(t * Mathf.PI * 3f + Time.time * swingRopeWaveSpeed * 1.5f) * swingRopeWaveHeight * 0.3f;
                        float combinedWave = wave1 + wave2;

                        float fadeOut = Mathf.Pow(Mathf.Sin(t * Mathf.PI), 0.5f);
                        combinedWave *= fadeOut;

                        float intensity = Mathf.Clamp01(swingHookFlyProgress * 2f);
                        combinedWave *= intensity;

                        Vector3 waveOffset = perpendicular * combinedWave;
                        if (IsValidVector(waveOffset))
                        {
                            point += waveOffset;
                        }
                    }
                }
            }

            swingLr.SetPosition(i, point);
        }
    }

    public bool IsSwinging() => swinging;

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

    public bool IsSwingingEnabled() => swingingEnabled;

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

    #endregion // 4.2 Swinging Hook System

    #endregion // 4. HOOK & ROPE SYSTEMS


    // =================================================================================================================
    // 5. INTERACTION & ITEM PICKUP SYSTEM
    // =================================================================================================================
    #region 5. INTERACTION & ITEM PICKUP SYSTEM

    public void SetInteractionEnabled(bool value)
    {
        useInteraction = value;
    }

    public void SetInteractKey(KeyCode newKey)
    {
        interactKey = newKey;
    }

    private void HandleItemPickupRaycast()
    {
        if (mainCamera == null) return;

        Ray ray = new Ray(mainCamera.transform.position, mainCamera.transform.forward);
        RaycastHit hit;

        isLookingAtLever = false;
        Lever hitLever = null;
        isLookingAtGrinder = false;
        Grinder hitGrinder = null;

        if (currentLever != null)
            isCollected = currentLever.collected;

        if (Physics.Raycast(ray, out hit, pickupRange, grinderLayer))
        {
            hitGrinder = hit.collider.GetComponent<Grinder>();
            if (hitGrinder != null)
            {
                currentGrinder = hitGrinder;
                isLookingAtGrinder = true;
            }
        }

        if (Physics.Raycast(ray, out hit, pickupRange, leverLayer))
        {
            hitLever = hit.collider.GetComponent<Lever>();
            if (hitLever != null)
            {
                currentLever = hitLever;
                isLookingAtLever = true;
            }
        }

        isLookingAtNPC = false;
        DialogueStarterByName hitDialogueStarter = null;

        if (Physics.Raycast(ray, out hit, pickupRange, npcLayer))
        {
            hitDialogueStarter = hit.collider.GetComponentInParent<DialogueStarterByName>();
            if (hitDialogueStarter != null)
            {
                currentDialogueStarterByName = hitDialogueStarter;
                isLookingAtNPC = true;
            }
        }

        float maxRange = Mathf.Max(maxGrappleDistance, maxSwingDistance);
        isLookingAtGrappleable = false;
        if (maxRange > 0 && Physics.Raycast(ray, maxRange, whatIsGrappleable))
        {
            isLookingAtGrappleable = true;
        }

        if (isLookingAtGrinder && currentGrinder != null && !wasLookingAtGrinder && isHolding)
        {
            currentGrinder.ShowUITip();
            wasLookingAtGrinder = true;
            if (crosshairSwitcher != null) crosshairSwitcher.ShowSwitchCrosshair();
        }

        if (!isLookingAtGrinder && wasLookingAtGrinder && previousGrinder != null)
        {
            previousGrinder.HideUITip();
            wasLookingAtGrinder = false;
            if (crosshairSwitcher != null) crosshairSwitcher.HideSwitchCrosshair();
        }

        if (!isLookingAtGrinder)
        {
            previousGrinder = currentGrinder;
            currentGrinder = null;
        }
        else
        {
            previousGrinder = currentGrinder;
        }

        if (isLookingAtLever && currentLever != null && !wasLookingAtLever && !isCollected)
        {
            currentLever.ShowUIKeybind();
            wasLookingAtLever = true;
            if (crosshairSwitcher != null) crosshairSwitcher.ShowSwitchCrosshair();
        }

        if (!isLookingAtLever && wasLookingAtLever && previousLever != null)
        {
            previousLever.HideUIKeybind();
            wasLookingAtLever = false;
            if (crosshairSwitcher != null) crosshairSwitcher.HideSwitchCrosshair();
        }

        if (!isLookingAtLever)
        {
            previousLever = currentLever;
            currentLever = null;
        }
        else
        {
            previousLever = currentLever;
        }

        if (!isLookingAtNPC)
        {
            previousDialogueStarterByName = currentDialogueStarterByName;
            currentDialogueStarterByName = null;
        }
        else
        {
            previousDialogueStarterByName = currentDialogueStarterByName;
        }

        if (isLookingAtNPC != wasLookingAtNPC)
        {
            if (isLookingAtNPC)
            {
                if (crosshairSwitcher != null) crosshairSwitcher.ShowSwitchCrosshair();
                if (currentDialogueStarterByName != null) currentDialogueStarterByName.ShowUITip();
            }
            else
            {
                if (crosshairSwitcher != null) crosshairSwitcher.HideSwitchCrosshair();
                if (previousDialogueStarterByName != null) previousDialogueStarterByName.HideUITip();
            }
            wasLookingAtNPC = isLookingAtNPC;
        }

        if (isLookingAtGrappleable != wasLookingAtGrappleable)
        {
            if (isLookingAtGrappleable)
            {
                if (crosshairSwitcher != null) crosshairSwitcher.ShowSwitchCrosshair();
            }
            else
            {
                if (crosshairSwitcher != null) crosshairSwitcher.HideSwitchCrosshair();
            }
            wasLookingAtGrappleable = isLookingAtGrappleable;
        }
    }

    private void HandleInteractionInput()
    {
        if (interactAction != null && interactAction.WasPressedThisFrame())
        {
            if (isLookingAtNPC)
            {
                if (currentDialogueStarterByName != null)
                {
                    currentDialogueStarterByName.StartDialogue();
                    currentDialogueStarterByName.HideUITip();
                }
            }

            if (currentLever != null)
            {
                currentLever.Collect();
                currentLever.HideUIKeybind();
            }

            if (!isHolding && !isLookingAtGrinder)
            {
                TryPickup();
            }
            else if (!isLookingAtGrinder && !isLookingAtLever)
            {
                Drop();
            }
            else if (isLookingAtGrinder && isHolding)
            {
                InsertNode();
            }
        }
    }

    private void TryPickup()
    {
        if (mainCamera == null) return;

        RaycastHit hit;
        if (Physics.Raycast(mainCamera.transform.position, mainCamera.transform.forward, out hit, pickupRange, interactableLayer))
        {
            Pickup(hit.collider.gameObject);
        }
    }

    public void ForcePickup(GameObject item)
    {
        if (item == null || isHolding) return;
        Pickup(item);
    }

    private void Pickup(GameObject item)
    {
        heldItem = item;
        originalItemScale = heldItem.transform.localScale;

        itemCollider = heldItem.GetComponent<Collider>();
        if (itemCollider != null)
            itemCollider.enabled = false;

        Rigidbody rb = heldItem.GetComponent<Rigidbody>();
        if (rb != null)
        {
            rb.isKinematic = true;
            rb.useGravity = false;
        }

        if (holdPointBuffer != null)
        {
            heldItem.transform.SetParent(holdPointBuffer.transform);
        }
        else if (holdPoint != null)
        {
            heldItem.transform.SetParent(holdPoint);
        }

        Transform targetHold = holdPoint != null ? holdPoint : (holdPointBuffer != null ? holdPointBuffer.transform : transform);
        heldItem.transform.position = targetHold.position;
        heldItem.transform.rotation = targetHold.rotation;

        isHolding = true;
    }

    private void Drop()
    {
        if (heldItem == null) return;

        heldItem.transform.SetParent(null);

        if (itemCollider != null)
        {
            itemCollider.enabled = true;
        }

        Rigidbody rb = heldItem.GetComponent<Rigidbody>();
        if (rb != null)
        {
            rb.isKinematic = false;
            rb.useGravity = true;
        }

        heldItem = null;
        isHolding = false;
        itemCollider = null;
    }

    private void InsertNode()
    {
        if (currentGrinder != null)
        {
            currentGrinder.GrinderInsertNode();
        }

        if (heldItem != null)
        {
            heldItem.transform.SetParent(null);
            Destroy(heldItem);
        }

        isHolding = false;
        itemCollider = null;
    }

    #endregion // 5. INTERACTION & ITEM PICKUP SYSTEM
    */


    // =================================================================================================================
    // 6. CAMERA & IMMERSION SYSTEMS
    // =================================================================================================================
    #region 6. CAMERA & IMMERSION SYSTEMS

    // -----------------------------------------------------------------------------------------------------------------
    #region 6.1 Camera Look & View Control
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
        }
        else
        {
            currentTilt = Mathf.SmoothDamp(currentTilt, 0, ref tiltVelocity, tiltSmoothTime);
            if (mainCamera != null)
            {
                mainCamera.transform.localRotation = Quaternion.Euler(rotationX, 0f, currentTilt);
            }
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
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
            float wallSide = Vector3.Dot(transform.right, wallNormal);
            float targetTilt = wallSide > 0 ? -wallTiltAngle : wallTiltAngle;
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

        if (mainCamera != null)
        {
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
    }

    private void TriggerLandingShake(float fallSpeed)
    {
        if (!enableLandingShake || fallSpeed < landingShakeMinFallSpeed)
            return;

        float impact = Mathf.InverseLerp(landingShakeMinFallSpeed, landingShakeMaxFallSpeed, fallSpeed);
        landingShakeStrength = Mathf.Lerp(0.4f, 1f, impact);
        landingShakeTimer = landingShakeDuration;
        landingShakeSeed = Random.value * 100f;
    }

    private void HandleLandingShake()
    {
        if (landingShakeTimer <= 0f)
            return;

        landingShakeTimer = Mathf.Max(0f, landingShakeTimer - Time.deltaTime);

        if (mainCamera == null)
            return;

        float duration = Mathf.Max(0.01f, landingShakeDuration);
        float elapsed = duration - landingShakeTimer;
        float normalized = Mathf.Clamp01(elapsed / duration);

        float attack = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(normalized / 0.3f));
        float decay = 1f - Mathf.SmoothStep(0f, 1f, normalized);
        float envelope = attack * decay;

        if (envelope <= 0f)
            return;

        float shakeTime = Time.time * landingShakeFrequency;
        float pitch = (Mathf.PerlinNoise(landingShakeSeed, shakeTime) * 2f - 1f) * landingShakeMagnitude * landingShakeStrength * envelope;
        float yaw = (Mathf.PerlinNoise(landingShakeSeed + 17.3f, shakeTime) * 2f - 1f) * landingShakeMagnitude * 0.5f * landingShakeStrength * envelope;
        float roll = (Mathf.PerlinNoise(landingShakeSeed + 41.9f, shakeTime) * 2f - 1f) * landingShakeMagnitude * 0.7f * landingShakeStrength * envelope;

        mainCamera.transform.localRotation *= Quaternion.Euler(pitch, yaw, roll);
    }

    private float NormalizeAngle(float angle)
    {
        while (angle > 180f) angle -= 360f;
        while (angle < -180f) angle += 360f;
        return angle;
    }

    private bool IsValidRotation(Vector3 eulerAngles)
    {
        return !float.IsNaN(eulerAngles.x) && !float.IsNaN(eulerAngles.y) && !float.IsNaN(eulerAngles.z) &&
               !float.IsInfinity(eulerAngles.x) && !float.IsInfinity(eulerAngles.y) && !float.IsInfinity(eulerAngles.z) &&
               Mathf.Abs(eulerAngles.x) <= 90f && Mathf.Abs(eulerAngles.z) <= 90f;
    }

    private bool IsValidVector(Vector3 vector)
    {
        return !float.IsNaN(vector.x) && !float.IsNaN(vector.y) && !float.IsNaN(vector.z) &&
               !float.IsInfinity(vector.x) && !float.IsInfinity(vector.y) && !float.IsInfinity(vector.z);
    }

    #endregion // 6.1 Camera Look & View Control


    // -----------------------------------------------------------------------------------------------------------------
    #region 6.2 Speed FOV, VFX & Wind Audio
    // -----------------------------------------------------------------------------------------------------------------

    private void HandleSpeedFovAndVfx()
    {
        if (mainCamera == null) return;

        float speed = currentSpeed;

        if (speed <= speedThreshold)
        {
            targetSpeedFOV = normalFOV;
        }
        else
        {
            float excessSpeed = speed - speedThreshold;
            float fovReduction = excessSpeed * shrinkMultiplier;
            targetSpeedFOV = Mathf.Max(normalFOV - fovReduction, minFOV);
        }

        if (isSprintActive)
        {
            targetSpeedFOV += sprintFovIncrease;
        }

        mainCamera.fieldOfView = Mathf.SmoothDamp(mainCamera.fieldOfView, targetSpeedFOV, ref speedFovVelocity, fovSmoothTime);

        if (vfxGameobject != null)
        {
            bool shouldBeActive = speed > speedThreshold;
            if (shouldBeActive != vfxWasActive)
            {
                vfxGameobject.SetActive(shouldBeActive);
                vfxWasActive = shouldBeActive;
            }
        }

        if (wingAudioSource != null)
        {
            float targetVolume = 0f;
            if (speed > audioSpeedThreshold)
            {
                float excessSpeed = speed - audioSpeedThreshold;
                float volumeRange = Mathf.Max(speedThreshold - audioSpeedThreshold, 1f);
                targetVolume = Mathf.Clamp01(excessSpeed / volumeRange) * maxVolume;
            }
            wingAudioSource.volume = Mathf.SmoothDamp(wingAudioSource.volume, targetVolume, ref audioVolumeVelocity, audioSmoothTime);
            if (wingAudioSource.volume < 0.01f && wingAudioSource.volume > 0f)
            {
                wingAudioSource.volume = 0f;
            }
        }
    }

    private void InitializeWingAudio()
    {
        if (wingAudioSource != null)
        {
            wingAudioSource.volume = 0f;
            wingAudioSource.loop = true;
            wingAudioSource.playOnAwake = false;
            SoundManager.PlaySound(wingSound, wingAudioSource);
        }
    }

    #endregion // 6.2 Speed FOV, VFX & Wind Audio

    private void HandleFootsteps()
    {
        bool isMovingOnGround = isGrounded && !isSliding;
        bool isWallRunning = wallRunning;

        if (!isMovingOnGround && !isWallRunning) { footstepTimer = 0f; return; }

        if (isWallRunning && currentGroundData == null && currentWall != null)
        {
            Surface surface = currentWall.GetComponent<Surface>();
            currentGroundData = surface != null ? surface.GroundData : null;
        }

        if (currentGroundData == null) return;

        bool hasInput = Mathf.Abs(inputH) > 0.1f || Mathf.Abs(inputV) > 0.1f;
        if (!hasInput || isStuck) { footstepTimer = 0f; return; }

        float interval = Mathf.Max(baseFootstepInterval - currentSpeed * footstepSpeedMultiplier, footstepMinInterval);

        footstepTimer += Time.deltaTime;
        if (footstepTimer >= interval)
        {
            footstepTimer = 0f;
            SoundManager.PlaySound(currentGroundData.footstepSound);
        }
    }

    // -----------------------------------------------------------------------------------------------------------------
    #region 6.3 Head Bobbing System
    // -----------------------------------------------------------------------------------------------------------------

    private void HandleHeadBob()
    {
        if (!enableHeadBob || mainCamera == null) return;

        float speedSqr = horizontalVelocity.sqrMagnitude;
        bool isMoving = speedSqr > 0.01f && isGrounded && !isStuck;

        if (isMoving && !isSliding)
        {
            bool isRunning = speedSqr > (runSpeed * 0.7f) * (runSpeed * 0.7f);
            float bobSpeed = isRunning ? runBobSpeed : walkBobSpeed;
            float bobAmount = isRunning ? runBobAmount : walkBobAmount;
            float bobAmountX = isRunning ? runBobAmountX : walkBobAmountX;
            float bobAmountY = isRunning ? runBobAmountY : walkBobAmountY;

            headBobTimer += Time.deltaTime * bobSpeed;
            float newY = defaultHeadBobY + Mathf.Sin(headBobTimer) * bobAmount + Mathf.Cos(headBobTimer * 0.8f) * bobAmountY;
            float newX = defaultHeadBobX + Mathf.Cos(headBobTimer * 0.5f) * bobAmountX;

            headBobTargetPos.x = Mathf.Lerp(mainCamera.transform.localPosition.x, newX, Time.deltaTime * 10f);
            headBobTargetPos.y = Mathf.Lerp(mainCamera.transform.localPosition.y, newY, Time.deltaTime * 10f);
            headBobTargetPos.z = mainCamera.transform.localPosition.z;
            mainCamera.transform.localPosition = headBobTargetPos;
        }
        else
        {
            headBobTimer = 0f;
            headBobTargetPos.x = Mathf.Lerp(mainCamera.transform.localPosition.x, defaultHeadBobX, Time.deltaTime * 10f);
            headBobTargetPos.y = Mathf.Lerp(mainCamera.transform.localPosition.y, defaultHeadBobY, Time.deltaTime * 10f);
            headBobTargetPos.z = mainCamera.transform.localPosition.z;
            mainCamera.transform.localPosition = headBobTargetPos;
        }
    }

    #endregion // 6.3 Head Bobbing System

    #endregion // 6. CAMERA & IMMERSION SYSTEMS


    // =================================================================================================================
    // 7. AUXILIARY & UTILITY SYSTEMS
    // =================================================================================================================
    #region 7. AUXILIARY & UTILITY SYSTEMS

    // -----------------------------------------------------------------------------------------------------------------
    #region 7.1 Ground Check & Surface Alignment
    // -----------------------------------------------------------------------------------------------------------------

    private void CheckGround()
    {
        float scaleMultiplier = transform.localScale.y / originalScale.y;

        Vector3 origin = transform.position + Vector3.up * (controller.radius * 0.5f * scaleMultiplier);
        float checkDist = groundCheckDistance + controller.radius * 0.5f * scaleMultiplier;
        float sphereRadius = controller.radius * groundCheckRadius * scaleMultiplier;

        isGrounded = Physics.SphereCast(origin, sphereRadius, Vector3.down, out RaycastHit hit, checkDist) &&
                     ((1 << hit.collider.gameObject.layer) & (groundLayer | slideLayer | rampLayer | wallLayer)) != 0;

        if (isGrounded)
        {
            Surface surface = hit.collider.GetComponent<Surface>();
            currentGroundData = surface != null ? surface.GroundData : null;
        }
        else
        {
            currentGroundData = null;
        }

        if (enableSurfaceAlignment)
        {
            bool isOnAlignmentLayer = isGrounded && ((1 << hit.collider.gameObject.layer) & alignmentLayers) != 0;
            targetSurfaceNormal = isOnAlignmentLayer ? ClampNormal(hit.normal) : Vector3.up;
        }
    }

    private void HandleAirTransitions(bool previouslyGrounded, bool previouslyOnRamp)
    {
        if (isJumping || velocity.y >= 0) return;

        if (previouslyOnRamp && !isGrounded && isSliding)
        {
            velocity.y = initialAirVelocity;
        }
    }

    private void AlignToSurface()
    {
        if (!enableSurfaceAlignment || wallRunning || /*activeGrappling ||*/ justWallJumped) return;

        currentSurfaceNormal = Vector3.Slerp(currentSurfaceNormal, targetSurfaceNormal, alignmentSmoothness * Time.deltaTime);

        Vector3 forward = Vector3.ProjectOnPlane(transform.forward, currentSurfaceNormal).normalized;
        Quaternion target = Quaternion.LookRotation(forward, currentSurfaceNormal);
        Vector3 euler = target.eulerAngles;
        euler.y = transform.eulerAngles.y;

        transform.rotation = Quaternion.Euler(euler);
    }

    private Vector3 ClampNormal(Vector3 normal)
    {
        float angle = Vector3.Angle(Vector3.up, normal);
        return angle > maxSlopeAngle ? Vector3.Slerp(Vector3.up, normal, maxSlopeAngle / angle) : normal;
    }

    #endregion // 7.1 Ground Check & Surface Alignment

    /*
    // -----------------------------------------------------------------------------------------------------------------
    #region 7.2 Pulse Scanner System
    // -----------------------------------------------------------------------------------------------------------------

    private void HandleScannerInput()
    {
        if (Input.GetKeyDown(scanKey) && !isScanning && scannerPrefab != null)
        {
            StartCoroutine(SpawnScans());
        }
    }

    private IEnumerator SpawnScans()
    {
        isScanning = true;

        for (int i = 0; i < scanCount; i++)
        {
            if (scannerPrefab != null)
            {
                GameObject scan = Instantiate(scannerPrefab, transform.position, Quaternion.identity);
                StartCoroutine(GrowScan(scan));
                Destroy(scan, destroyDelay);
            }
            yield return new WaitForSeconds(spawnDelay);
        }

        isScanning = false;
    }

    private IEnumerator GrowScan(GameObject scan)
    {
        while (scan != null)
        {
            scan.transform.localScale += Vector3.one * growSpeed * Time.deltaTime;
            yield return null;
        }
    }

    #endregion // 7.2 Pulse Scanner System
    */


    // -----------------------------------------------------------------------------------------------------------------
    #region 7.3 Keybinds
    // -----------------------------------------------------------------------------------------------------------------

    public void SetKeybinds(KeyCode crouch, KeyCode run, KeyCode jump)
    {
        slideKey = crouch;
        runKey = run;
        jumpKey = jump;
    }

    #endregion // 7.3 Keybinds

    #endregion // 7. AUXILIARY & UTILITY SYSTEMS
}

