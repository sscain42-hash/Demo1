using UnityEngine;

/// <summary>
/// Landing recovery — phát land animation (CLazy Land_Base_Wait/Move)
/// trong một khoảng ngắn rồi PopToParent về Idle/Run.
/// Là child state của Grounded.
/// </summary>
public class PlayerLandState : PlayerBaseState
{
    private const float LAND_DURATION = 0.45f;
    private static readonly int ANIM_LAND_WAIT = Animator.StringToHash("Land_Base_Wait");
    private static readonly int ANIM_LAND_MOVE = Animator.StringToHash("Land_Base_Move");

    private float _timer;

    public override StateCategory Category => StateCategory.Locomotion;

    public PlayerLandState(PlayerController ctx, PlayerStateFactory factory, bool moving)
        : base(ctx, factory)
    {
        _isChildState = true;
    }

    public override void EnterState()
    {
        _timer = 0f;
        bool moving = _ctx.InputVector.sqrMagnitude > 0.01f;
        _ctx.PlayAnimation(moving ? ANIM_LAND_MOVE : ANIM_LAND_WAIT, 0.1f);
    }

    protected override void UpdateState()
    {
        _timer += _ctx.PlayerDeltaTime;

        // Hết thời gian land → pop về parent (Grounded tự init Idle/Run)
        if (_timer >= LAND_DURATION)
        {
            PopToParent();
        }
    }
}
