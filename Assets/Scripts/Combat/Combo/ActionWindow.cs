using UnityEngine;
using System.Collections.Generic;

[System.Serializable]
public class ActionWindow
{
    [SerializeField] public string actionName;
    [SerializeField, Range(0, 1)] public float startTime;
    [SerializeField, Range(0, 1)] public float endTime;

    [Header("VFX Transform Settings")]
    [SerializeField] public bool enableVFX;
    [SerializeField] public TransformData vfxTransform = TransformData.Default;

    [Header("Movement Step (theo hướng input, không input thì hướng mặt)")]
    public Vector3 targetDistance;

    // 🔥 Lunge settings — các asset AttackData đã serialize sẵn các field này từ trước
    // (giữ lại đúng tên để không mất dữ liệu khi asset được lưu lại trong Editor).
    // State lunge riêng (PlayerLungeState) dùng config trên PlayerController;
    // các giá trị ở đây là mặc định tham khảo theo từng window Step/Lunge.
    [Header("Lunge Settings")]
    [Tooltip("Tầm lao tối đa tới mục tiêu")]
    public float lungeRange = 5f;

    [Tooltip("Dừng cách mục tiêu khoảng này")]
    public float stopRange = 1f;

    [Tooltip("Bán kính tìm mục tiêu khi lao")]
    [Range(0f, 2f)]
    public float lungeRadius = 0.35f;

    [Tooltip("Tự tìm mục tiêu gần nhất để lao về phía đó")]
    public bool lungeSeekTarget = true;

    [Tooltip("Easing quãng đường lao (0 → 1): vọt nhanh lúc đầu, giảm tốc về điểm dừng")]
    public AnimationCurve lungeEase = new AnimationCurve(
        new Keyframe(0f, 0f, 0f, 2.5f),
        new Keyframe(1f, 1f, 0f, 0f));

    [Header("HitBox Settings (OverlapBox)")]
    public Vector3 hitBoxSize = new Vector3(1.5f, 1.5f, 2f);
    public Vector3 hitBoxOffset = new Vector3(0f, 1f, 1.5f);
    public LayerMask targetLayer;

    [SerializeField] public List<AnimationEvent> eventEffects = new List<AnimationEvent>();

    [HideInInspector] public bool eventTriggered;

    public void ResetRuntime()
    {
        eventTriggered = false;
    }

    public bool IsInside(float normalizedTime)
        => normalizedTime >= startTime && normalizedTime <= endTime;
}

