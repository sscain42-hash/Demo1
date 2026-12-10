using System;
using System.Collections.Generic;
using UnityEngine;
using Combat.Parry;

[DefaultExecutionOrder(-100)]
[RequireComponent(typeof(CharacterController))]
public class PlayerController : CharacterActor,
                                IPlayerCombatEvents,
                                IParryCapable,
                                IParryReceiver
{
    #region CONFIGURATION

    [Header("GDC 2016 Constants — RoR2 style: apex ~0.5s, cao ~3m")]
    [field: SerializeField] public float JumpHeight { get; private set; } = 3f;
    [field: SerializeField] public float TimeToJumpApex { get; private set; } = 0.5f;
    [field: SerializeField] public float RunMaxSpeed { get; private set; } = 12f;
    [field: SerializeField] public float RunAcceleration { get; private set; } = 90f;
    [field: SerializeField] public float Friction { get; private set; } = 30f;

    [Header("Variable Gravity — RoR2: rise floaty, fall nhanh gọn")]
    [field: SerializeField] public float GravityScaling { get; private set; } = 1f;
    [field: SerializeField] public float FallClamp { get; private set; } = -20f;
    [field: SerializeField] public float RiseGravityMultiplier { get; private set; } = 1f;
    [field: SerializeField] public float FallGravityMultiplier { get; private set; } = 1.8f;

    [Header("Coyote & Jump Buffer")]
    [field: SerializeField] public float CoyoteTime { get; private set; } = 0.15f;
    [field: SerializeField] public float JumpBufferTime { get; private set; } = 0.1f;

    [Header("Double Jump")]
    [field: SerializeField] public int MaxJumps { get; private set; } = 2;
    [field: SerializeField] public float DoubleJumpVelocityMultiplier { get; private set; } = 0.85f;

    [Header("Combat Feel")]
    [Tooltip("Vận tốc nâng tối thiểu khi đòn đánh trúng mục tiêu trên không — giữ độ cao tấn công")]
    [field: SerializeField] public float HitLiftVelocity { get; private set; } = 3f;

    [Header("Dash Settings")]
    [field: SerializeField] public float DashForce { get; private set; } = 35f;
    [field: SerializeField] public float DashCooldown { get; private set; } = 1f;
    [field: SerializeField] public float DashLength { get; private set; } = 7f;
    [field: SerializeField] public float DashDuration { get; private set; } = 0.25f;

    [field: SerializeField]
    public AnimationCurve DashCurve { get; private set; } = AnimationCurve.Linear(0, 1, 1, 0);

    [Header("Lunge Settings")]
    [Tooltip("Khoảng cách 3D xa nhất tới mục tiêu để vẫn kích hoạt lunge (địch trên không/thấp hơn đều tính theo khoảng cách 3D). Phải <= CombatDetection.radiusCheck thì mới tìm thấy mục tiêu ở tầm này")]
    [field: SerializeField] public float LungeRange { get; private set; } = 5f;

    [Tooltip("Lunge dừng khi còn cách mục tiêu khoảng này (stopRange)")]
    [field: SerializeField] public float StopRange { get; private set; } = 1f;

    [Tooltip("Tốc độ lao trung bình (m/s) — thời gian lunge = quãng đường cần lao / tốc độ này")]
    [field: SerializeField] public float LungeSpeed { get; private set; } = 18f;

    [Tooltip("Công tắc tổng: tự động vào PlayerLungeState trước đòn đánh khi mục tiêu trong LungeRange và ngoài StopRange, lao xong tự nối đòn. Từng đòn còn phải bật useLungeBeforeAttack trong AttackData (checkbox trong Attack Timeline Editor) thì mới lunge.")]
    [field: SerializeField] public bool LungeBeforeAttack { get; private set; } = true;

    [Tooltip("Easing quãng đường lao (0 → 1): vọt nhanh lúc đầu, giảm tốc về điểm dừng")]
    [field: SerializeField]
    public AnimationCurve LungeCurve { get; private set; } = new AnimationCurve(
        new Keyframe(0f, 0f, 0f, 2.5f),
        new Keyframe(1f, 1f, 0f, 0f));

    [Header("Movement & Rotation")]
    [field: SerializeField] public float RotationSpeed { get; private set; } = 15f;
    [field: SerializeField] public float AirControl { get; private set; } = 8f;
    [field: SerializeField] public Transform MainCamera { get; private set; }

    [Header("Responsive Movement")]
    [field: SerializeField] public float TAttack { get; private set; } = 0.1f;
    [field: SerializeField] public float TRelease { get; private set; } = 0.15f;
    // Hệ số riêng cho air control — RoR style: điều khiển không trung linh hoạt hơn đất
    [field: SerializeField] public float AirTAttack { get; private set; } = 0.18f;
    [field: SerializeField] public float AirTRelease { get; private set; } = 0.28f;

    [Header("References")]
    [SerializeField] private PlayerSkillManager skillManager;
    public SO_PlayerConfiguration PlayerConfig;

    [Header("Hit Reaction")]
    [field: SerializeField] public float DashCancelStartTime { get; private set; } = 0.15f;

    #endregion

    #region COMPONENTS

    private CharacterController _charController;

    #endregion

    #region SERVICES

    private IPhysicsHandler _physicsHandler;
    private IRotationHandler _rotationHandler;
    private IAnimationHandler _animationHandler;
    private IInputHandler _inputHandler;
    private IMovementHandler _groundMovementHandler;
    private IMovementHandler _airMovementHandler;

    #endregion

    #region STATE MACHINE

    private PlayerStateFactory _states;
    private PlayerBaseState _currentState;

    private StateRequestType _pendingRequest = StateRequestType.None;
    private GameObject _pendingRequestSource;

    #endregion

    #region RUNTIME STATE

    private Vector3 _velocity;
    private float _jumpVelocity;
    private float _airFallSpeed;
    private Vector2 _inputVector;
    private Vector3 _appliedMovement;

    private float _gravity;
    private float _initialJumpVelocity;

    private float _coyoteCounter;
    private float _jumpBufferCounter;
    private float _dashCooldownTimer;

    private int _groundedFrameCount;
    private int _airborneFrameCount;
    private int _jumpCount;
    private const int GROUNDED_STABLE_FRAMES = 6; // ~0.1s @ 60fps
    private const float AIRBORNE_VELOCITY_THRESHOLD = -3f; // Only fall if velocity < -3

    private bool _isDashing;
    private bool _isAttacking;
    private bool _rotationLocked;

    private float _hitReactionIFrameTimer;

    private Combat.Parry.ParryMovementType _pendingParryMovement;

    // Mục tiêu + cờ nối đòn cho lần vào PlayerLungeState tiếp theo (giống pattern ParryMovement ở trên)
    private Transform _pendingLungeTarget;
    private bool _pendingLungeChainToAttack;

    // Temp rotation lock (parry snap)
    private float _tempRotationLockTimer = 0f;
    private Quaternion _lockedRotation;

    #endregion

    #region INPUT

    public PlayerInputs _playerInputs;

    #endregion

    #region VELOCITY PROVIDERS

    private RootMotionVelocityProvider _rootMotionProvider;
    private LungeVelocityProvider _lungeProvider;
    private readonly List<IVelocityProvider> _velocityProviders = new List<IVelocityProvider>();

    /// <summary>Provider lao về mục tiêu — PlayerLungeState điều khiển qua đây.</summary>
    public LungeVelocityProvider LungeProvider => _lungeProvider;

    public void RegisterVelocityProvider(IVelocityProvider provider)
    {
        if (provider == null) return;
        if (!_velocityProviders.Contains(provider))
            _velocityProviders.Add(provider);
    }

    public void UnregisterVelocityProvider(IVelocityProvider provider)
    {
        if (provider == null) return;
        _velocityProviders.Remove(provider);
    }

    #endregion

    #region PROPERTIES

    public CharacterController CharController => _charController;

    public Vector3 Velocity
    {
        get => new Vector3(_velocity.x, _jumpVelocity, _velocity.z);
        set
        {
            _velocity.x = value.x;
            _velocity.z = value.z;
            _jumpVelocity = value.y;
        }
    }

    public float JumpVelocity
    {
        get => _jumpVelocity;
        set => _jumpVelocity = value;
    }

    public Vector2 InputVector => _inputVector;

    public Vector3 AppliedMovement
    {
        get => _appliedMovement;
        set => _appliedMovement = value;
    }

    public float Gravity => _gravity;
    public float InitialJumpVelocity => _initialJumpVelocity;

    public IPhysicsHandler PhysicsHandler => _physicsHandler;
    public IRotationHandler RotationHandler => _rotationHandler;
    public IAnimationHandler AnimationHandler => _animationHandler;
    public IInputHandler InputHandler => _inputHandler;
    public IMovementHandler GroundMovementHandler => _groundMovementHandler;
    public IMovementHandler AirMovementHandler => _airMovementHandler;

    public float CoyoteCounter
    {
        get => _coyoteCounter;
        set => _coyoteCounter = Mathf.Max(0f, value);
    }

    public float JumpBufferCounter
    {
        get => _jumpBufferCounter;
        set => _jumpBufferCounter = Mathf.Max(0f, value);
    }

    public PlayerStateFactory States { get => _states; set => _states = value; }
    public PlayerBaseState CurrentState { get => _currentState; set => _currentState = value; }
    public bool IsAttacking => _isAttacking;

    public bool IsGroundedRaw => _charController.isGrounded;
    public bool IsGroundedStable => _groundedFrameCount >= GROUNDED_STABLE_FRAMES;
    public bool IsAirborneStable => _airborneFrameCount >= GROUNDED_STABLE_FRAMES && JumpVelocity < AIRBORNE_VELOCITY_THRESHOLD;

    /// <summary>Tốc độ rơi đỉnh kể từ lần rời đất gần nhất (dùng cho land anim).</summary>
    public float AirFallSpeed => _airFallSpeed;

    /// <summary>True khi vừa transition từ Airborne → Grounded (đặt bởi Airborne, consume bởi Grounded).</summary>
    public bool CameFromAir { get; set; }

    /// <summary>Thời gian (giây) đã ở trên không trước khi chạm đất — dùng phân biệt rơi thật vs micro-bounce.</summary>
    public float LastAirborneDuration { get; set; }

    public int JumpCount => _jumpCount;
    public bool CanDoubleJump => _jumpCount > 0 && _jumpCount < MaxJumps;

    public void RegisterJump()
    {
        _jumpCount++;
        _airFallSpeed = 0f;
    }
    public void ResetJumps()
    {
        _jumpCount = 0;
        _airFallSpeed = 0f;
    }

    public float HitReactionIFrameTimer => _hitReactionIFrameTimer;

    public bool IsInParryMovement => CurrentState is PlayerParryMovementState;

    /// <summary>
    /// DeltaTime theo "thời gian player" — được bù tốc độ trong perfect dodge slow-mo
    /// (player chạy nhanh hơn world đang bị kéo chậm).
    /// </summary>
    public float PlayerDeltaTime => PerfectDodgeSystem.PlayerDeltaTime;

    /// <summary>
    /// Đang trong dash (ground hoặc air) — dash là CHILD state nên phải duyệt cả chuỗi.
    /// </summary>
    public bool IsDashing
    {
        get
        {
            PlayerBaseState s = CurrentState;
            while (s != null)
            {
                if (s is PlayerDashState || s is PlayerAirDashState) return true;
                s = s.ChildState;
            }
            return false;
        }
    }

    #endregion

    #region ANIMATION HASHES

    public readonly int ID_Idle = Animator.StringToHash("HumanM@Idle01");
    public readonly int Anim_Run_F = Animator.StringToHash("HumanM@Run01_Forward");
    public readonly int Anim_Run_B = Animator.StringToHash("HumanM@Run01_Backward");
    public readonly int Anim_Run_L = Animator.StringToHash("HumanM@Run01_Left");
    public readonly int Anim_Run_R = Animator.StringToHash("HumanM@Run01_Right");
    public readonly int Anim_Run_FL = Animator.StringToHash("HumanM@Run01_ForwardLeft");
    public readonly int Anim_Run_FR = Animator.StringToHash("HumanM@Run01_ForwardRight");
    public readonly int Anim_Run_BL = Animator.StringToHash("HumanM@Run01_BackwardLeft");
    public readonly int Anim_Run_BR = Animator.StringToHash("HumanM@Run01_BackwardRight");

    /// <summary>Tốc độ rơi tối thiểu (m/s) để phát land animation.</summary>
    [field: SerializeField] public float LandAnimImpactThreshold { get; private set; } = 4f;
    public readonly int Anim_Dash = Animator.StringToHash("HumanM@Dash01");
    /// <summary>State "Lunge" khai báo riêng trên Animator (MainCharacter 1.controller) — dùng bởi PlayerLungeState.</summary>
    public readonly int Anim_Lunge = Animator.StringToHash("Lunge");
    public readonly int Anim_DashBack = Animator.StringToHash("DashBack");
    public readonly int HitReactionAnimName = Animator.StringToHash("KnockBack");
    public readonly int Anim_Parry = Animator.StringToHash("HumanM@Parry01");

    // Animator layers
    public const int Layer_Base = 0;
    public const int Layer_Attack = 0;
    public const int Layer_Parry = 2;

    private readonly Dictionary<Combat.Parry.ParryMovementType, int> _parryMovementHashes
     = new Dictionary<Combat.Parry.ParryMovementType, int>
 {
    { Combat.Parry.ParryMovementType.None,      Animator.StringToHash("HumanM@Parry01") },
    { Combat.Parry.ParryMovementType.Forward,   Animator.StringToHash("HumanM@Parry_Jump_F") },
    { Combat.Parry.ParryMovementType.Backward,  Animator.StringToHash("HumanM@Parry_Backflip") },
    { Combat.Parry.ParryMovementType.Left,      Animator.StringToHash("HumanM@Parry_Jump_L") },
    { Combat.Parry.ParryMovementType.Right,     Animator.StringToHash("HumanM@Parry_Jump_R") },
 };

    public int GetParryMovementHash(Combat.Parry.ParryMovementType type)
    {
        if (_parryMovementHashes.TryGetValue(type, out int h))
            return h;

        Debug.LogWarning($"[PlayerController] ParryMovement '{type}' không có hash — fallback Backward");
        return _parryMovementHashes[Combat.Parry.ParryMovementType.Backward];
    }
    #endregion

    #region DETECTION

    [SerializeField] private CombatDetection combatDetection;
    public CombatDetection CombatDetection => combatDetection;

    #endregion

    #region EVENTS

    public event Action<AttackType> OnPlayerSkillCast;
    public void RaiseSkillCast(AttackType skillType) => OnPlayerSkillCast?.Invoke(skillType);
    public int GetGroundedFrameCount() => _groundedFrameCount;
    public int GetAirborneFrameCount() => _airborneFrameCount;

    protected override void OnEnable()
    {
        base.OnEnable();
        if (skillManager != null)
        {
            skillManager.OnAttackRequested += HandleAttackRequest;
            skillManager.OnDashCancelRequested += HandleDashCancelRequest;
            skillManager.OnJumpCancelRequested += HandleJumpCancelRequest;
        }
    }

    protected override void OnDisable()
    {
        if (skillManager != null)
        {
            skillManager.OnAttackRequested -= HandleAttackRequest;
            skillManager.OnDashCancelRequested -= HandleDashCancelRequest;
            skillManager.OnJumpCancelRequested -= HandleJumpCancelRequest;
        }
        base.OnDisable();
    }

    private void HandleAttackRequest() => RequestState(StateRequestType.Attack);
    private void HandleDashCancelRequest() => RequestState(StateRequestType.Dash);
    private void HandleJumpCancelRequest() => RequestState(StateRequestType.Jump);

    #endregion

    #region UNITY LIFECYCLE

    private void OnAnimatorMove()
    {
        if (Animator == null) return;
        if (!ShouldApplyRootMotion()) return;

        var attackData = skillManager?.CurrentAttackData;
        if (attackData == null) return;

        Vector3 worldDelta = Animator.deltaPosition * attackData.rootMotionMultiplier;
        worldDelta.y = 0f;

        _rootMotionProvider?.FeedDelta(worldDelta);
    }

    protected override void Awake()
    {
        base.Awake();

        InitializeComponents();
        InitializeReferences();
        ComputePhysicsConstants();
        InitializeServices();

        States = new PlayerStateFactory(this);
    }

    private void Start()
    {
        _rotationLocked = false;
        _isAttacking = false;
        _isDashing = false;

        CurrentState = States.Grounded();
        CurrentState.EnterState();

        Debug.Log($"[Start] rotationLocked={_rotationLocked}, attacking={_isAttacking}");
    }

    private bool ShouldApplyRootMotion()
    {
        if (CurrentState == null) return false;

        if (CurrentState is PlayerAttackState)
        {
            var attackData = skillManager?.CurrentAttackData;
            if (attackData == null) return false;
            return attackData.useRootMotion;
        }

        return false;
    }

    private void Update()
    {
        if (CurrentState == null) return;

        ReadInput();
        UpdateTimers();
        UpdateFrameCounters();

        CurrentState.UpdateStates();

        UpdateTempRotationLock();

        ProcessStateRequests();

        ApplyGravity();
        ApplyMovement();
    }

    #endregion

    #region ABSTRACT IMPLEMENTATIONS (CharacterActor)

    public override bool IsPlayer => true;

    public override Vector3 GetLookDirection()
    {
        if (_inputHandler == null)
            return Model != null ? Model.forward : transform.forward;

        Vector3 dir = _inputHandler.GetMovementDirection(_inputVector);
        if (dir == Vector3.zero)
            return Model != null ? Model.forward : transform.forward;
        return dir;
    }

    public override Transform GetAttackTarget() => null;

    protected override ComboEngineBase CreateComboEngine()
        => new PlayerComboEngine(this, Animator);

    protected override float GetDamageMultiplier(AttackType type) => 100f;

    protected override bool CanTakeDamage()
    {
        if (IsDashing) return false;
        if (CurrentState is PlayerParryMovementState) return false;
        if (CurrentState is PlayerParryState) return false;
        return true;
    }

    public override void TakeDMG(int damage, bool isCRIT)
    {
        if (!CanTakeDamage())
        {
            // Né hoàn hảo: đòn đánh chạm trúng đúng lúc dash → slow-mo + tàn ảnh
            if (IsDashing)
                PerfectDodgeSystem.NotifyPerfectDodge(Model != null ? Model : transform);
            return;
        }

        base.TakeDMG(damage, isCRIT);
        DMGPopUpGenerator.Instance?.Create(transform.position + Vector3.up * 1.5f, damage, isCRIT, false);

        RequestState(StateRequestType.Hit);
        _hitReactionIFrameTimer = HitReactionIFrameDuration;

        ScreenShakeManager.Instance?.TriggerShake(isCRIT ? 0.5f : 0.3f);
        HitStopSystem.Instance?.Trigger(0.05f, 0.1f);
    }

    #endregion

    #region PARRY MOVEMENT API

    public void RequestParryMovement(Combat.Parry.ParryMovementType type)
    {
        _pendingParryMovement = type;

        _pendingRequest = StateRequestType.ParryMovement;
        _pendingRequestSource = null;
    }

    public Combat.Parry.ParryMovementType ConsumePendingParryMovement()
    {
        var m = _pendingParryMovement;
        _pendingParryMovement = Combat.Parry.ParryMovementType.None;
        return m;
    }

    #endregion

    #region LUNGE API

    /// <summary>
    /// Yêu cầu vào PlayerLungeState. <paramref name="target"/> null → state tự tìm
    /// mục tiêu gần nhất bằng CombatDetection, không có mục tiêu thì lao về phía trước.
    /// <paramref name="chainToAttack"/> true → lao tới StopRange xong tự nối Attack.
    /// </summary>
    public void RequestLunge(Transform target = null, bool chainToAttack = false)
    {
        _pendingLungeTarget = target;
        _pendingLungeChainToAttack = chainToAttack;
        RequestState(StateRequestType.Lunge);
    }

    public (Transform target, bool chainToAttack) ConsumePendingLungeTarget()
    {
        var result = (_pendingLungeTarget, _pendingLungeChainToAttack);
        _pendingLungeTarget = null;
        _pendingLungeChainToAttack = false;
        return result;
    }

    /// <summary>Lunge là CHILD state (của Grounded) nên phải duyệt cả chuỗi như IsDashing.</summary>
    public PlayerLungeState GetLungeState()
    {
        PlayerBaseState s = CurrentState;
        while (s != null)
        {
            if (s is PlayerLungeState lungeState) return lungeState;
            s = s.ChildState;
        }
        return null;
    }

    public bool IsLunging => GetLungeState() != null;

    /// <summary>Mục tiêu đang lao về phía (null nếu không đang lunge hoặc đang lao về điểm cố định).</summary>
    public Transform LungeTarget => GetLungeState()?.Target;

    #endregion

    #region STATE REQUEST API

    public void RequestState(StateRequestType type, GameObject source = null)
    {
        if ((int)type >= (int)_pendingRequest)
        {
            _pendingRequest = type;
            _pendingRequestSource = source;
        }
    }

    private void ProcessStateRequests()
    {
        if (_pendingRequest != StateRequestType.None)
        {
            var request = _pendingRequest;
            var source = _pendingRequestSource;
            _pendingRequest = StateRequestType.None;
            _pendingRequestSource = null;

            switch (request)
            {
                case StateRequestType.Dead:
                    if (!(CurrentState is PlayerDeadState))
                        ForceSwitchState(States.Dead());
                    return;

                case StateRequestType.Hit:
                    HandleHitRequest(source);
                    return;

                case StateRequestType.Parry:
                    HandleParryRequest();
                    return;

                case StateRequestType.Attack:
                    HandleAttackStateRequest();
                    return;

                case StateRequestType.Dash:
                    HandleDashStateRequest();
                    return;

                case StateRequestType.Lunge:
                    HandleLungeStateRequest();
                    return;

                case StateRequestType.Jump:
                    HandleJumpStateRequest();
                    return;

                case StateRequestType.ParryMovement:
                    HandleParryMovementRequest();
                    return;
            }
        }

        HandleImplicitTransitions();
    }

    private void HandleImplicitTransitions()
    {
        if (CurrentState is IImplicitTransitionable transitionable && transitionable.IsFinished)
        {
            SwitchState(ResolveGroundState());
            return;
        }
    }

    private void HandleHitRequest(GameObject attacker)
    {
        var category = CurrentState?.Category ?? StateCategory.Locomotion;
        if (category == StateCategory.Override) return;

        if (CurrentState is PlayerDashState) return;
        if (CurrentState is PlayerParryMovementState) return;
        if (CurrentState is PlayerAirDashState) return;

        // 🔥 Chỉ block khi parry window CÒN MỞ (đang thực sự parry)
        if (CurrentState is PlayerParryState parryState)
        {
            var pc = ParryController;
            bool windowStillOpen = pc != null
                && pc.CurrentState == Combat.Parry.ParryState.WindowOpen
                && pc.CurrentWindowFrames > 0;

            if (windowStillOpen) return;   // đang parry → không cho hit chen
                                           // ngược lại: parry đã hụt → cho hit vào
        }

        ForceSwitchState(States.Hit());
    }
    private void HandleParryRequest()
    {
        if (CurrentState is PlayerParryState) return;

        skillManager?.ForceCancelCombo(false);

        Vector3 v = Velocity;
        SetVelocity(v.x * 0.3f, v.y, v.z * 0.3f);

        ForceSwitchState(States.Parry());
    }

    private void HandleAttackStateRequest()
    {
        var category = CurrentState?.Category ?? StateCategory.Locomotion;

        if (category == StateCategory.Combat) return;
        if (category == StateCategory.Override) return;

        // 🔥 Lunge trước đòn: địch trong LungeRange nhưng chưa đủ gần để đánh trúng
        // → vào PlayerLungeState lao tới StopRange trước, tới nơi tự nối Attack.
        // Đòn đã được PlayerSkillManager ghi vào _pendingComboType nên nối đòn vẫn đúng chiêu.
        if (TryStartLungeBeforeAttack()) return;

        SwitchState(States.Attack());
    }

    /// <summary>
    /// Thử mở màn đòn đánh bằng một cú lunge. Trả true nếu đã vào lunge
    /// (hoặc đang lunge và đã ghi cờ nối đòn) — trường hợp đó KHÔNG được switch Attack ngay.
    /// </summary>
    private bool TryStartLungeBeforeAttack()
    {
        if (!LungeBeforeAttack) return false;

        // 🔥 Từng đòn tự quyết: AttackData.useLungeBeforeAttack tắt → không lunge mở màn
        // cho đòn này, đánh ngay tại chỗ (kể cả đang lunge thủ công cũng không nối đòn sau lunge).
        // PendingAttackData null (chưa gán chuỗi combo) → giữ hành vi cũ, cho lunge như trước.
        AttackData pendingAttack = skillManager?.PendingAttackData;
        if (pendingAttack != null && !pendingAttack.useLungeBeforeAttack) return false;

        // Lunge được cả khi đứng đất (Grounded) lẫn trên không (Airborne) —
        // địch trên không trung hay thấp hơn đều lao tới được theo khoảng cách 3D
        if (CurrentState is not PlayerGroundedState && CurrentState is not PlayerAirborneState) return false;

        // Đang lunge mà người chơi bấm đánh tiếp → lunge xong tự nối đòn
        if (GetLungeState() is PlayerLungeState lunging)
        {
            lunging.ChainToAttack = true;
            return true;
        }

        if (CombatDetection == null) return false;

        Vector3 facing = Model != null ? Model.forward : transform.forward;
        GameObject targetGO = CombatDetection.GetNearestTarget(transform.position, facing, gameObject);
        if (targetGO == null) return false;

        float distance = Vector3.Distance(transform.position, targetGO.transform.position);

        // Đã trong tầm đánh (<= StopRange) hoặc ngoài tầm lao (> LungeRange) → đánh như cũ
        if (distance <= StopRange || distance > LungeRange) return false;

        _pendingLungeTarget = targetGO.transform;
        _pendingLungeChainToAttack = true;
        CurrentState.SetChildState(States.Lunge());
        return true;
    }

    private void HandleLungeStateRequest()
    {
        var category = CurrentState?.Category ?? StateCategory.Locomotion;
        if (category == StateCategory.Override) return;
        if (category == StateCategory.Combat) return;
        if (IsLunging) return;

        if (CurrentState is PlayerGroundedState || CurrentState is PlayerAirborneState)
        {
            CurrentState.SetChildState(States.Lunge());
            return;
        }

        Debug.LogWarning($"[PlayerController] HandleLungeStateRequest: lunge chỉ hỗ trợ khi đang Grounded/Airborne (hiện tại: {CurrentState?.GetType().Name})");
    }

    private void HandleDashStateRequest()
    {
        if (!TryDash) return;
        if (IsLunging) return; // đang lunge thì dash không được thay child giữa chừng

        var category = CurrentState?.Category ?? StateCategory.Locomotion;
        if (category == StateCategory.Override) return;

        if (CurrentState is PlayerGroundedState groundedState)
        {
            groundedState.SetChildState(States.Dash());
            return;
        }

        if (CurrentState is PlayerAirborneState airborneState)
        {
            airborneState.SetChildState(States.AirDash());
            return;
        }

        if (category == StateCategory.Combat)
        {
            // Dash cancel từ combat: trên không → AirDash, dưới đất → Grounded + Dash
            if (!_charController.isGrounded)
            {
                var airState = States.Airborne();
                ForceSwitchState(airState);
                airState.SetChildState(States.AirDash());
            }
            else
            {
                ForceSwitchState(States.Grounded());
                if (CurrentState is PlayerGroundedState gState)
                {
                    gState.SetChildState(States.Dash());
                }
            }
            return;
        }

        Debug.LogWarning($"[PlayerController] HandleDashStateRequest fallback từ {CurrentState?.GetType().Name}");
        SwitchState(States.Grounded());
    }

    private void HandleJumpStateRequest()
    {
        if (!TryJump) return;

        var category = CurrentState?.Category ?? StateCategory.Locomotion;
        if (category == StateCategory.Override) return;
        if (category == StateCategory.Combat) return;

        SwitchState(States.Airborne());
    }

    private void HandleParryMovementRequest()
    {
        if (CurrentState is PlayerDeadState) return;
        if (CurrentState is PlayerHitState) return;

        skillManager?.ForceCancelCombo(false);
        _playerInputs?.ClearBuffer();

        ForceSwitchState(States.ParryMovement());
    }

    private void SwitchState(PlayerBaseState newState)
    {
        if (newState == null) return;
        if (CurrentState != null && CurrentState.GetType() == newState.GetType()) return;

        CurrentState?.ForceExit();
        CurrentState = newState;

        _rotationLocked = false;

        CurrentState.EnterState();
    }

    private void ForceSwitchState(PlayerBaseState newState)
    {
        if (newState == null) return;

        CurrentState?.ForceExit();
        CurrentState = newState;

        _rotationLocked = false;

        CurrentState.EnterState();
    }

    #endregion

    #region INITIALIZATION

    private void InitializeComponents()
    {
        _charController = GetComponent<CharacterController>();

        if (skillManager == null)
            skillManager = GetComponent<PlayerSkillManager>();
    }

    private void InitializeReferences()
    {
        if (MainCamera == null && Camera.main != null)
            MainCamera = Camera.main.transform;

        if (Animator == null)
            animator = GetComponentInChildren<Animator>();
    }

    public void SwitchStateExternal(PlayerBaseState newState)
    {
        SwitchState(newState);
    }

    private void InitializeServices()
    {
        _rootMotionProvider = new RootMotionVelocityProvider();
        RegisterVelocityProvider(_rootMotionProvider);

        _lungeProvider = new LungeVelocityProvider();
        RegisterVelocityProvider(_lungeProvider);

        _physicsHandler = new GravityHandler(_gravity, GravityScaling, FallClamp);
        _rotationHandler = new ModelRotationHandler();

        _animationHandler = new MovementAnimationHandler(
            Animator, ID_Idle,
            Anim_Run_F, Anim_Run_B, Anim_Run_L, Anim_Run_R,
            Anim_Run_FL, Anim_Run_FR, Anim_Run_BL, Anim_Run_BR);

        _inputHandler = new CameraRelativeInputHandler(MainCamera, _playerInputs);

        _groundMovementHandler = new ResponsiveMovementHandler(RunMaxSpeed, TAttack, TRelease);
        _airMovementHandler = new ResponsiveMovementHandler(RunMaxSpeed, AirTAttack, AirTRelease);
    }

    private void ComputePhysicsConstants()
    {
        _gravity = -(2f * JumpHeight) / Mathf.Pow(TimeToJumpApex, 2f);
        _initialJumpVelocity = Mathf.Abs(_gravity) * TimeToJumpApex;
    }

    #endregion

    #region UPDATE FLOW

    private void ReadInput()
    {
        if (_inputHandler != null)
            _inputVector = _inputHandler.ReadMovementInput();
    }

    private void UpdateTimers()
    {
        if (_playerInputs != null && _playerInputs.JumpHeld)
            _jumpBufferCounter = JumpBufferTime;
        else
            _jumpBufferCounter = Mathf.Max(0f, _jumpBufferCounter - PlayerDeltaTime);

        if (_charController.isGrounded)
            _coyoteCounter = CoyoteTime;
        else
            _coyoteCounter = Mathf.Max(0f, _coyoteCounter - PlayerDeltaTime);

        if (_dashCooldownTimer > 0f)
            _dashCooldownTimer -= PlayerDeltaTime;

        if (_hitReactionIFrameTimer > 0f)
            _hitReactionIFrameTimer -= PlayerDeltaTime;
    }

    private void UpdateFrameCounters()
    {
        if (_charController.isGrounded)
        {
            _groundedFrameCount++;
            _airborneFrameCount = 0;
        }
        else
        {
            _airborneFrameCount++;
            _groundedFrameCount = 0;
        }
    }

    #endregion

    #region GROUND STATE RESOLUTION

    public PlayerBaseState ResolveGroundState()
    {
        if (_charController.isGrounded)
        {
            if (_jumpVelocity < 3f)
                return States.Grounded();
            if (_jumpVelocity < 5f && IsGroundedStable)
                return States.Grounded();
        }

        if (IsGroundedStable)
            return States.Grounded();

        if (_groundedFrameCount > 0 && _jumpVelocity < 1f)
            return States.Grounded();

        return States.Airborne();
    }

    #endregion

    #region MOVEMENT

    private void ApplyGravity()
    {
        if (HasExclusiveProviderActive())
        {
            _jumpVelocity = 0f;
            return;
        }

        if (_charController.isGrounded && _jumpVelocity < 0f && !_isDashing)
        {
            _jumpVelocity = -2f;
        }
        else
        {
            // RoR style: đang bay lên (velocity > 0) → gravity nhẹ/floaty; đang rơi → gravity mạnh/gọn
            float gScale = _jumpVelocity > 0f
                ? GravityScaling * RiseGravityMultiplier
                : GravityScaling * FallGravityMultiplier;
            _jumpVelocity += _gravity * gScale * PlayerDeltaTime;
            _jumpVelocity = Mathf.Max(_jumpVelocity, FallClamp);

            // Track tốc độ rơi đỉnh — CHỈ khi thực sự airborne (isGrounded=false).
            // Trên đất (dash/attack) jumpVelocity âm là bình thường, không phải fall.
            if (_jumpVelocity < 0f && !_charController.isGrounded)
                _airFallSpeed = Mathf.Max(_airFallSpeed, -_jumpVelocity);
        }
    }

    private void ApplyMovement()
    {
        // 1. Exclusive provider
        for (int i = 0; i < _velocityProviders.Count; i++)
        {
            var p = _velocityProviders[i];
            if (p == null || !p.IsActive) continue;

            if (p is IExclusiveVelocityProvider)
            {
                _charController.Move(p.GetVelocityModifier() * Time.deltaTime);
                return;
            }
        }

        // 2. Non-exclusive — Priority cao nhất
        IVelocityProvider best = null;
        int bestPriority = int.MinValue;
        for (int i = 0; i < _velocityProviders.Count; i++)
        {
            var p = _velocityProviders[i];
            if (p == null || !p.IsActive) continue;
            if (p.Priority > bestPriority) { best = p; bestPriority = p.Priority; }
        }

        if (best != null)
        {
            Vector3 providerVelocity = best.GetVelocityModifier();
            // Step window (IStepAuthorityProvider) là scripted dash — khi đang
            // phát sinh displacement thì BỎ QUA gravity hoàn toàn trên trục Y.
            // Trên đất vẫn cộng lực ép -2 để CharacterController giữ grounded;
            // trên không đồng bộ _jumpVelocity theo step để hết window không
            // bị "rơi đột ngột". Provider khác (parry jump, lunge...) cộng dồn
            // Y như cũ.
            bool stepActive = best is IStepAuthorityProvider &&
                              providerVelocity.sqrMagnitude > 0.0001f;
            float yMotion;
            if (stepActive)
            {
                yMotion = providerVelocity.y + (_charController.isGrounded ? -2f : 0f);
                if (!_charController.isGrounded)
                    _jumpVelocity = providerVelocity.y;
            }
            else
            {
                yMotion = providerVelocity.y + _jumpVelocity;
            }
            Vector3 providerMotion = new Vector3(providerVelocity.x, yMotion, providerVelocity.z);
            _charController.Move(providerMotion * Time.deltaTime);
            return;
        }

        // 3. Fallback — dùng PlayerDeltaTime (đã bù slow-mo) để player giữ lợi thế
        Vector3 motion = new Vector3(_velocity.x, _jumpVelocity, _velocity.z);
        _charController.Move(motion * PlayerDeltaTime);
    }

    private bool HasExclusiveProviderActive()
    {
        for (int i = 0; i < _velocityProviders.Count; i++)
        {
            var p = _velocityProviders[i];
            if (p != null && p.IsActive && p is IExclusiveVelocityProvider)
                return true;
        }
        return false;
    }

    #endregion

    #region ROTATION

    public void RotateModel(Vector3 direction)
    {
        if (Model == null || _rotationLocked) return;
        if (direction.sqrMagnitude < 0.001f) return;

        Model.rotation = Quaternion.LookRotation(direction.normalized);
    }

    public void RotateTowardDirection(Transform model, Vector3 direction, float rotationSpeed)
    {
        if (model == null) return;
        if (direction.sqrMagnitude < 0.01f) return;

        Quaternion targetRotation = Quaternion.LookRotation(direction);
        float t = rotationSpeed * PlayerDeltaTime;
        model.rotation = Quaternion.Slerp(model.rotation, targetRotation, t);
    }

    public void HandleRotation()
    {
        if (_rotationLocked) return;
        if (_inputVector.sqrMagnitude <= 0.01f) return;

        Vector3 moveDirection = GetLookDirection();
        _rotationHandler?.RotateTowardDirection(Model, moveDirection, RotationSpeed);
    }

    public void LockRotationForDuration(float duration)
    {
        if (duration <= 0f) return;
        _tempRotationLockTimer = duration;
        _rotationLocked = true;
        if (Model != null) _lockedRotation = Model.rotation;
    }

    private void UpdateTempRotationLock()
    {
        if (_tempRotationLockTimer <= 0f) return;

        _tempRotationLockTimer -= PlayerDeltaTime;

        if (Model != null)
            Model.rotation = _lockedRotation;

        if (_tempRotationLockTimer <= 0f)
            _rotationLocked = false;
    }

    #endregion

    #region INPUT ACTIONS

    public bool TryNormalAttack =>
        !IsAttacking &&
        _playerInputs != null &&
        _playerInputs.HasCommand(BufferedAction.NormalAttack);

    public bool TryDash =>
        _dashCooldownTimer <= 0f &&
        _playerInputs != null &&
        _playerInputs.HasCommand(BufferedAction.Dash);

    public bool TryJump =>
        _playerInputs != null &&
        _playerInputs.HasCommand(BufferedAction.Jump);

    #endregion

    #region ANIMATION

    public int GetMovementAnimation()
    {
        return _animationHandler != null
            ? _animationHandler.GetMovementAnimation(_inputVector, IsAttacking)
            : 0;
    }

    public void PlayAnimation(int animHash, float transition = 0.1f)
        => _animationHandler?.PlayAnimation(animHash, transition);

    #endregion

    #region COMBAT LOCKS

    public void SetAttackLock(bool value) => _isAttacking = value;
    public void SetRotationLock(bool value) => _rotationLocked = value;
    public void ResetDashCooldown() => _dashCooldownTimer = DashCooldown;

    #endregion

    #region UTILITIES

    public Vector3 GetHorizontalDashDirection()
    {
        Vector3 forwardDir;

        if (_inputVector.sqrMagnitude > 0.01f && MainCamera != null)
        {
            Vector3 cameraForward = MainCamera.forward;
            Vector3 cameraRight = MainCamera.right;

            cameraForward.y = 0f;
            cameraRight.y = 0f;
            cameraForward.Normalize();
            cameraRight.Normalize();

            forwardDir = cameraForward * _inputVector.y + cameraRight * _inputVector.x;
        }
        else
        {
            forwardDir = MainCamera != null ? -MainCamera.forward : -transform.forward;
            forwardDir.y = 0f;
        }

        return forwardDir.normalized;
    }

    public void SetVelocity(float x, float y, float z)
    {
        _velocity.x = x;
        _velocity.z = z;
        _jumpVelocity = y;
    }

    #endregion

    #region LUNGE GIZMOS

#if UNITY_EDITOR
    // Chọn Player trong Hierarchy là thấy: cầu LungeRange quanh player (cyan),
    // cầu StopRange quanh mục tiêu (cam), đường lao 3D + điểm dừng (xanh lá).
    // Chạy cả Edit mode (tìm mục tiêu bằng CombatDetection) lẫn Play mode (mục tiêu đang lunge).
    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(0.2f, 0.8f, 1f, 0.35f);
        Gizmos.DrawWireSphere(transform.position, LungeRange);

        PlayerLungeState lunging = GetLungeState();
        Transform target = lunging != null ? lunging.Target : null;

        if (target == null && CombatDetection != null)
        {
            Vector3 facing = Model != null ? Model.forward : transform.forward;
            GameObject targetGO = CombatDetection.GetNearestTarget(transform.position, facing, gameObject);
            target = targetGO != null ? targetGO.transform : null;
        }

        Vector3 labelPos = transform.position + Vector3.up * 2.4f;

        if (target != null)
        {
            // Hướng lao 3D: địch trên không thì điểm dừng cũng trên không ngang độ cao với địch
            Vector3 toTarget = target.position - transform.position;
            Vector3 dir;
            if (toTarget.sqrMagnitude > 0.001f)
            {
                dir = toTarget.normalized;
            }
            else
            {
                dir = transform.forward;
                dir.y = 0f;
                dir = dir.sqrMagnitude > 0.001f ? dir.normalized : Vector3.forward;
            }

            // Điểm dừng lunge: cách mục tiêu đúng StopRange theo khoảng cách 3D
            Vector3 destination = target.position - dir * StopRange;

            Gizmos.color = new Color(1f, 0.55f, 0.15f, 0.9f);
            Gizmos.DrawWireSphere(target.position, StopRange);

            Gizmos.color = Color.red;
            Gizmos.DrawLine(transform.position, target.position);

            Gizmos.color = Color.green;
            Gizmos.DrawWireSphere(destination, 0.22f);
            Gizmos.DrawLine(destination, target.position);

            UnityEditor.Handles.Label(destination + Vector3.up * 0.9f, "điểm dừng");
        }
        else if (lunging != null)
        {
            // Đang lunge về điểm cố định phía trước (không có mục tiêu)
            Gizmos.color = Color.green;
            Gizmos.DrawWireSphere(lunging.Destination + Vector3.up * 0.5f, 0.22f);
        }

        UnityEditor.Handles.Label(labelPos, $"LungeRange {LungeRange:0.0}m • StopRange {StopRange:0.0}m");
    }
