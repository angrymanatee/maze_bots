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

    private static LayoutSpec Spec(float onPath = 0.5f) => new()
    {
        SpawnArea = new Aabb(new Vector3(-4.5f, 0, -9.5f), new Vector3(9.0f, 0, 19.0f)),
        GoalArea = new Aabb(new Vector3(-4.25f, 0, -9.25f), new Vector3(8.5f, 0, 18.5f)),
        TrapArea = new Aabb(new Vector3(-3.75f, 0, -8.75f), new Vector3(7.5f, 0, 17.5f)),
        MinSpawnGoalDistance = 6.0f,
        TrapHalfExtent = 1.0f,
        TrapOnPathProbability = onPath,
        RandomizeSpawnPosition = true,
        RandomizeSpawnFacing = true,
        RandomizeGoal = true,
        RandomizeTrap = true,
        MaxSampleAttempts = 100,
    };

    private static LayoutSample SceneDefaults() => new()
    {
        SpawnPosition = new Vector3(0, 0, 6),
        SpawnYaw = 0.0f,
        GoalPosition = new Vector3(0, 0, -6),
        TrapPosition = new Vector3(0, 0, 0),
    };

    [TestCase]
    public void Sample_IsDeterministicForOneSeed()
    {
        LayoutSample first = LayoutSampler.Sample(new Random(42), Spec(), SceneDefaults());
        LayoutSample second = LayoutSampler.Sample(new Random(42), Spec(), SceneDefaults());

        AssertThat(first).IsEqual(second);
    }

    [TestCase]
    public void Sample_DifferentSeedsGiveDifferentLayouts()
    {
        LayoutSample first = LayoutSampler.Sample(new Random(1), Spec(), SceneDefaults());
        LayoutSample second = LayoutSampler.Sample(new Random(2), Spec(), SceneDefaults());

        AssertThat(first).IsNotEqual(second);
    }

    [TestCase]
    public void Sample_AlwaysMeetsMinimumSpawnGoalDistance()
    {
        for (int seed = 0; seed < 200; seed++)
        {
            LayoutSample sample = LayoutSampler.Sample(new Random(seed), Spec(), SceneDefaults());
            float distance = sample.SpawnPosition.DistanceTo(sample.GoalPosition);
            AssertThat(distance).IsGreaterEqual(6.0f);
        }
    }

    [TestCase]
    public void Sample_DisabledAxesKeepSceneDefaults()
    {
        LayoutSpec spec = Spec() with { RandomizeGoal = false, RandomizeSpawnFacing = false };
        LayoutSample sample = LayoutSampler.Sample(new Random(5), spec, SceneDefaults());

        AssertThat(sample.GoalPosition).IsEqual(new Vector3(0, 0, -6));
        AssertThat(sample.SpawnYaw).IsEqualApprox(0.0f, 1e-6f);
        // The enabled axis still varies.
        AssertThat(sample.SpawnPosition).IsNotEqual(new Vector3(0, 0, 6));
    }

    [TestCase]
    public void Sample_ImpossibleSeparation_Throws()
    {
        LayoutSpec spec = Spec() with { MinSpawnGoalDistance = 1000.0f, MaxSampleAttempts = 20 };

        AssertThrown(() => LayoutSampler.Sample(new Random(0), spec, SceneDefaults()))
            .IsInstanceOf<InvalidOperationException>();
    }
}
