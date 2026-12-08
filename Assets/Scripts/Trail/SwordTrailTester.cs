using System.Collections;
using UnityEngine;

namespace Demo1.VFX
{
    /// <summary>
    /// Để test trail mà không cần animation: gắn vào một object (không phải chính kiếm cũng được),
    /// kéo "Swing Target" (kiếm hoặc pivot cha của kiếm) và "Trail" vào.
    /// Cứ mỗi "Interval" giây, target sẽ vung một vòng quanh trục đã chọn và bật trail.
    /// Chuột phải vào component > "Swing Once" để vung thử ngay (chạy trong Play Mode).
    /// </summary>
    public class SwordTrailTester : MonoBehaviour
    {
        public SwordMeshTrail trail;
        public Transform swingTarget;
        public Vector3 localAxis = Vector3.up;
        [Range(30, 360)] public float swingAngle = 220f;
        [Min(0.05f)] public float swingDuration = 0.3f;
        [Min(0.2f)] public float interval = 1.5f;
        public bool autoLoop = true;

        Quaternion startRot;
        bool swinging;

        void Start()
        {
            if (swingTarget) startRot = swingTarget.localRotation;
            if (autoLoop) StartCoroutine(Loop());
        }

        IEnumerator Loop()
        {
            while (true)
            {
                yield return new WaitForSeconds(interval);
                yield return Swing();
            }
        }

        [ContextMenu("Swing Once")]
        void SwingOnce()
        {
            if (Application.isPlaying && !swinging) StartCoroutine(Swing());
        }

        IEnumerator Swing()
        {
            if (!trail || !swingTarget) yield break;
            swinging = true;
            trail.StartTrail();

            float t = 0f;
            while (t < swingDuration)
            {
                t += Time.deltaTime;
                float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / swingDuration));
                swingTarget.localRotation = startRot * Quaternion.AngleAxis(swingAngle * k, localAxis);
                yield return null;
            }

            trail.StopTrail();
            yield return new WaitForSeconds(0.2f);
            swingTarget.localRotation = startRot;
            swinging = false;
        }
    }
}
