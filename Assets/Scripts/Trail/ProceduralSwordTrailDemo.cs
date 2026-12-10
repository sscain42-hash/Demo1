using UnityEngine;

#if UNITY_EDITOR
using UnityEditor;
#endif

namespace Demo1.VFX
{
    /// <summary>
    /// Demo script để test ProceduralSwordTrail.
    /// Gắn vào object có trail, dùng phím Space để bật/tắt trail thủ công.
    /// </summary>
    public class ProceduralSwordTrailDemo : MonoBehaviour
    {
        [Header("Trail Reference")]
        [Tooltip("Reference đến ProceduralSwordTrail component.")]
        public ProceduralSwordTrail trail;
        
        [Header("Auto Swing Demo")]
        [Tooltip("Tự động swing demo (kiếm xoay tự động).")]
        public bool autoSwing = true;
        
        [Tooltip("Tốc độ xoay (độ/giây).")]
        public float swingSpeed = 180f;
        
        [Tooltip("Góc swing (từ -angle đến +angle).")]
        public float swingAngle = 45f;
        
        [Tooltip("Khoảng thời gian giữa các swing.")]
        public float swingInterval = 1.5f;
        
        private float _swingTimer;
        private bool _swinging;
        private float _currentAngle;
        private float _swingDirection = 1f;
        
        void Start()
        {
            if (trail == null)
                trail = GetComponent<ProceduralSwordTrail>();
        }
        
        void Update()
        {
            // Manual control with Space
            if (Input.GetKeyDown(KeyCode.Space))
            {
                if (trail.IsActive)
                    trail.StopTrail();
                else
                    trail.StartTrail();
            }
            
            // Clear with C
            if (Input.GetKeyDown(KeyCode.C))
            {
                trail.ClearTrail();
            }
            
            // Auto swing demo
            if (autoSwing)
            {
                UpdateAutoSwing();
            }
        }
        
        void UpdateAutoSwing()
        {
            _swingTimer -= Time.deltaTime;
            
            if (_swingTimer <= 0f && !_swinging)
            {
                // Start new swing
                _swinging = true;
                _currentAngle = -swingAngle;
                _swingDirection = 1f;
                trail.StartTrail();
            }
            
            if (_swinging)
            {
                // Rotate sword
                float delta = swingSpeed * Time.deltaTime * _swingDirection;
                _currentAngle += delta;
                
                // Apply rotation
                transform.localRotation = Quaternion.Euler(0f, _currentAngle, 0f);
                
                // Check swing end
                if (_currentAngle >= swingAngle)
                {
                    _swinging = false;
                    _swingTimer = swingInterval;
                    trail.StopTrail();
                }
            }
        }
        
#if UNITY_EDITOR
        void OnGUI()
        {
            GUILayout.BeginArea(new Rect(10, 10, 300, 200));
            GUILayout.Label("Procedural Sword Trail Demo", EditorStyles.boldLabel);
            GUILayout.Space(10);
            GUILayout.Label("Controls:");
            GUILayout.Label("Space - Toggle trail");
            GUILayout.Label("C - Clear trail");
            GUILayout.Space(10);
            GUILayout.Label($"State: {trail.CurrentState}");
            GUILayout.Label($"Samples: {GetSampleCount()}");
            GUILayout.EndArea();
        }
#endif
        
        int GetSampleCount()
        {
            // Access private field via reflection for demo only
            var field = typeof(ProceduralSwordTrail).GetField("_rawSamples",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            if (field != null)
            {
                var list = field.GetValue(trail) as System.Collections.IList;
                return list?.Count ?? 0;
            }
            return 0;
        }
    }
}
