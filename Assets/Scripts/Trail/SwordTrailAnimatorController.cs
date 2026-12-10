using UnityEngine;

namespace Demo1.VFX
{
    /// <summary>
    /// Helper component để điều khiển ProceduralSwordTrail từ Animation Event.
    /// Gắn vào nhân vật/weapon holder, rồi gán reference đến ProceduralSwordTrail component.
    /// 
    /// Animation Events có thể gọi:
    /// - TrailOn() / TrailOff() - bật/tắt trail index cụ thể
    /// - TrailOnAll() / TrailOffAll() - bật/tắt tất cả trails
    /// - TrailOnForSeconds(index, seconds) - bật trail index trong n giây
    /// </summary>
    public class SwordTrailAnimatorController : MonoBehaviour
    {
        [System.Serializable]
        public class TrailReference
        {
            [Tooltip("Tên định danh cho trail (dùng để gọi theo name thay vì index).")]
            public string name;
            
            [Tooltip("Reference đến ProceduralSwordTrail component.")]
            public ProceduralSwordTrail trail;
        }
        
        [Header("Trail References")]
        [Tooltip("Danh sách các trail được điều khiển bởi component này.")]
        public TrailReference[] trails;
        
        [Header("Default Behavior")]
        [Tooltip("Tự động tắt tất cả trails khi component disable (khi đổi animation/state).")]
        public bool autoStopOnDisable = true;
        
        #region Public API - Index-based
        
        /// <summary>Bật trail theo index (0-based).</summary>
        public void TrailOn(int index)
        {
            if (index >= 0 && index < trails.Length && trails[index].trail != null)
                trails[index].trail.StartTrail();
        }
        
        /// <summary>Tắt trail theo index.</summary>
        public void TrailOff(int index)
        {
            if (index >= 0 && index < trails.Length && trails[index].trail != null)
                trails[index].trail.StopTrail();
        }
        
        /// <summary>Xóa trail theo index ngay lập tức.</summary>
        public void TrailClear(int index)
        {
            if (index >= 0 && index < trails.Length && trails[index].trail != null)
                trails[index].trail.ClearTrail();
        }
        
        /// <summary>Bật trail index trong n giây rồi tự tắt.</summary>
        public void TrailOnForSeconds(int index, float seconds)
        {
            if (index >= 0 && index < trails.Length && trails[index].trail != null)
                trails[index].trail.StartTrailForSeconds(seconds);
        }
        
        #endregion
        
        #region Public API - Name-based
        
        /// <summary>Bật trail theo tên.</summary>
        public void TrailOn(string name)
        {
            var trail = FindTrail(name);
            if (trail != null) trail.StartTrail();
        }
        
        /// <summary>Tắt trail theo tên.</summary>
        public void TrailOff(string name)
        {
            var trail = FindTrail(name);
            if (trail != null) trail.StopTrail();
        }
        
        /// <summary>Xóa trail theo tên.</summary>
        public void TrailClear(string name)
        {
            var trail = FindTrail(name);
            if (trail != null) trail.ClearTrail();
        }
        
        /// <summary>Bật trail tên trong n giây.</summary>
        public void TrailOnForSeconds(string name, float seconds)
        {
            var trail = FindTrail(name);
            if (trail != null) trail.StartTrailForSeconds(seconds);
        }
        
        #endregion
        
        #region Public API - All Trails
        
        /// <summary>Bật tất cả trails.</summary>
        public void TrailOnAll()
        {
            foreach (var t in trails)
            {
                if (t.trail != null) t.trail.StartTrail();
            }
        }
        
        /// <summary>Tắt tất cả trails.</summary>
        public void TrailOffAll()
        {
            foreach (var t in trails)
            {
                if (t.trail != null) t.trail.StopTrail();
            }
        }
        
        /// <summary>Xóa tất cả trails.</summary>
        public void TrailClearAll()
        {
            foreach (var t in trails)
            {
                if (t.trail != null) t.trail.ClearTrail();
            }
        }
        
        #endregion
        
        #region Animation Event Friendly (no params)
        
        /// <summary>Bắt đầu trail đầu tiên (dùng cho Animation Event không có param).</summary>
        public void TrailOn() => TrailOn(0);
        
        /// <summary>Dừng trail đầu tiên.</summary>
        public void TrailOff() => TrailOff(0);
        
        /// <summary>Xóa trail đầu tiên.</summary>
        public void TrailClear() => TrailClear(0);
        
        #endregion
        
        #region Lifecycle
        
        void OnDisable()
        {
            if (autoStopOnDisable)
            {
                TrailOffAll();
            }
        }
        
        #endregion
        
        #region Helpers
        
        ProceduralSwordTrail FindTrail(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            
            foreach (var t in trails)
            {
                if (t.name == name && t.trail != null)
                    return t.trail;
            }
            return null;
        }
        
        #endregion
    }
}
