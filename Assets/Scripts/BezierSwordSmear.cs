using System;
using System.Collections.Generic;
using UnityEngine;

[DefaultExecutionOrder(9999)]
public class BezierSwordSmear : MonoBehaviour
{
    [Serializable]
    public class Layer
    {
        public string name = "Layer";
        public Material material;

        [Tooltip("Vị trí tâm vệt dọc lưỡi: 0 = gốc, 1 = mũi, >1 = vươn ra ngoài.")]
        public float centerOnBlade = 0.85f;

        [Tooltip("Độ rộng vệt so với chiều dài lưỡi kiếm.")]
        public float widthScale = 0.35f;

        [Tooltip("Thời gian tồn tại (giây).")]
        public float lifetime = 0.28f;

        [Tooltip("Scale theo tuổi: 0 = mới nhất, 1 = cũ nhất.")]
        public AnimationCurve scaleOverTime = DefaultScaleCurve();

        [Tooltip("Màu theo tuổi: 0 = mới nhất, 1 = cũ nhất.")]
        public Gradient colorOverAge = DefaultColorGradient();

        [Range(0f, 8f)] public float intensity = 2f;
    }

    [Header("Weapon Anchors")]
    [SerializeField] private Transform basePoint;
    [SerializeField] private Transform tipPoint;

    [Header("Trail Settings (Like TrailRenderer)")]
    [Tooltip("Thời gian tồn tại của một điểm trên vệt chém (giây)")]
    [SerializeField] private float time = 0.2f;

    [Tooltip("Khoảng cách tối thiểu để ghi nhận một điểm mới (sẽ tự scale theo speed)")]
    [SerializeField] private float minVertexDistance = 0.02f;

    [Range(1, 20)][SerializeField] private int subdivisionsPerSegment = 5;
    [SerializeField] private float tipExtension = 0.3f;

    [Tooltip("Thời gian mờ dần khi dừng vung kiếm")]
    [SerializeField] private float fadeDuration = 0.15f;

    [Header("Speed Adaptation")]
    [SerializeField] private float speedThresholdLow = 2f;
    [SerializeField] private float speedThresholdHigh = 15f;
    [SerializeField] private int maxSubSteps = 256;

    [Header("Low-FPS Smoothing")]
    [SerializeField] private float lowFpsSmoothing = 0.5f;

    [Header("Mesh Rendering")]
    [Tooltip("Tạo cả 2 mặt — bắt buộc nếu material Cull Back")]
    [SerializeField] private bool doubleSided = true;

    [Tooltip("Đảo winding order — dùng khi mesh bị lộn mặt")]
    [SerializeField] private bool flipWinding = false;

    [Header("Preset System (Epic-style)")]
    [Tooltip("Nếu preset được gán, override các setting thủ công bằng preset config")]
    [SerializeField] private SwordTrailPreset preset;

    [Header("Layers")]
    public List<Layer> layers = new List<Layer>();

    [Header("Debug")]
    [SerializeField] private bool logStateWhenEmpty = false;
    [SerializeField] private bool drawGizmos = false;

    // --- RUNTIME STATE ---
    private bool _isEmitting;
    private float _fadeTimer;
    private bool _isFading;

    private Vector3 _smoothedBasePos;
    private Vector3 _smoothedTipPos;
    private bool _hasSmoothedPos;
    private Vector3 _prevRawBasePos;

    struct Sample
    {
        public Vector3 BasePos;
        public Vector3 TipPos;
        public float TimeAdded;
    }

    class LayerRuntime
    {
        public GameObject go;
        public Mesh mesh;
        public MeshRenderer renderer;
        public MaterialPropertyBlock mpb;
    }

    private readonly List<Sample> _rawPoints = new List<Sample>();
    private readonly List<Sample> _smoothedPoints = new List<Sample>();
    private readonly List<LayerRuntime> runtimes = new List<LayerRuntime>();

