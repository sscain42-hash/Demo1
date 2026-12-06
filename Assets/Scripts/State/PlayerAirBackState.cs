using UnityEngine;

/// <summary>
/// Bay về phía sau — loop pose CLazy Jmp_BackAir_Keep.
/// Được Airborne chọn khi đang rơi + input hướng lùi.
/// </summary>
public class PlayerAirBackState : PlayerBaseState
{
    private static readonly int ANIM_AIR_BACK = Animator.StringToHash("Jmp_BackAir_Keep");

    public override StateCategory Category => StateCategory.Locomotion;

    public PlayerAirBackState(PlayerController ctx, PlayerStateFactory factory)
        : base(ctx, factory)
    {
        _isChildState = true;
    }

    public override void EnterState()
    {
        _ctx.PlayAnimation(ANIM_AIR_BACK, 0.2f);
    }

    protected override void UpdateState()
    {
        if (_ctx.JumpVelocity > 0f)
        {
            SwitchState(_factory.AirRise());
        }
    }
}
