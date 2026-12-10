using UnityEngine;

namespace Demo1.VFX
{
    /// <summary>
    /// Preset configuration cho ProceduralSwordTrail.
    /// Tạo preset để dễ dàng áp dụng các style trail khác nhau (glowing thin, standard slash, v.v.).
    /// 
    /// Usage:
    /// 1. Create > Demo1 > VFX > Procedural Sword Trail Preset
    /// 2. Cấu hình các giá trị trong Inspector
    /// 3. Gán preset vào ProceduralSwordTrail và gọi ApplyPreset()
    /// </summary>
    [CreateAssetMenu(fileName = "NewTrailPreset", menuName = "Demo1/VFX/Procedural Sword Trail Preset")]
    public class ProceduralSwordTrailPreset : ScriptableObject
    {
        [Header("Trail Settings")]
        public Material trailMaterial;
        public float lifetime = 0.35f;
        public float minSampleDistance = 0.015f;
        public float sampleInterval = 0f;
        [Range(2, 16)] public int linesAcrossTrail = 2;
        public ProceduralSwordTrail.TrailSpace spaceMode = ProceduralSwordTrail.TrailSpace.World;

        [Header("Fan Pivot")]
        public bool useFanPivot = false;
        public Transform fanPivot;
        public float minFanDiameter = 4f;

        [Header("Smoothing")]
        public bool enableSmoothing = true;
        public ProceduralSwordTrail.SmoothingMode smoothingMode = ProceduralSwordTrail.SmoothingMode.CatmullRom;
        [Range(0.1f, 2f)] public float bezierTension = 0.7f;
        [Range(0f, 0.95f)] public float inputSmoothing = 0.5f;
        public float maxSmoothedDistance = 0.08f;
        [Range(0, 32)] public int maxIntermediatePoints = 8;
        
        [Header("Fade & Taper")]
        public bool fadeAlphaOverLifetime = true;
        public AnimationCurve alphaOverLifetime = new AnimationCurve(
            new Keyframe(0f, 1f),
            new Keyframe(1f, 0f));
        public bool taperWidth = true;
        [Range(0f, 1f)] public float tailWidthRatio = 0.3f;
        
        [Header("Color")]
        public Gradient colorOverLifetime = new Gradient();
        
        [Header("Stop & Fade")]
        public float fadeOutDuration = 0.2f;
        
        [Header("Performance")]
        public bool useUnscaledTime = false;
        public string dissolvePropertyName = "_Dissolve";
        [Range(0f, 1f)] public float dissolveValue = 0f;
        
        #region Apply/Copy
        
        public void ApplyTo(ProceduralSwordTrail trail)
        {
            if (trail == null) return;
            
            trail.trailMaterial = trailMaterial;
            trail.lifetime = lifetime;
            trail.minSampleDistance = minSampleDistance;
            trail.sampleInterval = sampleInterval;
            trail.linesAcrossTrail = linesAcrossTrail;
            trail.spaceMode = spaceMode;
            trail.useFanPivot = useFanPivot;
            trail.fanPivot = fanPivot;
            trail.minFanDiameter = minFanDiameter;

            trail.enableSmoothing = enableSmoothing;
            trail.smoothingMode = smoothingMode;
            trail.bezierTension = bezierTension;
            trail.inputSmoothing = inputSmoothing;
            trail.maxSmoothedDistance = maxSmoothedDistance;
            trail.maxIntermediatePoints = maxIntermediatePoints;
            
            trail.fadeAlphaOverLifetime = fadeAlphaOverLifetime;
            trail.alphaOverLifetime = CloneCurve(alphaOverLifetime);
            trail.taperWidth = taperWidth;
            trail.tailWidthRatio = tailWidthRatio;
            
            trail.colorOverLifetime = CloneGradient(colorOverLifetime);
            
            trail.fadeOutDuration = fadeOutDuration;
            
            trail.useUnscaledTime = useUnscaledTime;
            trail.dissolvePropertyName = dissolvePropertyName;
            trail.dissolveValue = dissolveValue;
        }
        
        public void CopyFrom(ProceduralSwordTrail trail)
        {
            if (trail == null) return;
            
            trailMaterial = trail.trailMaterial;
            lifetime = trail.lifetime;
            minSampleDistance = trail.minSampleDistance;
            sampleInterval = trail.sampleInterval;
            linesAcrossTrail = trail.linesAcrossTrail;
            spaceMode = trail.spaceMode;
            useFanPivot = trail.useFanPivot;
            fanPivot = trail.fanPivot;
            minFanDiameter = trail.minFanDiameter;

            enableSmoothing = trail.enableSmoothing;
            smoothingMode = trail.smoothingMode;
            bezierTension = trail.bezierTension;
            inputSmoothing = trail.inputSmoothing;
            maxSmoothedDistance = trail.maxSmoothedDistance;
            maxIntermediatePoints = trail.maxIntermediatePoints;
            
            fadeAlphaOverLifetime = trail.fadeAlphaOverLifetime;
            alphaOverLifetime = CloneCurve(trail.alphaOverLifetime);
            taperWidth = trail.taperWidth;
            tailWidthRatio = trail.tailWidthRatio;
            
            colorOverLifetime = CloneGradient(trail.colorOverLifetime);
            
            fadeOutDuration = trail.fadeOutDuration;
            
            useUnscaledTime = trail.useUnscaledTime;
            dissolvePropertyName = trail.dissolvePropertyName;
            dissolveValue = trail.dissolveValue;
        }
        
        static AnimationCurve CloneCurve(AnimationCurve c)
        {
            if (c == null) return new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0f));
            return new AnimationCurve(c.keys);
        }
        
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
        
        #endregion
    }
}
