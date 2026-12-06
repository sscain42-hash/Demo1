using UnityEngine;

/// <summary>
/// Bay về phía trước — loop pose CLazy Jmp_FrontAir_A_Keep.
/// Được Airborne chọn khi đang rơi + input hướng tới.
/// </summary>
public class PlayerAirFrontState : PlayerBaseState
{
    private static readonly int ANIM_AIR_FRONT = Animator.StringToHash("Jmp_FrontAir_A_Keep");

    public override StateCategory Category => StateCategory.Locomotion;

    public PlayerAirFrontState(PlayerController ctx, PlayerStateFactory factory)
        : base(ctx, factory)
    {
        _isChildState = true;
    }

    public override void EnterState()
    {
        _ctx.PlayAnimation(ANIM_AIR_FRONT, 0.2f);
    }

    protected override void UpdateState()
    {
        // Lại bay lên (vd: double jump sót) → về AirRise
        if (_ctx.JumpVelocity > 0f)
        {
            SwitchState(_factory.AirRise());
        }
    }
}
