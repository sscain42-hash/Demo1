using UnityEngine;

public class LockOnIndicator : MonoBehaviour, IIndicatorBehaviour
{
    private Transform _target;
    private Vector3 _offset;
    private bool _isTracking;

    // ═══════════════════════════════════════════════════════════
    // HEALTH RING — vòng máu tròn cùng tâm với icon lock-on
    // ═══════════════════════════════════════════════════════════
    private const int RingTextureSize = 128;
    private const float RingOuterRadiusPx = 60f; // bán kính ngoài trong texture 128×128
    private const float RingInnerRadiusPx = 46f; // bán kính trong → độ dày vòng ≈ 14px

    [Header("=== Health Ring (vòng máu quanh icon lock) ===")]
    [Tooltip("Bật vòng máu tròn quanh icon lock-on, fill theo tỉ lệ HP của mục tiêu. Mục tiêu không có CharacterActor/Health thì vòng tự ẩn, icon vẫn hiện bình thường.")]
    [SerializeField] private bool enableHealthRing = true;

    [Tooltip("Đường kính vòng máu (đơn vị world trước khi nhân scale mục tiêu) — icon lock có kích thước 1")]
    [Range(0.5f, 3f)]
    [SerializeField] private float healthRingDiameter = 1.3f;

    [Tooltip("Màu vòng máu khi đầy HP")]
    [SerializeField] private Color healthRingFullColor = new Color(0.3f, 0.9f, 0.35f);

    [Tooltip("Màu vòng máu khi sắp chết (0 HP)")]
    [SerializeField] private Color healthRingLowColor = new Color(0.95f, 0.25f, 0.2f);

    [Tooltip("Màu phần vòng chưa fill (nền sau phần máu đã mất)")]
    [SerializeField] private Color healthRingBackgroundColor = new Color(0f, 0f, 0f, 0.45f);

    private CharacterActor _actor;
    private Transform _healthRingTransform;
    private SpriteRenderer _healthRingRenderer;
    private Texture2D _healthRingTexture;
    private Sprite _healthRingSprite;
    private int _lastDrawnCurrent = int.MinValue;
    private int _lastDrawnMax = int.MinValue;

    private void Awake() => EnsureHealthRing();

    public void Initialize(Transform caster, Transform target, Vector3 offset,Vector3 scale)
    {
        _target = target;
        _offset = offset;
        _isTracking = _target != null;

        // Điều chỉnh kích thước của Canvas trong không gian 3D dựa theo đòn đánh
        transform.localScale = target.localScale;

        BindHealthRing(target);
    }

    public void Tick()
    {
        // Nếu mục tiêu chết hoặc biến mất -> Tự động trả bản thân về Pool
        if (!_isTracking || _target == null || !_target.gameObject.activeInHierarchy)
        {
            if (TryGetComponent(out Reference myRef))
            {
                myRef.Release();
            }
            return;
        }

        // 🔥 BÁM CHẶT: Tính toán vị trí ở LateUpdate để không bao giờ bị chậm nhịp
        transform.position = _target.position + _offset;
    }

    private void OnDisable() => UnbindHealthRing();

    private void OnDestroy()
    {
        UnbindHealthRing();
        if (_healthRingSprite != null) Destroy(_healthRingSprite);
        if (_healthRingTexture != null) Destroy(_healthRingTexture);
    }

    // ═══════════════════════════════════════════════════════════
    // HEALTH RING
    // ═══════════════════════════════════════════════════════════
    /// <summary>Tạo child "HealthRing" cùng tâm icon (pool tạo sẵn nhiều instance nên texture vẽ riêng từng instance).</summary>
    private void EnsureHealthRing()
    {
        if (_healthRingRenderer != null) return;

        var ringGO = new GameObject("HealthRing");
        ringGO.transform.SetParent(transform, false);
        ringGO.transform.localPosition = Vector3.zero;
        _healthRingTransform = ringGO.transform;
        _healthRingTransform.localScale = new Vector3(healthRingDiameter, healthRingDiameter, 1f);

        _healthRingTexture = new Texture2D(RingTextureSize, RingTextureSize, TextureFormat.RGBA32, false)
        {
            name = "LockOnHealthRing",
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp
        };

        // ppu = kích thước texture → sprite rộng đúng 1 unit trước khi nhân healthRingDiameter
        _healthRingSprite = Sprite.Create(
            _healthRingTexture,
            new Rect(0, 0, RingTextureSize, RingTextureSize),
            new Vector2(0.5f, 0.5f),
            RingTextureSize);

        _healthRingRenderer = ringGO.AddComponent<SpriteRenderer>();
        _healthRingRenderer.sprite = _healthRingSprite;
        _healthRingRenderer.sortingOrder = 10; // nổi trên icon khi vòng chồng lên mép icon
        _healthRingRenderer.enabled = false;
    }

