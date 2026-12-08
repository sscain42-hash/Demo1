using UnityEngine;

/// <summary>
/// Takeoff state — phát animation bật nhảy (CLazy Jmp_Base_A/B_Start),
/// sau TAKEOFF_DURATION chuyển sang AirRise loop.
/// </summary>
public class PlayerJumpState : PlayerBaseState
{
    private const float JUMP_RELEASE_MULTIPLIER = 0.5f;
    private const float TAKEOFF_DURATION = 0.3f;

    private static readonly int ANIM_TAKEOFF = Animator.StringToHash("Jmp_Base_A_Start");
    private static readonly int ANIM_TAKEOFF_DOUBLE = Animator.StringToHash("Jmp_Base_B_Start");

    private float _timer;
    private bool _wasJumpHeld = true;

    public override StateCategory Category => StateCategory.Locomotion;

    public PlayerJumpState(PlayerController ctx, PlayerStateFactory factory)
        : base(ctx, factory)
    {
        _isChildState = true;
    }

    public override void EnterState()
    {
        // Hết lượt nhảy → không takeoff nữa (chặn re-entry spawn takeoff lặp lại)
        if (_ctx.JumpCount >= _ctx.MaxJumps)
        {
            SwitchState(_factory.Fall());
            return;
        }

        bool isDoubleJump = _ctx.JumpCount > 0;
        _ctx.PlayAnimation(isDoubleJump ? ANIM_TAKEOFF_DOUBLE : ANIM_TAKEOFF, 0.05f);
        float multiplier = isDoubleJump ? _ctx.DoubleJumpVelocityMultiplier : 1f;
        _ctx.JumpVelocity = _ctx.InitialJumpVelocity * multiplier;
        _ctx.JumpBufferCounter = 0f;
        _ctx.CoyoteCounter = 0f;
        _timer = 0f;
        _wasJumpHeld = _ctx._playerInputs != null && _ctx._playerInputs.JumpHeld;

        // Nuốt command để cùng 1 lần nhấn không trigger nhảy kép ngay lập tức
        _ctx._playerInputs?.ConsumeCommand(BufferedAction.Jump);
        _ctx.RegisterJump();
    }

    protected override void UpdateState()
    {
        _timer += _ctx.PlayerDeltaTime;

        // Variable jump height — cắt ĐÚNG 1 LẦN tại frame thả nút
        // (trước đây nhân mỗi frame → thả nút là vận tốc về ~0 ngay)
        bool jumpHeld = _ctx._playerInputs != null && _ctx._playerInputs.JumpHeld;
        if (_wasJumpHeld && !jumpHeld && _ctx.JumpVelocity > 0f)
            _ctx.JumpVelocity *= JUMP_RELEASE_MULTIPLIER;
        _wasJumpHeld = jumpHeld;

        if (_ctx.JumpVelocity <= 0f)
        {
            SwitchState(_factory.Fall());
        }
        else if (_timer >= TAKEOFF_DURATION)
        {
            SwitchState(_factory.AirRise());
        }
    }
}
