using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Target Lock-on kiểu Risk of Rain 2 — vùng quét hình tròn tâm CROSSHAIR (screen-space).
///
/// - SCAN REGION: chỉ những object nằm trong vòng tròn tâm màn hình
///   (bán kính = scanRadiusViewport × chiều cao màn hình) mới được lock.
///   UI (TargetScanCrosshairUI) vẽ vòng tròn này + crosshair "[o]".
/// - AUTO LOCK: quét mỗi scanInterval, chọn mục tiêu gần tâm crosshair nhất
///   (tie-break: khoảng cách world). Hysteresis chống giật lock.
/// - Mất lock khi không còn object nào trong vùng quét / target chết / vượt loseLockRadius.
/// - TOGGLE: phím toggleLockKey / Middle Mouse → bật/tắt lock-on.
/// - CYCLE: phím cycleTargetKey → nhảy sang ứng viên kế tiếp trong vùng quét.
/// </summary>
public class TargetLockManager : MonoBehaviour
{
    // ═══════════════════════════════════════════════════════════
    // PUBLIC API
    // ═══════════════════════════════════════════════════════════
    private GameObject _currentTarget;
    public GameObject CurrentTarget => _currentTarget;
    public bool IsLocked => _currentTarget != null;
    public bool IsSuspended => _userSuspended;

    public event Action<GameObject> OnTargetLocked;
    public event Action OnTargetUnlocked;

    // ═══════════════════════════════════════════════════════════
    // SCAN REGION (screen-space, tâm = crosshair)
    // ═══════════════════════════════════════════════════════════
    [Header("=== Scan Region (tâm crosshair) ===")]
    [Tooltip("Bán kính vùng quét tính theo tỉ lệ chiều cao màn hình. 0.15 = 15% chiều cao màn hình")]
    [SerializeField, Range(0.02f, 0.5f)] private float scanRadiusViewport = 0.15f;

    /// <summary>Bán kính vùng quét (fraction of screen height) — cho UI vẽ vòng tròn.</summary>
    public float ScanRadiusViewport => scanRadiusViewport;

    /// <summary>Số object hợp lệ đang nằm trong vùng quét ở lần scan gần nhất.</summary>
    public int ScanHitCount => _scanHitCount;
    public bool HasScanCandidate => _scanHitCount > 0;

    // ═══════════════════════════════════════════════════════════
    // DETECTION (world-space acquisition range)
    // ═══════════════════════════════════════════════════════════
    [Header("=== Detection ===")]
    [Tooltip("Layer chứa mục tiêu. Để 0 = tự động dùng layer 'Enemy'")]
    [SerializeField] private LayerMask targetLayer = 0;

    [Tooltip("Tầm acquire tối đa (world) — ứng viên phải nằm trong bán kính này VÀ trong vòng quét crosshair")]
    [SerializeField] private float lockRadius = 15f;

    [Tooltip("Mất lock nếu target xa hơn giá trị này (world)")]
    [SerializeField] private float loseLockRadius = 22f;

    [Tooltip("Chu kỳ quét lại mục tiêu (giây)")]
    [SerializeField] private float scanInterval = 0.08f;

    // ═══════════════════════════════════════════════════════════
    // HYSTERESIS
    // ═══════════════════════════════════════════════════════════
    [Header("=== Retarget ===")]
    [Tooltip("Target mới phải gần tâm crosshair hơn target hiện tại X% bán kính mới bị đổi (chống giật lock)")]
    [Range(0f, 1f)] [SerializeField] private float retargetMargin = 0.15f;

    // ═══════════════════════════════════════════════════════════
    // INPUT
    // ═══════════════════════════════════════════════════════════
    [Header("=== Input ===")]
    [Tooltip("Phím bật/tắt lock-on")]
    [SerializeField] private Key toggleLockKey = Key.T;

    [Tooltip("Phím chuyển sang target kế tiếp")]
    [SerializeField] private Key cycleTargetKey = Key.V;

    [Tooltip("Middle Mouse Button cũng dùng để toggle lock-on")]
    [SerializeField] private bool useMiddleMouseToggle = true;

    // ═══════════════════════════════════════════════════════════
    // STATE
    // ═══════════════════════════════════════════════════════════
    [Header("=== State ===")]
    public bool IsLockingEnabled = true;

    private bool _userSuspended;
    private float _scanTimer;
    private Camera _cam;
    private LayerMask _effectiveLayer;
    private int _scanHitCount;

