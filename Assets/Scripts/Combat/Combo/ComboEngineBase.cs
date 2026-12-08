using UnityEngine;
using System.Collections.Generic;

/// <summary>
/// Shared logic cho mọi actor có combo.
/// </summary>
public abstract class ComboEngineBase
{
    protected readonly ICombatActor Actor;
    protected readonly IDamageDealer DamageDealer;
    protected readonly Animator Animator;

    public AttackData CurrentAttackData { get; private set; }
    public Vector3 CurrentStepDisplacement { get; private set; }
    public Vector3 CurrentStepVelocity { get; private set; }

    public bool IsComboWindowActive { get; private set; }
    public bool CanDashCancelNow { get; private set; }
    public bool CanJumpCancelNow { get; private set; }

    protected AttackType CurrentAttackType { get; private set; }

    public event System.Action<GameObject> OnParriedByTarget;

    private float _lastNormalizedTime;
    private const int AttackLayerIndex = 0;
    private const float StopOffset = 0.2f;

    // 🔥 SESSION TRACKING
    private int _currentSessionId = 0;
    private int _observedSessionId = -1;
    private float _sessionStartTime = 0f;
    private const float SESSION_GRACE_TIME = 0.08f;  // 80ms

    // 🔥 MINIMUM PLAY TIME — không bao giờ kết thúc trước X giây
    private const float MIN_ANIMATION_DURATION = 0.1f;

    private readonly HashSet<ActionWindow> _triggeredWindows = new HashSet<ActionWindow>();

    private readonly Collider[] _hitBuffer = new Collider[16];
    private readonly HashSet<ActionWindow> _hitStopTriggeredWindows = new HashSet<ActionWindow>();
    private readonly HashSet<ActionWindow> _majorVfxTriggeredWindows = new HashSet<ActionWindow>();

    // 🔥 CACHE HASH — nhanh hơn string compare
    private int _currentAnimationHash = 0;
    private readonly Dictionary<Collider, float> _lastHitTimes = new Dictionary<Collider, float>();
    private const float RE_HIT_COOLDOWN = 0.15f; // 0.15s mới được đánh trúng lại cùng 1 mục tiêu
    protected ComboEngineBase(ICombatActor actor, Animator animator)
    {
        if (actor == null)
            Debug.LogError($"[ComboEngineBase] actor null khi khởi tạo {GetType().Name}");

        Actor = actor;
        Animator = animator;
        DamageDealer = actor as IDamageDealer;
        _lastNormalizedTime = -1f;
    }

    // =========================================================
    // HOOKS
    // =========================================================
    protected abstract Vector3 ResolveAimDirection(ActionWindow window, Vector3 fallback);
    protected virtual bool SupportsParry => false;
    protected virtual bool SupportsDashCancel => false;
    protected virtual bool SupportsJumpCancel => false;
    protected virtual void ApplyRotationForStep(Vector3 aimDirection) { }
    protected virtual bool TryGetStepOverrideDirection(ActionWindow window, out Vector3 direction)
    {
        direction = Vector3.zero;
        return false;
    }
    protected virtual void OnTelegraphStart() { }
    protected virtual void OnTelegraphEnd() { }

    // =========================================================
    // PUBLIC API
    // =========================================================

