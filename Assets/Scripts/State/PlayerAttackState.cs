using NodeCanvas.Tasks.Actions;
using UnityEngine;

public class PlayerAttackState : PlayerBaseState, IImplicitTransitionable
{
    private readonly PlayerSkillManager _skillManager;
    private float _stateTimer;
    private bool _startedAirborne;
    private const float HARD_TIMEOUT = 3f;

    public override StateCategory Category => StateCategory.Combat;

    public bool IsFinished =>
        _stateTimer >= HARD_TIMEOUT ||
        _skillManager == null ||
        !_skillManager.IsAttacking;

    public PlayerAttackState(PlayerController ctx, PlayerStateFactory factory)
        : base(ctx, factory)
    {
        _skillManager = ctx.GetComponent<PlayerSkillManager>();
    }

    public override void EnterState()
    {
        _stateTimer = 0f;
        _startedAirborne = !_ctx.IsGroundedRaw;
        _ctx.SetAttackLock(true);

        _ctx.AnimationHandler?.Invalidate();

        Vector3 v = _ctx.Velocity;
        _ctx.SetVelocity(v.x * 0.3f, v.y, v.z * 0.3f);

        _skillManager?.StartPendingCombo();

        // Trọng lực khi bắt đầu đòn
        ScreenShakeManager.Instance?.TriggerShake(0.3f);
        HitStopSystem.Instance?.Trigger(0.05f, 0.1f);

        Debug.Log($"[STATE] PlayerAttackState.Enter — anim={_ctx.Animator?.GetCurrentAnimatorStateInfo(0).shortNameHash}");
    }

    protected override void UpdateState()
    {
        _stateTimer += _ctx.PlayerDeltaTime;

        // 🔥 INTENT-BASED STATE LOCKING (Wuthering Waves/DMC Style)
        // Attack khởi tạo trên không → không áp ground-lock (vốn chỉ dành cho đòn đất)
        var currentAttackData = _skillManager?.CurrentAttackData;
        bool isGroundLocked = !_startedAirborne &&
                              currentAttackData != null && currentAttackData.isGroundLocked;

        // Check điều kiện để mở khóa chuyển sang Airborne
        bool shouldUnlockAirborne = CheckIntentBasedAirTransition(currentAttackData);

        // Cho phép jump khi đang attack (nếu attack data cho phép)
        if (_ctx.TryJump && (!isGroundLocked || shouldUnlockAirborne))
        {
            _ctx.SetAttackLock(false);
            _skillManager?.ForceCancelCombo(false);
            SwitchState(_factory.Airborne());
            return;
        }

        // Step window đang đẩy nhân vật → không unlock airborne giữa chừng,
        // tránh chiêu lướt bị fall ngắt khi trượt khỏi mép/địa hình.
        bool stepInProgress = _skillManager != null &&
                              _skillManager.CurrentStepVelocity.sqrMagnitude > 0.0001f;

        // Rơi tự do vượt ngưỡng → mở khóa chuyển sang Airborne
        if (isGroundLocked && shouldUnlockAirborne && !stepInProgress)
        {
            Debug.Log($"[STATE] Attack → Intent-based unlock airborne (fall={_ctx.JumpVelocity:F2})");
            _ctx.SetAttackLock(false);
            _skillManager?.ForceCancelCombo(false);
            SwitchState(_factory.Airborne());
            return;
        }

        // Safety net
        if (_stateTimer >= HARD_TIMEOUT && _skillManager != null && _skillManager.IsAttacking)
        {
            Debug.LogWarning($"[PlayerAttackState] ⚠️ Kẹt {HARD_TIMEOUT}s — force cancel");
            _skillManager.ForceCancelCombo(false);
        }
    }

    /// <summary>
    /// Kiểm tra điều kiện Intent-based để mở khóa chuyển sang Airborne
    /// </summary>
    private bool CheckIntentBasedAirTransition(AttackData data)
    {
        if (data == null) return true; // Không có data → không lock, cho phép chuyển

        // 1. Attack cho phép Air Transition → luôn cho phép
        if (data.allowAirTransition) return true;

        // 2. Launch Hit (hất tung từ sát thương) → mở khóa
        if (_ctx.JumpVelocity > data.launchVelocityThreshold)
        {
            Debug.Log($"[STATE] Launch hit detected (vel={_ctx.JumpVelocity:F2} > threshold={data.launchVelocityThreshold})");
            return true;
        }

        // 3. Rơi tự do vượt ngưỡng FallHeightThreshold → mở khóa
        if (_ctx.IsAirborneStable && _ctx.JumpVelocity < -data.fallHeightThreshold)
        {
            Debug.Log($"[STATE] Free fall detected (vel={_ctx.JumpVelocity:F2} < threshold={-data.fallHeightThreshold})");
            return true;
        }

        // 4. Rơi hẳn khỏi vách đá (StepDown) → mở khóa
        // Check raycast xuống đất
        if (_ctx.IsAirborneStable)
        {
            Vector3 rayOrigin = _ctx.transform.position + Vector3.up * 0.5f;
            if (Physics.Raycast(rayOrigin, Vector3.down, out RaycastHit hit, 100f, Physics.DefaultRaycastLayers))
            {
                float distanceToGround = hit.distance;
                if (distanceToGround > data.stepDownHeightThreshold)
                {
                    Debug.Log($"[STATE] Step down detected (distance={distanceToGround:F2} > threshold={data.stepDownHeightThreshold})");
                    return true;
                }
            }
        }

        return false; // Không thỏa mãn nào → vẫn lock ground
    }

    protected override void ExitState()
    {
        _ctx.SetAttackLock(false);
        _skillManager?.OnAttackStateExit();

        // 🔥 KHÔNG CrossFade ở đây - để state machine tự quyết định animation
        // Khi chuyển sang GroundedState, nó sẽ tự chọn Idle/Run/Land animation
        // Điều này tránh conflict giữa CrossFade thủ công và state machine
        _ctx.AnimationHandler?.Invalidate(); // Reset cache để state mới crossfade được
        
        Debug.Log($"[STATE] PlayerAttackState.Exit → AnimationHandler invalidated");
    }
}