using UnityEngine;

namespace Demo1.VFX
{
    /// <summary>
    /// Preset cho SwordMeshTrail (tương đương "Preset" trong HS_Sword Mesh Trail).
    /// Create > Demo1 > VFX > Sword Trail Preset
    /// Khi gán preset vào SwordMeshTrail, các giá trị sẽ được COPY sang component (có thể chỉnh riêng sau đó).
    /// </summary>
    [CreateAssetMenu(fileName = "SwordTrailPreset", menuName = "Demo1/VFX/Sword Trail Preset")]
    public class SwordTrailPreset : ScriptableObject
    {
        [Header("Trail")]
        public Material trailMaterial;
        [Tooltip("Tên property float trong shader dùng để dissolve.")]
        public string dissolvePropertyName = "_Dissolve";
        [Range(0f, 1f), Tooltip("Mức dissolve tại cuối vòng đời của trail (0 = tắt dissolve).")]
        public float maximumDissolve = 0f;
        [Min(0.01f)] public float trailLifetime = 0.25f;
        [Min(0f), Tooltip("Khoảng cách tối thiểu giữa 2 section (đơn vị world).")]
        public float minimumSectionDistance = 0.015f;
        [Min(0f), Tooltip("Thời gian tối thiểu giữa 2 lần lấy mẫu (0 = mỗi frame).")]
        public float sampleInterval = 0f;
        [Range(2, 16), Tooltip("Số đỉnh ngang bề rộng trail (2 = chỉ 2 cạnh).")]
        public int linesAlongTrail = 2;

        [Header("Fade")]
        public bool fadeAlphaOverLifetime = true;
        public AnimationCurve alphaOverLifetime = new AnimationCurve(
            new Keyframe(0f, 1f), new Keyframe(1f, 0f));
        [Tooltip("Màu nhân thêm theo tuổi của section (0 = mới, 1 = cũ).")]
        public Gradient colorOverLifetime = DefaultGradient();

        [Header("Start")]
        public bool startActive = false;
        public bool clearPreviousTrailOnStart = true;

        [Header("Stop")]
        [Tooltip("Sau StopTrail vẫn tiếp tục ghi điểm trong stopSampleDuration giây.")]
        public bool continueSamplingAfterStop = true;
        [Min(0f)] public float stopSampleDuration = 0.12f;

        [Header("Low FPS Curve Smoothing")]
        public bool smoothLowFps = true;
        [Min(0.001f), Tooltip("Khoảng cách tối đa giữa 2 section sau khi làm mượt.")]
        public float maximumSmoothedSection = 0.08f;
        [Range(0, 32)] public int maxIntermediateSections = 8;

        // ------------------------------------------------------------ copy qua lại với component
        public void ApplyTo(SwordMeshTrail t)
        {
            if (!t) return;
            t.trailMaterial = trailMaterial;
            t.dissolvePropertyName = dissolvePropertyName;
            t.maximumDissolve = maximumDissolve;
            t.trailLifetime = trailLifetime;
            t.minimumSectionDistance = minimumSectionDistance;
            t.sampleInterval = sampleInterval;
            t.linesAlongTrail = linesAlongTrail;
            t.fadeAlphaOverLifetime = fadeAlphaOverLifetime;
            t.alphaOverLifetime = CloneCurve(alphaOverLifetime);
            t.colorOverLifetime = CloneGradient(colorOverLifetime);
            t.startActive = startActive;
            t.clearPreviousTrailOnStart = clearPreviousTrailOnStart;
            t.continueSamplingAfterStop = continueSamplingAfterStop;
            t.stopSampleDuration = stopSampleDuration;
            t.smoothLowFps = smoothLowFps;
            t.maximumSmoothedSection = maximumSmoothedSection;
            t.maxIntermediateSections = maxIntermediateSections;
        }

        public void CopyFrom(SwordMeshTrail t)
        {
            if (!t) return;
            trailMaterial = t.trailMaterial;
            dissolvePropertyName = t.dissolvePropertyName;
            maximumDissolve = t.maximumDissolve;
            trailLifetime = t.trailLifetime;
            minimumSectionDistance = t.minimumSectionDistance;
            sampleInterval = t.sampleInterval;
            linesAlongTrail = t.linesAlongTrail;
            fadeAlphaOverLifetime = t.fadeAlphaOverLifetime;
            alphaOverLifetime = CloneCurve(t.alphaOverLifetime);
            colorOverLifetime = CloneGradient(t.colorOverLifetime);
            startActive = t.startActive;
            clearPreviousTrailOnStart = t.clearPreviousTrailOnStart;
            continueSamplingAfterStop = t.continueSamplingAfterStop;
            stopSampleDuration = t.stopSampleDuration;
            smoothLowFps = t.smoothLowFps;
            maximumSmoothedSection = t.maximumSmoothedSection;
            maxIntermediateSections = t.maxIntermediateSections;
        }

        static AnimationCurve CloneCurve(AnimationCurve c)
            => c == null ? new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0f)) : new AnimationCurve(c.keys);

        static Gradient CloneGradient(Gradient g)
        {
            if (g == null) return DefaultGradient();
            var n = new Gradient();
            n.SetKeys(g.colorKeys, g.alphaKeys);
            n.mode = g.mode;
            return n;
        }

        static Gradient DefaultGradient()
        {
            var g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
            return g;
        }
    }
}