    private readonly Collider[] _hitBuffer = new Collider[32];
    private readonly List<ScoredTarget> _candidates = new List<ScoredTarget>(32);

    private struct ScoredTarget
    {
        public GameObject root;
        public float screenDistPx; // khoảng cách tới tâm crosshair (pixel)
        public float worldDist;    // tie-break
    }

    // ═══════════════════════════════════════════════════════════
    // LIFECYCLE
    // ═══════════════════════════════════════════════════════════
    private void Awake()
    {
        _effectiveLayer = targetLayer != 0 ? targetLayer : LayerMask.GetMask("Enemy");
        _cam = Camera.main;
    }

    private void Update()
    {
        if (_cam == null) _cam = Camera.main;

        HandleInput();

        _scanTimer -= Time.deltaTime;
        if (_scanTimer > 0f) return;
        _scanTimer = scanInterval;

        UpdateLock();
    }

    // ═══════════════════════════════════════════════════════════
    // INPUT
    // ═══════════════════════════════════════════════════════════
    private void HandleInput()
    {
        var kb = Keyboard.current;
        var mouse = Mouse.current;
        if (kb == null && mouse == null) return;

        bool toggle = (kb != null && kb[toggleLockKey].wasPressedThisFrame)
                   || (useMiddleMouseToggle && mouse != null && mouse.middleButton.wasPressedThisFrame);
        bool cycle = kb != null && kb[cycleTargetKey].wasPressedThisFrame;

        if (toggle)
        {
            _userSuspended = !_userSuspended;
            if (_userSuspended)
            {
                Unlock();
            }
            else
            {
                // Bật lại → quét ngay lập tức lấy target tốt nhất
                UpdateLock(true);
            }
        }

        if (cycle && IsLockingEnabled && !_userSuspended)
            CycleTarget();
    }

    // ═══════════════════════════════════════════════════════════
    // CORE LOGIC — scan region tâm crosshair
    // ═══════════════════════════════════════════════════════════
    private void UpdateLock(bool forceAcquire = false)
    {
        if (!IsLockingEnabled || _userSuspended)
        {
            _scanHitCount = 0;
            if (IsLocked) Unlock();
            return;
        }

        // 1. Target hiện tại còn hợp lệ không?
        if (IsLocked && !IsValidTarget(_currentTarget))
        {
            SetTarget(null);
            return;
        }

        // 2. Quét ứng viên trong vòng crosshair
        GatherScanCandidates();

        if (_candidates.Count == 0)
        {
            // RoR2-style: không còn object nào trong vùng quét → mất lock
            if (IsLocked) SetTarget(null);
            return;
        }

        // 3. Gần tâm crosshair nhất là best (worldDist chỉ là tie-break)
        _candidates.Sort(CompareCandidates);
        var best = _candidates[0];

        if (!IsLocked)
        {
            SetTarget(best.root);
            return;
        }

        // 4. Hysteresis — chỉ đổi khi target mới gần tâm hơn đủ margin
        if (best.root != _currentTarget)
        {
            float marginPx = retargetMargin * ScanRadiusPx();
            if (best.screenDistPx < ScreenDistPxOf(_currentTarget) - marginPx)
                SetTarget(best.root);
        }
    }

    private void CycleTarget()
    {
        GatherScanCandidates();
        if (_candidates.Count == 0) return;

        _candidates.Sort(CompareCandidates);

        int currentIndex = -1;
        for (int i = 0; i < _candidates.Count; i++)
        {
            if (_candidates[i].root == _currentTarget) { currentIndex = i; break; }
        }

        int nextIndex = (currentIndex + 1) % _candidates.Count;
        if (nextIndex == currentIndex && _candidates.Count > 1)
            nextIndex = (nextIndex + 1) % _candidates.Count;

        SetTarget(_candidates[nextIndex].root);
    }

    private static int CompareCandidates(ScoredTarget a, ScoredTarget b)
    {
        int c = a.screenDistPx.CompareTo(b.screenDistPx);
        return c != 0 ? c : a.worldDist.CompareTo(b.worldDist);
    }

