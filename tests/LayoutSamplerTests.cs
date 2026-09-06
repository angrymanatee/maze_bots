using System;
using GdUnit4;
using Godot;
using static GdUnit4.Assertions;

namespace MazeBots;

[TestSuite]
public class LayoutSamplerTests
{
    [TestCase]
    public void PointOnSegment_ZeroOffset_InterpolatesEndpoints()
    {
        var start = new Vector3(0, 0, 0);
        var end = new Vector3(10, 0, 0);

        AssertThat(LayoutSampler.PointOnSegment(start, end, 0.0f, 0.0f).X).IsEqualApprox(0.0f, 1e-5f);
        AssertThat(LayoutSampler.PointOnSegment(start, end, 1.0f, 0.0f).X).IsEqualApprox(10.0f, 1e-5f);
        AssertThat(LayoutSampler.PointOnSegment(start, end, 0.5f, 0.0f).X).IsEqualApprox(5.0f, 1e-5f);
    }

    [TestCase]
    public void PointOnSegment_Offset_MovesPerpendicularByExactlyThatDistance()
    {
        var start = new Vector3(0, 0, 0);
        var end = new Vector3(10, 0, 0);

        Vector3 offset = LayoutSampler.PointOnSegment(start, end, 0.5f, 2.0f);

        // Still halfway along the segment, displaced 2.0 along the XZ normal.
        AssertThat(offset.X).IsEqualApprox(5.0f, 1e-5f);
        AssertThat(Mathf.Abs(offset.Z)).IsEqualApprox(2.0f, 1e-5f);
        AssertThat(offset.Y).IsEqualApprox(0.0f, 1e-5f);
    }

    [TestCase]
    public void SampleInAabb_AlwaysInsideTheBox()
    {
        var area = new Aabb(new Vector3(-4.0f, 0, -9.0f), new Vector3(8.0f, 0, 18.0f));
        var rng = new Random(1234);

        for (int i = 0; i < 500; i++)
        {
            Vector3 point = LayoutSampler.SampleInAabb(rng, area);
            AssertThat(point.X).IsGreaterEqual(-4.0f);
            AssertThat(point.X).IsLessEqual(4.0f);
            AssertThat(point.Z).IsGreaterEqual(-9.0f);
            AssertThat(point.Z).IsLessEqual(9.0f);
        }
    }

    [TestCase]
    public void DeriveSeed_IsStableAndVariesWithBothInputs()
    {
        AssertThat(LayoutSampler.DeriveSeed(7, 3)).IsEqual(LayoutSampler.DeriveSeed(7, 3));
        AssertThat(LayoutSampler.DeriveSeed(7, 3)).IsNotEqual(LayoutSampler.DeriveSeed(7, 4));
        AssertThat(LayoutSampler.DeriveSeed(7, 3)).IsNotEqual(LayoutSampler.DeriveSeed(8, 3));
    }
}
