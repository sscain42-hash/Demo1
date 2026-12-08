using UnityEditor;
using UnityEngine;

public static class SwordTrailPresetCreator
{
    [MenuItem("Tools/Combat/Create Default Trail Presets")]
    public static void CreateDefaults()
    {
        if (!AssetDatabase.IsValidFolder("Assets/SO/TrailPresets"))
            AssetDatabase.CreateFolder("Assets/SO", "TrailPresets");

        // 1. Normal attack preset (tương đương ảnh "Slash blue")
        var slashBlue = ScriptableObject.CreateInstance<SwordTrailPreset>();
        slashBlue.name = "SlashBlueTrail";
        slashBlue.trailLifetime = 0.25f; // như ảnh
        slashBlue.minSectionDistance = 0.015f; // như ảnh
        slashBlue.maxSectionCount = 50;
        slashBlue.lowFpsSmoothing = 0.08f; // Maximum Smoothed Section

        slashBlue.dissolvePropertyName = "_Dissolve"; // như ảnh
        slashBlue.dissolveStartValue = 1f; // Maximum Dissolve = 0 (dissolve từ 1 về 0)
        slashBlue.dissolveEndValue = 0f;
        slashBlue.dissolveCurve = AnimationCurve.Linear(0f, 1f, 1f, 0f);

        // Lines Along Trail = 2 → tạo 2 layer
        slashBlue.layers = new SwordTrailPreset.TrailLayer[2];
        slashBlue.layers[0] = new SwordTrailPreset.TrailLayer
        {
            color = new Color(0.2f, 0.6f, 1f), // blue
            alphaCurve = AnimationCurve.EaseInOut(0f, 1f, 1f, 0f), // Alpha Over Lifetime curve
            uvTiling = Vector2.one,
            uvOffset = Vector2.zero,
            followBladeDirection = true
        };
        slashBlue.layers[1] = new SwordTrailPreset.TrailLayer
        {
            color = new Color(0.5f, 0.8f, 1f, 0.5f), // blue nhạt (layer thứ 2)
            alphaCurve = AnimationCurve.Linear(0f, 0.8f, 1f, 0f),
            uvTiling = Vector2.one,
            uvOffset = Vector2.zero,
            followBladeDirection = true
        };

        AssetDatabase.CreateAsset(slashBlue, "Assets/SO/TrailPresets/SlashBlueTrail.asset");

        // 2. Skill E preset (longer, glow - giữ nguyên)
        var skillE = ScriptableObject.CreateInstance<SwordTrailPreset>();
        skillE.name = "SkillETrail";
        skillE.trailLifetime = 0.6f;
        skillE.minSectionDistance = 0.015f;
        skillE.maxSectionCount = 80;
        skillE.lowFpsSmoothing = 0.3f;
        skillE.dissolvePropertyName = "_Dissolve";
        skillE.dissolveStartValue = 1f;
        skillE.dissolveEndValue = 0f;
        skillE.dissolveCurve = AnimationCurve.EaseInOut(0f, 1f, 1f, 0f);

        skillE.layers = new SwordTrailPreset.TrailLayer[2];
        skillE.layers[0] = new SwordTrailPreset.TrailLayer
        {
            color = new Color(1f, 0.3f, 0.1f), // đỏ cam
            alphaCurve = AnimationCurve.EaseInOut(0f, 1f, 1f, 0f),
            uvTiling = Vector2.one,
            uvOffset = Vector2.zero,
            followBladeDirection = true
        };
        skillE.layers[1] = new SwordTrailPreset.TrailLayer
        {
            color = new Color(1f, 0.8f, 0.2f, 0.5f), // vàng trong
            alphaCurve = AnimationCurve.Linear(0f, 0.5f, 1f, 0f),
            uvTiling = Vector2.one * 2f,
            uvOffset = Vector2.zero,
            followBladeDirection = true
        };

        AssetDatabase.CreateAsset(skillE, "Assets/SO/TrailPresets/SkillETrail.asset");

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[SwordTrailPreset] Created presets: SlashBlueTrail (mapped from HS_Sword config), SkillETrail");
    }
}
