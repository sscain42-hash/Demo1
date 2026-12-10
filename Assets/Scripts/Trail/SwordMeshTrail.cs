using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Demo1.VFX
{
    /// <summary>
    /// Sword mesh trail (Unity 6, không phụ thuộc asset ngoài).
    /// Gắn vào kiếm (hoặc object cha của kiếm). Trail là mesh world-space nằm trên GameObject riêng,
    /// nên không bị kéo theo khi kiếm di chuyển.
    ///
    /// Điều khiển:  StartTrail() / StopTrail()  hoặc Animation Event  TrailOn / TrailOff.
    /// Preset: gán preset => giá trị được copy sang component, có thể chỉnh riêng từng kiếm.
    /// </summary>
    [DisallowMultipleComponent]
    public class SwordMeshTrail : MonoBehaviour
    {
        public enum PointMode { Automatic, Manual }
        public enum AutoAxis { Longest, X, Y, Z }

        struct Section { public Vector3 a, b; public float time; }

        // ------------------------------------------------------------------ Preset
        public SwordTrailPreset preset;
        [SerializeField, HideInInspector] SwordTrailPreset appliedPreset;

        // ------------------------------------------------------------------ Trail
        public Material trailMaterial;
        [Tooltip("Tên property float trong shader dùng để dissolve.")]
        public string dissolvePropertyName = "_Dissolve";
        [Range(0f, 1f)] public float maximumDissolve = 0f;
        [Min(0.01f)] public float trailLifetime = 0.25f;
        [Min(0f)] public float minimumSectionDistance = 0.015f;
        [Min(0f)] public float sampleInterval = 0f;
        [Range(2, 16)] public int linesAlongTrail = 2;
        public bool fadeAlphaOverLifetime = true;
        public AnimationCurve alphaOverLifetime = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0f));
        public Gradient colorOverLifetime = new Gradient();
        public bool startActive;
        public bool clearPreviousTrailOnStart = true;
        [Tooltip("Dùng unscaled time (trail vẫn chạy khi hit-stop / timeScale = 0).")]
        public bool useUnscaledTime;

        [Header("Stop")]
        [Tooltip("Sau StopTrail vẫn tiếp tục ghi điểm trong khoảng thời gian này, để trail 'trôi' theo đà vung kiếm thay vì đông cứng ngay.")]
        public bool continueSamplingAfterStop = true;
        [Min(0f), Tooltip("Thời gian tiếp tục ghi điểm sau khi StopTrail (giây). 0 = tắt.")]
        public float stopSampleDuration = 0.12f;

        // ------------------------------------------------------------------ Low FPS Curve Smoothing
        public bool smoothLowFps = true;
        [Min(0.001f)] public float maximumSmoothedSection = 0.08f;
        [Range(0, 32)] public int maxIntermediateSections = 8;

        // ------------------------------------------------------------------ Trail points
        public PointMode pointMode = PointMode.Automatic;
        [Tooltip("Manual: điểm A (gần chuôi).")] public Transform pointA;
        [Tooltip("Manual: điểm B (mũi kiếm).")] public Transform pointB;
        [Tooltip("Automatic: renderer của lưỡi kiếm (để trống = tự tìm trong children).")]
        public Renderer autoRenderer;
        public AutoAxis autoAxis = AutoAxis.Longest;
        [Tooltip("Đảo chiều A/B.")] public bool autoInvert;
        [Range(0f, 1f), Tooltip("Vị trí điểm A dọc theo kiếm (0 = đầu mút, 1 = đầu kia).")]
        public float autoStart = 0.25f;
        [Range(0f, 1f), Tooltip("Vị trí điểm B dọc theo kiếm.")]
        public float autoEnd = 1f;

        // ------------------------------------------------------------------ runtime
        readonly List<Section> sections = new List<Section>(128);
        readonly List<Vector3> verts = new List<Vector3>(512);
        readonly List<Vector2> uvs = new List<Vector2>(512);
        readonly List<Color> colors = new List<Color>(512);
        readonly List<int> tris = new List<int>(2048);

        GameObject trailGO;
        MeshFilter meshFilter;
        MeshRenderer meshRenderer;
        Mesh mesh;
        MaterialPropertyBlock mpb;

        bool active;
        bool stopping;
        float stopDeadline;
        bool hasLast;
        Vector3 lastA, lastB;
        float lastSampleTime;
        Coroutine timedRoutine;

        public bool IsActive => active;

        // ---------------------------------------------------------------- preset
        /// <summary>Copy toàn bộ giá trị từ preset sang component.</summary>
        public void ApplyPreset()
        {
            if (preset) preset.ApplyTo(this);
            appliedPreset = preset;
        }

        void OnValidate()
        {
            // tự áp preset khi vừa gán / đổi preset trong Inspector
            if (preset != appliedPreset)
            {
                if (preset) preset.ApplyTo(this);
                appliedPreset = preset;
            }
            trailLifetime = Mathf.Max(0.01f, trailLifetime);
            maximumSmoothedSection = Mathf.Max(0.001f, maximumSmoothedSection);
            stopSampleDuration = Mathf.Max(0f, stopSampleDuration);
            linesAlongTrail = Mathf.Clamp(linesAlongTrail, 2, 16);
        }

        // ---------------------------------------------------------------- lifecycle
        void Awake()
        {
            if (preset && appliedPreset != preset) ApplyPreset();

            mpb = new MaterialPropertyBlock();
            mesh = new Mesh { name = "SwordTrailMesh", indexFormat = IndexFormat.UInt32 };
            mesh.MarkDynamic();

            trailGO = new GameObject(name + "_SwordTrail");
            trailGO.layer = gameObject.layer;
            meshFilter = trailGO.AddComponent<MeshFilter>();
            meshFilter.sharedMesh = mesh;
            meshRenderer = trailGO.AddComponent<MeshRenderer>();
            meshRenderer.shadowCastingMode = ShadowCastingMode.Off;
            meshRenderer.receiveShadows = false;
            meshRenderer.lightProbeUsage = LightProbeUsage.Off;
            meshRenderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            meshRenderer.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            meshRenderer.enabled = false;
        }

        void OnEnable()
        {
            if (startActive) StartTrail();
        }

        void OnDisable()
        {
            if (timedRoutine != null) { StopCoroutine(timedRoutine); timedRoutine = null; }
            active = false;
            stopping = false;
            ClearTrail();
        }

        void OnDestroy()
        {
            if (trailGO) Destroy(trailGO);
            if (mesh) Destroy(mesh);
        }

        // ---------------------------------------------------------------- public API
        public void StartTrail()
        {
            stopping = false;
            if (clearPreviousTrailOnStart) ClearTrail();
            active = true;
            hasLast = false;
            if (GetPoints(out var a, out var b))
                AddSection(a, b, Now(), false);
        }

        public void StopTrail()
        {
            if (stopping) return;
            if (!active) return;
            if (continueSamplingAfterStop && stopSampleDuration > 0f)
            {
                // Grace period: vẫn ghi điểm để trail trôi theo đà vung, hết giờ mới chốt.
                stopping = true;
                stopDeadline = Now() + stopSampleDuration;
                return;
            }
            if (GetPoints(out var a, out var b))
                AddSection(a, b, Now(), true);   // chốt đầu trail lần cuối
            active = false;
            hasLast = false;
        }

        public void StartTrailForSeconds(float seconds)
        {
            if (timedRoutine != null) StopCoroutine(timedRoutine);
            StartTrail();
            timedRoutine = StartCoroutine(StopAfter(seconds));
        }

        public void ClearTrail()
        {
            sections.Clear();
            if (mesh) mesh.Clear();
            if (meshRenderer) meshRenderer.enabled = false;
        }

        // Animation Event friendly
        public void TrailOn() => StartTrail();
        public void TrailOff() => StopTrail();
        public void TrailOnForSeconds(float seconds) => StartTrailForSeconds(seconds);

        IEnumerator StopAfter(float s)
        {
            if (useUnscaledTime) yield return new WaitForSecondsRealtime(s);
            else yield return new WaitForSeconds(s);
            StopTrail();
            timedRoutine = null;
        }

        // ---------------------------------------------------------------- update
        void LateUpdate()
        {
            if (!trailMaterial) return;

            float now = Now();
            if (stopping && now >= stopDeadline)
            {
                stopping = false;
                active = false;
                hasLast = false;
            }
            if (active) TrySample(now);
            RemoveExpired(now);
            Rebuild(now);
        }

        float Now() => useUnscaledTime ? Time.unscaledTime : Time.time;

        void TrySample(float now)
        {
            if (!GetPoints(out var a, out var b)) return;

            if (sampleInterval > 0f && now - lastSampleTime < sampleInterval) return;

            if (hasLast)
            {
                // Trong grace period sau StopTrail, nới ngưỡng để bắt cả phần đuôi chuyển động chậm.
                float minDist = minimumSectionDistance * (stopping ? 0.5f : 1f);
                float moved = Mathf.Max((a - lastA).sqrMagnitude, (b - lastB).sqrMagnitude);
                if (moved < minDist * minDist) return;
            }
            AddSection(a, b, now, false);
        }

        void AddSection(Vector3 a, Vector3 b, float now, bool force)
        {
            // Low-FPS curve smoothing: chèn các section trung gian theo Hermite spline
            if (smoothLowFps && sections.Count >= 2 && hasLast)
            {
                Section p0 = sections[sections.Count - 2];
                Section p1 = sections[sections.Count - 1];
                float dist = Mathf.Max(Vector3.Distance(p1.a, a), Vector3.Distance(p1.b, b));
                int n = Mathf.Min(maxIntermediateSections,
                                  Mathf.CeilToInt(dist / maximumSmoothedSection) - 1);
                for (int i = 1; i <= n; i++)
                {
                    float t = i / (float)(n + 1);
                    Section s;
                    s.a = Hermite(p1.a, (a - p0.a) * 0.5f, a, a - p1.a, t);
                    s.b = Hermite(p1.b, (b - p0.b) * 0.5f, b, b - p1.b, t);
                    s.time = Mathf.Lerp(p1.time, now, t);
                    sections.Add(s);
                }
            }

            sections.Add(new Section { a = a, b = b, time = now });
            lastA = a; lastB = b; lastSampleTime = now; hasLast = true;
        }

        static Vector3 Hermite(Vector3 p1, Vector3 m1, Vector3 p2, Vector3 m2, float t)
        {
            float t2 = t * t, t3 = t2 * t;
            return (2f * t3 - 3f * t2 + 1f) * p1 + (t3 - 2f * t2 + t) * m1
                 + (-2f * t3 + 3f * t2) * p2 + (t3 - t2) * m2;
        }

        void RemoveExpired(float now)
        {
            int expired = 0;
            while (expired < sections.Count && now - sections[expired].time > trailLifetime) expired++;
            if (expired > 0) sections.RemoveRange(0, expired);
        }

        // ---------------------------------------------------------------- mesh
        void Rebuild(float now)
        {
            bool live = active && GetPoints(out _, out _);
            int count = sections.Count + (live ? 1 : 0);
            if (count < 2)
            {
                if (meshRenderer.enabled) { mesh.Clear(); meshRenderer.enabled = false; }
                return;
            }

            int lines = Mathf.Max(2, linesAlongTrail);
            float life = Mathf.Max(0.0001f, trailLifetime);

            verts.Clear(); uvs.Clear(); colors.Clear(); tris.Clear();

            Vector3 liveA = default, liveB = default;
            if (live) GetPoints(out liveA, out liveB);

            for (int i = 0; i < count; i++)
            {
                Vector3 a, b; float time;
                if (i < sections.Count) { a = sections[i].a; b = sections[i].b; time = sections[i].time; }
                else { a = liveA; b = liveB; time = now; }

                float age01 = Mathf.Clamp01((now - time) / life);
                float alpha = fadeAlphaOverLifetime && alphaOverLifetime != null
                    ? Mathf.Clamp01(alphaOverLifetime.Evaluate(age01)) : 1f;
                Color c = colorOverLifetime != null ? colorOverLifetime.Evaluate(age01) : Color.white;
                c.a *= alpha;

                for (int j = 0; j < lines; j++)
                {
                    float v = j / (float)(lines - 1);
                    verts.Add(Vector3.Lerp(a, b, v));
                    uvs.Add(new Vector2(age01, v));
                    colors.Add(c);
                }
            }

            for (int i = 0; i < count - 1; i++)
            {
                for (int j = 0; j < lines - 1; j++)
                {
                    int i0 = i * lines + j;
                    int i1 = i0 + 1;
                    int i2 = i0 + lines;
                    int i3 = i2 + 1;
                    tris.Add(i0); tris.Add(i2); tris.Add(i1);
                    tris.Add(i1); tris.Add(i2); tris.Add(i3);
                }
            }

            mesh.Clear();
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetColors(colors);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();

            if (meshRenderer.sharedMaterial != trailMaterial)
                meshRenderer.sharedMaterial = trailMaterial;

            meshRenderer.GetPropertyBlock(mpb);
            if (!string.IsNullOrEmpty(dissolvePropertyName))
                mpb.SetFloat(dissolvePropertyName, maximumDissolve);
            meshRenderer.SetPropertyBlock(mpb);

            meshRenderer.enabled = true;
        }

        // ---------------------------------------------------------------- points
        bool GetPoints(out Vector3 a, out Vector3 b)
        {
            if (pointMode == PointMode.Manual)
            {
                a = b = default;
                if (!pointA || !pointB) return false;
                a = pointA.position; b = pointB.position;
                return true;
            }
            return GetAutoPoints(out a, out b);
        }

        /// <summary>Tính 2 điểm từ bounds của Auto Renderer (dùng cho chế độ Automatic và nút "Create Trail Points").</summary>
        public bool GetAutoPoints(out Vector3 a, out Vector3 b)
        {
            a = b = default;

            if (!autoRenderer) autoRenderer = GetComponentInChildren<Renderer>();
            if (!autoRenderer) return false;

            Bounds lb = autoRenderer.localBounds;
            Transform t = autoRenderer.transform;

            int axis;
            switch (autoAxis)
            {
                case AutoAxis.X: axis = 0; break;
                case AutoAxis.Y: axis = 1; break;
                case AutoAxis.Z: axis = 2; break;
                default:
                    Vector3 ws = Vector3.Scale(lb.size, t.lossyScale);
                    axis = (ws.x >= ws.y && ws.x >= ws.z) ? 0 : (ws.y >= ws.z ? 1 : 2);
                    break;
            }

            Vector3 dir = Vector3.zero; dir[axis] = 1f;
            Vector3 lo = lb.center - dir * lb.extents[axis];
            Vector3 hi = lb.center + dir * lb.extents[axis];
            if (autoInvert) { var tmp = lo; lo = hi; hi = tmp; }

            a = t.TransformPoint(Vector3.Lerp(lo, hi, autoStart));
            b = t.TransformPoint(Vector3.Lerp(lo, hi, autoEnd));
            return true;
        }

        void OnDrawGizmosSelected()
        {
            if (!enabled) return;
            if (GetPoints(out var a, out var b))
            {
                Gizmos.color = Color.cyan;
                Gizmos.DrawLine(a, b);
                Gizmos.DrawWireSphere(a, 0.02f);
                Gizmos.color = Color.yellow;
                Gizmos.DrawWireSphere(b, 0.02f);
            }
        }
    }
}