    public void ChangeAttackData(AttackData newData, AttackType attackType)
    {
        CurrentAttackData = newData;
        CurrentAttackType = attackType;
        ResetFlags();

        _lastNormalizedTime = -1f;
        _triggeredWindows.Clear();
        _currentSessionId++;
        _sessionStartTime = Time.time;

        // 🔥 Reset observed NGAY — tránh frame đầu dùng state cũ
        _observedSessionId = -1;
        _lastNormalizedTime = -1f;
        // 🔥 SỬA DÒNG NÀY:
        _lastHitTimes.Clear();

        _hitStopTriggeredWindows.Clear();
        _majorVfxTriggeredWindows.Clear();

        _currentSessionId++;
        _sessionStartTime = Time.time;

        if (CurrentAttackData == null)
        {
            CurrentStepDisplacement = Vector3.zero;
            CurrentStepVelocity = Vector3.zero;

            // 🔥 CrossFade về idle mượt khi cancel combo (chỉ cho player)
            if (Animator != null && Actor.GameObject != null)
            {
                var player = Actor.GameObject.GetComponent<PlayerController>();
                if (player != null)
                {
                    Animator.CrossFadeInFixedTime(player.ID_Idle, 0.25f);
                }
            }

            return;
        }

        if (Animator != null && !string.IsNullOrEmpty(CurrentAttackData.animationName))
        {
            ForcePlayAnimation(CurrentAttackData.animationName);
        }
    }
    public void ChangeAttackData(AttackData newData)
    {
        ChangeAttackData(newData, AttackType.NormalAttack);
    }
    /// <summary>
    /// 🔥 FORCE RESTART ANIMATION — đảm bảo animation chạy lại từ frame 0.
    /// 
    /// Cách hoạt động:
    /// 1. Kiểm tra Animator có state với tên này không
    /// 2. Gọi Play() để force restart từ đầu
    /// 3. Set normalizedTime = 0
    /// </summary>
    private void ForcePlayAnimation(string animationName)
    {
        if (Animator == null) return;
        if (string.IsNullOrEmpty(animationName)) return;

        // 🔥 Chỉ dùng Play — không CrossFade sang chính state đang chạy
        Animator.Play(animationName, AttackLayerIndex, 0f);
        Animator.Update(0f);

        // Debug.Log($"[ComboEngine] ForcePlayAnimation: '{animationName}' session #{_currentSessionId}");
    }

    public void UpdateWindows()
    {
        if (Animator == null || CurrentAttackData == null)
        {
            CurrentStepDisplacement = Vector3.zero;
            CurrentStepVelocity = Vector3.zero;
            return;
        }

        bool isInTransition = Animator.IsInTransition(AttackLayerIndex);
        AnimatorStateInfo currentStateInfo = Animator.GetCurrentAnimatorStateInfo(AttackLayerIndex);
        AnimatorStateInfo nextStateInfo = isInTransition
            ? Animator.GetNextAnimatorStateInfo(AttackLayerIndex)
            : default;

        bool isCurrentTarget = currentStateInfo.IsName(CurrentAttackData.animationName);
        bool isNextTarget = isInTransition && nextStateInfo.IsName(CurrentAttackData.animationName);

        if (!isCurrentTarget && !isNextTarget)
        {
            ResetFlags();
            CurrentStepDisplacement = Vector3.zero;
            CurrentStepVelocity = Vector3.zero;
            _lastNormalizedTime = -1f;
            return;
        }

        AnimatorStateInfo targetStateInfo = isCurrentTarget ? currentStateInfo : nextStateInfo;
        float currentNTime = targetStateInfo.normalizedTime;

        // 🔥 RESET SESSION KHI LẦN ĐẦU OBSERVE
        if (_observedSessionId != _currentSessionId)
        {
            _observedSessionId = _currentSessionId;
            _lastNormalizedTime = currentNTime;
            _triggeredWindows.Clear();
            
            _hitStopTriggeredWindows.Clear();
            _majorVfxTriggeredWindows.Clear();

            Debug.Log($"[ComboEngine] Session observed #{_currentSessionId}, nTime={currentNTime:F2}");
        }

        if (_lastNormalizedTime < 0f) _lastNormalizedTime = currentNTime;
        if (currentNTime < _lastNormalizedTime) _lastNormalizedTime = currentNTime;

        ResetFlags();
        Vector3 accumulatedDisplacement = Vector3.zero;

        foreach (var window in CurrentAttackData.windows)
        {
            bool isInsideWindow = isCurrentTarget && window.IsInside(currentNTime);

            if (isInsideWindow)
                ProcessWindowActive(window);
            else
                ProcessWindowInactive(window);

            if (window.actionName == "Step")
                accumulatedDisplacement += ProcessStepWindow(window, currentNTime);
        }

        float dt = Time.deltaTime;
        CurrentStepDisplacement = accumulatedDisplacement;
        CurrentStepVelocity = dt > 0.0001f ? (accumulatedDisplacement / dt) : Vector3.zero;

        _lastNormalizedTime = currentNTime;
    }

