using System.Collections.Generic;
using UnityEngine;

[ExecuteAlways]
public class MeadowController : MonoBehaviour
{
    [Header("Spawn")]
    public int seed = 31;
    public float innerRadius = 30f;
    public float outerRadius = 80f;
    public int innerCount = 9000;
    public int outerCount = 3000;
    public float minHeight = 0.35f;
    public float maxHeight = 0.9f;
    public float minWidthFactor = 0.4f;
    public float maxWidthFactor = 0.8f;
    public float yBase = 0.02f;
    public float yJitter = 0.03f;
    public bool autoRebuild = true;

    [Header("Tints (rgb = color, alpha = wind mobility)")]
    public Color tintA = new Color(0.75f, 1f, 0.7f);
    public Color tintB = new Color(1.15f, 1f, 0.75f);
    public Color tintC = new Color(0.85f, 0.9f, 1f);
    public float mobilityMin = 0.25f;
    public float mobilityMax = 1f;

    [Header("Wind (pushed to material)")]
    public Vector4 windDir = new Vector4(0.8f, 0f, 0.6f, 0f);
    public float windStrength = 0.14f;
    public float windSpeed = 1.8f;
    public float windScale = 0.6f;
    public float gustStrength = 0.5f;
    public float gustSpeed = 0.9f;
    public float gustScale = 0.12f;
    public float calmFraction = 0.35f;
    public float tintStrength = 0.2f;

    public Texture2D bladeTexture;

    MeshFilter _mf;

    void Reset() { _mf = GetComponent<MeshFilter>(); }

    void OnEnable()
    {
        Rebuild();
        ApplyWind();
    }

    void OnValidate()
    {
        ApplyWind();
        if (autoRebuild) Rebuild();
    }

    [ContextMenu("Rebuild Grass")]
    public void Rebuild()
    {
        _mf = _mf != null ? _mf : GetComponent<MeshFilter>();
        if (_mf == null) return;
#if UNITY_EDITOR
        if (bladeTexture == null)
            bladeTexture = UnityEditor.AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Generated/GrassBlade.asset");
#endif

        var rng = new System.Random(seed);
        var verts = new List<Vector3>();
        var uvs = new List<Vector2>();
        var cols = new List<Color>();
        var tris = new List<int>();
        var norms = new List<Vector3>();

        SpawnZone(0f, innerRadius, innerCount, rng, verts, uvs, cols, tris, norms);
        SpawnZone(innerRadius, outerRadius, outerCount, rng, verts, uvs, cols, tris, norms);

        var mesh = new Mesh { name = "MeadowGrassRuntime" };
        mesh.SetVertices(verts);
        mesh.SetUVs(0, uvs);
        mesh.SetColors(cols);
        mesh.SetTriangles(tris, 0);
        mesh.SetNormals(norms);
        mesh.RecalculateBounds();
        _mf.sharedMesh = mesh;
    }

    void SpawnZone(float rMin, float rMax, int count, System.Random rng,
        List<Vector3> verts, List<Vector2> uvs, List<Color> cols, List<int> tris, List<Vector3> norms)
    {
        for (int i = 0; i < count; i++)
        {
            float ang = (float)rng.NextDouble() * Mathf.PI * 2f;
            float t = Mathf.Sqrt((float)rng.NextDouble());
            float rad = rMin <= 0f ? t * rMax : rMin + t * (rMax - rMin);
            var pos = new Vector3(Mathf.Cos(ang) * rad, yBase + (float)rng.NextDouble() * yJitter, Mathf.Sin(ang) * rad);
            float h = Mathf.Lerp(minHeight, maxHeight, (float)rng.NextDouble());
            float w = h * Mathf.Lerp(minWidthFactor, maxWidthFactor, (float)rng.NextDouble());
            float yaw = (float)rng.NextDouble() * 180f;

            // mobility: calm patches via low-freq noise + per-tuft jitter
            float mobNoise = Mathf.PerlinNoise(pos.x * 0.05f + seed * 0.13f, pos.z * 0.05f + seed * 0.07f);
            float mob = Mathf.Lerp(mobilityMin, mobilityMax, mobNoise) * (0.7f + 0.6f * (float)rng.NextDouble());
            var tint = Color.Lerp(tintA, (float)rng.NextDouble() < 0.5f ? tintB : tintC, (float)rng.NextDouble());
            tint.a = Mathf.Clamp01(mob);

            for (int q = 0; q < 2; q++)
            {
                var r2 = Quaternion.Euler(0, yaw + q * 90f, 0) * Vector3.right;
                int b = verts.Count;
                verts.Add(pos - r2 * (w * 0.5f));
                verts.Add(pos + r2 * (w * 0.5f));
                verts.Add(pos - r2 * (w * 0.5f) + Vector3.up * h);
                verts.Add(pos + r2 * (w * 0.5f) + Vector3.up * h);
                uvs.Add(new Vector2(0, 0)); uvs.Add(new Vector2(1, 0)); uvs.Add(new Vector2(0, 1)); uvs.Add(new Vector2(1, 1));
                for (int k = 0; k < 4; k++) { cols.Add(tint); norms.Add(Vector3.up); }
                tris.Add(b); tris.Add(b + 2); tris.Add(b + 1);
                tris.Add(b + 1); tris.Add(b + 2); tris.Add(b + 3);
            }
        }
    }

    public void ApplyWind()
    {
        var r = GetComponent<MeshRenderer>();
        if (r == null || r.sharedMaterial == null) return;
        var m = r.sharedMaterial;
        m.SetVector("_WindDir", windDir);
        m.SetFloat("_WindStrength", windStrength);
        m.SetFloat("_WindSpeed", windSpeed);
        m.SetFloat("_WindScale", windScale);
        m.SetFloat("_GustStrength", gustStrength);
        m.SetFloat("_GustSpeed", gustSpeed);
        m.SetFloat("_GustScale", gustScale);
        m.SetFloat("_CalmFraction", calmFraction);
        m.SetFloat("_TintStrength", tintStrength);
    }
}
