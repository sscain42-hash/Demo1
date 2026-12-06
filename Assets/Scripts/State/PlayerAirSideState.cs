using UnityEngine;

/// <summary>
/// Bay ngang — loop pose CLazy Jmp_SideAir_A_Keep.
/// Được Airborne chọn khi đang rơi + input strafe trái/phải.
/// </summary>
public class PlayerAirSideState : PlayerBaseState
{
    private static readonly int ANIM_AIR_SIDE = Animator.StringToHash("Jmp_SideAir_A_Keep");

    public override StateCategory Category => StateCategory.Locomotion;

    public PlayerAirSideState(PlayerController ctx, PlayerStateFactory factory)
        : base(ctx, factory)
    {
        _isChildState = true;
    }

    public override void EnterState()
    {
        _ctx.PlayAnimation(ANIM_AIR_SIDE, 0.2f);
    }

    protected override void UpdateState()
    {
        if (_ctx.JumpVelocity > 0f)
        {
            SwitchState(_factory.AirRise());
        }
    }
}
