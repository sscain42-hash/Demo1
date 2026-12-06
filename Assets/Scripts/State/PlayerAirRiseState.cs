using UnityEngine;

/// <summary>
/// Bay lên — loop pose CLazy Jump_Up_A_Loop.
/// Hết lực bay lên → chuyển sang Fall (parent Airborne sẽ chọn directional fall nếu có input).
/// </summary>
public class PlayerAirRiseState : PlayerBaseState
{
    private static readonly int ANIM_AIR_RISE = Animator.StringToHash("Jump_Up_A_Loop");

    public override StateCategory Category => StateCategory.Locomotion;

    public PlayerAirRiseState(PlayerController ctx, PlayerStateFactory factory)
        : base(ctx, factory)
    {
        _isChildState = true;
    }

    public override void EnterState()
    {
        _ctx.PlayAnimation(ANIM_AIR_RISE, 0.25f);
    }

    protected override void UpdateState()
    {
        if (_ctx.JumpVelocity <= 0f)
        {
            SwitchState(_factory.Fall());
        }
    }
}
