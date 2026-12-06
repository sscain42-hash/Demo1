using UnityEngine;
using Unity.Cinemachine;

/// <summary>
/// Điều chỉnh FOV động theo trạng thái nhân vật — đặc trưng WuWa/Genshin.
/// Tăng FOV khi sprint/dash/attack, giảm về combat thường.
/// </summary>
public class DynamicFOVController : MonoBehaviour
{
    [Header("Cinemachine")]
    [SerializeField] private CinemachineCamera _vcam;

    [Header("FOV Settings")]
    [SerializeField] private float _combatFOV = 50f;
    [SerializeField] private float _sprintFOV = 60f;
    [SerializeField] private float _dashFOV = 65f;
    [SerializeField] private float _attackFOV = 55f;
    [SerializeField] private float _lerpSpeed = 5f;

    [Header("Detection")]
    [SerializeField] private PlayerController _playerController;
    [SerializeField] private float _sprintSpeedThreshold = 5f;

    private float _targetFOV;

    private void Awake()
    {
        if (_vcam == null)
            _vcam = GetComponent<CinemachineCamera>();

        if (_playerController == null)
            _playerController = FindFirstObjectByType<PlayerController>();

        _targetFOV = _combatFOV;
    }

    private void Update()
    {
        if (_vcam == null || _playerController == null) return;

        _targetFOV = CalculateTargetFOV();
        var lens = _vcam.Lens;
        float newFOV = Mathf.Lerp(lens.FieldOfView, _targetFOV, _lerpSpeed * Time.deltaTime);
        lens.FieldOfView = newFOV;
        _vcam.Lens = lens;
    }

    private float CalculateTargetFOV()
    {
        // Check dash state
        if (_playerController.CurrentState is PlayerDashState || _playerController.CurrentState is PlayerAirDashState)
            return _dashFOV;

        // Check attack state
        if (_playerController.CurrentState is PlayerAttackState)
            return _attackFOV;

        // Check sprint speed
        Vector3 velocity = _playerController.Velocity;
        float horizontalSpeed = new Vector2(velocity.x, velocity.z).magnitude;
        if (horizontalSpeed > _sprintSpeedThreshold)
            return _sprintFOV;

        return _combatFOV;
    }
}
