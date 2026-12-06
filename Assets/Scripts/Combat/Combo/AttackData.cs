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
    public List<ActionWindow> windows = new List<ActionWindow>();
    // Thêm vào ScriptableObject chứa dữ liệu đòn đánh của bạn
    [Header("Screen Shake")]
    public bool useScreenShake = true;
    public float shakeForce = 0.2f; // Đòn đánh thường nên để từ 0.1 - 0.3

    [Header("Camera Effect Settings")]
    public bool enableCameraZoom = false; // Tích chọn nếu chiêu này cần Zoom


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