#endif

    #endregion

    #region GUI DEBUG

    private GUIStyle _cachedStyle;

    private void OnGUI()
    {
        if (CurrentState == null) return;

        if (_cachedStyle == null)
        {
            _cachedStyle = new GUIStyle(GUI.skin.box)
            {
                fontSize = 20,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleLeft
            };
            _cachedStyle.normal.textColor = Color.yellow;
        }

        string stateText = GetFormattedStateName(CurrentState);
        string info = $"<b>State:</b> {stateText}\n" +
                      $"<b>ParryMove:</b> {IsInParryMovement} | " +
                      $"<b>PendingReq:</b> {_pendingRequest}";

        GUI.Box(new Rect(10, 10, 500, 60), info, _cachedStyle);
    }

    private string GetFormattedStateName(PlayerBaseState state)
    {
        if (state == null) return "None";
        string name = state.GetType().Name;
        if (state.ChildState != null)
            name += " → " + GetFormattedStateName(state.ChildState);
        return name;
    }

    public float GetAnimatorClipLengthByHash(int hash)
    {
        var controller = Animator?.runtimeAnimatorController;
        if (controller == null) return 0f;
        foreach (var clip in controller.animationClips)
            if (clip != null && Animator.StringToHash(clip.name) == hash)
                return clip.length;
        return 0f;
    }

    #endregion
}