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
    }
}
#endif
