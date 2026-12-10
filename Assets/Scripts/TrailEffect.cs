using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(LineRenderer))]
public class TrailEffect : MonoBehaviour
{
    [Header("Trail Appearance")]
    [Tooltip("Màu của trail.")]
    public Color trailColor = Color.white;
    
    [Tooltip("Độ rộng của trail.")]
    public float trailWidth = 0.05f;
    
    [Tooltip("Thời gian tồn tại của trail (giây).")]
    public float lifetime = 0.5f;
    
    [Tooltip("Số điểm tối đa trên trail.")]
    public int maxPoints = 50;
    
    [Tooltip("Khoảng cách tối thiểu giữa các điểm.")]
    public float minDistance = 0.02f;
    
    [Header("Emission/Glow")]
    [Tooltip("Bật phát sáng (cần shader hỗ trợ emission).")]
    public bool useEmission = true;
    
    [Range(0f, 5f)]
    [Tooltip("Độ sáng emission.")]
    public float emissionIntensity = 1.5f;
    
    [Header("Fade")]
    [Tooltip("Tắt dần alpha theo tuổi.")]
    public bool fadeOverLifetime = true;
    
    [Tooltip("Curve alpha theo thời gian (0 = mới, 1 = cũ).")]
    public AnimationCurve fadeCurve = new AnimationCurve(
        new Keyframe(0f, 1f),
        new Keyframe(1f, 0f));
    
    private LineRenderer lineRenderer;
    private List<Vector3> points = new List<Vector3>();
    private List<float> pointTimes = new List<float>();
    private Vector3 lastPosition;
    
    void Awake()
    {
        lineRenderer = GetComponent<LineRenderer>();
        SetupLineRenderer();
    }
    
    void OnEnable()
    {
        if (lineRenderer == null) lineRenderer = GetComponent<LineRenderer>();
        SetupLineRenderer();
        ClearTrail();
        lastPosition = transform.position;
    }
    
    void OnDisable()
    {
        ClearTrail();
    }
    
    void SetupLineRenderer()
    {
        lineRenderer.startWidth = trailWidth;
        lineRenderer.endWidth = trailWidth;
        lineRenderer.startColor = trailColor;
        lineRenderer.endColor = trailColor;
        lineRenderer.useWorldSpace = true;
        lineRenderer.loop = false;
        lineRenderer.material = CreateTrailMaterial();
        lineRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        lineRenderer.receiveShadows = false;
    }
    
    Material CreateTrailMaterial()
    {
        // Tìm shader cho glowing trail
        Shader shader = Shader.Find("Custom/GlowingTrail");
        if (shader == null) shader = Shader.Find("Sprites/Default");
        if (shader == null) shader = Shader.Find("Unlit/Transparent");
        
        Material mat = new Material(shader);
        mat.color = trailColor;
        return mat;
    }
    
    void Update()
    {
        Vector3 currentPos = transform.position;
        float dist = Vector3.Distance(currentPos, lastPosition);
        
        // Thêm điểm mới nếu di chuyển đủ xa
        if (dist > minDistance)
        {
            AddPoint(currentPos);
            lastPosition = currentPos;
        }
        
        // Xóa điểm cũ
        RemoveExpiredPoints();
        
        // Cập nhật LineRenderer
        UpdateLineRenderer();
    }
    
    void AddPoint(Vector3 position)
    {
        points.Add(position);
        pointTimes.Add(Time.time);
        
        // Giới hạn số điểm
        if (points.Count > maxPoints)
        {
            points.RemoveAt(0);
            pointTimes.RemoveAt(0);
        }
    }
    
    void RemoveExpiredPoints()
    {
        float expireTime = Time.time - lifetime;
        
        while (points.Count > 0 && pointTimes[0] < expireTime)
        {
            points.RemoveAt(0);
            pointTimes.RemoveAt(0);
        }
    }
    
    void UpdateLineRenderer()
    {
        int count = points.Count;
        if (count < 2)
        {
            lineRenderer.enabled = false;
            return;
        }
        
        lineRenderer.enabled = true;
        lineRenderer.positionCount = count;
        
        for (int i = 0; i < count; i++)
        {
            lineRenderer.SetPosition(i, points[i]);
        }
        
        // Update width taper (đầu dày hơn đuôi)
        lineRenderer.startWidth = trailWidth;
        lineRenderer.endWidth = trailWidth * 0.3f;
        
        // Update fade
        if (fadeOverLifetime)
        {
            float age0 = (Time.time - pointTimes[0]) / lifetime;
            float ageN = (Time.time - pointTimes[count - 1]) / lifetime;
            
            Color startColor = trailColor;
            Color endColor = trailColor;
            
            startColor.a *= fadeCurve.Evaluate(Mathf.Clamp01(age0));
            endColor.a *= fadeCurve.Evaluate(Mathf.Clamp01(ageN));
            
            lineRenderer.startColor = startColor;
            lineRenderer.endColor = endColor;
        }
        else
        {
            lineRenderer.startColor = trailColor;
            lineRenderer.endColor = trailColor;
        }
        
        // Update emission
        if (useEmission)
        {
            lineRenderer.material.EnableKeyword("_EMISSION");
            lineRenderer.material.SetColor("_EmissionColor", trailColor * emissionIntensity);
        }
        else
        {
            lineRenderer.material.DisableKeyword("_EMISSION");
        }
    }
    
    public void ClearTrail()
    {
        points.Clear();
        pointTimes.Clear();
        lineRenderer.positionCount = 0;
        lineRenderer.enabled = false;
    }
    
    void OnValidate()
    {
        if (lineRenderer == null) lineRenderer = GetComponent<LineRenderer>();
        if (lineRenderer != null)
        {
            lineRenderer.startWidth = trailWidth;
            lineRenderer.endWidth = trailWidth * 0.3f;
        }
    }
}
