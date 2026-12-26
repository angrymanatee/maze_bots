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

    // Values recorded before cover and defenders were added. Changing the draw order would
    // move every layout behind the recorded training baseline.
    [TestCase(0, 0, 1.9230676f, 5.8705187f, -2.6457016f, 1.1188116f, 5.692736f, 2.143484f, 5.45329f)]
    [TestCase(0, 1, 2.3597965f, 1.436141f, -4.321446f, -3.6182113f, 4.5698805f, 0.37410355f, 7.474045f)]
    [TestCase(0, 2, 3.6803398f, 9.035988f, 0.86305857f, -9.244586f, 5.062955f, 3.066214f, -0.9799895f)]
    [TestCase(0, 3, 2.7232199f, 8.839777f, -3.277871f, -4.0828047f, 1.7685188f, 1.5331154f, -3.1812687f)]
    [TestCase(0, 4, -0.22469616f, -2.1139064f, 0.71447897f, 4.7134295f, 4.716568f, 3.3931508f, -3.830235f)]
    [TestCase(10000, 0, 1.0353818f, 3.524353f, 4.460413f, -3.79598f, 0.8244617f, -2.6763406f, 5.814927f)]
    [TestCase(10000, 1, -0.737736f, -2.704516f, 4.2471523f, 2.270976f, 5.035279f, -3.6320512f, -2.147223f)]
    [TestCase(10000, 2, 2.5598078f, -5.7786627f, -1.0932109f, 4.4777975f, 2.021487f, -2.7208488f, -1.6424742f)]
    [TestCase(10000, 3, 3.2784462f, 3.870387f, 3.4837527f, -3.2567697f, 5.864455f, 4.304855f, -1.8499255f)]
    [TestCase(10000, 4, -1.1955283f, -3.8688488f, -1.8588762f, 9.435532f, 2.4524312f, -1.2779925f, 8.485907f)]
    public void Sample_ExistingMaps_AreUnchanged(
        int envSeed, int episode, float goalX, float goalZ, float spawnX, float spawnZ,
        float yaw, float trapX, float trapZ)
    {
        var rng = new Random(LayoutSampler.DeriveSeed(envSeed, episode));
        LayoutSample sample = LayoutSampler.Sample(rng, Spec(), SceneDefaults());

        AssertThat(sample.GoalPosition.DistanceTo(new Vector3(goalX, 0, goalZ))).IsLess(1e-6f);
        AssertThat(sample.SpawnPosition.DistanceTo(new Vector3(spawnX, 0, spawnZ))).IsLess(1e-6f);
        AssertThat(sample.SpawnYaw).IsEqualApprox(yaw, 1e-6f);
        AssertThat(sample.TrapPosition.Value.DistanceTo(new Vector3(trapX, 0, trapZ))).IsLess(1e-6f);
    }

    private const int LayoutCount = 2000;

    /// The Chase map's three blocks, as XZ rectangles.
    public static readonly Rect2[] ChaseCover =
    {
        new(-1.5f, -0.5f, 3.0f, 1.0f),
        new(-3.75f, -5.0f, 2.5f, 1.0f),
        new(1.25f, 4.0f, 2.5f, 1.0f),
    };

    public static LayoutSpec ChaseSpec() => Spec() with
    {
        RandomizeTrap = false,
        Obstacles = ChaseCover,
        SpawnClearance = 0.5f,
        GoalClearance = 0.75f,
        RandomizeDefender = true,
        DefenderArea = new Aabb(new Vector3(-4.5f, 0, -9.5f), new Vector3(9.0f, 0, 19.0f)),
        MinDefenderRunnerDistance = 5.0f,
        MinDefenderGoalDistance = 3.0f,
    };

    public static LayoutSample SampleChase(int seed) => LayoutSampler.Sample(
        new Random(seed),
        ChaseSpec(),
        new LayoutSample { DefenderPosition = new Vector3(0, 0, -3) });

    [TestCase]
    public void IsClear_MeasuresFromTheBlocksEdge()
    {
        AssertThat(LayoutSampler.IsClear(new Vector3(0, 0, 0), ChaseCover, 0.0f)).IsFalse();
        AssertThat(LayoutSampler.IsClear(new Vector3(0, 0, 0.9f), ChaseCover, 0.5f)).IsFalse();
        AssertThat(LayoutSampler.IsClear(new Vector3(0, 0, 1.1f), ChaseCover, 0.5f)).IsTrue();
    }

    [TestCase]
    public void Sample_NothingOverlapsCover()
    {
        for (int seed = 0; seed < LayoutCount; seed++)
        {
            LayoutSample sample = SampleChase(seed);
            AssertThat(LayoutSampler.IsClear(sample.SpawnPosition, ChaseCover, 0.5f)).IsTrue();
            AssertThat(LayoutSampler.IsClear(sample.DefenderPosition.Value, ChaseCover, 0.5f)).IsTrue();
            AssertThat(LayoutSampler.IsClear(sample.GoalPosition, ChaseCover, 0.75f)).IsTrue();
        }
    }

    [TestCase]
    public void Sample_RespectsAllDistances()
    {
        for (int seed = 0; seed < LayoutCount; seed++)
        {
            LayoutSample sample = SampleChase(seed);
            Vector3 defender = sample.DefenderPosition.Value;
            AssertThat(sample.SpawnPosition.DistanceTo(sample.GoalPosition)).IsGreaterEqual(6.0f);
            AssertThat(defender.DistanceTo(sample.SpawnPosition)).IsGreaterEqual(5.0f);
            AssertThat(defender.DistanceTo(sample.GoalPosition)).IsGreaterEqual(3.0f);
        }
    }

    [TestCase]
    public void Sample_MapWithoutADefender_GetsNone()
    {
        LayoutSample sample = LayoutSampler.Sample(new Random(3), ChaseSpec(), SceneDefaults());

        AssertThat(sample.DefenderPosition.HasValue).IsFalse();
    }

    [TestCase]
    public void SampleRespawn_IsClearAndFarEnough()
    {
        for (int seed = 0; seed < LayoutCount; seed++)
        {
            LayoutSample layout = SampleChase(seed);
            Vector3 respawn = LayoutSampler.SampleRespawn(
                new Random(seed), ChaseSpec(), layout.GoalPosition, layout.SpawnPosition, 4.0f, 5.0f);

            AssertThat(LayoutSampler.IsClear(respawn, ChaseCover, 0.5f)).IsTrue();
            AssertThat(respawn.DistanceTo(layout.GoalPosition)).IsGreaterEqual(4.0f);
            AssertThat(respawn.DistanceTo(layout.SpawnPosition)).IsGreaterEqual(5.0f);
        }
    }

    [TestCase]
    public void SampleRespawn_WhenImpossible_ReturnsAFarClearPoint()
    {
        var corner = new Vector3(-4.0f, 0, -9.0f);
        Vector3 respawn = LayoutSampler.SampleRespawn(
            new Random(1), ChaseSpec(), corner, corner, 50.0f, 50.0f);

        AssertThat(LayoutSampler.IsClear(respawn, ChaseCover, 0.5f)).IsTrue();
        // The best of 100 draws is close to the opposite corner, 19.7 m away.
        AssertThat(respawn.DistanceTo(corner)).IsGreater(15.0f);
    }

    [TestCase]
    public void SampleRespawn_SameSeed_SamePoint()
    {
        Vector3 Draw() => LayoutSampler.SampleRespawn(
            new Random(9), ChaseSpec(), Vector3.Zero, new Vector3(0, 0, 8), 4.0f, 5.0f);

        AssertThat(Draw()).IsEqual(Draw());
    }
}
