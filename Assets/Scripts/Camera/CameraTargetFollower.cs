using UnityEngine;

/// <summary>
/// Camera target follower — bám theo vị trí player nhưng KHÔNG inherit rotation.
/// Giống Genshin/WuWa: camera orbit độc lập với hướng nhân vật quay.
/// </summary>
public class CameraTargetFollower : MonoBehaviour
{
    [SerializeField] private Transform _playerTransform;
    [SerializeField] private Vector3 _offset = new Vector3(0, 1.4f, 0);
    [SerializeField] private float _positionDamping = 8f;

    private Vector3 _targetPosition;
    private Vector3 _currentVelocity;

    private void Awake()
    {
        if (_playerTransform == null)
        {
            var pc = FindFirstObjectByType<PlayerController>();
            if (pc != null) _playerTransform = pc.transform;
        }
    }

    private void LateUpdate()
    {
        if (_playerTransform == null) return;

        _targetPosition = _playerTransform.position + _offset;

        // Smooth follow position only — rotation stays fixed
        transform.position = Vector3.SmoothDamp(
            transform.position,
            _targetPosition,
            ref _currentVelocity,
            1f / _positionDamping
        );
    }
}