    private void BindHealthRing(Transform target)
    {
        UnbindHealthRing();
        EnsureHealthRing();
        _healthRingRenderer.enabled = false;

        if (!enableHealthRing || target == null) return;

        // Target truyền vào là HitPoint/xương chest nằm dưới root của địch
        _actor = target.GetComponentInParent<CharacterActor>();
        if (_actor == null || _actor.Health == null)
        {
            _actor = null;
            return;
        }

        _actor.Health.OnCurrentValueChangeEvent += HandleHealthChanged;
        _actor.Health.OnMaxValueChangeEvent += HandleMaxHealthChanged;
        _actor.Health.OnInitValueEvent += HandleHealthInit;

        _healthRingTransform.localScale = new Vector3(healthRingDiameter, healthRingDiameter, 1f);
        RefreshHealthRing(true);
    }

    private void UnbindHealthRing()
    {
        if (_actor != null && _actor.Health != null)
        {
            _actor.Health.OnCurrentValueChangeEvent -= HandleHealthChanged;
            _actor.Health.OnMaxValueChangeEvent -= HandleMaxHealthChanged;
            _actor.Health.OnInitValueEvent -= HandleHealthInit;
        }
        _actor = null;
    }

    private void HandleHealthChanged(int newValue) => RefreshHealthRing();
    private void HandleMaxHealthChanged(int newValue) => RefreshHealthRing();
    private void HandleHealthInit(int currentValue, int maxValue) => RefreshHealthRing();

    private void RefreshHealthRing(bool force = false)
    {
        EnsureHealthRing();

        if (_actor == null || _actor.Health == null)
        {
            _healthRingRenderer.enabled = false;
            return;
        }

        int current = _actor.Health.CurrentValue;
        int max = _actor.Health.MaxValue;

        _healthRingRenderer.enabled = enableHealthRing && max > 0;
        if (!_healthRingRenderer.enabled) return;
        if (!force && current == _lastDrawnCurrent && max == _lastDrawnMax) return;

        _lastDrawnCurrent = current;
        _lastDrawnMax = max;

        float fraction = max > 0 ? Mathf.Clamp01((float)current / max) : 0f;
        DrawHealthRing(fraction);
    }

    /// <summary>
    /// Vẽ vòng máu lên texture: nền tối toàn vòng + phần máu fill từ đỉnh đi xuống theo kim đồng hồ.
    /// Chỉ gọi khi HP đổi (event) nên chi phí 128×128 không đáng kể.
    /// </summary>
    private void DrawHealthRing(float fraction)
    {
        Color fillColor = Color.Lerp(healthRingLowColor, healthRingFullColor, fraction);
        float fillAngle = fraction * 360f;
        float center = (RingTextureSize - 1) * 0.5f;

        for (int y = 0; y < RingTextureSize; y++)
        {
            for (int x = 0; x < RingTextureSize; x++)
            {
                float dx = x - center;
                float dy = y - center;
                float distance = Mathf.Sqrt(dx * dx + dy * dy);

                // Phủ mép trong/ngoài vòng lệch nửa pixel → khử răng cưa 1px
                float edgeCoverage = Mathf.Clamp01(
                    Mathf.Min(distance - RingInnerRadiusPx, RingOuterRadiusPx - distance) + 0.5f);
                if (edgeCoverage <= 0f)
                {
                    _healthRingTexture.SetPixel(x, y, Color.clear);
                    continue;
                }

                // Góc quét từ đỉnh (12h) đi xuống theo kim đồng hồ: phải = 90°, đáy = 180°, trái = 270°
                float angleFromTop = Mathf.Repeat(90f - Mathf.Atan2(dy, dx) * Mathf.Rad2Deg, 360f);

                // Mức fill tại pixel: 1 = đã fill, 0 = nền. Khử răng cưa ở mép đang fill bằng cách
                // blend fill↔nền trong ±1° quanh mép (không được nhân alpha nền về 0 ở vùng xa mép).
                float fillMix;
                if (fraction <= 0f) fillMix = 0f;
                else if (fraction >= 1f) fillMix = 1f;
                else fillMix = Mathf.Clamp01((fillAngle - angleFromTop) * 0.5f + 0.5f);

                Color pixel = Color.Lerp(healthRingBackgroundColor, fillColor, fillMix);
                pixel.a *= edgeCoverage;
                _healthRingTexture.SetPixel(x, y, pixel);
            }
        }

        _healthRingTexture.Apply();
    }
}
