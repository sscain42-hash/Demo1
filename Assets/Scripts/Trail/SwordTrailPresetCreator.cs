#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Demo1.VFX.EditorTools
{
    /// <summary>
    /// Menu: Demo1 > VFX > Create Sample Sword Trail Presets
    /// Tạo sẵn Material + Preset (Blue, Fire, Magenta, White) trong Assets/Demo1/VFX/TrailPresets.
    /// File này phải nằm trong một thư mục tên "Editor".
    /// Cần 3 texture: SwordTrail_StreakFine, SwordTrail_StreakSwirl, SwordTrail_Noise đã import vào project.
    /// </summary>
    public static class SwordTrailPresetCreator
    {
        const string Folder = "Assets/Demo1/VFX/TrailPresets";

        [MenuItem("Demo1/VFX/Create Sample Sword Trail Presets")]
        static void CreateAll()
        {
            var shader = Shader.Find("Demo1/VFX/Sword Trail (URP)");
            if (!shader)
            {
                EditorUtility.DisplayDialog("Sword Trail", "Không tìm thấy shader 'Demo1/VFX/Sword Trail (URP)'. Hãy import SwordTrail.shader trước.", "OK");
                return;
            }

            var streakFine = FindTexture("SwordTrail_StreakFine");
            var streakSwirl = FindTexture("SwordTrail_StreakSwirl");
            var noise = FindTexture("SwordTrail_Noise");
            if (!streakFine || !streakSwirl || !noise)
            {
                EditorUtility.DisplayDialog("Sword Trail", "Thiếu texture SwordTrail_StreakFine / SwordTrail_StreakSwirl / SwordTrail_Noise trong project.", "OK");
                return;
            }

            EnsureFolder(Folder);

            Make("Slash Blue", shader, streakFine, noise,
                 baseColor: new Color(0.25f, 0.6f, 1f), intensity: 3.5f, scroll: 0f,
                 mid: new Color(0.3f, 0.65f, 1f), tail: new Color(0.05f, 0.2f, 0.9f),
                 lifetime: 0.30f, lines: 4, maxDissolve: 0.35f, widthPower: 1f);

            Make("Slash Fire", shader, streakFine, noise,
                 baseColor: new Color(1f, 0.45f, 0.05f), intensity: 3.5f, scroll: 0.4f,
                 mid: new Color(1f, 0.55f, 0.1f), tail: new Color(0.6f, 0.1f, 0f),
                 lifetime: 0.28f, lines: 4, maxDissolve: 0.6f, widthPower: 1.4f, headTint: new Color(1f, 0.92f, 0.55f));

            Make("Slash Magenta", shader, streakSwirl, noise,
                 baseColor: new Color(1f, 0.25f, 0.75f), intensity: 3f, scroll: 0.25f,
                 mid: new Color(1f, 0.2f, 0.7f), tail: new Color(0.4f, 0.1f, 0.95f),
                 lifetime: 0.40f, lines: 6, maxDissolve: 0.5f, widthPower: 0.8f);

            Make("Slash White", shader, streakFine, noise,
                 baseColor: new Color(1f, 1f, 1f), intensity: 2.5f, scroll: 0f,
                 mid: new Color(0.9f, 0.95f, 1f), tail: new Color(0.6f, 0.7f, 0.9f),
                 lifetime: 0.22f, lines: 2, maxDissolve: 0f, widthPower: 1.2f);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[SwordTrail] Đã tạo preset mẫu tại " + Folder);
        }

        static void Make(string name, Shader shader, Texture2D streak, Texture2D noise,
                         Color baseColor, float intensity, float scroll, Color mid, Color tail,
                         float lifetime, int lines, float maxDissolve, float widthPower,
                         Color? headTint = null)
        {
            string matPath = $"{Folder}/{name}.mat";
            string presetPath = $"{Folder}/{name}.asset";

            var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (!mat)
            {
                mat = new Material(shader) { name = name };
                AssetDatabase.CreateAsset(mat, matPath);
            }
            mat.SetColor("_BaseColor", baseColor);
            mat.SetTexture("_BaseMap", streak);
            mat.SetTexture("_DissolveTex", noise);
            mat.SetFloat("_Intensity", intensity);
            mat.SetFloat("_ScrollSpeed", scroll);
            mat.SetFloat("_WidthPower", widthPower);
            mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
            EditorUtility.SetDirty(mat);

            var preset = AssetDatabase.LoadAssetAtPath<SwordTrailPreset>(presetPath);
            bool isNew = !preset;
            if (isNew) preset = ScriptableObject.CreateInstance<SwordTrailPreset>();

            preset.trailMaterial = mat;
            preset.dissolvePropertyName = "_Dissolve";
            preset.maximumDissolve = maxDissolve;
            preset.trailLifetime = lifetime;
            preset.minimumSectionDistance = 0.015f;
            preset.sampleInterval = 0f;
            preset.linesAlongTrail = lines;
            preset.fadeAlphaOverLifetime = true;
            preset.alphaOverLifetime = new AnimationCurve(
                new Keyframe(0f, 1f), new Keyframe(0.35f, 0.8f), new Keyframe(1f, 0f));
            preset.clearPreviousTrailOnStart = true;
            preset.smoothLowFps = true;
            preset.maximumSmoothedSection = 0.08f;
            preset.maxIntermediateSections = 8;

            var g = new Gradient();
            g.SetKeys(
                new[]
                {
                    new GradientColorKey(headTint ?? Color.white, 0f),
                    new GradientColorKey(mid, 0.25f),
                    new GradientColorKey(tail, 1f)
                },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
            preset.colorOverLifetime = g;

            if (isNew) AssetDatabase.CreateAsset(preset, presetPath);
            else EditorUtility.SetDirty(preset);
        }

        static Texture2D FindTexture(string name)
        {
            foreach (var guid in AssetDatabase.FindAssets(name + " t:Texture2D"))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (Path.GetFileNameWithoutExtension(path) == name)
                {
                    var imp = AssetImporter.GetAtPath(path) as TextureImporter;
                    if (imp != null)
                    {
                        bool changed = false;
                        if (imp.wrapMode != TextureWrapMode.Repeat) { imp.wrapMode = TextureWrapMode.Repeat; changed = true; }
                        if (name.EndsWith("Noise") && imp.sRGBTexture) { imp.sRGBTexture = false; changed = true; }
                        if (changed) imp.SaveAndReimport();
                    }
                    return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
                }
            }
            return null;
        }

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }
    }
}
#endif
