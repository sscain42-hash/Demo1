using UnityEngine;

/// <summary>
/// Preset cho sword trail — tương tự Epic Sword Slash Effects System.
/// Lưu cấu hình multi-layer, dissolve, alpha curve, particle settings.
/// </summary>
[CreateAssetMenu(fileName = "NewTrailPreset", menuName = "Combat/Sword Trail Preset")]
public class SwordTrailPreset : ScriptableObject
{
    [Header("Trail Configuration")]
    [Tooltip("Thời gian tồn tại trail (giây)")]
    public float trailLifetime = 0.4f;

    [Tooltip("Khoảng cách tối thiểu giữa các điểm trail (dài hơn = ít điểm hơn)")]
    public float minSectionDistance = 0.02f;

    [Tooltip("Số điểm tối đa cho trail dài")]
    public int maxSectionCount = 50;

    [Tooltip("Smooth curve khi FPS thấp — giảm nếu FPS thấp để tránh gấp khúc")]
    public float lowFpsSmoothing = 0.5f;

    [Header("Multi-Layer Settings")]
    public TrailLayer[] layers;

    [Header("Dissolve")]
    [Tooltip("Tên property dissolve trong shader (ví dụ: _Dissolve, _Alpha)")]
    public string dissolvePropertyName = "_Dissolve";

    [Tooltip("Dissolve start value (material có sẵn)")]
    public float dissolveStartValue = 1f;

    [Tooltip("Dissolve end value")]
    public float dissolveEndValue = 0f;

    [Tooltip("Kéo dài dissolve theo trail lifetime")]
    public AnimationCurve dissolveCurve = AnimationCurve.Linear(0f, 1f, 1f, 0f);

    [Header("Particle Effect")]
    [Tooltip("Spawn particle khi trail kích hoạt")]
    public GameObject particlePrefab;

    [Tooltip("Tần suất spawn particle (1 = mỗi frame, 0.5 = mỗi 2 frame)")]
    public float particleSpawnRate = 0.2f;

    [Tooltip("Offset spawn particle so với trail point")]
    public Vector3 particleOffset = Vector3.zero;

    [System.Serializable]
    public class TrailLayer
    {
        [Tooltip("Material cho layer này")]
        public Material material;

        [Tooltip("Màu sắc cho layer (nếu material có _Color property)")]
        public Color color = Color.white;

        [Tooltip("Alpha over lifetime curve")]
        public AnimationCurve alphaCurve = AnimationCurve.Linear(0f, 1f, 1f, 0f);

        [Tooltip("Offset UV tiling (cho texture scroll)")]
        public Vector2 uvTiling = Vector2.one;

        [Tooltip("Offset UV offset (cho texture scroll)")]
        public Vector2 uvOffset = Vector2.zero;

        [Tooltip("Xoay dọc theo hướng blade")]
        public bool followBladeDirection = true;
    }
}
