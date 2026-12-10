using UnityEngine;

namespace Demo1.VFX
{
    /// <summary>
    /// Toán thuần cho spline của sword trail: Catmull-Rom centripetal, cubic Hermite
    /// (dạng tương đương Bézier), clamp tangent và ước lượng độ dài cung.
    ///
    /// Tách riêng khỏi <see cref="ProceduralSwordTrail"/> để có assembly definition
    /// riêng (<c>Demo1.VFX.TrailMath</c>) và viết được EditMode test — game code vẫn
    /// nằm ở Assembly-CSharp nên test asmdef không thể tham chiếu trực tiếp.
    ///
    /// Tất cả hàm đều là pure static, không cấp phát heap (Zero-GC).
    /// </summary>
    public static class TrailSplineMath
    {
        /// <summary>
        /// Catmull-Rom centripetal (alpha = 0.5): tránh overshoot/loop khi sample
        /// không đều nhau, cho đường cung tròn đẹp thay vì gợn sóng.
        /// </summary>
        public static Vector3 CatmullRom(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t)
        {
            float d01 = Mathf.Pow(Mathf.Max(Vector3.Distance(p0, p1), 1e-4f), 0.5f);
            float d12 = Mathf.Pow(Mathf.Max(Vector3.Distance(p1, p2), 1e-4f), 0.5f);
            float d23 = Mathf.Pow(Mathf.Max(Vector3.Distance(p2, p3), 1e-4f), 0.5f);

            float t0 = 0f;
            float t1 = t0 + d01;
            float t2 = t1 + d12;
            float t3 = t2 + d23;

            float tt = Mathf.Lerp(t1, t2, t);

            // Barry-Goldman formulation
            Vector3 a1 = ((t1 - tt) * p0 + (tt - t0) * p1) / (t1 - t0);
            Vector3 a2 = ((t2 - tt) * p1 + (tt - t1) * p2) / (t2 - t1);
            Vector3 a3 = ((t3 - tt) * p2 + (tt - t2) * p3) / (t3 - t2);

            Vector3 b1 = ((t2 - tt) * a1 + (tt - t0) * a2) / (t2 - t0);
            Vector3 b2 = ((t3 - tt) * a2 + (tt - t1) * a3) / (t3 - t1);

            return ((t2 - tt) * b1 + (tt - t1) * b2) / (t2 - t1);
        }

        /// <summary>
        /// Cubic Hermite (dạng tương đương cubic Bézier): tangent tại 2 đầu suy từ
        /// vận tốc thật của kiếm đo được tại sample, × thời lượng đoạn × tension.
        /// </summary>
        public static Vector3 CubicHermite(Vector3 p0, Vector3 p1, Vector3 m0, Vector3 m1, float t)
        {
            float t2 = t * t;
            float t3 = t2 * t;

            float h00 = 2f * t3 - 3f * t2 + 1f; // p0
            float h10 = t3 - 2f * t2 + t;       // m0
            float h01 = -2f * t3 + 3f * t2;     // p1
            float h11 = t3 - t2;                // m1

            return h00 * p0 + h10 * m0 + h01 * p1 + h11 * m1;
        }

        /// <summary>Clamp độ dài tangent ≤ 1× đoạn để đường cong không overshoot thành loop khi sample thưa.</summary>
        public static Vector3 ClampTangent(Vector3 tangent, Vector3 from, Vector3 to)
        {
            float maxLen = Vector3.Distance(from, to) * 1.0f;
            float mag = tangent.magnitude;
            if (mag > maxLen && mag > 1e-6f)
                tangent *= maxLen / mag;
            return tangent;
        }

        /// <summary>Ước lượng độ dài đường Bézier bằng đa giác điều khiển (để chia ring đều theo cung).</summary>
        public static float CubicBezierApproxLength(Vector3 p0, Vector3 p1, Vector3 m0, Vector3 m1)
        {
            Vector3 b1 = p0 + m0 / 3f;
            Vector3 b2 = p1 - m1 / 3f;
            return Vector3.Distance(p0, b1) + Vector3.Distance(b1, b2) + Vector3.Distance(b2, p1);
        }
    }
}