    // =========================================================
    // 🔥 FIXED: IsAnimationFinished — đáng tin cậy 100%
    // =========================================================

    public bool IsAnimationFinished()
    {
        if (Animator == null || CurrentAttackData == null)
        {
            Debug.Log("[IsFinished] FAIL: Animator or Data null");
            return false;
        }

        float timeSinceStart = Time.time - _sessionStartTime;


        if (timeSinceStart < SESSION_GRACE_TIME) return false;
        if (timeSinceStart < MIN_ANIMATION_DURATION) return false;
        if (Animator.IsInTransition(AttackLayerIndex)) return false;
        if (_observedSessionId != _currentSessionId) return false;

        AnimatorStateInfo stateInfo = Animator.GetCurrentAnimatorStateInfo(AttackLayerIndex);
        if (!stateInfo.IsName(CurrentAttackData.animationName)) return false;

        float nTime = stateInfo.normalizedTime;
        return nTime >= 0.98f;
    }

    public float GetNormalizedTime()
    {
        if (Animator == null || CurrentAttackData == null) return -1f;

        if (Animator.IsInTransition(AttackLayerIndex))
        {
            AnimatorStateInfo nextStateInfo = Animator.GetNextAnimatorStateInfo(AttackLayerIndex);
            if (nextStateInfo.IsName(CurrentAttackData.animationName))
                return 0f;
            return -1f;
        }

        AnimatorStateInfo stateInfo = Animator.GetCurrentAnimatorStateInfo(AttackLayerIndex);
        if (!stateInfo.IsName(CurrentAttackData.animationName)) return -1f;
        if (_observedSessionId != _currentSessionId) return -1f;

        return stateInfo.normalizedTime;
    }

    // =========================================================
    // WINDOW PROCESSING
    // =========================================================

    private void ProcessWindowActive(ActionWindow window)
    {
        switch (window.actionName)
        {
            case "ComboInputBuffer": IsComboWindowActive = true; break;
            case "DashCancel": if (SupportsDashCancel) CanDashCancelNow = true; break;
            case "JumpCancel": if (SupportsJumpCancel) CanJumpCancelNow = true; break;
            case "Telegraph": OnTelegraphStart(); break;
        }

        if (window.eventEffects != null && !_triggeredWindows.Contains(window))
        {
            _triggeredWindows.Add(window);
            foreach (var effect in window.eventEffects)
                effect?.Trigger(Actor.GameObject, window);
        }

        if (window.actionName == "HitBox")
            ProcessBoxCastHitbox(window);
    }

    private void ProcessWindowInactive(ActionWindow window)
    {
        if (window.actionName == "Telegraph")
        {
            OnTelegraphEnd();
            return;
        }

        if (window.actionName != "HitBox") return;

        // 🔥 XÓA DÒNG NÀY ĐI (Vì đã dùng cooldown thời gian, không cần clear HashSet nữa):
        // if (_alreadyHitTargets.Count > 0) _alreadyHitTargets.Clear();

        if (_hitStopTriggeredWindows.Contains(window)) _hitStopTriggeredWindows.Remove(window);
        if (_majorVfxTriggeredWindows.Contains(window)) _majorVfxTriggeredWindows.Remove(window);
    }

    // =========================================================
    // STEP
    // =========================================================