    // ═══════════════════════════════════════════════════════════
    // SCAN — physics overlap (world range) + screen-space filter (vòng crosshair)
    // ═══════════════════════════════════════════════════════════
    private void GatherScanCandidates()
    {
        _candidates.Clear();
        _scanHitCount = 0;

        if (_cam == null) return;

        Vector3 origin = transform.position;
        float radiusPx = ScanRadiusPx();
        int count = Physics.OverlapSphereNonAlloc(origin, lockRadius, _hitBuffer, _effectiveLayer);

        for (int i = 0; i < count; i++)
        {
            var col = _hitBuffer[i];
            if (col == null) continue;

            // Resolve về root combat object (collider thường nằm trên child)
            var actor = col.GetComponentInParent<CharacterActor>();
            GameObject root = actor != null ? actor.gameObject : col.gameObject;

            // Bỏ qua bản thân player
            if (root == gameObject || root.transform.IsChildOf(transform)) continue;
            if (!root.activeInHierarchy) continue;

            // Actor chết → bỏ
            if (actor != null && actor.Health != null && actor.Health.CurrentValue <= 0)
                continue;

            // Dedupe
            bool dup = false;
            for (int j = 0; j < _candidates.Count; j++)
                if (_candidates[j].root == root) { dup = true; break; }
            if (dup) continue;

            float worldDist = Vector3.Distance(origin, root.transform.position);

            // 🔥 SCREEN-SPACE FILTER — chỉ nhận object trong vòng tròn tâm crosshair
            float screenDist = ScreenDistPxOf(root);
            if (screenDist < 0f || screenDist > radiusPx) continue;

            _candidates.Add(new ScoredTarget
            {
                root = root,
                screenDistPx = screenDist,
                worldDist = worldDist
            });
        }

        _scanHitCount = _candidates.Count;
    }

    /// <summary>
    /// Khoảng cách pixel từ tâm màn hình (crosshair) tới target.
    /// Trả về -1 nếu target ở sau camera / không project được.
    /// </summary>
    private float ScreenDistPxOf(GameObject target)
    {
        if (_cam == null || target == null) return -1f;

        Vector3 vp = _cam.WorldToViewportPoint(target.transform.position + Vector3.up * 1f);
        if (vp.z <= 0f) return -1f; // sau lưng camera

        float dx = (vp.x - 0.5f) * Screen.width;
        float dy = (vp.y - 0.5f) * Screen.height;
        return Mathf.Sqrt(dx * dx + dy * dy);
    }

    private float ScanRadiusPx()
    {
        return scanRadiusViewport * Screen.height;
    }

    // ═══════════════════════════════════════════════════════════
    // TARGET VALIDITY
    // ═══════════════════════════════════════════════════════════
    private bool IsValidTarget(GameObject target)
    {
        if (target == null || !target.activeInHierarchy) return false;

        // Chết rồi (Health về 0) → invalid
        var actor = target.GetComponent<CharacterActor>();
        if (actor != null && actor.Health != null && actor.Health.CurrentValue <= 0)
            return false;

        float dist = Vector3.Distance(transform.position, target.transform.position);
        return dist <= loseLockRadius;
    }

    // ═══════════════════════════════════════════════════════════
    // LOCK / UNLOCK
    // ═══════════════════════════════════════════════════════════
    private void SetTarget(GameObject target)
    {
        if (_currentTarget == target) return;

        Unlock();

        _currentTarget = target;
        if (target != null)
        {
            IndicatorManager.Instance?.SpawnIndicator(
                IndicatorKey.LockOnTarget, target.transform, Vector3.zero);
            OnTargetLocked?.Invoke(target);
        }
    }

    public void Unlock()
    {
        if (_currentTarget == null) return;

        _currentTarget = null;
        IndicatorManager.Instance?.ClearActiveIndicator();
        OnTargetUnlocked?.Invoke();
    }

    /// <summary>Giữ tương thích: gọi từ Detection event cũ (nếu còn dùng).</summary>
    public void TryLock(GameObject target)
    {
        if (!IsLockingEnabled || _userSuspended || IsLocked || target == null) return;
        if (!IsValidTarget(target)) return;
        SetTarget(target);
    }

    // ═══════════════════════════════════════════════════════════
    // GIZMOS
    // ═══════════════════════════════════════════════════════════
#if UNITY_EDITOR
    private void OnDrawGizmosSelected()
    {
        // World-space acquisition range
        Gizmos.color = new Color(0.2f, 0.8f, 1f, 0.4f);
        Gizmos.DrawWireSphere(transform.position, lockRadius);
        Gizmos.color = new Color(1f, 0.4f, 0.2f, 0.25f);
        Gizmos.DrawWireSphere(transform.position, loseLockRadius);

        // Ghi chú: scan region thật là vòng tròn SCREEN-SPACE tâm crosshair
        // — xem trực quan qua TargetScanCrosshairUI trong Play mode.
    }
#endif
}