    private readonly List<Vector3> _vertices = new List<Vector3>();
    private readonly List<Vector3> _normals = new List<Vector3>();
    private readonly List<int> _triangles = new List<int>();
    private readonly List<Vector2> _uvs = new List<Vector2>();
    private readonly List<Color> _colors = new List<Color>();

    private float maxLifetime;
    private float _particleTimer;
    private int _dissolveId;
    private int _colorId;
    static readonly int IntensityId = Shader.PropertyToID("_Intensity");

    // ---------- defaults ----------
    static AnimationCurve DefaultScaleCurve()
    {
        var c = new AnimationCurve(
            new Keyframe(0f, 1f),
            new Keyframe(0.3f, 1.2f),
            new Keyframe(1f, 0.5f));
        for (int i = 0; i < c.length; i++) c.SmoothTangents(i, 0f);
        return c;
    }

    static Gradient DefaultColorGradient()
    {
        var g = new Gradient();
        g.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(0.7f, 0.85f, 1f), 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.35f), new GradientAlphaKey(0f, 1f) });
        return g;
    }

    // ---------- lifecycle ----------
    void Awake()
    {
        // Áp dụng preset nếu có
        if (preset != null)
        {
            ApplyPreset();
        }

        if (layers == null || layers.Count == 0)
        {
            Debug.LogWarning("[BezierSwordSmear] Không có layer trong Inspector. Thêm ít nhất 1 layer với material.");
            return;
        }

        Shader fallback = Shader.Find("Custom/SlashArcAdditive");
        if (fallback == null) fallback = Shader.Find("Sprites/Default");

        foreach (var l in layers)
        {
            maxLifetime = Mathf.Max(maxLifetime, l.lifetime);

            var rt = new LayerRuntime();
            rt.mesh = new Mesh { name = "BezierSmear_" + l.name };
            rt.mesh.MarkDynamic();

            rt.go = new GameObject(name + "_Layer_" + l.name);
            rt.go.layer = gameObject.layer;
            rt.go.AddComponent<MeshFilter>().sharedMesh = rt.mesh;
            rt.renderer = rt.go.AddComponent<MeshRenderer>();
            rt.renderer.sharedMaterial = l.material != null ? l.material : new Material(fallback);
            rt.renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            rt.renderer.receiveShadows = false;
            rt.renderer.enabled = false;
            rt.mpb = new MaterialPropertyBlock();

            runtimes.Add(rt);
        }

        // Cache shader property IDs từ preset
        if (preset != null && !string.IsNullOrEmpty(preset.dissolvePropertyName))
            _dissolveId = Shader.PropertyToID(preset.dissolvePropertyName);
        _colorId = Shader.PropertyToID("_Color");
    }

    private void ApplyPreset()
    {
        if (preset == null) return;

        time = preset.trailLifetime;
        minVertexDistance = preset.minSectionDistance;
        // lowFpsSmoothing chưa có field runtime — bỏ qua tạm

        // Convert preset layers to legacy layers (preserve backward compat)
        if (preset.layers != null && preset.layers.Length > 0)
        {
            layers.Clear();
            foreach (var pl in preset.layers)
            {
                layers.Add(new Layer
                {
                    name = "PresetLayer",
                    material = pl.material,
                    lifetime = preset.trailLifetime,
                    intensity = 1f,
                    colorOverAge = new Gradient()
                });
            }
        }
    }

    void OnDestroy()
    {
        foreach (var rt in runtimes)
        {
            if (rt.go != null) Destroy(rt.go);
            if (rt.mesh != null) Destroy(rt.mesh);
        }
    }

    // ---------- API (Animation Event) ----------
    public void StartSmear()
    {
        if (basePoint == null || tipPoint == null)
        {
            Debug.LogWarning($"[BezierSwordSmear] {name}: chưa gán basePoint/tipPoint!");
            return;
        }

        _isEmitting = true;
        _isFading = false;
        _fadeTimer = 0f;

        ResetState();

        // Bật renderer ngay khi start
        foreach (var rt in runtimes)
        {
            rt.renderer.enabled = true;
        }
    }

    public void StopSmear()
    {
        if (!_isEmitting) return;

        _isEmitting = false;
        _isFading = true;
        _fadeTimer = 0f;
    }

    public void ClearTrail()
    {
        _rawPoints.Clear();
        _smoothedPoints.Clear();
        _hasSmoothedPos = false;

        foreach (var rt in runtimes)
        {
            rt.mesh.Clear();
            rt.mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 1000f);
            rt.renderer.enabled = false;
        }
    }

    // ---------- update ----------
    void Update()
    {
        if (_isEmitting)
        {
            RecordCurrentPositions();
            CleanupOldPoints();
        }

        if (_isFading)
        {
            _fadeTimer += Time.deltaTime;
            if (_fadeTimer >= fadeDuration)
            {
                _isFading = false;
                foreach (var rt in runtimes) rt.renderer.enabled = false;
                ResetState();
                return;
            }
        }

        if (_isEmitting || _isFading)
        {
            GenerateSmoothedPoints();
            BuildLayers();
            SpawnParticles(); // Spawn particle theo preset
        }
    }

    // ---------- RECORD POINTS (logic bản cũ) ----------
    private void RecordCurrentPositions()
    {
        if (basePoint == null || tipPoint == null) return;

        Vector3 rawBase = basePoint.position;
        Vector3 rawTip = tipPoint.position;

        float dt = Mathf.Min(Time.deltaTime, 0.05f);
        float currentSpeed = dt > 0.0001f
            ? Vector3.Distance(rawBase, _prevRawBasePos) / dt
            : 0f;
        float speedT = Mathf.InverseLerp(speedThresholdLow, speedThresholdHigh, currentSpeed);
        float smoothSpeed = Mathf.Lerp(14f, 120f, speedT);
        float smoothFactor = 1f - Mathf.Exp(-smoothSpeed * dt);

        if (!_hasSmoothedPos)
        {
            _smoothedBasePos = rawBase;
            _smoothedTipPos = rawTip;
            _hasSmoothedPos = true;
        }
        else
        {
            _smoothedBasePos = Vector3.Lerp(_smoothedBasePos, rawBase, smoothFactor);
            _smoothedTipPos = Vector3.Lerp(_smoothedTipPos, rawTip, smoothFactor);
        }

        _prevRawBasePos = rawBase;

        Vector3 curBase = _smoothedBasePos;
        Vector3 curTipDir = (_smoothedTipPos - _smoothedBasePos).normalized;
        if (curTipDir == Vector3.zero)
            curTipDir = transform.parent != null ? transform.parent.forward : Vector3.forward;

        float currentBladeLength = Vector3.Distance(_smoothedBasePos, _smoothedTipPos) + tipExtension;
        Vector3 curTip = curBase + curTipDir * currentBladeLength;

        if (_rawPoints.Count == 0)
        {
            AddPoint(curBase, curTip);
            Vector3 fakeDir = curTipDir * 0.01f;
            AddPoint(curBase - fakeDir, curTip - fakeDir);
            return;
        }

        Sample lastPoint = _rawPoints[_rawPoints.Count - 1];
        float distMoved = Vector3.Distance(lastPoint.TipPos, curTip);

        float adaptiveMinDist = Mathf.Lerp(minVertexDistance * 0.5f, minVertexDistance, speedT);
        if (distMoved < adaptiveMinDist) return;

        int subSteps = Mathf.CeilToInt(distMoved / adaptiveMinDist);
        subSteps = Mathf.Clamp(subSteps, 1, maxSubSteps);

        Vector3 lastDir = (lastPoint.TipPos - lastPoint.BasePos).normalized;
        Vector3 curDir = (curTip - curBase).normalized;
        float lastBladeLen = Vector3.Distance(lastPoint.BasePos, lastPoint.TipPos);
        float curBladeLen = Vector3.Distance(curBase, curTip);

        for (int i = 1; i <= subSteps; i++)
        {
            float t = (float)i / subSteps;
            Vector3 interpBase = Vector3.Lerp(lastPoint.BasePos, curBase, t);
            Vector3 interpDir = Vector3.Slerp(lastDir, curDir, t).normalized;
            float interpLen = Mathf.Lerp(lastBladeLen, curBladeLen, t);
            Vector3 interpTip = interpBase + interpDir * interpLen;

            AddPoint(interpBase, interpTip);
        }
    }

    private void AddPoint(Vector3 bPos, Vector3 tPos)
    {
        _rawPoints.Add(new Sample
        {
            BasePos = bPos,
            TipPos = tPos,
            TimeAdded = Time.time
        });
    }

    private void CleanupOldPoints()
    {
        float expireTime = Time.time - time;
        while (_rawPoints.Count > 0 && _rawPoints[0].TimeAdded < expireTime)
            _rawPoints.RemoveAt(0);
    }

    // ---------- SMOOTH (logic bản cũ với Catmull-Rom) ----------
    private void GenerateSmoothedPoints()
    {
        _smoothedPoints.Clear();
        int count = _rawPoints.Count;

        if (count == 0) return;

        if (count == 1)
        {
            var p = _rawPoints[0];
            Vector3 delta = (p.TipPos - p.BasePos) * 0.05f;
            _smoothedPoints.Add(new Sample { BasePos = p.BasePos - delta, TipPos = p.TipPos - delta, TimeAdded = p.TimeAdded });
            _smoothedPoints.Add(p);
            return;
        }

        if (count == 2)
        {
            _smoothedPoints.Add(_rawPoints[0]);
            _smoothedPoints.Add(_rawPoints[1]);
            return;
        }

        for (int i = 0; i < count - 1; i++)
        {
            Sample p0 = _rawPoints[Mathf.Max(i - 1, 0)];
            Sample p1 = _rawPoints[i];
            Sample p2 = _rawPoints[i + 1];
            Sample p3 = _rawPoints[Mathf.Min(i + 2, count - 1)];

            int startStep = (i == 0) ? 0 : 1;

            for (int step = startStep; step <= subdivisionsPerSegment; step++)
            {
                float t = (float)step / subdivisionsPerSegment;

                Vector3 smoothBase = CatmullRom(p0.BasePos, p1.BasePos, p2.BasePos, p3.BasePos, t);
                Vector3 smoothTipRaw = CatmullRom(p0.TipPos, p1.TipPos, p2.TipPos, p3.TipPos, t);

                Vector3 dir = (smoothTipRaw - smoothBase).normalized;
                if (dir == Vector3.zero) dir = Vector3.forward;

                float bladeLen = Mathf.Lerp(
                    Vector3.Distance(p1.BasePos, p1.TipPos),
                    Vector3.Distance(p2.BasePos, p2.TipPos), t);
                Vector3 smoothTip = smoothBase + dir * bladeLen;

                _smoothedPoints.Add(new Sample
                {
                    BasePos = smoothBase,
                    TipPos = smoothTip,
                    TimeAdded = Mathf.Lerp(p1.TimeAdded, p2.TimeAdded, t)
                });
            }
        }
    }

    // ---------- BUILD LAYERS (kết hợp logic cũ với multi-layer mới) ----------
    private void BuildLayers()
    {
        if (_smoothedPoints.Count < 2)
        {
            if (logStateWhenEmpty)
                Debug.Log($"[Smear] Empty: raw={_rawPoints.Count} smoothed={_smoothedPoints.Count} " +
                          $"emitting={_isEmitting} fading={_isFading}");

            foreach (var rt in runtimes)
            {
                rt.mesh.Clear();
                rt.mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 1000f);
                rt.renderer.enabled = false;
            }
            return;
        }

        float maxFade = _isFading ? (1f - (_fadeTimer / fadeDuration)) : 1f;

        for (int layerIdx = 0; layerIdx < layers.Count; layerIdx++)
        {
            BuildLayer(layers[layerIdx], runtimes[layerIdx], maxFade, layerIdx);
        }
    }

    private void BuildLayer(Layer layer, LayerRuntime rt, float maxFade, int layerIdx)
    {
        rt.renderer.enabled = true;

        _vertices.Clear();
        _normals.Clear();
        _triangles.Clear();
        _uvs.Clear();
        _colors.Clear();

        int total = _smoothedPoints.Count;

        if (total < 2)
        {
            if (logStateWhenEmpty)
                Debug.LogWarning($"[BezierSwordSmear] Layer '{layer.name}': smoothed points < 2 ({total})");
            return;
        }

        // Tính dissolve cho toàn bộ layer (1 lần) dựa trên lifetime progress
        float dissolve = 1f;
        if (preset != null && _dissolveId != 0)
        {
            float layerAge = _isFading ? _fadeTimer / fadeDuration : 0f;
            dissolve = Mathf.Lerp(preset.dissolveStartValue, preset.dissolveEndValue,
                preset.dissolveCurve.Evaluate(layerAge));
        }

        for (int i = 0; i < total; i++)
        {
            // --- Vertex position bản cũ (dùng trực tiếp BasePos/TipPos) ---
            Sample s = _smoothedPoints[i];
            float age = (Time.time - s.TimeAdded) / layer.lifetime;
            float ageClamped = Mathf.Clamp01(age);

            _vertices.Add(s.BasePos);
            _vertices.Add(s.TipPos);

            // --- UV mapping bản cũ (uv.x = progress dọc cung) ---
            float progress = (float)i / (total - 1);
            _uvs.Add(new Vector2(progress, 0)); // dọc cung
            _uvs.Add(new Vector2(progress, 1)); // chiều rộng blade

            // --- Color gradient over age (tính năng mới) ---
            Color ageColor = layer.colorOverAge.Evaluate(ageClamped);
            float alphaProgress = 1f - Mathf.Abs(progress - 0.5f) * 2f;
            float finalAlpha = alphaProgress * maxFade;

            // Áp dụng alpha curve từ preset nếu có
            if (preset != null && preset.layers != null && layerIdx < preset.layers.Length)
            {
                var pl = preset.layers[layerIdx];
                finalAlpha *= pl.alphaCurve.Evaluate(ageClamped);
            }

            _colors.Add(ageColor * finalAlpha * 0.5f);
            _colors.Add(ageColor * finalAlpha * 1.0f);

            // --- Normal thủ công ---
            Vector3 nWS = ComputeSmoothNormal(i);
            _normals.Add(nWS);
            _normals.Add(nWS);
        }

        GenerateTriangles();

        rt.mesh.Clear();
        rt.mesh.SetVertices(_vertices);
        rt.mesh.SetNormals(_normals);
        rt.mesh.SetTriangles(_triangles, 0);
        rt.mesh.SetUVs(0, _uvs);
        rt.mesh.SetColors(_colors);
        rt.mesh.RecalculateBounds();
        rt.mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 1000f);

        rt.renderer.GetPropertyBlock(rt.mpb);
        rt.mpb.SetFloat(IntensityId, layer.intensity);
        rt.mpb.SetFloat(_dissolveId, dissolve);

        // Color override từ preset layer
        if (preset != null && preset.layers != null && layerIdx < preset.layers.Length)
        {
            var pl = preset.layers[layerIdx];
            rt.mpb.SetColor(_colorId, pl.color);
        }

        rt.renderer.SetPropertyBlock(rt.mpb);

        if (logStateWhenEmpty)
            Debug.Log($"[BezierSwordSmear] Layer '{layer.name}': verts={_vertices.Count} tris={_triangles.Count} enabled={rt.renderer.enabled}");
    }

    private Vector3 ComputeSmoothNormal(int index)
    {
        var p = _smoothedPoints[index];

        Vector3 along;
        if (index == 0)
            along = (_smoothedPoints[1].BasePos - p.BasePos);
        else if (index == _smoothedPoints.Count - 1)
            along = (p.BasePos - _smoothedPoints[index - 1].BasePos);
        else
            along = (_smoothedPoints[index + 1].BasePos - _smoothedPoints[index - 1].BasePos);

        Vector3 blade = (p.TipPos - p.BasePos);

        if (along.sqrMagnitude < 1e-6f || blade.sqrMagnitude < 1e-6f)
            return Vector3.up;

        Vector3 n = Vector3.Cross(blade, along).normalized;
        return n.sqrMagnitude > 1e-6f ? n : Vector3.up;
    }

    private void GenerateTriangles()
    {
        int count = _smoothedPoints.Count;

        for (int i = 0; i < count - 1; i++)
        {
            int bL = i * 2;
            int tL = i * 2 + 1;
            int bR = (i + 1) * 2;
            int tR = (i + 1) * 2 + 1;

            if (!flipWinding)
            {
                _triangles.Add(bL); _triangles.Add(tL); _triangles.Add(bR);
                _triangles.Add(bR); _triangles.Add(tL); _triangles.Add(tR);

                if (doubleSided)
                {
                    _triangles.Add(bL); _triangles.Add(bR); _triangles.Add(tL);
                    _triangles.Add(bR); _triangles.Add(tR); _triangles.Add(tL);
                }
            }
            else
            {
                _triangles.Add(bL); _triangles.Add(bR); _triangles.Add(tL);
                _triangles.Add(bR); _triangles.Add(tR); _triangles.Add(tL);

                if (doubleSided)
                {
                    _triangles.Add(bL); _triangles.Add(tL); _triangles.Add(bR);
                    _triangles.Add(bR); _triangles.Add(tL); _triangles.Add(tR);
                }
            }
        }
    }

    private void SpawnParticles()
    {
        if (preset == null || preset.particlePrefab == null) return;

        _particleTimer += Time.deltaTime;
        if (_particleTimer < preset.particleSpawnRate) return;
        _particleTimer = 0f;

        if (_smoothedPoints.Count == 0) return;

        // Spawn ở giữa trail (sample giữa)
        int mid = _smoothedPoints.Count / 2;
        var s = _smoothedPoints[mid];
        Vector3 spawnPos = (s.BasePos + s.TipPos) * 0.5f + preset.particleOffset;

        Instantiate(preset.particlePrefab, spawnPos, Quaternion.identity);
    }

    private void ResetState()
    {
        _rawPoints.Clear();
        _smoothedPoints.Clear();
        _hasSmoothedPos = false;
        _particleTimer = 0f;
    }

    private void OnDrawGizmos()
    {
        if (!drawGizmos) return;
        if (_smoothedPoints == null || _smoothedPoints.Count < 2) return;

        Gizmos.color = Color.red;
        for (int i = 0; i < _smoothedPoints.Count - 1; i++)
        {
            var p1 = _smoothedPoints[i];
            var p2 = _smoothedPoints[i + 1];
            Gizmos.DrawLine(p1.BasePos, p1.TipPos);
            Gizmos.DrawLine(p2.BasePos, p2.TipPos);
            Gizmos.DrawLine(p1.BasePos, p2.BasePos);
        }
    }

    static Vector3 CatmullRom(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t)
    {
        float t2 = t * t, t3 = t2 * t;
        return 0.5f * ((2f * p1) +
                       (-p0 + p2) * t +
                       (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 +
                       (-p0 + 3f * p1 - 3f * p2 + p3) * t3);
    }
}
