using UnityEngine;

/// <summary>
/// 🔥 Provider cho cú lao (lunge) về phía mục tiêu — dùng bởi PlayerLungeState.
///
/// Cách lao: tổng quãng đường = khoảng cách 3D tới điểm đích trừ StopRange.
/// Thời gian lao = quãng đường / tốc độ trung bình, vị trí dọc đường đi theo
/// easing curve (mặc định tăng tốc vọt đầu rồi giảm tốc vào điểm dừng, giống
/// đường lungeEase trong AttackData). Homing: hướng được tính lại mỗi frame
/// về vị trí hiện tại của mục tiêu.
///
/// Lao 3D: địch trên không thì lao lên ngang độ cao với địch, địch thấp hơn
/// thì lao xuống — trục Y do provider này quyết định hoàn toàn
/// (IStepAuthorityProvider): PlayerController không cộng gravity lên trục Y
/// khi đang lunge, trừ lực ép đất -2 khi vẫn còn grounded.
///
/// LƯU Ý: PlayerController.ApplyMovement nhân giá trị trả về với deltaTime,
/// nên hàm này phải trả VELOCITY (quãng đường frame này / dt) chứ không phải displacement.
/// </summary>
public class LungeVelocityProvider : IVelocityProvider, IStepAuthorityProvider
{
    public int Priority => 20; // Cao hơn Step (10) và RootMotion (5): lunge là chủ đạo khi đang kích hoạt
    public bool IsActive { get; private set; }

    /// <summary>Mục tiêu đang lao về phía (null khi lao tới điểm cố định).</summary>
    public Transform Target => _target;

    private Transform _owner;
    private Transform _target;
    private Vector3 _destination;
    private float _stopDistance;
    private float _speed;
    private AnimationCurve _curve;
    private float _timer;
    private float _duration;
    private float _travelDistance;
    private float _lastEase;

    /// <summary>
    /// Lao về phía <paramref name="target"/> và dừng khi cách mục tiêu
    /// <paramref name="stopDistance"/> (StopRange) theo khoảng cách 3D —
    /// tức là dừng ngang độ cao với mục tiêu khi mục tiêu ở trên không.
    /// </summary>
    public void StartLunge(Transform owner, Transform target, float stopDistance, float speed, AnimationCurve curve)
    {
        _owner = owner;
        _target = target;
        _destination = Vector3.zero;
        _stopDistance = Mathf.Max(0f, stopDistance);
        Begin(speed, curve);
    }

    /// <summary>Lao tới điểm cố định (dùng khi không có mục tiêu để bám).</summary>
    public void StartLungeToPoint(Transform owner, Vector3 destination, float speed, AnimationCurve curve)
    {
        _owner = owner;
        _target = null;
        _destination = destination;
        _stopDistance = 0f;
        Begin(speed, curve);
    }

    private void Begin(float speed, AnimationCurve curve)
    {
        _speed = Mathf.Max(0.1f, speed);
        _curve = curve;
        _timer = 0f;
        _lastEase = 0f;

        float distance = Vector3.Distance(_owner.position, GoalPosition());
        _travelDistance = Mathf.Max(0f, distance - (_target != null ? _stopDistance : 0f));
        _duration = Mathf.Max(0.01f, _travelDistance / _speed);

        // Đã nằm trong StopRange (hoặc sát điểm đích) → không có gì để lao
        IsActive = _travelDistance > 0.001f;
    }

    public Vector3 GetVelocityModifier()
    {
        if (!IsActive || _owner == null) return Vector3.zero;

        float dt = Time.deltaTime;
        if (dt <= 0.0001f) return Vector3.zero;

        // Đã lọt vào StopRange của mục tiêu (khoảng cách 3D) → dừng ngay
        // (kể cả khi easing chưa chạy hết)
        if (_target != null && Vector3.Distance(_owner.position, _target.position) <= _stopDistance)
        {
            IsActive = false;
            return Vector3.zero;
        }

        _timer += dt;
        float progress = Mathf.Clamp01(_timer / _duration);
        float ease = EvaluateEase(progress);

        if (progress >= 1f)
            IsActive = false; // frame này vẫn trả velocity của bước cuối rồi mới tắt hẳn

        Vector3 toGoal = GoalPosition() - _owner.position;
        if (toGoal.sqrMagnitude < 0.0001f)
        {
            IsActive = false;
            return Vector3.zero;
        }

        float easeDelta = Mathf.Max(0f, ease - _lastEase);
        _lastEase = ease;

        float stepDistance = easeDelta * _travelDistance;
        return toGoal.normalized * (stepDistance / dt);
    }

    public void StopLunge()
    {
        IsActive = false;
        _target = null;
    }

    private float EvaluateEase(float progress)
    {
        if (_curve != null) return _curve.Evaluate(progress);
        // Fallback ease-out khi curve null: vọt nhanh lúc đầu, giảm tốc về 0 ở cuối
        float inv = 1f - progress;
        return 1f - inv * inv;
    }

    private Vector3 GoalPosition() => _target != null ? _target.position : _destination;
}
