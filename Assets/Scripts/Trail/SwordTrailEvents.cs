using UnityEngine;

namespace Demo1.VFX
{
    /// <summary>
    /// Đặt cùng GameObject với Animator. Animation Event chỉ gọi được hàm trên object có Animator,
    /// nên script này chuyển tiếp sang các SwordMeshTrail (kiếm, tay, chân...).
    /// Animation Event dùng được:
    ///   SlashTrailOn / SlashTrailOff                 -> bật/tắt TẤT CẢ trail
    ///   SlashTrailOnIndex(int) / SlashTrailOffIndex(int)  -> bật/tắt trail thứ N
    ///   SlashTrailPulse(float giây)                  -> bật rồi tự tắt sau N giây
    /// </summary>
    public class SwordTrailEvents : MonoBehaviour
    {
        public SwordMeshTrail[] trails;

        void Reset() => trails = GetComponentsInChildren<SwordMeshTrail>(true);

        public void SlashTrailOn()  { foreach (var t in trails) if (t) t.StartTrail(); }
        public void SlashTrailOff() { foreach (var t in trails) if (t) t.StopTrail(); }

        public void SlashTrailOnIndex(int index)  { if (Valid(index)) trails[index].StartTrail(); }
        public void SlashTrailOffIndex(int index) { if (Valid(index)) trails[index].StopTrail(); }

        public void SlashTrailPulse(float seconds)
        {
            foreach (var t in trails) if (t) t.StartTrailForSeconds(seconds);
        }

        bool Valid(int i) => trails != null && i >= 0 && i < trails.Length && trails[i];
    }
}
