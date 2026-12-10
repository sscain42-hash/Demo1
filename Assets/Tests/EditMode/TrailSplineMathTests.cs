using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools.Constraints;
using Is = UnityEngine.TestTools.Constraints.Is;

namespace Demo1.VFX.Tests
{
    /// <summary>
    /// EditMode test cho toán spline của sword trail (<see cref="TrailSplineMath"/>).
    ///
    /// Bao phủ 3 nhóm theo yêu cầu verify:
    /// 1. Nominal — đường cong đi qua 2 đầu đoạn, cung tròn đều không gợn.
    /// 2. Boundary — điểm trùng nhau / đoạn dài 0 không sinh NaN.
    /// 3. Regression — Hermite suy biến về Lerp khi tangent = 0, clamp tangent không vượt 1× đoạn.
    /// Kèm Zero-GC assertion cho hot path.
    /// </summary>
    public class TrailSplineMathTests
    {
        const float Eps = 1e-4f;

        #region 1. Nominal

        [Test]
        public void CatmullRom_Endpoints_AreInterpolated()
        {
            Vector3 p0 = new Vector3(-1f, 0f, 0f);
            Vector3 p1 = new Vector3(0f, 0f, 0f);
            Vector3 p2 = new Vector3(1f, 0f, 0f);
            Vector3 p3 = new Vector3(2f, 0f, 0f);

            Vector3 atStart = TrailSplineMath.CatmullRom(p0, p1, p2, p3, 0f);
            Vector3 atEnd = TrailSplineMath.CatmullRom(p0, p1, p2, p3, 1f);

            Assert.That(Vector3.Distance(atStart, p1), Is.LessThan(Eps), "t=0 phải trùng p1");
            Assert.That(Vector3.Distance(atEnd, p2), Is.LessThan(Eps), "t=1 phải trùng p2");
        }

        [Test]
        public void CatmullRom_CollinearSamples_StayOnChord()
        {
            // Sample đều trên một đường thẳng: mọi điểm nội suy phải nằm trên đoạn,
            // không được vượt ra ngoài (overshoot) — đúng ca "cung tròn không gợn".
            Vector3 p0 = new Vector3(0f, 0f, -1f);
            Vector3 p1 = new Vector3(0f, 0f, 0f);
            Vector3 p2 = new Vector3(0f, 0f, 1f);
            Vector3 p3 = new Vector3(0f, 0f, 2f);

            for (int i = 0; i <= 10; i++)
            {
                Vector3 p = TrailSplineMath.CatmullRom(p0, p1, p2, p3, i / 10f);
                Assert.That(Mathf.Abs(p.x), Is.LessThan(1e-3f), $"x phải = 0 tại t={i / 10f}");
                Assert.That(Mathf.Abs(p.y), Is.LessThan(1e-3f), $"y phải = 0 tại t={i / 10f}");
                Assert.That(p.z, Is.InRange(-Eps, 1f + Eps), $"z phải nằm trong [0,1] tại t={i / 10f}");
            }
        }

        [Test]
        public void CatmullRom_UnevenSpacing_NoOvershootOutsideControlHull()
        {
            // Spacing lệch mạnh (0.05 rồi 1.0): centripetal phải không văng ra ngoài
            // bounding box của 4 điểm điều khiển.
            Vector3 p0 = new Vector3(0f, 0f, 0f);
            Vector3 p1 = new Vector3(0.05f, 0f, 0f);
            Vector3 p2 = new Vector3(1.05f, 0f, 0f);
            Vector3 p3 = new Vector3(2.05f, 0f, 0f);

            Bounds hull = new Bounds(p0, Vector3.zero);
            hull.Encapsulate(p1);
            hull.Encapsulate(p2);
            hull.Encapsulate(p3);
            hull.Expand(0.02f);

            for (int i = 0; i <= 20; i++)
            {
                Vector3 p = TrailSplineMath.CatmullRom(p0, p1, p2, p3, i / 20f);
                Assert.That(hull.Contains(p), Is.True, $"điểm nội suy văng khỏi hull tại t={i / 20f}: {p}");
            }
        }

        #endregion

        #region 2. Boundary

        [Test]
        public void CatmullRom_DuplicatePoints_ProducesFiniteValues()
        {
            Vector3 p = new Vector3(1f, 2f, 3f);

            Vector3 result = TrailSplineMath.CatmullRom(p, p, p, p, 0.5f);

            Assert.That(float.IsNaN(result.x) || float.IsNaN(result.y) || float.IsNaN(result.z), Is.False,
                "trùng toàn bộ điểm không được sinh NaN");
            Assert.That(float.IsInfinity(result.x) || float.IsInfinity(result.y) || float.IsInfinity(result.z), Is.False,
                "trùng toàn bộ điểm không được sinh Inf");
        }

