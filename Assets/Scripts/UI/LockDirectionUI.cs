using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// Đường chỉ hướng lock-target vẽ bằng UI Toolkit.
///
/// Khi TargetLockManager.IsLocked:
///   - Target hiện trên màn hình → line kéo từ vị trí target tới RÌA ĐỐI DIỆN
///     (địch bên trái → line chạy sang rìa phải; địch bên phải → rìa trái).
///   - Target ngoài màn hình / sau lưng camera → điểm bắt đầu kẹp vào mép màn
///     hình gần target nhất, line vẫn chỉ về phía đối diện.
///
/// Tự spawn khi vào Play mode — không cần gắn vào scene.
/// Yêu cầu PanelSettings tại Resources/UI/LockDirectionPanelSettings.
/// </summary>
[RequireComponent(typeof(UIDocument))]
public class LockDirectionUI : MonoBehaviour
{
    private const string PanelSettingsResourcePath = "UI/LockDirectionPanelSettings";

    private UIDocument _doc;
    private TargetLockManager _lockManager;
    private Camera _cam;

    private VisualElement _root;
    private VisualElement _line;
    private float _alpha;

    [Header("Line Style")]
    [SerializeField] private Color lineColor = new Color(0.3f, 0.9f, 1f, 0.85f);
    [SerializeField, Range(1f, 8f)] private float lineThickness = 3f;
    [Tooltip("Khoảng cách từ mép màn hình tới điểm bắt đầu/kết thúc line (panel units)")]
    [SerializeField] private float edgePadding = 4f;
    [SerializeField] private float fadeSpeed = 10f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AutoSpawn()
    {
        if (!Application.isPlaying) return;
        if (FindAnyObjectByType<LockDirectionUI>() != null) return;

        var go = new GameObject(nameof(LockDirectionUI));
        go.AddComponent<LockDirectionUI>();
    }

    private void Awake()
    {
        _doc = GetComponent<UIDocument>();

        if (_doc.panelSettings == null)
        {
            var settings = Resources.Load<PanelSettings>(PanelSettingsResourcePath);
            if (settings == null)
            {
                Debug.LogWarning($"[LockDirectionUI] Thiếu PanelSettings: Resources/{PanelSettingsResourcePath}.asset — line sẽ không hiển thị.");
                enabled = false;
                return;
            }
            _doc.panelSettings = settings;
        }
    }

    private void OnEnable() => BuildUI();

    private void OnDisable()
    {
        _root = null;
        _line = null;
    }

    private void BuildUI()
    {
        var root = _doc.rootVisualElement;
        root.Clear();
        root.style.position = Position.Absolute;
        root.style.left = 0; root.style.top = 0; root.style.right = 0; root.style.bottom = 0;
        root.pickingMode = PickingMode.Ignore;

        _line = new VisualElement { name = "lock-direction-line" };
        _line.style.position = Position.Absolute;
        _line.style.backgroundColor = lineColor;
        _line.style.transformOrigin = new TransformOrigin(Length.Percent(50), Length.Percent(50));
        _line.pickingMode = PickingMode.Ignore;
        _line.visible = false;
        root.Add(_line);

        _root = root;
    }

    private void Update()
    {
        if (_root == null) return;
        if (_lockManager == null) _lockManager = FindAnyObjectByType<TargetLockManager>();
        if (_cam == null) _cam = Camera.main;
        if (_lockManager == null || _cam == null)
        {
            _alpha = 0f;
            _line.visible = false;
            return;
        }

        var target = _lockManager.CurrentTarget;
        bool active = _lockManager.IsLocked && target != null;
        _alpha = Mathf.MoveTowards(_alpha, active ? 1f : 0f, fadeSpeed * Time.unscaledDeltaTime);

        if (_alpha <= 0f)
        {
            _line.visible = false;
            return;
        }

        // ── Vị trí target trên màn hình (panel units) ──
        Vector3 vp = _cam.WorldToViewportPoint(target.transform.position + Vector3.up * 1f);
        bool behind = vp.z <= 0f;

        float panelW = _root.worldBound.width;
        float panelH = _root.worldBound.height;
        if (panelW <= 0f || panelH <= 0f) return;

        float sx, sy;
        if (behind)
        {
            // Sau lưng camera: xác định phía ngang bằng camera-space X,
            // kẹp điểm bắt đầu vào rìa màn hình ở giữa chiều cao
            Vector3 local = _cam.transform.InverseTransformPoint(target.transform.position);
            bool targetRight = local.x > 0f;
            sx = targetRight ? panelW - edgePadding : edgePadding;
            sy = panelH * 0.5f;
        }
        else
        {
            // Kẹp viewport vào trong màn hình (target ngoài màn hình vẫn neo vào mép gần nhất)
            float cx = Mathf.Clamp(vp.x, 0f, 1f);
            float cy = Mathf.Clamp(vp.y, 0f, 1f);
            sx = Mathf.Lerp(edgePadding, panelW - edgePadding, cx);
            sy = Mathf.Lerp(panelH - edgePadding, edgePadding, cy); // UI Toolkit: y hướng xuống
        }

        // ── Điểm kết thúc: rìa đối diện theo phương ngang ──
        bool enemyLeft = sx < panelW * 0.5f;
        float ex = enemyLeft ? panelW - edgePadding : edgePadding; // trái → phải, phải → trái
        float ey = sy;

        float dx = ex - sx;
        float dy = ey - sy;
        float len = Mathf.Sqrt(dx * dx + dy * dy);
        if (len < 1f) { _line.visible = false; return; }

        float angle = Mathf.Atan2(dy, dx) * Mathf.Rad2Deg;
        float midX = (sx + ex) * 0.5f;
        float midY = (sy + ey) * 0.5f;

        _line.visible = true;
        _line.style.width = len;
        _line.style.height = lineThickness;
        _line.style.left = midX - len * 0.5f;
        _line.style.top = midY - lineThickness * 0.5f;
        _line.style.rotate = new Rotate(angle);
        _line.style.opacity = _alpha;
    }
}
