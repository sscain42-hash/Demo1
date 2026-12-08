using UnityEngine;

public class PlayerAttackState : PlayerBaseState, IImplicitTransitionable
{
    private readonly PlayerSkillManager _skillManager;
    private float _stateTimer;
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
        _ctx.SetAttackLock(true);

        _ctx.AnimationHandler?.Invalidate();

        Vector3 v = _ctx.Velocity;
        _ctx.SetVelocity(v.x * 0.3f, v.y, v.z * 0.3f);

        _skillManager?.StartPendingCombo();

        ScreenShakeManager.Instance?.TriggerShake(0.3f);
        HitStopSystem.Instance?.Trigger(0.05f, 0.1f);

        Debug.Log($"[STATE] PlayerAttackState.Enter — anim={_ctx.Animator?.GetCurrentAnimatorStateInfo(0).shortNameHash}");
    }

    protected override void UpdateState()
    {
        _stateTimer += _ctx.PlayerDeltaTime;

        // 🔥 COMBAT STICKY (RoR2/DMC style): locomotion KHÔNG được ngắt combat.
        // Attack luôn chơi hết animation; rơi/tiếp đất do ResolveGroundState()
        // quyết định SAU khi chiêu kết thúc. Chỉ thoát sớm bởi input rõ ràng:
        // jump cancel, parry, hit, dead — xử lý ở ProcessStateRequests.
        if (_ctx.TryJump)
        {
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
