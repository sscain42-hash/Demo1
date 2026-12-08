using UnityEngine;

public class PlayerComboEngine : ComboEngineBase
{
    private readonly PlayerController _player;

    public PlayerComboEngine(PlayerController player, Animator animator)
        : base(player, animator)
    {
        _player = player;

        // 🔥 Hook khi player bị parry (dù player thường không bị parry)
        OnParriedByTarget += HandleParried;
    }

    private void HandleParried(GameObject parrier)
    {
        Debug.Log($"[PlayerComboEngine] Player bị parry bởi {parrier?.name}");
        HitStopSystem.Instance.Trigger(0.1f, 0.05f);
        // Có thể thêm stagger, VFX, SFX tại đây
    }

    protected override bool SupportsParry => true;
    protected override bool SupportsDashCancel => true;
    protected override bool SupportsJumpCancel => true;

    protected override Transform GetSwordTransform() => _player.SwordTransform;

    // Trúng mục tiêu trên không → nâng nhẹ để giữ độ cao tấn công (RoR2-style hit pop)
    // Giá trị tune trong PlayerController → Combat Feel → Hit Lift Velocity
    protected override void OnLandedHit()
    {
        if (_player.IsGroundedRaw) return;
        if (_player.JumpVelocity < _player.HitLiftVelocity)
            _player.JumpVelocity = _player.HitLiftVelocity;
    }

    protected override Vector3 ResolveAimDirection(ActionWindow window, Vector3 fallback)
    {
        // Mọi Step đều lao theo hướng crosshair (fallback = GetCameraAimDirection),
        // không soft-lock sang target.
        return fallback;
    }

    protected override void ApplyRotationForStep(Vector3 aimDirection)
    {
        if (_player.Model == null || aimDirection == Vector3.zero) return;

        // Model chỉ xoay theo yaw — aimDirection có thể có Y (địa hình/crosshair
        // cao/thấp), flatten để nhân vật không bị ngửa/ngửa theo pitch.
        Vector3 flatAim = aimDirection;
        flatAim.y = 0f;
        if (flatAim.sqrMagnitude < 0.001f) return;

        float beforeY = _player.transform.position.y;
        _player.Model.rotation = Quaternion.LookRotation(flatAim);
        float afterY = _player.transform.position.y;

        if (Mathf.Abs(afterY - beforeY) > 0.001f)
        {
            Vector3 posFixed = _player.transform.position;
            posFixed.y = beforeY;
            _player.transform.position = posFixed;
        }
    }
}
