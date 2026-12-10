using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Demo1.VFX
{
    /// <summary>
    /// Hệ thống Sword Slash Trail procedural với hiệu năng cao, đường cong mượt, và Start/Stop sạch.
    /// Tương thích URP/Built-in, dùng Dynamic Mesh với pre-allocated lists để tránh GC Alloc.
    /// 
    /// Cách dùng:
    /// 1. Gắn component vào object cha của kiếm
    /// 2. Gán basePoint (gần chuôi) và tipPoint (mũi kiếm)
    /// 3. Gán trailMaterial (thường là shader additive/transparent)
    /// 4. Gọi StartTrail() / StopTrail() qua code hoặc Animation Event
    /// 
    /// Animation Event:
    /// - TrailOn() = StartTrail()
    /// - TrailOff() = StopTrail()
    /// - TrailOnForSeconds(seconds) = Start rồi tự Stop sau n giây
    /// </summary>
    [DisallowMultipleComponent]
    public class ProceduralSwordTrail : MonoBehaviour
    {
        #region Enums & State
        
        public enum State { Idle, Emitting, Fading }

        /// <summary>Cách nội suy giữa 2 sample gốc khi làm mượt đường cong trail.</summary>
        public enum SmoothingMode
        {
            /// <summary>Centripetal Catmull-Rom suy tangent từ điểm lân cận (cách cũ).</summary>
            CatmullRom = 0,
            /// <summary>Cubic Bézier/Hermite: tangent suy từ vận tốc thật của kiếm tại 2 đầu đoạn.</summary>
            CubicBezierVelocity = 1
        }

        /// <summary>Không gian tọa độ dùng để ghi sample và dựng mesh trail.</summary>
        public enum TrailSpace
        {
            /// <summary>World space: sample ghi toạ độ thế giới, mesh đứng ở gốc world (mặc định như cũ).</summary>
            World = 0,
            /// <summary>Local space: sample ghi toạ độ theo transform cha của object chứa trail —
            /// lịch sử trail bám theo chuyển động của cha thay vì đứng yên trong world.</summary>
            Local = 1
        }
        
        /// <summary>Sample một vị trí trên vũ khí tại thời điểm cụ thể.</summary>
        struct Sample
        {
            public Vector3 basePos;  // Vị trí gốc (gần chuôi)
            public Vector3 tipPos;   // Vị trí mũi
            public Vector3 baseVel;  // Vận tốc gốc kiếm tại thời điểm sample (tangent cho Bézier)
            public Vector3 tipVel;   // Vận tốc mũi kiếm tại thời điểm sample (tangent cho Bézier)
            public float time;       // Thời gian khi sample được ghi
            public float speed;      // Tốc độ tại thời điểm sample (dùng cho UV arc-length)
        }
        
        /// <summary>Runtime data cho một layer trail (nếu hỗ trợ multi-layer).</summary>
        class LayerRuntime
        {
            public GameObject go;
            public MeshFilter meshFilter;
            public MeshRenderer meshRenderer;
            public Mesh mesh;
            public MaterialPropertyBlock mpb;
        }
        
        #endregion
        
        #region Serialized Settings
        
        [Header("Preset")]
        [Tooltip("Preset configuration (tùy chọn - ghi đè các setting bên dưới khi Apply).")]
        public ProceduralSwordTrailPreset preset;
        [SerializeField, HideInInspector] ProceduralSwordTrailPreset _appliedPreset;
        
        [Header("Weapon Anchors")]
        [Tooltip("Transform gần chuôi/gốc lưỡi kiếm.")]
        public Transform basePoint;
        
        [Tooltip("Transform ở mũi lưỡi kiếm.")]
        public Transform tipPoint;
        
        [Header("Trail Settings")]
        [Tooltip("Material cho trail (thường là shader additive/transparent).")]
        public Material trailMaterial;
        
        [Min(0.01f), Tooltip("Thời gian tồn tại của một sample trên trail (giây).")]
        public float lifetime = 0.35f;
        
        [Min(0f), Tooltip("Khoảng cách tối thiểu để ghi một sample mới (world units). Bỏ qua các động tác nhỏ hơn ngưỡng này để cung không bị gợn.")]
        public float minSampleDistance = 0.015f;
        
        [Min(0f), Tooltip("Thời gian tối thiểu giữa 2 lần sample (0 = mỗi frame).")]
        public float sampleInterval = 0f;
        
        [Range(2, 16), Tooltip("Số vertex ngang bề rộng trail (2 = chỉ 2 cạnh).")]
        public int linesAcrossTrail = 2;

        [Tooltip("World: trail ghi theo toạ độ thế giới, mesh ở gốc world. Local: trail ghi theo toạ độ của transform cha của object chứa trail — lịch sử trail bám theo chuyển động của cha. Đổi mode giữa chừng sẽ xoá trail hiện tại.")]
        public TrailSpace spaceMode = TrailSpace.World;

        [Header("Fan Pivot")]
        [Tooltip("Bật chế độ quạt: mũi kiếm luôn cách tâm tối thiểu minFanDiameter/2, trail giữ hình cánh quạt quanh tâm thay vì bẹp khi animation không vươn đủ xa.")]
        public bool useFanPivot = false;

        [Tooltip("Tâm hình quạt. Để trống = dùng transform gốc của hierarchy (thường là Player).")]
        public Transform fanPivot;

        [Min(0f), Tooltip("Đường kính tối thiểu của vòng quạt tính từ tâm: mũi kiếm luôn cách tâm ít nhất giá trị này / 2.")]
        public float minFanDiameter = 4f;

        [Header("Smoothing & Curvature")]
        [Tooltip("Bật làm mượt đường cong khi FPS thấp hoặc di chuyển nhanh.")]
        public bool enableSmoothing = true;

        [Tooltip("CatmullRom (mặc định): tangent suy từ điểm lân cận — đã test ổn định ở sample rate hiện tại. CubicBezierVelocity: tangent suy từ vận tốc thật của kiếm; chỉ nên dùng khi sample rất dày (vận tốc backwards-diff ở sample thưa gây overshoot khỏi quỹ đạo kiếm).")]
        public SmoothingMode smoothingMode = SmoothingMode.CatmullRom;

        [Range(0.1f, 2f), Tooltip("Hệ số nhân tangent Bézier (1 = đúng vận tốc đo được). Cao hơn = cong/bám vận tốc mạnh hơn nhưng dễ overshoot; tự động giảm khi kiếm đảo hướng đột ngột.")]
        public float bezierTension = 0.7f;
        
        [Range(0f, 0.95f), Tooltip("Lọc thấp vị trí input trước khi ghi sample (0 = tắt). Cao hơn giúp khử rung tay/động tác nhỏ, cung tròn đẹp hơn nhưng trail bám chậm hơn một chút.")]
        public float inputSmoothing = 0.5f;
        
        [Min(0.01f), Tooltip("Khoảng cách tối đa giữa 2 sample sau khi làm mượt (chèn thêm điểm trung gian).")]
        public float maxSmoothedDistance = 0.08f;
        
        [Range(0, 32), Tooltip("Số điểm trung gian tối đa chèn giữa 2 sample gốc.")]
        public int maxIntermediatePoints = 8;
        
        [Header("Fade & Taper")]
        [Tooltip("Tắt dần alpha theo tuổi sample.")]
        public bool fadeAlphaOverLifetime = true;
        
        [Tooltip("Curve alpha theo tuổi (0 = mới nhất, 1 = cũ nhất).")]
        public AnimationCurve alphaOverLifetime = new AnimationCurve(
            new Keyframe(0f, 1f),
            new Keyframe(1f, 0f));
        
        [Tooltip("Taper độ rộng: đầu trail rộng hơn đuôi.")]
        public bool taperWidth = true;
        
        [Range(0f, 1f), Tooltip("Độ rộng đuôi trail so với đầu (0 = đuôi nhọn hẳn, 1 = đều).")]
        public float tailWidthRatio = 0.3f;
        
        [Header("Color Gradient")]
        [Tooltip("Màu nhân thêm theo tuổi sample.")]
        public Gradient colorOverLifetime = new Gradient();
        
        [Header("Stop & Fade Out")]
        [Min(0f), Tooltip("Thời gian fade out toàn bộ trail sau khi ngừng hoàn toàn (giây).")]
        public float fadeOutDuration = 0.2f;
        
        [Header("Performance")]
        [Tooltip("Dùng unscaled time (trail vẫn chạy khi hit-stop / timeScale = 0).")]
        public bool useUnscaledTime = false;
        
        [Tooltip("Shader property name cho dissolve (để dùng MaterialPropertyBlock).")]
        public string dissolvePropertyName = "_Dissolve";
        
        [Range(0f, 1f), Tooltip("Giá trị dissolve mặc định.")]
        public float dissolveValue = 0f;
        
        [Header("Debug")]
        [Tooltip("Vẽ Gizmos hiển thị base/tip points khi.")]
        public bool drawGizmos = true;
        
        #endregion
        
        #region Runtime State
        
        private State _state = State.Idle;
        private float _fadeOutTimer;
        
        // Sample history (raw positions)
        private readonly List<Sample> _rawSamples = new List<Sample>(128);
        
        // Smoothed samples (for mesh generation)
        private readonly List<Sample> _smoothedSamples = new List<Sample>(256);
        
        // Mesh data (pre-allocated)
        private readonly List<Vector3> _vertices = new List<Vector3>(1024);
        private readonly List<Vector2> _uvs = new List<Vector2>(1024);
        private readonly List<Color> _colors = new List<Color>(1024);
        private readonly List<int> _triangles = new List<int>(2048);
        
        // Mesh object
        private LayerRuntime _layer;

        // Mode không gian mesh/sample hiện đang áp dụng (đổi spaceMode giữa chừng → đồng bộ lại)
        private TrailSpace _appliedSpaceMode = TrailSpace.World;
        
        // Sampling state
        private Vector3 _lastBasePos;
        private Vector3 _lastTipPos;
        private bool _hasLastSample;
        private float _lastSampleTime;
        
        // Input low-pass (khử rung tay)
        private Vector3 _filteredBasePos;
        private Vector3 _filteredTipPos;
        private bool _hasFilteredSample;
        
        // Shader property IDs
        private int _dissolveId;
        private int _colorId;
        
        #endregion
        
        #region Properties
        
        public State CurrentState => _state;
        public bool IsEmitting => _state == State.Emitting;
        public bool IsActive => _state != State.Idle;
        
        #endregion
        
        #region Preset
        
        /// <summary>Áp dụng preset vào component (copy giá trị từ preset).</summary>
        public void ApplyPreset()
        {
            if (preset != null)
            {
                preset.ApplyTo(this);
                _appliedPreset = preset;
            }
        }
        
        void OnValidate()
        {
            // Tự áp preset khi vừa gán/đổi preset trong Inspector
            if (preset != _appliedPreset)
            {
                if (preset != null) preset.ApplyTo(this);
                _appliedPreset = preset;
            }
            
            // Clamp các giá trị
            lifetime = Mathf.Max(0.01f, lifetime);
            minSampleDistance = Mathf.Max(0f, minSampleDistance);
            inputSmoothing = Mathf.Clamp(inputSmoothing, 0f, 0.95f);
            bezierTension = Mathf.Clamp(bezierTension, 0.1f, 2f);
            maxSmoothedDistance = Mathf.Max(0.01f, maxSmoothedDistance);
            linesAcrossTrail = Mathf.Clamp(linesAcrossTrail, 2, 16);
            maxIntermediatePoints = Mathf.Clamp(maxIntermediatePoints, 0, 32);
            tailWidthRatio = Mathf.Clamp01(tailWidthRatio);
            dissolveValue = Mathf.Clamp01(dissolveValue);
        }
        
        #endregion
        
        #region Lifecycle
        
        void Awake()
        {
            SetupMeshObject();
            CacheShaderPropertyIds();
        }
        
        void OnEnable()
        {
            if (_layer == null) SetupMeshObject();
            if (startOnEnable) StartTrail();
        }
        
        void OnDisable()
        {
            StopTrailImmediate();
            ClearTrail();
        }
        
        void OnDestroy()
        {
            CleanupMeshObject();
        }
        
        void LateUpdate()
        {
            SyncSpaceMode();

            float now = Now();
            
            // State machine
            switch (_state)
            {
                case State.Idle:
                    // Không làm gì
                    break;
                    
                case State.Emitting:
                    ProcessEmitting(now);
                    break;
                    
                case State.Fading:
                    ProcessFading(now);
                    break;
            }
            
            // Luôn cleanup old samples và rebuild mesh nếu có dữ liệu
            CleanupOldSamples(now);
            
            if (_rawSamples.Count > 0)
            {
                GenerateSmoothedSamples();
                RebuildMesh(now);
            }
            else
            {
                HideMesh();
            }
        }
        
        #endregion
        
        #region Public API
        
        [Tooltip("Tự động Start khi OnEnable.")]
        public bool startOnEnable = false;
        
        /// <summary>Bắt đầu ghi trail. Xóa trail cũ nếu clearOnStart = true.</summary>
        public void StartTrail(bool clearOnStart = true)
        {
            if (clearOnStart) ClearTrail();
            
            _state = State.Emitting;
            _fadeOutTimer = 0f;
            _hasLastSample = false;
            _hasFilteredSample = false;
            
            // Ghi sample đầu ngay lập tức
            RecordCurrentSample(Now());
        }
        
        /// <summary>Ngừng ghi trail, bắt đầu fade out.</summary>
        public void StopTrail()
        {
            if (_state != State.Emitting) return;
            EnterFading();
        }
        
        /// <summary>Ngừng và xóa trail ngay lập tức (dùng cho teleport/hủy chiêu).</summary>
        public void StopTrailImmediate()
        {
            _state = State.Idle;
            _fadeOutTimer = 0f;
        }
        
        /// <summary>Xóa toàn bộ dữ liệu trail.</summary>
        public void ClearTrail()
        {
            _rawSamples.Clear();
            _smoothedSamples.Clear();
            _hasLastSample = false;
            _hasFilteredSample = false;
            HideMesh();
        }
        
        /// <summary>Start trail và tự động Stop sau n giây.</summary>
        public void StartTrailForSeconds(float seconds)
        {
            StartCoroutine(StartThenStop(seconds));
        }
        
        IEnumerator StartThenStop(float seconds)
        {
            StartTrail();
            if (useUnscaledTime) yield return new WaitForSecondsRealtime(seconds);
            else yield return new WaitForSeconds(seconds);
            StopTrail();
        }
        
        // Animation Event friendly methods
        public void TrailOn() => StartTrail();
        public void TrailOff() => StopTrail();
        public void TrailOnForSeconds(float seconds) => StartTrailForSeconds(seconds);
        public void TrailClear() => ClearTrail();
        
        #endregion
        
        #region State Processing
        
        void ProcessEmitting(float now)
        {
            // Ghi sample mới
            RecordCurrentSample(now);
        }
        
        void ProcessFading(float now)
        {
            _fadeOutTimer += useUnscaledTime ? Time.unscaledDeltaTime : Time.deltaTime;
            
            if (_fadeOutTimer >= fadeOutDuration)
            {
                // Fade out hoàn tất
                _state = State.Idle;
                _fadeOutTimer = 0f;
                HideMesh();
            }
        }
        
        void EnterFading()
        {
            _state = State.Fading;
            _fadeOutTimer = 0f;
        }
        
        #endregion
        
        #region Sampling

        /// <summary>Transform tham chiếu cho Local space (cha của object chứa trail); null = world space.</summary>
        private Transform SpaceReference =>
            spaceMode == TrailSpace.Local ? transform.parent : null;

        private Vector3 ToTrailSpace(Vector3 worldPos)
        {
            Transform reference = SpaceReference;
            return reference != null ? reference.InverseTransformPoint(worldPos) : worldPos;
        }

        /// <summary>Tâm hình quạt: fanPivot nếu được gán, không thì gốc của hierarchy (thường là Player).</summary>
        private Transform FanPivotTransform => fanPivot != null ? fanPivot : transform.root;

        /// <summary>
        /// Ép một điểm world ra xa tâm tối thiểu minFanDiameter/2 theo hướng hiện tại từ tâm
        /// (chỉ kéo dài theo tia tâm→điểm, không đổi hướng). Điểm trùng tâm thì dùng fallbackDir làm hướng đẩy.
        /// </summary>
        private Vector3 EnforceMinFanRadius(Vector3 worldPos, Vector3 fallbackDir)
        {
            Vector3 pivotPos = FanPivotTransform.position;
            float minRadius = minFanDiameter * 0.5f;
            if (minRadius <= 0f) return worldPos;

            Vector3 offset = worldPos - pivotPos;
            float dist = offset.magnitude;
            if (dist >= minRadius) return worldPos;

            Vector3 dir = dist > 0.0001f ? offset / dist : fallbackDir;
            if (dir.sqrMagnitude < 0.000001f) dir = Vector3.forward;
            dir.Normalize();
            return pivotPos + dir * minRadius;
        }

        /// <summary>
        /// Đồng bộ khi spaceMode thay đổi giữa chừng: history cũ thuộc không gian khác nên xoá hết,
        /// đồng thời parent lại mesh object theo mode mới.
        /// </summary>
        private void SyncSpaceMode()
        {
            if (spaceMode == _appliedSpaceMode) return;
            _appliedSpaceMode = spaceMode;
            ClearTrail();
            if (_layer != null && _layer.meshFilter != null)
                ApplyMeshParent(_layer.meshFilter.transform);
        }

        void RecordCurrentSample(float now)
        {
            SyncSpaceMode();

            if (basePoint == null || tipPoint == null) return;
            
            Vector3 currentBase = basePoint.position;
            Vector3 currentTip = tipPoint.position;
            
            // Lọc thấp input: khử rung tay / động tác quá nhỏ để cung không bị dị dạng.
            // inputSmoothing là lượng giữ lại mỗi frame ở 60fps, quy đổi theo deltaTime.
            if (inputSmoothing > 0f && _hasFilteredSample)
            {
                float dt = Mathf.Max(Time.deltaTime, 0.0001f);
                float keep = Mathf.Pow(inputSmoothing, dt * 60f);
                float k = 1f - Mathf.Clamp01(keep);
                currentBase = Vector3.Lerp(_filteredBasePos, currentBase, k);
                currentTip = Vector3.Lerp(_filteredTipPos, currentTip, k);
            }
            _filteredBasePos = currentBase;
            _filteredTipPos = currentTip;
            _hasFilteredSample = true;

            // Quạt tối thiểu: đẩy mũi kiếm ra khỏi tầm bẹp ngay trong world space, trước khi đổi không gian —
            // sample lưu xuống luôn nằm trên vòng bán kính tối thiểu quanh tâm, nội suy giữa các sample không bẹp được.
            if (useFanPivot)
                currentTip = EnforceMinFanRadius(currentTip, currentTip - currentBase);

            // Đổi sang không gian trail (Local = theo cha của object chứa trail) TRƯỚC khi đo khoảng cách/vận tốc,
            // để sample lưu xuống, min-distance và velocity đều nhất quán trong cùng một không gian.
            // (_lastBasePos/_lastTipPos từ đây cũng lưu toạ độ trail-space.)
            currentBase = ToTrailSpace(currentBase);
            currentTip = ToTrailSpace(currentTip);

            // Kiểm tra sample interval
            if (sampleInterval > 0f && _hasLastSample && (now - _lastSampleTime) < sampleInterval)
                return;
            
            // Kiểm tra min distance (đo trên mũi kiếm + gốc kiếm)
            if (_hasLastSample)
            {
                float dist = Mathf.Max(
                    Vector3.Distance(currentBase, _lastBasePos),
                    Vector3.Distance(currentTip, _lastTipPos));
                if (dist < minSampleDistance) return;
            }
            
            // Tính tốc độ + vận tốc vector (dùng cho UV arc-length và tangent Bézier)
            float speed = 0f;
            Vector3 baseVel = Vector3.zero;
            Vector3 tipVel = Vector3.zero;
            if (_hasLastSample)
            {
                float dt = now - _lastSampleTime;
                if (dt > 0.0001f)
                {
                    baseVel = (currentBase - _lastBasePos) / dt;
                    tipVel = (currentTip - _lastTipPos) / dt;
                    speed = tipVel.magnitude;
                }
            }
            
            // Thêm sample
            _rawSamples.Add(new Sample
            {
                basePos = currentBase,
                tipPos = currentTip,
                baseVel = baseVel,
                tipVel = tipVel,
                time = now,
                speed = speed
            });
            
            _lastBasePos = currentBase;
            _lastTipPos = currentTip;
            _lastSampleTime = now;
            _hasLastSample = true;
        }
        
        void CleanupOldSamples(float now)
        {
            float expireTime = now - lifetime;
            
            while (_rawSamples.Count > 0 && _rawSamples[0].time < expireTime)
            {
                _rawSamples.RemoveAt(0);
            }
        }
        
        #endregion
        
        #region Smoothing (Catmull-Rom / Hermite)
        
        void GenerateSmoothedSamples()
        {
            _smoothedSamples.Clear();
            int count = _rawSamples.Count;
            
            if (count == 0) return;
            
            if (count == 1)
            {
                _smoothedSamples.Add(_rawSamples[0]);
                return;
            }
            
            bool useBezierVelocity = enableSmoothing
                && smoothingMode == SmoothingMode.CubicBezierVelocity;

            // Nội suy từng đoạn giữa 2 sample gốc (Catmull-Rom hoặc cubic Bézier theo vận tốc)
            for (int i = 0; i < count - 1; i++)
            {
                Sample p0 = _rawSamples[Mathf.Max(i - 1, 0)];
                Sample p1 = _rawSamples[i];
                Sample p2 = _rawSamples[i + 1];
                Sample p3 = _rawSamples[Mathf.Min(i + 2, count - 1)];

                float segDt = Mathf.Max(p2.time - p1.time, 0.0001f);
                Vector3 mBase0 = Vector3.zero, mBase1 = Vector3.zero;
                Vector3 mTip0 = Vector3.zero, mTip1 = Vector3.zero;
                float approxLen = Vector3.Distance(p1.tipPos, p2.tipPos);

                if (useBezierVelocity)
                {
                    float tension = bezierTension;

                    // Kiếm đảo hướng đột ngột (góc rẽ > 120°): giảm tension để ribbon
                    // không bị gấp/overshoot thành loop chồng lên nhau.
                    Vector3 prevDir = p1.tipPos - p0.tipPos;
                    Vector3 segDir = p2.tipPos - p1.tipPos;
                    if (prevDir.sqrMagnitude > 1e-8f && segDir.sqrMagnitude > 1e-8f)
                    {
                        float turnAngle = Vector3.Angle(prevDir, segDir);
                        if (turnAngle > 120f)
                            tension *= Mathf.Lerp(1f, 0.35f, Mathf.Clamp01((turnAngle - 120f) / 60f));
                    }

                    mTip0 = TrailSplineMath.ClampTangent(p1.tipVel * (segDt * tension), p1.tipPos, p2.tipPos);
                    mTip1 = TrailSplineMath.ClampTangent(p2.tipVel * (segDt * tension), p1.tipPos, p2.tipPos);
                    mBase0 = TrailSplineMath.ClampTangent(p1.baseVel * (segDt * tension), p1.basePos, p2.basePos);
                    mBase1 = TrailSplineMath.ClampTangent(p2.baseVel * (segDt * tension), p1.basePos, p2.basePos);

                    approxLen = Mathf.Max(approxLen,
                        TrailSplineMath.CubicBezierApproxLength(p1.tipPos, p2.tipPos, mTip0, mTip1));
                }
                
                // Chia đoạn theo khoảng cách để ring phân bố đều (không dồn cục)
                int subdivisions = 1;
                
                if (enableSmoothing && maxSmoothedDistance > 0f)
                {
                    subdivisions = Mathf.Clamp(
                        Mathf.CeilToInt(approxLen / maxSmoothedDistance),
                        1, maxIntermediatePoints + 1);
                }
                
                // Đoạn sau bỏ step 0 để không tạo ring trùng tại điểm nối
                int firstStep = i == 0 ? 0 : 1;
                
                for (int step = firstStep; step <= subdivisions; step++)
                {
                    float t = (float)step / subdivisions;
                    
                    Vector3 smoothBase, smoothTip;
                    if (useBezierVelocity)
                    {
                        smoothBase = TrailSplineMath.CubicHermite(p1.basePos, p2.basePos, mBase0, mBase1, t);
                        smoothTip = TrailSplineMath.CubicHermite(p1.tipPos, p2.tipPos, mTip0, mTip1, t);
                    }
                    else
                    {
                        smoothBase = TrailSplineMath.CatmullRom(p0.basePos, p1.basePos, p2.basePos, p3.basePos, t);
                        smoothTip = TrailSplineMath.CatmullRom(p0.tipPos, p1.tipPos, p2.tipPos, p3.tipPos, t);
                    }
                    
                    // Reconstruct hướng base->tip để giữ đúng độ dài lưỡi
                    Vector3 dir = smoothTip - smoothBase;
                    float len = dir.magnitude;
                    if (len > 1e-5f) dir /= len;
                    else dir = Vector3.forward;
                    
                    float bladeLen = Mathf.Lerp(
                        Vector3.Distance(p1.basePos, p1.tipPos),
                        Vector3.Distance(p2.basePos, p2.tipPos), t);
                    smoothTip = smoothBase + dir * bladeLen;
                    
                    AddSmoothedSample(smoothBase, smoothTip,
                        Mathf.Lerp(p1.time, p2.time, t),
                        Mathf.Lerp(p1.speed, p2.speed, t));
                }
            }
        }
        
        /// <summary>Thêm ring đã làm mượt, bỏ ring trùng vị trí (normal suy biến gây đốm đen).</summary>
        void AddSmoothedSample(Vector3 basePos, Vector3 tipPos, float time, float speed)
        {
            if (_smoothedSamples.Count > 0)
            {
                Sample last = _smoothedSamples[_smoothedSamples.Count - 1];
                if ((basePos - last.basePos).sqrMagnitude < 1e-8f &&
                    (tipPos - last.tipPos).sqrMagnitude < 1e-8f)
                    return;
            }
            
            _smoothedSamples.Add(new Sample
            {
                basePos = basePos,
                tipPos = tipPos,
                time = time,
                speed = speed
            });
        }
        
        // Toán spline thuần nằm ở TrailSplineMath (assembly Demo1.VFX.TrailMath)
        // để viết được EditMode test mà không phải tách asmdef cho toàn bộ game code.
        
        #endregion
        
        #region Mesh Generation
        
        void RebuildMesh(float now)
        {
            int count = _smoothedSamples.Count;
            if (count < 2)
            {
                HideMesh();
                return;
            }
            
            int lines = Mathf.Max(2, linesAcrossTrail);
            Transform meshTransform = _layer.meshFilter.transform;
            
            // Clear và pre-allocate
            _vertices.Clear();
            _uvs.Clear();
            _colors.Clear();
            _triangles.Clear();
            
            // Tính fade out factor
            float fadeOutFactor = 1f;
            if (_state == State.Fading)
            {
                fadeOutFactor = 1f - (_fadeOutTimer / fadeOutDuration);
            }
            
            // Tính arc length thực tế của polyline đã làm mượt (chuẩn hoá uv.x về 0..1).
            float smoothedArcLength = 0f;
            for (int i = 1; i < count; i++)
                smoothedArcLength += Vector3.Distance(_smoothedSamples[i].tipPos, _smoothedSamples[i - 1].tipPos);
            
            float currentArcLength = 0f;
            
            for (int i = 0; i < count; i++)
            {
                Sample s = _smoothedSamples[i];
                
                // Tính tuổi (0 = mới nhất, 1 = cũ nhất)
                float age = Mathf.Clamp01((now - s.time) / lifetime);
                
                // Alpha theo curve
                float alpha = fadeAlphaOverLifetime && alphaOverLifetime != null
                    ? alphaOverLifetime.Evaluate(age) : 1f;
                alpha *= fadeOutFactor;
                
                // Color theo gradient
                Color gradColor = colorOverLifetime != null 
                    ? colorOverLifetime.Evaluate(age) : Color.white;
                gradColor.a *= alpha;
                
                // Taper width
                float widthFactor = taperWidth ? Mathf.Lerp(tailWidthRatio, 1f, 1f - age) : 1f;
                
                // Tính UV x theo arc-length của polyline hiện tại
                float uvX = 0f;
                if (smoothedArcLength > 0.0001f)
                {
                    if (i > 0)
                    {
                        currentArcLength += Vector3.Distance(
                            _smoothedSamples[i].tipPos,
                            _smoothedSamples[i - 1].tipPos);
                    }
                    uvX = Mathf.Clamp01(currentArcLength / smoothedArcLength);
                }
                else
                {
                    uvX = (float)i / (count - 1);
                }
                
                // Tạo vertices dọc bề rộng trail
                for (int j = 0; j < lines; j++)
                {
                    float v = j / (float)(lines - 1);
                    Vector3 pos = Vector3.Lerp(s.basePos, s.tipPos, v);
                    
                    // Apply taper (thu nhỏ về phía đuôi)
                    Vector3 center = Vector3.Lerp(s.basePos, s.tipPos, 0.5f);
                    pos = Vector3.Lerp(center, pos, widthFactor);
                    
                    // World: sample là toạ độ world, đổi về local của mesh (identity ở gốc world) cho an toàn.
                    // Local: sample ĐÃ là toạ độ theo cha và mesh cũng identity-local dưới cha đó — dùng thẳng,
                    // đổi thêm lần nữa bằng InverseTransformPoint sẽ bị tính trùng không gian.
                    _vertices.Add(spaceMode == TrailSpace.Local
                        ? pos
                        : meshTransform.InverseTransformPoint(pos));
                    _uvs.Add(new Vector2(uvX, v));
                    _colors.Add(gradColor);
                }
            }
            
            // Generate triangles
            for (int i = 0; i < count - 1; i++)
            {
                for (int j = 0; j < lines - 1; j++)
                {
                    int i0 = i * lines + j;
                    int i1 = i0 + 1;
                    int i2 = i0 + lines;
                    int i3 = i2 + 1;
                    
                    _triangles.Add(i0);
                    _triangles.Add(i2);
                    _triangles.Add(i1);
                    
                    _triangles.Add(i1);
                    _triangles.Add(i2);
                    _triangles.Add(i3);
                }
            }
            
            // Apply vào mesh
            Mesh mesh = _layer.mesh;
            mesh.Clear();
            mesh.SetVertices(_vertices);
            mesh.SetUVs(0, _uvs);
            mesh.SetColors(_colors);
            mesh.SetTriangles(_triangles, 0);
            mesh.RecalculateBounds();
            
            // Apply material settings
            if (_layer.meshRenderer.sharedMaterial != trailMaterial)
                _layer.meshRenderer.sharedMaterial = trailMaterial;
            
            _layer.meshRenderer.GetPropertyBlock(_layer.mpb);
            if (!string.IsNullOrEmpty(dissolvePropertyName))
                _layer.mpb.SetFloat(_dissolveId, dissolveValue);
            _layer.meshRenderer.SetPropertyBlock(_layer.mpb);
            
            _layer.meshRenderer.enabled = true;
        }
        
        void HideMesh()
        {
            if (_layer != null && _layer.meshRenderer != null)
                _layer.meshRenderer.enabled = false;
        }
        
        #endregion
        
        #region Mesh Object Setup

        /// <summary>
        /// Parent mesh theo spaceMode: World = gốc world identity (vertex world, không bám animation vũ khí);
        /// Local = cha của object chứa trail với identity local (vertex đã ở không gian của cha,
        /// nên mesh bám theo chuyển động của cha khi render).
        /// </summary>
        private void ApplyMeshParent(Transform meshTransform)
        {
            Transform parent = spaceMode == TrailSpace.Local ? transform.parent : null;
            meshTransform.SetParent(parent, false);
            meshTransform.localPosition = Vector3.zero;
            meshTransform.localRotation = Quaternion.identity;
            meshTransform.localScale = Vector3.one;
        }

        void SetupMeshObject()
        {
            string goName = name + "_TrailMesh";

            // Tìm hoặc tạo GameObject cho mesh (Local mode: mesh nằm dưới cha, không phải dưới object chứa trail)
            Transform existing = transform.Find(goName);
            if (existing == null && spaceMode == TrailSpace.Local && transform.parent != null)
                existing = transform.parent.Find(goName);
            if (existing != null)
            {
                ApplyMeshParent(existing);

                MeshFilter existingFilter = existing.GetComponent<MeshFilter>();
                MeshRenderer existingRenderer = existing.GetComponent<MeshRenderer>();
                if (existingFilter != null && existingRenderer != null)
                {
                    _layer = new LayerRuntime
                    {
                        go = existing.gameObject,
                        meshFilter = existingFilter,
                        meshRenderer = existingRenderer,
                        mesh = existingFilter.sharedMesh
                    };

                    if (_layer.mesh == null)
                    {
                        _layer.mesh = new Mesh { name = "ProceduralTrailMesh", indexFormat = IndexFormat.UInt32 };
                        _layer.mesh.MarkDynamic();
                        existingFilter.sharedMesh = _layer.mesh;
                    }

                    if (_layer.mpb == null) _layer.mpb = new MaterialPropertyBlock();

                    _appliedSpaceMode = spaceMode;
                    return;
                }

                Destroy(existing.gameObject);
            }
            
            // Tạo mới
            var go = new GameObject(goName);
            // Parent theo spaceMode (xem ApplyMeshParent): World = gốc world để vertex world
            // đứng yên trong không gian; Local = dưới cha của trail để vertex local bám theo cha.
            ApplyMeshParent(go.transform);
            go.layer = gameObject.layer;
            go.hideFlags = HideFlags.HideInHierarchy;
            
            _layer = new LayerRuntime();
            _layer.go = go;
            _layer.meshFilter = go.AddComponent<MeshFilter>();
            _layer.meshRenderer = go.AddComponent<MeshRenderer>();
            
            _layer.mesh = new Mesh { name = "ProceduralTrailMesh", indexFormat = IndexFormat.UInt32 };
            _layer.mesh.MarkDynamic();
            _layer.meshFilter.sharedMesh = _layer.mesh;
            
            _layer.meshRenderer.shadowCastingMode = ShadowCastingMode.Off;
            _layer.meshRenderer.receiveShadows = false;
            _layer.meshRenderer.lightProbeUsage = LightProbeUsage.Off;
            _layer.meshRenderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            _layer.meshRenderer.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            _layer.meshRenderer.enabled = false;

            _layer.mpb = new MaterialPropertyBlock();

            _appliedSpaceMode = spaceMode;
        }
        
        void CleanupMeshObject()
        {
            if (_layer != null)
            {
                if (_layer.mesh != null) Destroy(_layer.mesh);
                if (_layer.go != null) Destroy(_layer.go);
                _layer = null;
            }
        }
        
        void CacheShaderPropertyIds()
        {
            if (!string.IsNullOrEmpty(dissolvePropertyName))
                _dissolveId = Shader.PropertyToID(dissolvePropertyName);
            _colorId = Shader.PropertyToID("_Color");
        }
        
        #endregion
        
        #region Utilities
        
        float Now()
        {
            return useUnscaledTime ? Time.unscaledTime : Time.time;
        }
        
        #endregion
        
        #region Gizmos
        
        void OnDrawGizmosSelected()
        {
            if (!drawGizmos) return;
            
            if (basePoint != null)
            {
                Gizmos.color = Color.cyan;
                Gizmos.DrawWireSphere(basePoint.position, 0.02f);
            }
            
            if (tipPoint != null)
            {
                Gizmos.color = Color.yellow;
                Gizmos.DrawWireSphere(tipPoint.position, 0.02f);
            }
            
            if (basePoint != null && tipPoint != null)
            {
                Gizmos.color = Color.white;
                Gizmos.DrawLine(basePoint.position, tipPoint.position);
            }
        }
        
        #endregion
    }
}
