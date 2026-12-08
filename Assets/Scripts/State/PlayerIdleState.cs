using UnityEngine;

public class PlayerIdleState : PlayerBaseState
{
    public override StateCategory Category => StateCategory.Locomotion;

    public PlayerIdleState(PlayerController ctx, PlayerStateFactory factory)
        : base(ctx, factory)
    {
        _isChildState = true;
    }

    public override void EnterState()
    {
        _ctx.PlayAnimation(_ctx.ID_Idle, 0.3f);
        Debug.Log($"[STATE] PlayerIdleState.Enter — animHash={_ctx.ID_Idle} transition=0.3s");
    }

    protected override void UpdateState()
    {
        // 🔥 Decay velocity về 0 — nhân vật trượt nhẹ khi dừng
        Vector3 velocity = _ctx.Velocity;
        _ctx.GroundMovementHandler.ApplyMovement(Vector3.zero, 0f, ref velocity);
        _ctx.Velocity = velocity;

        CheckSwitchState();
    }

    public override void CheckSwitchState()
    {
        if (_ctx.InputVector.magnitude > 0.01f)
            SwitchState(_factory.Run());
    }
}
