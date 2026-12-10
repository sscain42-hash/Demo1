using UnityEngine;

/// <summary>
/// 🔥 LUNGE — state LAO TỚI MỤC TIÊU (gap-closer trước đòn đánh), là state riêng
/// (child của Grounded/Airborne, giống Dash) chứ không nằm trong AttackData windows.
///
/// Cách dùng:
/// - Tự động: bấm đánh khi địch trong LungeRange nhưng ngoài StopRange →
///   PlayerController.HandleAttackStateRequest tự vào state này rồi nối Attack.
/// - Thủ công: PlayerController.RequestLunge(target, chainToAttack).
/// - Không có mục tiêu: lao thẳng về phía trước một quãng LungeRange.
///
/// Di chuyển do LungeVelocityProvider đảm nhận (đăng ký sẵn trên PlayerController);
/// state này chỉ lo: chọn hướng/mục tiêu, phát animation "Lunge" trên Animator,
/// xoay mặt về mục tiêu và quyết định điểm kết thúc (tới StopRange / hết quãng / hết giờ).
///
/// Lao 3D: khoảng cách tính theo không gian 3 chiều — địch trên không thì lao
/// lên ngang độ cao với địch, địch thấp hơn thì lao xuống, địch dưới đất khi
/// đang ở trên không cũng lao xuống được (xem LungeVelocityProvider).
/// </summary>
public class PlayerLungeState : PlayerBaseState
{
    // Bảo hiểm kẹt state — lunge bình thường chỉ mất ~(LungeRange-StopRange)/LungeSpeed giây
    private const float HARD_TIMEOUT = 1.5f;

    private Transform _target;
    private Vector3 _direction;
    private Vector3 _destination;
    private bool _hasTarget;
    private float _timer;

    public override StateCategory Category => StateCategory.Combat;

    /// <summary>Mục tiêu đang lao về phía (null nếu lao về điểm cố định phía trước).</summary>
    public Transform Target => _target;
    public bool HasTarget => _hasTarget;

    /// <summary>Điểm đích để vẽ gizmo: vị trí mục tiêu, hoặc điểm cố định khi không có mục tiêu.</summary>
    public Vector3 Destination => _hasTarget && _target != null ? _target.position : _destination;

    /// <summary>
    /// True → lao xong tự chuyển sang Attack (đòn đã bấm từ trước được nối tiếp).
    /// Người chơi bấm đánh giữa lúc lunge cũng bật cờ này lên.
    /// </summary>
    public bool ChainToAttack { get; set; }

    public PlayerLungeState(PlayerController ctx, PlayerStateFactory factory)
        : base(ctx, factory)
    {
        _isChildState = true;
    }

    public override void EnterState()
    {
        _timer = 0f;

        (_target, ChainToAttack) = _ctx.ConsumePendingLungeTarget();
        if (_target == null)
            _target = FindNearestTarget();

        _hasTarget = _target != null;
        Vector3 origin = _ctx.transform.position;

        if (_hasTarget)
        {
            _direction = Flatten(_target.position - origin);
            if (_direction.sqrMagnitude < 0.001f)
                _direction = Flatten(GetFacing());
        }
        else
        {
            // Không có mục tiêu: lao về phía trước (ưu tiên hướng input camera-relative)
            _direction = _ctx.InputVector.sqrMagnitude > 0.01f
                ? _ctx.GetHorizontalDashDirection()
                : Flatten(GetFacing());
            _destination = origin + _direction * _ctx.LungeRange;
        }

        _direction = _direction.sqrMagnitude > 0.001f ? _direction.normalized : Vector3.forward;

        // Xoay mặt ngay về hướng lao + khóa xoay để Grounded.HandleRotation không giành quyền
        if (_ctx.Model != null)
            _ctx.Model.rotation = Quaternion.LookRotation(_direction);
        _ctx.SetRotationLock(true);

        // 🔥 Animation riêng: state "Lunge" đã khai báo trên Animator (MainCharacter 1.controller)
        _ctx.PlayAnimation(_ctx.Anim_Lunge, 0.05f);
        _ctx.AnimationHandler?.Invalidate();

        // Bắt đầu lao — provider tự dừng khi vào trong StopRange hoặc hết quãng đường
        if (_hasTarget)
            _ctx.LungeProvider.StartLunge(_ctx.transform, _target, _ctx.StopRange, _ctx.LungeSpeed, _ctx.LungeCurve);
        else
            _ctx.LungeProvider.StartLungeToPoint(_ctx.transform, _destination, _ctx.LungeSpeed, _ctx.LungeCurve);

        Debug.Log(_hasTarget
            ? $"[STATE] PlayerLungeState.Enter → target={_target.name}, chainToAttack={ChainToAttack}"
            : $"[STATE] PlayerLungeState.Enter → lao về phía trước (không có mục tiêu), chainToAttack={ChainToAttack}");
    }

    protected override void UpdateState()
    {
        _timer += _ctx.PlayerDeltaTime;

        // Homing nhẹ: mặt luôn hướng về mục tiêu trong lúc lao
        if (_hasTarget && _target != null && _ctx.Model != null)
        {
            Vector3 dir = Flatten(_target.position - _ctx.transform.position);
            if (dir.sqrMagnitude > 0.001f)
                _ctx.Model.rotation = Quaternion.LookRotation(dir.normalized);
        }

        bool targetLost = _hasTarget && _target == null;
        bool finished = targetLost
            || _ctx.LungeProvider == null || !_ctx.LungeProvider.IsActive
            || _timer >= HARD_TIMEOUT;

        if (!finished) return;

        if (ChainToAttack)
            SwitchState(_factory.Attack()); // root mới — AttackState tự StartPendingCombo
        else
            PopToParent(); // về Grounded → Idle/Run như Dash
    }

    protected override void ExitState()
    {
        _ctx.LungeProvider?.StopLunge();
        _ctx.SetRotationLock(false);
        _ctx.AnimationHandler?.Invalidate();
    }

    private Transform FindNearestTarget()
    {
        if (_ctx.CombatDetection == null) return null;

        GameObject target = _ctx.CombatDetection.GetNearestTarget(
            _ctx.transform.position, GetFacing(), _ctx.gameObject);
        return target != null ? target.transform : null;
    }

    private Vector3 GetFacing()
    {
        Vector3 facing = _ctx.Model != null ? _ctx.Model.forward : _ctx.transform.forward;
        return Flatten(facing);
    }

    private static Vector3 Flatten(Vector3 v)
    {
        v.y = 0f;
        return v;
    }
}