        [Test]
        public void ClampTangent_ZeroLengthSegment_ReturnsFinite()
        {
            Vector3 from = new Vector3(1f, 1f, 1f);
            Vector3 tangent = new Vector3(10f, 0f, 0f);

            Vector3 clamped = TrailSplineMath.ClampTangent(tangent, from, from);

            Assert.That(float.IsNaN(clamped.x), Is.False);
            Assert.That(clamped.magnitude, Is.LessThan(1e-3f), "đoạn dài 0 → tangent phải bị triệt tiêu");
        }

        [Test]
        public void CubicHermite_ClampsAtEndpoints()
        {
            Vector3 p0 = new Vector3(0f, 0f, 0f);
            Vector3 p1 = new Vector3(1f, 0f, 0f);
            Vector3 m0 = new Vector3(0.5f, 0f, 0f);
            Vector3 m1 = new Vector3(-0.5f, 0f, 0f);

            Assert.That(Vector3.Distance(TrailSplineMath.CubicHermite(p0, p1, m0, m1, 0f), p0), Is.LessThan(Eps));
            Assert.That(Vector3.Distance(TrailSplineMath.CubicHermite(p0, p1, m0, m1, 1f), p1), Is.LessThan(Eps));
        }

        #endregion

        #region 3. Regression / Baseline

        [Test]
        public void CubicHermite_ZeroTangents_FollowsSmoothstep()
        {
            // Hermite với tangent = 0 KHÔNG phải Lerp: nó là smoothstep h01 = 3t² − 2t³,
            // chỉ trùng Lerp tại t = 0, 0.5, 1. Đây là hành vi chuẩn của cubic Hermite.
            Vector3 p0 = new Vector3(0f, 0f, 0f);
            Vector3 p1 = new Vector3(2f, 4f, 6f);
            Vector3 zero = Vector3.zero;

            for (int i = 0; i <= 10; i++)
            {
                float t = i / 10f;
                float h01 = -2f * t * t * t + 3f * t * t;
                Vector3 expected = h01 * p1;
                Vector3 hermite = TrailSplineMath.CubicHermite(p0, p1, zero, zero, t);
                Assert.That(Vector3.Distance(hermite, expected), Is.LessThan(1e-3f),
                    $"phải theo smoothstep tại t={t}");
            }

            Vector3 midpoint = TrailSplineMath.CubicHermite(p0, p1, zero, zero, 0.5f);
            Assert.That(Vector3.Distance(midpoint, Vector3.Lerp(p0, p1, 0.5f)), Is.LessThan(1e-3f),
                "tại t=0.5 smoothstep phải trùng trung điểm");
        }

        [Test]
        public void ClampTangent_CapsAtSegmentLength()
        {
            Vector3 from = Vector3.zero;
            Vector3 to = new Vector3(1f, 0f, 0f);
            Vector3 hugeTangent = new Vector3(100f, 0f, 0f);

            Vector3 clamped = TrailSplineMath.ClampTangent(hugeTangent, from, to);

            Assert.That(clamped.magnitude, Is.LessThanOrEqualTo(1f + 1e-3f), "tangent không được vượt 1× độ dài đoạn");
            Assert.That(clamped.magnitude, Is.GreaterThan(0.9f), "tangent ngắn hơn không bị thay đổi");
        }

        [Test]
        public void CubicBezierApproxLength_IsBetweenChordAndControlPolygon()
        {
            Vector3 p0 = Vector3.zero;
            Vector3 p1 = new Vector3(1f, 1f, 0f);
            Vector3 m0 = new Vector3(0.5f, 0f, 0f);
            Vector3 m1 = new Vector3(0f, 0.5f, 0f);

            float approx = TrailSplineMath.CubicBezierApproxLength(p0, p1, m0, m1);
            float chord = Vector3.Distance(p0, p1);
            float polygon = Vector3.Distance(p0, p0 + m0 / 3f)
                          + Vector3.Distance(p0 + m0 / 3f, p1 - m1 / 3f)
                          + Vector3.Distance(p1 - m1 / 3f, p1);

            Assert.That(approx, Is.GreaterThanOrEqualTo(chord - 1e-3f), "độ dài cung không nhỏ hơn chord");
            Assert.That(approx, Is.LessThanOrEqualTo(polygon + 1e-3f), "độ dài cung không vượt đa giác điều khiển");
        }

        #endregion

        #region 4. Zero-GC

        [Test]
        public void SplineMath_HotPath_DoesNotAllocate()
        {
            Vector3 p0 = new Vector3(0f, 0f, 0f);
            Vector3 p1 = new Vector3(1f, 0f, 0f);
            Vector3 p2 = new Vector3(2f, 0f, 0f);
            Vector3 p3 = new Vector3(3f, 0f, 0f);

            Assert.That(() =>
            {
                TrailSplineMath.CatmullRom(p0, p1, p2, p3, 0.5f);
                TrailSplineMath.CubicHermite(p0, p1, p2, p3, 0.5f);
                TrailSplineMath.ClampTangent(p2, p0, p3);
                TrailSplineMath.CubicBezierApproxLength(p0, p3, p1, p2);
            }, Is.Not.AllocatingGCMemory());
        }

        #endregion
    }
}
