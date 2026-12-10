using UnityEngine;
using Unity.Cinemachine;

/// <summary>
/// Soft-Lock camera assist — tự động xoay camera nhẹ khi đánh quái ở rìa màn hình.
/// Giống Genshin/WuWa: khi bấm đánh mà không chạm chuột, camera tự xoay để đưa quái vào khung hình.
///
/// Chống giật khi vào combat:
/// - Weight vào/ra có thời gian ramp (blendIn/blendOut) thay vì bật/tắt tức thì.
/// - Hysteresis: bắt đầu assist ở góc lớn, chỉ nhả khi góc đã nhỏ hơn ngưỡng nhả.
/// - Giới hạn tốc độ góc và không bao giờ xoay vượt quá mục tiêu (tránh overshoot → rung).
/// </summary>
public class CombatCameraAssist : MonoBehaviour
{
    [Header("Cinemachine")]
    [SerializeField] private CinemachineOrbitalFollow _orbitalFollow;
    [SerializeField] private CinemachineCamera _vcam;

    [Header("Target Lock")]
    [SerializeField] private TargetLockManager _targetLockManager;

    [Header("Assist Settings")]
    [SerializeField] private float _assistSpeed = 150f; // độ/giây (giới hạn bởi _maxAngularSpeed)
    [SerializeField] private float _mouseIdleTime = 0.3f; // giây không chạm chuột
    [SerializeField] private float _maxAngleThreshold = 120f; // góc tối đa để assist
    [SerializeField] private float _angleThreshold = 30f; // góc tối thiểu để bắt đầu assist
    [SerializeField] private float _releaseAngleThreshold = 12f; // góc để ngừng assist (hysteresis)

    [Header("Smoothing")]
    [Tooltip("Thời gian ramp weight 0 → 1 khi bắt đầu assist. Tăng để camera vào combat êm hơn.")]
    [SerializeField] private float _blendInTime = 0.35f;
    [Tooltip("Thời gian ramp weight 1 → 0 khi hết combat / ngừng assist.")]
    [SerializeField] private float _blendOutTime = 0.25f;
    [Tooltip("Tốc độ xoay tối đa (độ/giây) khi weight = 1. Giữ thấp để không mất định vị.")]
    [SerializeField] private float _maxAngularSpeed = 70f;

    private float _lastMouseInputTime;
    private float _assistWeight;
    private PlayerController _playerController;

    private void Awake()
    {
        if (_orbitalFollow == null)
            _orbitalFollow = GetComponent<CinemachineOrbitalFollow>();

        if (_vcam == null)
            _vcam = GetComponent<CinemachineCamera>();

        if (_targetLockManager == null)
            _targetLockManager = FindFirstObjectByType<TargetLockManager>();

        _playerController = FindFirstObjectByType<PlayerController>();
    }

    private void Update()
    {
        if (_orbitalFollow == null || _vcam == null || _targetLockManager == null) return;

        // Track look input (new Input System qua PlayerInputs)
        Vector2 lookDelta = _playerController?._playerInputs?.Look ?? Vector2.zero;
        if (lookDelta.magnitude > 0.01f)
            _lastMouseInputTime = Time.time;

        // Ramp weight thay vì bật/tắt tức thì → vào/ra combat không bị giật.
        float targetWeight = ShouldAssist() ? 1f : 0f;
        float blendTime = targetWeight > _assistWeight ? _blendInTime : _blendOutTime;

        if (blendTime > 0.0001f)
            _assistWeight = Mathf.MoveTowards(
                _assistWeight, targetWeight, Time.deltaTime / blendTime);
        else
            _assistWeight = targetWeight;

        if (_assistWeight <= 0.0001f) return;

        // SmoothStep để weight vào/ra mềm ở hai đầu.
        float easedWeight = _assistWeight * _assistWeight * (3f - 2f * _assistWeight);
        AssistCameraRotation(easedWeight);
    }

    private bool ShouldAssist()
    {
        // Must have a locked target
        if (_targetLockManager.CurrentTarget == null) return false;

        // Must be attacking (check player state)
        if (_playerController == null) return false;
        if (!(_playerController.CurrentState is PlayerAttackState)) return false;

        // Mouse must be idle for _mouseIdleTime
        if (Time.time - _lastMouseInputTime < _mouseIdleTime) return false;

        // Hysteresis: đang assist thì chỉ nhả khi góc đã nhỏ hơn ngưỡng nhả,
        // tránh bật/tắt liên tục quanh _angleThreshold gây rung camera.
        bool engaged = _assistWeight > 0.0001f;
        float threshold = engaged ? _releaseAngleThreshold : _angleThreshold;

        float angle = AngleToTarget();
        return angle > threshold && angle < _maxAngleThreshold;
    }

    private void AssistCameraRotation(float weight)
    {
        if (_targetLockManager.CurrentTarget == null) return;

        Vector3 toTarget = TargetDirection();
        if (toTarget.sqrMagnitude < 0.0001f) return;

        Vector3 camForward = _vcam.transform.forward;
        camForward.y = 0f;
        if (camForward.sqrMagnitude < 0.0001f) return;
        camForward.Normalize();

        float angle = Vector3.Angle(camForward, toTarget);

        // Calculate direction to rotate
        Vector3 cross = Vector3.Cross(camForward, toTarget);
        float direction = cross.y >= 0f ? 1f : -1f;

        // Tốc độ tăng dần theo góc nhưng có trần tuyệt đối, nhân weight ramp.
        float speed = Mathf.Min(_assistSpeed, _maxAngularSpeed) * weight * Mathf.Clamp01(angle / 90f);

        // Không bao giờ xoay vượt quá mục tiêu → hết overshoot/sign-flip qua lại.
        float rotationAmount = Mathf.Min(speed * Time.deltaTime, angle);
        _orbitalFollow.HorizontalAxis.Value += rotationAmount * direction;

        // Clamp to prevent over-rotation
        _orbitalFollow.HorizontalAxis.Value = Mathf.Clamp(
            _orbitalFollow.HorizontalAxis.Value,
            _orbitalFollow.HorizontalAxis.Range.x,
            _orbitalFollow.HorizontalAxis.Range.y
        );
    }

    private Vector3 TargetDirection()
    {
        Vector3 camPos = _vcam.transform.position;
        Vector3 targetPos = _targetLockManager.CurrentTarget.transform.position;
        Vector3 toTarget = targetPos - camPos;
        toTarget.y = 0f;
        return toTarget.normalized;
    }

    private float AngleToTarget()
    {
        Vector3 toTarget = TargetDirection();
        if (toTarget.sqrMagnitude < 0.0001f) return 0f;

        Vector3 camForward = _vcam.transform.forward;
        camForward.y = 0f;
        if (camForward.sqrMagnitude < 0.0001f) return 0f;

        return Vector3.Angle(camForward, toTarget);
    }
}
