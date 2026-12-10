using UnityEngine;

public class PlayerAirborneState : PlayerBaseState
{
    protected float _airborneTimer;

    public override StateCategory Category => StateCategory.Locomotion;

    public PlayerAirborneState(PlayerController ctx, PlayerStateFactory factory)
        : base(ctx, factory)
    {
        // Root: _isChildState = false (mặc định)
    }

    public override void EnterState()
    {
        _airborneTimer = 0f;
        _ctx.CameFromAir = true;
        InitializeSubState();
    }

    protected override void UpdateState()
    {
        _airborneTimer += _ctx.PlayerDeltaTime;

        _ctx.HandleRotation();

        // Đang lunge (child) → lunge tự xử lý chuyển động 3D + điểm kết thúc,
        // không cho air control / landing / air-dash / double-jump đổi state giữa chừng
        if (_childState is PlayerLungeState) return;

        ApplyAirControl();
        CheckLanding();

        // Nếu CheckLanding đã switch sang Grounded → dừng
        if (_ctx.CurrentState != this) return;

        CheckAirDashRequest();
        CheckDoubleJump();
        UpdateFallDirectionAnim();
    }

    public override void InitializeSubState()
    {
        // Chỉ nhảy khi có NHẤN MỚI (TryJump) — JumpBufferCounter một mình bị giữ phím Space
        // topping up mỗi frame → re-trigger takeoff liên tục.
        // Và chỉ khi còn lượt nhảy (lần 1: JumpCount==0, lần 2: CanDoubleJump).
        if (_ctx.TryJump && _ctx.JumpBufferCounter > 0f &&
            (_ctx.JumpCount == 0 || _ctx.CanDoubleJump))
            SetChildState(_factory.Jump());
        else
            SetChildState(_factory.Fall());
    }

    protected virtual void ApplyAirControl()
    {
        if (_ctx.InputVector.sqrMagnitude <= 0.01f) return;

        Vector3 moveDir = _ctx.GetLookDirection();
        Vector3 velocity = _ctx.Velocity;
        _ctx.AirMovementHandler.ApplyAirControl(moveDir, ref velocity);
        _ctx.Velocity = velocity;
    }

    protected virtual void CheckLanding()
    {
        bool landing =
            (_ctx.CharController.isGrounded && Mathf.Abs(_ctx.JumpVelocity) < 2f) ||
            _ctx.IsGroundedStable ||
            (_ctx.IsGroundedRaw && Mathf.Abs(_ctx.JumpVelocity) < 1f);

        if (!landing) return;

        // Ghi lại thời gian airborne — Grounded dùng để quyết định land anim
        // (micro-bounce vài frame do attack lunge không tính là "rơi")
        _ctx.LastAirborneDuration = _airborneTimer;
        SwitchState(_factory.Grounded());
    }

    protected virtual void CheckAirDashRequest()
    {
        if (_ctx.TryDash && !(_childState is PlayerAirDashState))
        {
            if (_childState != null)
            {
                _childState.ForceExit();
                _childState = null;
            }
            SetChildState(_factory.AirDash());
        }
    }

    /// <summary>
    /// Double jump: đã nhảy ít nhất 1 lần, còn lượt, và có nhấn jump mới.
    /// Re-enter Jump state → phát lại Jump_Begin + velocity giảm nhẹ.
    /// </summary>
    protected virtual void CheckDoubleJump()
    {
        if (!_ctx.CanDoubleJump) return;
        if (_childState is PlayerAirDashState) return;
        if (!_ctx.TryJump || _ctx.JumpBufferCounter <= 0f) return;

        if (_childState != null)
        {
            _childState.ForceExit();
            _childState = null;
        }
        SetChildState(_factory.Jump());
    }

    /// <summary>
    /// Đang rơi + có input hướng → đổi sang directional air anim
    /// (Front/Back/Side). Không input → Fall (Jump_Down loop).
    /// </summary>
    protected virtual void UpdateFallDirectionAnim()
    {
        // Chỉ can thiệp khi đang rơi thật (JumpVelocity <= 0)
        if (_ctx.JumpVelocity > 0f) return;

        // Không đụng vào takeoff / airdash / rise / lunge states
        if (_childState is PlayerJumpState ||
            _childState is PlayerAirDashState ||
            _childState is PlayerAirRiseState ||
            _childState is PlayerLungeState) return;

        PlayerBaseState desired = GetDesiredFallState();
        if (desired != null && desired.GetType() != _childState?.GetType())
        {
            _childState?.ForceExit();
            _childState = null;
            SetChildState(desired);
        }
    }

    private PlayerBaseState GetDesiredFallState()
    {
        Vector2 input = _ctx.InputVector;
        if (input.sqrMagnitude < 0.16f) return _factory.Fall();
        if (input.y > 0.5f) return _factory.AirFront();
        if (input.y < -0.5f) return _factory.AirBack();
        return _factory.AirSide();
    }
}
