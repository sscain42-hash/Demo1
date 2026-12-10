#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

namespace Demo1.VFX.EditorTools
{
    /// <summary>
    /// Inspector cho SwordMeshTrail: chia nhóm giống HS_Sword Mesh Trail,
    /// có nút Apply/Save Preset, Create Trail Points, và nút Start/Stop khi đang Play.
    /// File này phải nằm trong thư mục tên "Editor".
    /// </summary>
    [CustomEditor(typeof(SwordMeshTrail))]
    public class SwordMeshTrailEditor : Editor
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

        // ---------------- Quick Preset Creation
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
            }
        }

        static void CreateGlowingThinTrailPreset()
        {
            var preset = ScriptableObject.CreateInstance<SwordTrailPreset>();
            preset.name = "GlowingThinTrail";
            
            // Cấu hình cho vệt trắng phát sáng mỏng
            preset.trailLifetime = 0.35f;
            preset.minimumSectionDistance = 0.01f;
            preset.sampleInterval = 0f;
            preset.linesAlongTrail = 2;
            preset.fadeAlphaOverLifetime = true;
            preset.alphaOverLifetime = new AnimationCurve(
                new Keyframe(0f, 1f),
                new Keyframe(0.3f, 0.8f),
                new Keyframe(1f, 0f));
            for (int i = 0; i < preset.alphaOverLifetime.length; i++)
                preset.alphaOverLifetime.SmoothTangents(i, 0f);
            
            // Color gradient: trắng -> trắng xanh nhạt
            var colorGrad = new Gradient();
            colorGrad.SetKeys(
                new[] { 
                    new GradientColorKey(Color.white, 0f),
                    new GradientColorKey(new Color(0.8f, 0.9f, 1f), 0.5f),
                    new GradientColorKey(new Color(0.6f, 0.8f, 1f), 1f)
                },
                new[] { 
                    new GradientAlphaKey(1f, 0f),
                    new GradientAlphaKey(0.8f, 0.3f),
                    new GradientAlphaKey(0f, 1f)
                });
            preset.colorOverLifetime = colorGrad;
            
            preset.clearPreviousTrailOnStart = true;
            preset.smoothLowFps = true;
            preset.maximumSmoothedSection = 0.06f;
            preset.maxIntermediateSections = 6;
            preset.continueSamplingAfterStop = true;
            preset.stopSampleDuration = 0.1f;
            
            // Material additive
            preset.trailMaterial = CreateGlowingTrailMaterial();
            preset.dissolvePropertyName = "";
            preset.maximumDissolve = 0f;
            
            SavePreset(preset, "Assets/Demo1/VFX/TrailPresets/GlowingThinTrail.asset");
        }

        static void CreateStandardSlashPreset()
        {
            var preset = ScriptableObject.CreateInstance<SwordTrailPreset>();
            preset.name = "StandardSlash";
            
            preset.trailLifetime = 0.25f;
            preset.minimumSectionDistance = 0.015f;
            preset.sampleInterval = 0f;
            preset.linesAlongTrail = 3;
            preset.fadeAlphaOverLifetime = true;
            preset.alphaOverLifetime = new AnimationCurve(
                new Keyframe(0f, 1f),
                new Keyframe(1f, 0f));
            
            var colorGrad = new Gradient();
            colorGrad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
            preset.colorOverLifetime = colorGrad;
            
            preset.clearPreviousTrailOnStart = true;
            preset.smoothLowFps = true;
            preset.maximumSmoothedSection = 0.08f;
            preset.maxIntermediateSections = 8;
            preset.continueSamplingAfterStop = true;
            preset.stopSampleDuration = 0.12f;
            
            preset.trailMaterial = null; // Sử dụng material mặc định
            preset.dissolvePropertyName = "_Dissolve";
            preset.maximumDissolve = 0f;
            
            SavePreset(preset, "Assets/Demo1/VFX/TrailPresets/StandardSlash.asset");
        }

        static Material CreateGlowingTrailMaterial()
        {
            Shader shader = Shader.Find("Custom/GlowingTrail");
            if (shader == null) shader = Shader.Find("Mobile/Particles/Additive");
            if (shader == null) shader = Shader.Find("Particles/Additive");
            
            var mat = new Material(shader);
            mat.color = Color.white;
            if (mat.HasProperty("_EmissionColor"))
                mat.SetColor("_EmissionColor", Color.white * 1.5f);
            if (mat.HasProperty("_EmissionIntensity"))
                mat.SetFloat("_EmissionIntensity", 1.5f);
            
            return mat;
        }

        static void SavePreset(SwordTrailPreset preset, string path)
        {
            if (!AssetDatabase.IsValidFolder("Assets/Demo1/VFX/TrailPresets"))
            {
                if (!AssetDatabase.IsValidFolder("Assets/Demo1/VFX"))
                    AssetDatabase.CreateFolder("Assets", "Demo1");
                if (!AssetDatabase.IsValidFolder("Assets/Demo1/VFX"))
                    AssetDatabase.CreateFolder("Assets/Demo1", "VFX");
                AssetDatabase.CreateFolder("Assets/Demo1/VFX", "TrailPresets");
            }
            
            AssetDatabase.CreateAsset(preset, path);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"[SwordTrailPreset] Created preset: {path}");
            Selection.activeObject = preset;
        }

        public override void OnInspectorGUI()
        {
            var t = (SwordMeshTrail)target;
            serializedObject.Update();

            using (new EditorGUI.DisabledScope(true))
                EditorGUILayout.PropertyField(serializedObject.FindProperty("m_Script"));

            // ---------------- Preset
            Section("Preset");
            P("preset");
            serializedObject.ApplyModifiedProperties();   // gán preset => OnValidate tự copy giá trị

            using (new EditorGUILayout.HorizontalScope())
            using (new EditorGUI.DisabledScope(!t.preset))
            {
                if (GUILayout.Button(new GUIContent("Apply Preset", "Copy lại toàn bộ giá trị từ preset (ghi đè chỉnh sửa riêng).")))
                {
                    Undo.RecordObject(t, "Apply Sword Trail Preset");
                    t.ApplyPreset();
                    EditorUtility.SetDirty(t);
                }
                if (GUILayout.Button(new GUIContent("Save To Preset", "Ghi các giá trị hiện tại vào asset preset.")))
                {
                    Undo.RecordObject(t.preset, "Save Sword Trail Preset");
                    t.preset.CopyFrom(t);
                    EditorUtility.SetDirty(t.preset);
                    AssetDatabase.SaveAssets();
                }
            }
            serializedObject.Update();

            // ---------------- Quick Presets
            QuickPresetSection();

            // ---------------- Trail
            Section("Trail");
            P("trailMaterial");
            P("dissolvePropertyName");
            P("maximumDissolve");
            P("trailLifetime");
            P("minimumSectionDistance");
            P("sampleInterval");
            P("linesAlongTrail");
            P("fadeAlphaOverLifetime");
            P("alphaOverLifetime");
            P("colorOverLifetime");
            P("startActive");
            P("clearPreviousTrailOnStart");
            P("useUnscaledTime");

            // ---------------- Stop
            Section("Stop");
            P("continueSamplingAfterStop");
            using (new EditorGUI.DisabledScope(!t.continueSamplingAfterStop))
                P("stopSampleDuration");

            // ---------------- Low FPS
            Section("Low FPS Curve Smoothing");
            var smooth = serializedObject.FindProperty("smoothLowFps");
            EditorGUILayout.PropertyField(smooth);
            using (new EditorGUI.DisabledScope(!smooth.boolValue))
            {
                P("maximumSmoothedSection");
                P("maxIntermediateSections");
            }

            // ---------------- Points
            Section("Trail Points");
            var modeProp = serializedObject.FindProperty("pointMode");
            EditorGUILayout.PropertyField(modeProp);
            bool manual = modeProp.enumValueIndex == (int)SwordMeshTrail.PointMode.Manual;
            if (manual)
            {
                P("pointA");
                P("pointB");
            }
            else
            {
                P("autoRenderer");
                P("autoAxis");
                P("autoInvert");
                P("autoStart");
                P("autoEnd");
            }
            if (!manual)
            {
                EditorGUILayout.HelpBox("Automatic: tính 2 điểm từ bounds của Auto Renderer. " +
                    "Nút bên dưới tạo sẵn 2 object 'Trail Point A/B' dưới Auto Renderer rồi chuyển sang Manual.", MessageType.None);
            }

            serializedObject.ApplyModifiedProperties();

            if (!manual && GUILayout.Button("Create Trail Point A / B From Renderer"))
                CreateTrailPoints(t);

            // ---------------- Test khi Play
            if (Application.isPlaying)
            {
                Section("Test (Play Mode)");
                EditorGUILayout.LabelField("Active", t.IsActive ? "Yes" : "No");
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("Start Trail")) t.StartTrail();
                    if (GUILayout.Button("Stop Trail")) t.StopTrail();
                    if (GUILayout.Button("Clear")) t.ClearTrail();
                }
                Repaint();
            }
        }

        static void CreateTrailPoints(SwordMeshTrail t)
        {
            if (!t.GetAutoPoints(out var a, out var b))
            {
                EditorUtility.DisplayDialog("Sword Trail",
                    "Không tìm thấy Renderer. Hãy gán Auto Renderer (mesh lưỡi kiếm) trước.", "OK");
                return;
            }

            Transform parent = t.autoRenderer ? t.autoRenderer.transform : t.transform;
            Undo.RecordObject(t, "Create Trail Points");

            Transform ta = t.pointA ? t.pointA : MakePoint("Trail Point A", parent);
            Transform tb = t.pointB ? t.pointB : MakePoint("Trail Point B", parent);
            Undo.RecordObject(ta, "Move Trail Point");
            Undo.RecordObject(tb, "Move Trail Point");
            ta.position = a;
            tb.position = b;

            t.pointA = ta;
            t.pointB = tb;
            t.pointMode = SwordMeshTrail.PointMode.Manual;
            EditorUtility.SetDirty(t);
        }

        static Transform MakePoint(string name, Transform parent)
        {
            var go = new GameObject(name);
            Undo.RegisterCreatedObjectUndo(go, "Create " + name);
            go.transform.SetParent(parent, false);
            return go.transform;
        }

        // ---------------- Menu Items
        [MenuItem("Tools/Combat/Create Glowing Thin Trail Preset")]
        static void MenuCreateGlowingThinTrail()
        {
            CreateGlowingThinTrailPreset();
        }

        [MenuItem("Tools/Combat/Create Standard Slash Preset")]
        static void MenuCreateStandardSlash()
        {
            CreateStandardSlashPreset();
        }
    }
}
#endif
