using System;
using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(fileName = "NewAttackData", menuName = "Combat/Attack Data")]
public class AttackData : ScriptableObject
{
    public string animationName;
    
    [Header("Root Motion")]
    [Tooltip("Nếu true, animation sẽ dùng root motion để di chuyển nhân vật")]
    public bool useRootMotion = true;

    [Tooltip("Hệ số nhân root motion. 1 = giữ nguyên, 0.5 = giảm nửa")]
    [Range(0f, 2f)]
    public float rootMotionMultiplier = 1f;

    [Header("Lunge")]
    [Tooltip("Bật: bấm đánh khi địch trong tầm lunge (PlayerController.LungeRange) nhưng ngoài tầm đánh sẽ tự lao tới trước rồi mới đánh. Tắt: đánh ngay tại chỗ, không lunge mở màn cho đòn này. Chỉ áp dụng khi PlayerController.LungeBeforeAttack đang bật.")]
    public bool useLungeBeforeAttack = true;

    public List<ActionWindow> windows = new List<ActionWindow>();
    
    // Thêm vào ScriptableObject chứa dữ liệu đòn đánh của bạn
    [Header("Screen Shake")]
    public bool useScreenShake = true;
    public float shakeForce = 0.2f; // Đòn đánh thường nên để từ 0.1 - 0.3

    [Header("Camera Effect Settings")]
    public bool enableCameraZoom = false; // Tích chọn nếu chiêu này cần Zoom

    [Header("Intent-Based State Locking (Wuthering Waves/DMC Style)")]
    [Tooltip("Nếu true, đòn đánh sẽ LOCK nhân vật xuống đất trong suốt active/recovery")]
    public bool isGroundLocked = true;

    [Tooltip("Nếu true, cho phép chuyển sang Airborne khi có input nhảy hoặc hất tung")]
    public bool allowAirTransition = false;

    [Tooltip("Ngưỡng velocity Y để kích hoạt hất tung (launch hit)")]
    [Range(0f, 20f)]
    public float launchVelocityThreshold = 8f;

    [Tooltip("Ngưỡng rơi từ trên cao để bỏ ground lock (rơi hẳn khỏi vách đá)")]
    [Range(0f, 10f)]
    public float stepDownHeightThreshold = 2f;

    [Tooltip("Ngưỡng rơi tự do để cho phép chuyển sang Airborne (rơi nhẹ vẫn lock)")]
    [Range(0f, 2f)]
    public float fallHeightThreshold = 0.8f;

}

/// <summary>
/// Vẽ gizmo cho các ActionWindow "HitBox" của attack đang chạy.
/// Gọi từ OnDrawGizmos của MonoBehaviour sở hữu combo engine — chỉ hiển thị trong Play mode.
/// </summary>
public static class HitboxGizmoUtility
{
    private static readonly Color ActiveColor = new Color(1f, 0.25f, 0.2f, 0.9f);
    private static readonly Color UpcomingColor = new Color(1f, 0.25f, 0.2f, 0.15f);

    public static void DrawHitboxWindows(Transform actor, AttackData data, float normalizedTime)
    {
        if (!Application.isPlaying || actor == null || data?.windows == null) return;
        if (normalizedTime < 0f) return; // không có attack anim đang chạy

        foreach (var window in data.windows)
        {
            if (window == null || window.actionName != "HitBox") continue;
            if (window.hitBoxSize == Vector3.zero) continue;

            bool isActive = window.IsInside(normalizedTime);
            Gizmos.color = isActive ? ActiveColor : UpcomingColor;

            Vector3 center = actor.TransformPoint(window.hitBoxOffset);
            Gizmos.matrix = Matrix4x4.TRS(center, actor.rotation, Vector3.one);
            Gizmos.DrawWireCube(Vector3.zero, window.hitBoxSize);
        }

        Gizmos.matrix = Matrix4x4.identity;
    }
}


