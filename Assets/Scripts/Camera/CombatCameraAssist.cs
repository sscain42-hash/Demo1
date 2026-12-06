using UnityEngine;
using Unity.Cinemachine;

/// <summary>
/// Soft-Lock camera assist — tự động xoay camera nhẹ khi đánh quái ở rìa màn hình.
/// Giống Genshin/WuWa: khi bấm đánh mà không chạm chuột, camera tự xoay để đưa quái vào khung hình.
/// </summary>
public class CombatCameraAssist : MonoBehaviour
{
    [Header("Cinemachine")]
    [SerializeField] private CinemachineOrbitalFollow _orbitalFollow;
    [SerializeField] private CinemachineCamera _vcam;

    [Header("Target Lock")]
    [SerializeField] private TargetLockManager _targetLockManager;

    [Header("Assist Settings")]
    [SerializeField] private float _assistSpeed = 150f; // độ/giây
    [SerializeField] private float _mouseIdleTime = 0.3f; // giây không chạm chuột
    [SerializeField] private float _maxAngleThreshold = 120f; // góc tối đa để assist
    [SerializeField] private float _angleThreshold = 30f; // góc tối thiểu để bắt đầu assist

    private float _lastMouseInputTime;
    private bool _isAssisting;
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

        // Check if should assist
        bool shouldAssist = ShouldAssist();

        if (shouldAssist && !_isAssisting)
        {
            _isAssisting = true;
        }
        else if (!shouldAssist && _isAssisting)
        {
            _isAssisting = false;
        }

        if (_isAssisting)
        {
            AssistCameraRotation();
        }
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

        // Calculate angle to target
        Vector3 camPos = _vcam.transform.position;
        Vector3 targetPos = _targetLockManager.CurrentTarget.transform.position;
        Vector3 toTarget = targetPos - camPos;
        toTarget.y = 0f;

        Vector3 camForward = _vcam.transform.forward;
        camForward.y = 0f;

        float angle = Vector3.Angle(camForward, toTarget.normalized);

        // Only assist if angle is within threshold
        return angle > _angleThreshold && angle < _maxAngleThreshold;
    }

    private void AssistCameraRotation()
    {
        if (_targetLockManager.CurrentTarget == null) return;

        Vector3 camPos = _vcam.transform.position;
        Vector3 targetPos = _targetLockManager.CurrentTarget.transform.position;
        Vector3 toTarget = targetPos - camPos;
        toTarget.y = 0f;

        Vector3 camForward = _vcam.transform.forward;
        camForward.y = 0f;

        float angle = Vector3.Angle(camForward, toTarget.normalized);

        // Calculate direction to rotate
        Vector3 cross = Vector3.Cross(camForward, toTarget.normalized);
        float direction = cross.y > 0 ? 1f : -1f;

        // Smooth rotate horizontal axis
        float rotationAmount = _assistSpeed * Time.deltaTime * direction * (angle / 90f);
        _orbitalFollow.HorizontalAxis.Value += rotationAmount;

        // Clamp to prevent over-rotation
        _orbitalFollow.HorizontalAxis.Value = Mathf.Clamp(
            _orbitalFollow.HorizontalAxis.Value,
            _orbitalFollow.HorizontalAxis.Range.x,
            _orbitalFollow.HorizontalAxis.Range.y
        );
    }
}
