using UnityEngine;

/// <summary>
/// Provider bình thường — PlayerController pick provider Priority cao nhất khi nhiều cái active.
/// </summary>
public interface IVelocityProvider
{
    Vector3 GetVelocityModifier();
    bool IsActive { get; }
    int Priority { get; }
}

/// <summary>
/// MARKER INTERFACE — Provider "độc quyền".
/// 
/// Khi active:
///   - Bypass toàn bộ provider khác (kể cả Priority cao hơn)
///   - Bypass gravity (jumpVelocity = 0)
///   - Apply trực tiếp velocity, không qua fallback movement
/// 
/// Dùng cho: ParryMovement, SmartLunge, Knockback, GrapplingHook, 
/// Teleport, Dash đặc biệt... bất cứ thứ gì cần override hoàn toàn.
/// 
/// PlayerController KHÔNG cần biết class cụ thể — chỉ check marker này.
/// </summary>
public interface IExclusiveVelocityProvider : IVelocityProvider { }

/// <summary>
/// MARKER INTERFACE — Provider điều khiển cả trục Y trong lúc active.
///
/// Bình thường ApplyMovement cộng providerVelocity.y với _jumpVelocity (gravity).
/// Provider implement interface này (vd: Step window của combo) thì Y của nó
/// là authoritative — gravity không cộng thêm, cho phép lướt lên/xuống theo
/// hướng chỉ định mà không bị trọng lực triệt tiêu.
/// </summary>
public interface IStepAuthorityProvider : IVelocityProvider { }