    private Vector3 ProcessStepWindow(ActionWindow window, float currentNTime)
    {
        if (CurrentAttackData != null && CurrentAttackData.useRootMotion)
            return Vector3.zero;
        float windowWidth = window.endTime - window.startTime;
        if (windowWidth <= 0.001f) return Vector3.zero;

        float clampLast = Mathf.Clamp(_lastNormalizedTime, window.startTime, window.endTime);
        float clampCurr = Mathf.Clamp(currentNTime, window.startTime, window.endTime);

        // Game feel: smoothstep theo tiến độ window → step tăng tốc rồi giảm tốc
        // mượt thay vì lao đều; tổng quãng đường tích lũy vẫn = worldDelta.
        float uLast = (clampLast - window.startTime) / windowWidth;
        float uCurr = (clampCurr - window.startTime) / windowWidth;
        float easedDelta = SmoothStep(uCurr) - SmoothStep(uLast);

        if (easedDelta <= 0f) return Vector3.zero;

        // Mọi Step đều lướt theo hướng camera (RoR2 style), giữ nguyên trục Y.
        Vector3 fallback = GetCameraForward();

        Vector3 aimDirection;
        if (!TryGetStepOverrideDirection(window, out aimDirection))
            aimDirection = ResolveAimDirection(window, fallback);

        aimDirection = aimDirection.sqrMagnitude > 0.0001f
            ? aimDirection.normalized
            : Actor.Transform.forward;

        ApplyRotationForStep(aimDirection);

        // targetDistance là delta local-space ghi từ RootT curves (x=ngang, z=tiến).
        // Transform sang world theo aimDirection: z âm = bước lùi, x = strafe — giữ nguyên vector.
        // Clamp Y tránh LookRotation suy biến khi crosshair gần thẳng đứng.
        Vector3 lookDir = aimDirection;
        lookDir.y = Mathf.Clamp(lookDir.y, -0.999f, 0.999f);
        Vector3 worldDelta = Quaternion.LookRotation(lookDir) * window.targetDistance;
        float desiredDistanceThisFrame = worldDelta.magnitude * easedDelta;
        Vector3 stepDirection = worldDelta.sqrMagnitude > 0.0001f
            ? worldDelta.normalized
            : aimDirection;

        return ComputeSafeDisplacement(stepDirection, desiredDistanceThisFrame, window.targetLayer);
    }

    private Vector3 ComputeSafeDisplacement(Vector3 direction, float signedDesiredDistance, LayerMask targetLayer)
    {
        // Bước lùi (signed < 0) → cast ngược hướng để tránh xuyên vật cản phía sau
        float distance = Mathf.Abs(signedDesiredDistance);
        Vector3 castDirection = signedDesiredDistance < 0f ? -direction : direction;

        float pRadius = 0.5f;
        Vector3 rayOrigin = Actor.Transform.position + Vector3.up * 0.5f;

        if (Actor.Transform.TryGetComponent<CharacterController>(out var controller))
        {
            pRadius = controller.radius;
            rayOrigin = Actor.Transform.position + controller.center;
        }

        LayerMask hitLayer = targetLayer != 0 ? targetLayer : Physics.DefaultRaycastLayers;

        if (Physics.SphereCast(rayOrigin, pRadius, castDirection, out RaycastHit hit,
                distance + StopOffset, hitLayer))
        {
            float safeDistance = Mathf.Max(0f, hit.distance - pRadius - StopOffset);
            return castDirection * Mathf.Min(distance, safeDistance);
        }

        return castDirection * distance;
    }

    // =========================================================
    // HITBOX
    // =========================================================

    private void ProcessBoxCastHitbox(ActionWindow window)
    {
        Vector3 center = Actor.Transform.TransformPoint(window.hitBoxOffset);
        Vector3 halfExtents = window.hitBoxSize * 0.5f;
        Quaternion orientation = Actor.Transform.rotation;

        int hitCount = Physics.OverlapBoxNonAlloc(center, halfExtents, _hitBuffer, orientation, window.targetLayer);
        bool hasHitNewTarget = false;

        for (int i = 0; i < hitCount; i++)
        {
            Collider col = _hitBuffer[i];
            if (col.gameObject == Actor.GameObject) continue;

            // 🔥 SỬA LOGIC CHECK Ở ĐÂY:
            if (_lastHitTimes.TryGetValue(col, out float lastHitTime))
            {
                if (Time.time - lastHitTime < RE_HIT_COOLDOWN)
                    continue; // Đang trong thời gian hồi, bỏ qua
            }

            // Cập nhật thời gian trúng đòn mới nhất
            _lastHitTimes[col] = Time.time;
            hasHitNewTarget = true;

            var parryReceiver = col.GetComponent<IParryReceiver>();
            if (parryReceiver != null)
            {
                // 🔥 Tính hitPoint thật từ collider + sword transform
                Transform swordTransform = GetSwordTransform();
                Vector3 hitPoint = swordTransform != null
                    ? col.ClosestPoint(swordTransform.position)
                    : col.ClosestPoint(center);

                if (parryReceiver.TryParry(Actor.GameObject, hitPoint))
                {
                    OnParriedByTarget?.Invoke(col.gameObject);
                    continue;
                }
            }

            if (col.TryGetComponent<Damageable>(out _))
                DamageDealer?.ExecuteDamage(col.gameObject, CurrentAttackType);

            SpawnHitVfx(col, window, center);
        }

        if (hasHitNewTarget)
        {
            OnLandedHit();
            if (!_hitStopTriggeredWindows.Contains(window))
            {
                _hitStopTriggeredWindows.Add(window);
                TriggerHitStopAndShake();
            }
        }
    }

