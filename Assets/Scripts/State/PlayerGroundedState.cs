using UnityEngine;

public class PlayerGroundedState : PlayerBaseState
{
    private float _pendingLandImpact = -1f;

    public override StateCategory Category => StateCategory.Locomotion;

    public PlayerGroundedState(PlayerController ctx, PlayerStateFactory factory)
        : base(ctx, factory) { }

    public override void EnterState()
    {
        // Chỉ phát land anim khi THẬT SỰ rơi từ trên không đủ lâu
        // (attack/dash trên đất re-enter Grounded cũng chạy EnterState → không được land;
        //  micro-bounce do attack lunge < 0.2s airborne cũng không tính)
        const float MIN_AIR_TIME_FOR_LAND = 0.2f;
        _pendingLandImpact =
            (_ctx.CameFromAir && _ctx.LastAirborneDuration >= MIN_AIR_TIME_FOR_LAND)
                ? _ctx.AirFallSpeed
                : 0f;
        _ctx.CameFromAir = false;
        _ctx.JumpVelocity = -2f;
        _ctx.ResetJumps();
        InitializeSubState();
    }

    protected override void UpdateState()
    {
        _ctx.HandleRotation();

        // Đang lunge (child) thì lunge tự xử lý điểm kết thúc — không cho jump/dash ngắt ngang
        if (_childState is PlayerLungeState) return;

        // Cho phép jump khi đang attack (game feel)
        if (_ctx.TryJump && _ctx.JumpBufferCounter > 0f)
        {
            SwitchState(_factory.Airborne());
            return;
        }

        if (_ctx.TryDash)
        {
            SetChildState(_factory.Dash());
            return;
        }

        CheckSwitchToAirborne();
    }

    public override void CheckSwitchState() { }

    private void CheckSwitchToAirborne()
    {
        if (_ctx.IsAirborneStable && _ctx.JumpVelocity < -0.1f)
        {
            SwitchState(_factory.Airborne());   // 🔥 ĐỔI
        }
    }

    public override void InitializeSubState()
    {
        // Vừa tiếp đất với impact đủ lớn → land recovery
        if (_pendingLandImpact >= _ctx.LandAnimImpactThreshold)
        {
            _pendingLandImpact = -1f;
            bool moving = _ctx.InputVector.sqrMagnitude > 0.01f;
            SetChildState(_factory.Land(moving));
            Debug.Log($"[STATE] Grounded → Land (impact={_pendingLandImpact} moving={moving})");
            return;
        }
        _pendingLandImpact = -1f;

        if (_ctx.InputVector.magnitude < 0.01f)
        {
            SetChildState(_factory.Idle());
            Debug.Log($"[STATE] Grounded → Idle");
        }
        else
        {
            SetChildState(_factory.Run());
            Debug.Log($"[STATE] Grounded → Run");
        }
    }
}
