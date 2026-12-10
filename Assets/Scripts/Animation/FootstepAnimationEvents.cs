using UnityEngine;

/// <summary>
/// Nhận AnimationEvent <c>FootL</c>/<c>FootR</c> từ các clip di chuyển
/// (vd: <c>2Hand-Sword-Run-Forward</c>).
///
/// Trước đây không có component nào trên GameObject chứa Animator nhận các event
/// này nên Console spam lỗi "AnimationEvent 'FootL'/'FootR' ... has no receiver"
/// mỗi bước chạy — làm phình console và chậm cả các query qua Unity MCP.
///
/// Gắn component này cùng GameObject với Animator. Để trống clip thì event vẫn
/// được nhận bình thường (im lặng); gán AudioClip để phát tiếng bước chân sau này.
/// </summary>
public class FootstepAnimationEvents : MonoBehaviour
{
    [Header("=== Footstep SFX (tuỳ chọn) ===")]
    [Tooltip("Tiếng bước chân cho cả hai chân (để trống = không phát tiếng).")]
    [field: SerializeField] public AudioClip FootstepClip { get; private set; }

    [Tooltip("Tiếng bước chân trái riêng; để trống thì dùng FootstepClip.")]
    [field: SerializeField] public AudioClip FootstepClipLeft { get; private set; }

    private AudioSource _audioSource;

    void Awake()
    {
        _audioSource = GetComponent<AudioSource>();
    }

    /// <summary>AnimationEvent từ clip: chân trái chạm đất.</summary>
    public void FootL()
    {
        PlayFootstep(FootstepClipLeft != null ? FootstepClipLeft : FootstepClip);
    }

    /// <summary>AnimationEvent từ clip: chân phải chạm đất.</summary>
    public void FootR()
    {
        PlayFootstep(FootstepClip);
    }

    void PlayFootstep(AudioClip clip)
    {
        if (clip == null || _audioSource == null) return;
        _audioSource.PlayOneShot(clip);
    }
}