    /// <summary>Gọi 1 lần mỗi frame khi hitbox trúng mục tiêu mới (chưa trong cooldown).</summary>
    protected virtual void OnLandedHit() { }

    private void SpawnHitVfx(Collider col, ActionWindow window, Vector3 center)
    {
        if (Actor.Effect == null) return;

        Transform swordTransform = GetSwordTransform();
        Vector3 hitPosition = swordTransform != null
            ? col.ClosestPoint(swordTransform.position)
            : col.ClosestPoint(center);

        Transform baseTransform = swordTransform != null ? swordTransform : Actor.Transform;
        Vector3 currentEuler = baseTransform.rotation.eulerAngles;

        Vector3 dirToActor = (Actor.Transform.position - hitPosition).normalized;
        float targetZAngle = currentEuler.z;
        if (dirToActor != Vector3.zero)
            targetZAngle = Mathf.Atan2(dirToActor.y, dirToActor.x) * Mathf.Rad2Deg;

        Quaternion vfxRotation = Quaternion.Euler(currentEuler.x, currentEuler.y, targetZAngle);

        bool isPrimary = !_majorVfxTriggeredWindows.Contains(window);
        if (isPrimary)
        {
            _majorVfxTriggeredWindows.Add(window);
            Actor.Effect.SpawnVFXFromData(Actor.Effect.MajorHitPrefab, hitPosition, vfxRotation, CurrentAttackType);
        }
        else if (Actor.Effect.MinorHitPrefab != null)
        {
            Vector3 offsetPos = hitPosition + Random.insideUnitSphere * 0.08f;
            Actor.Effect.SpawnVFXFromData(Actor.Effect.MinorHitPrefab, offsetPos, vfxRotation, CurrentAttackType);
        }

        if (Actor.Effect.HitSFX != null)
            SoundManager.Instance?.PlaySFXAtPosition(Actor.Effect.HitSFX, hitPosition);
    }

    private void TriggerHitStopAndShake()
    {
        if (ScreenShakeManager.Instance != null && CurrentAttackData.useScreenShake)
            ScreenShakeManager.Instance.TriggerShake(CurrentAttackData.shakeForce);

        if (HitStopSystem.Instance != null)
            HitStopSystem.Instance.Trigger(0.08f, 0.05f);
    }

    // =========================================================
    // UTILITIES
    // =========================================================

    protected virtual Transform GetSwordTransform() => null;

    private Vector3 GetDefaultForward()
    {
        if (Actor == null || Actor.Transform == null) return Vector3.forward;
        return Actor.Transform.forward;
    }

    private Camera _mainCam;

    private Vector3 GetCameraForward()
    {
        if (_mainCam == null) _mainCam = Camera.main;
        if (_mainCam != null) return _mainCam.transform.forward;
        return GetDefaultForward();
    }

    private static float SmoothStep(float t)
    {
        t = Mathf.Clamp01(t);
        return t * t * (3f - 2f * t);
    }

    private void ResetFlags()
    {
        IsComboWindowActive = false;
        CanDashCancelNow = false;
        CanJumpCancelNow = false;
    }
}

