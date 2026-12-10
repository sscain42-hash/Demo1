#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

namespace Demo1.VFX.EditorTools
{
    [CustomEditor(typeof(ProceduralSwordTrail))]
    public class ProceduralSwordTrailEditor : Editor
    {
        void P(string name)
        {
            var p = serializedObject.FindProperty(name);
            if (p != null) EditorGUILayout.PropertyField(p, true);
        }
        
        static void Section(string title)
        {
            EditorGUILayout.Space(6);
            EditorGUILayout.LabelField(title, EditorStyles.boldLabel);
        }
        
        public override void OnInspectorGUI()
        {
            var trail = (ProceduralSwordTrail)target;
            serializedObject.Update();
            
            using (new EditorGUI.DisabledScope(true))
                EditorGUILayout.PropertyField(serializedObject.FindProperty("m_Script"));
            
            // ---------------- Preset
            Section("Preset");
            P("preset");
            serializedObject.ApplyModifiedProperties();
            
            using (new EditorGUILayout.HorizontalScope())
            using (new EditorGUI.DisabledScope(!trail.preset))
            {
                if (GUILayout.Button("Apply Preset"))
                {
                    Undo.RecordObject(trail, "Apply Trail Preset");
                    trail.ApplyPreset();
                    EditorUtility.SetDirty(trail);
                }
                if (GUILayout.Button("Save To Preset"))
                {
                    Undo.RecordObject(trail.preset, "Save Trail Preset");
                    trail.preset.CopyFrom(trail);
                    EditorUtility.SetDirty(trail.preset);
                    AssetDatabase.SaveAssets();
                }
            }
            serializedObject.Update();
            
            // ---------------- Quick Presets
            QuickPresetSection();
            
            // ---------------- Anchors
            Section("Weapon Anchors");
            P("basePoint");
            P("tipPoint");

            // ---------------- Generation Space
            Section("Generation Space");
            P("spaceMode");
            P("useFanPivot");
            using (new EditorGUI.DisabledScope(!trail.useFanPivot))
            {
                P("fanPivot");
                P("minFanDiameter");
            }

            // ---------------- Trail Settings
            Section("Trail Settings");
            P("trailMaterial");
            P("lifetime");
            P("minSampleDistance");
            P("sampleInterval");
            P("linesAcrossTrail");
            
            // ---------------- Smoothing
            Section("Smoothing");
            P("enableSmoothing");
            using (new EditorGUI.DisabledScope(!trail.enableSmoothing))
            {
                P("smoothingMode");
                if (trail.smoothingMode == ProceduralSwordTrail.SmoothingMode.CubicBezierVelocity)
                    P("bezierTension");
                P("inputSmoothing");
                P("maxSmoothedDistance");
                P("maxIntermediatePoints");
            }
            
            // ---------------- Fade & Taper
            Section("Fade & Taper");
            P("fadeAlphaOverLifetime");
            P("alphaOverLifetime");
            P("taperWidth");
            using (new EditorGUI.DisabledScope(!trail.taperWidth))
                P("tailWidthRatio");
            
            // ---------------- Color
            Section("Color Gradient");
            P("colorOverLifetime");
            
            // ---------------- Stop & Fade
            Section("Stop & Fade");
            P("fadeOutDuration");
            
            // ---------------- Performance
            Section("Performance");
            P("useUnscaledTime");
            P("dissolvePropertyName");
            P("dissolveValue");
            
            // ---------------- Debug
            Section("Debug");
            P("drawGizmos");
            P("startOnEnable");
            
            serializedObject.ApplyModifiedProperties();
            
            // ---------------- Test when playing
            if (Application.isPlaying)
            {
                Section("Test (Play Mode)");
                EditorGUILayout.LabelField("State", trail.CurrentState.ToString());
                EditorGUILayout.LabelField("Is Emitting", trail.IsEmitting.ToString());
                EditorGUILayout.LabelField("Is Active", trail.IsActive.ToString());
                
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("Start")) trail.StartTrail();
                    if (GUILayout.Button("Stop")) trail.StopTrail();
                    if (GUILayout.Button("Clear")) trail.ClearTrail();
                }
                Repaint();
            }
        }
        
        #region Quick Presets
        
        static void QuickPresetSection()
        {
            EditorGUILayout.Space(10);
            EditorGUILayout.LabelField("Quick Presets", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("Tạo preset nhanh cho các style trail phổ biến.", MessageType.Info);
            
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Glowing Thin Trail"))
                    CreateGlowingThinTrailPreset();
                if (GUILayout.Button("Standard Slash"))
                    CreateStandardSlashPreset();
                if (GUILayout.Button("Long Fade Trail"))
                    CreateLongFadeTrailPreset();
            }
        }
        
        static void CreateGlowingThinTrailPreset()
        {
            var preset = ScriptableObject.CreateInstance<ProceduralSwordTrailPreset>();
            preset.name = "GlowingThinTrail";
            
            // Style: vệt trắng phát sáng mỏng, fade nhanh
            preset.lifetime = 0.3f;
            preset.minSampleDistance = 0.01f;
            preset.sampleInterval = 0f;
            preset.linesAcrossTrail = 2;
            
            preset.enableSmoothing = true;
            preset.smoothingMode = ProceduralSwordTrail.SmoothingMode.CatmullRom;
            preset.bezierTension = 0.7f;
            preset.maxSmoothedDistance = 0.05f;
            preset.maxIntermediatePoints = 6;
            
            preset.fadeAlphaOverLifetime = true;
            preset.alphaOverLifetime = new AnimationCurve(
                new Keyframe(0f, 1f),
                new Keyframe(0.2f, 0.9f),
                new Keyframe(1f, 0f));
            for (int i = 0; i < preset.alphaOverLifetime.length; i++)
                preset.alphaOverLifetime.SmoothTangents(i, 0f);
            
            preset.taperWidth = true;
            preset.tailWidthRatio = 0.2f;
            
            // Color: trắng -> trắng xanh nhạt
            var colorGrad = new Gradient();
            colorGrad.SetKeys(
                new[] {
                    new GradientColorKey(Color.white, 0f),
                    new GradientColorKey(new Color(0.85f, 0.95f, 1f), 0.5f),
                    new GradientColorKey(new Color(0.7f, 0.85f, 1f), 1f)
                },
                new[] {
                    new GradientAlphaKey(1f, 0f),
                    new GradientAlphaKey(0.9f, 0.3f),
                    new GradientAlphaKey(0f, 1f)
                });
            preset.colorOverLifetime = colorGrad;
            
            preset.fadeOutDuration = 0.15f;
            
            preset.useUnscaledTime = false;
            preset.dissolvePropertyName = "";
            preset.dissolveValue = 0f;
            
            // Material additive
            preset.trailMaterial = CreateAdditiveMaterial(Color.white);
            
            SavePreset(preset, "Assets/Demo1/VFX/TrailPresets/GlowingThinTrail.asset");
        }
        
        static void CreateStandardSlashPreset()
        {
            var preset = ScriptableObject.CreateInstance<ProceduralSwordTrailPreset>();
            preset.name = "StandardSlash";
            
            preset.lifetime = 0.35f;
            preset.minSampleDistance = 0.015f;
            preset.sampleInterval = 0f;
            preset.linesAcrossTrail = 3;
            
            preset.enableSmoothing = true;
            preset.smoothingMode = ProceduralSwordTrail.SmoothingMode.CatmullRom;
            preset.bezierTension = 0.7f;
            preset.maxSmoothedDistance = 0.08f;
            preset.maxIntermediatePoints = 8;
            
            preset.fadeAlphaOverLifetime = true;
            preset.alphaOverLifetime = new AnimationCurve(
                new Keyframe(0f, 1f),
                new Keyframe(1f, 0f));
            
            preset.taperWidth = true;
            preset.tailWidthRatio = 0.4f;
            
            var colorGrad = new Gradient();
            colorGrad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
            preset.colorOverLifetime = colorGrad;
            
            preset.fadeOutDuration = 0.2f;
            
            preset.useUnscaledTime = false;
            preset.dissolvePropertyName = "_Dissolve";
            preset.dissolveValue = 0f;
            
            preset.trailMaterial = null; // Dùng material mặc định
            
            SavePreset(preset, "Assets/Demo1/VFX/TrailPresets/StandardSlash.asset");
        }
        
        static void CreateLongFadeTrailPreset()
        {
            var preset = ScriptableObject.CreateInstance<ProceduralSwordTrailPreset>();
            preset.name = "LongFadeTrail";
            
            preset.lifetime = 0.6f;
            preset.minSampleDistance = 0.02f;
            preset.sampleInterval = 0f;
            preset.linesAcrossTrail = 4;
            
            preset.enableSmoothing = true;
            preset.smoothingMode = ProceduralSwordTrail.SmoothingMode.CatmullRom;
            preset.bezierTension = 0.7f;
            preset.maxSmoothedDistance = 0.1f;
            preset.maxIntermediatePoints = 10;
            
            preset.fadeAlphaOverLifetime = true;
            preset.alphaOverLifetime = new AnimationCurve(
                new Keyframe(0f, 1f),
                new Keyframe(0.5f, 0.7f),
                new Keyframe(1f, 0f));
            for (int i = 0; i < preset.alphaOverLifetime.length; i++)
                preset.alphaOverLifetime.SmoothTangents(i, 0f);
            
            preset.taperWidth = true;
            preset.tailWidthRatio = 0.5f;
            
            var colorGrad = new Gradient();
            colorGrad.SetKeys(
                new[] {
                    new GradientColorKey(new Color(1f, 0.8f, 0.5f), 0f),
                    new GradientColorKey(new Color(1f, 0.5f, 0.2f), 1f)
                },
                new[] {
                    new GradientAlphaKey(1f, 0f),
                    new GradientAlphaKey(0.8f, 0.3f),
                    new GradientAlphaKey(0f, 1f)
                });
            preset.colorOverLifetime = colorGrad;
            
            preset.fadeOutDuration = 0.3f;
            
            preset.useUnscaledTime = false;
            preset.dissolvePropertyName = "";
            preset.dissolveValue = 0f;
            
            preset.trailMaterial = CreateAdditiveMaterial(new Color(1f, 0.8f, 0.5f));
            
            SavePreset(preset, "Assets/Demo1/VFX/TrailPresets/LongFadeTrail.asset");
        }
        
        static Material CreateAdditiveMaterial(Color color)
        {
            Shader shader = Shader.Find("Custom/GlowingTrail");
            if (shader == null) shader = Shader.Find("Mobile/Particles/Additive");
            if (shader == null) shader = Shader.Find("Particles/Additive");
            
            var mat = new Material(shader);
            mat.color = color;
            if (mat.HasProperty("_EmissionColor"))
                mat.SetColor("_EmissionColor", color * 1.5f);
            if (mat.HasProperty("_EmissionIntensity"))
                mat.SetFloat("_EmissionIntensity", 1.5f);
            
            return mat;
        }
        
        static void SavePreset(ProceduralSwordTrailPreset preset, string path)
        {
            EnsureFolderExists("Assets/Demo1/VFX/TrailPresets");
            
            AssetDatabase.CreateAsset(preset, path);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"[ProceduralSwordTrail] Created preset: {path}");
            Selection.activeObject = preset;
        }
        
        static void EnsureFolderExists(string path)
        {
            string[] parts = path.Split('/');
            string current = "";
            
            for (int i = 0; i < parts.Length - 1; i++)
            {
                current = string.IsNullOrEmpty(current) ? parts[i] : current + "/" + parts[i];
                if (!AssetDatabase.IsValidFolder(current))
                {
                    string parent = i == 0 ? "" : current.Substring(0, current.LastIndexOf('/'));
                    string folder = parts[i];
                    AssetDatabase.CreateFolder(parent, folder);
                }
            }
        }
        
        #endregion
        
        #region Menu Items
        
        [MenuItem("Tools/Combat/Create Glowing Thin Trail Preset")]
        static void MenuCreateGlowingThinTrail() => CreateGlowingThinTrailPreset();
        
        [MenuItem("Tools/Combat/Create Standard Slash Preset")]
        static void MenuCreateStandardSlash() => CreateStandardSlashPreset();
        
        [MenuItem("Tools/Combat/Create Long Fade Trail Preset")]
        static void MenuCreateLongFadeTrail() => CreateLongFadeTrailPreset();
        
        #endregion
    }
}
#endif
