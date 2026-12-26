using System;
using GdUnit4;
using Godot;
using static GdUnit4.Assertions;

namespace MazeBots;

[TestSuite]
public class ChaseNavigatorTests
{
    private const float Clearance = 0.35f;
    private const float BodyRadius = 0.25f;

    // 8 ticks at 5 m/s: the furthest a defender travels before it can change its mind.
    private const float StepLength = 0.67f;
    private const int MaxSteps = 60;

    // A target touching a block's corner is approached to the clearance edge, 0.17 m short.
    private const float ArrivalDistance = 0.18f;

    private static readonly Rect2[] Cover = LayoutSamplerTests.ChaseCover;

    private static Vector2 Next(Vector2 from, Vector2 to) =>
        ChaseNavigator.NextWaypoint(from, to, Cover, Clearance);

    private static bool IsClear(Vector2 point, float clearance) =>
        LayoutSampler.IsClear(new Vector3(point.X, 0, point.Y), Cover, clearance);

    /// Follows waypoints and returns where it ends up, failing if it ever clips a block.
    private static Vector2 Walk(Vector2 from, Vector2 to, float minimumGap = BodyRadius - 0.01f)
    {
        Vector2 position = from;
        for (int step = 0; step < MaxSteps && position.DistanceTo(to) > ArrivalDistance; step++)
        {
            Vector2 next = position.MoveToward(Next(position, to), StepLength);
            for (int sample = 0; sample <= 10; sample++)
            {
                AssertThat(IsClear(position.Lerp(next, sample / 10.0f), minimumGap)).IsTrue();
            }
            position = next;
        }
        return position;
    }

    [TestCase]
    public void ClearLine_ReturnsTheTarget()
    {
        var target = new Vector2(4.3f, -9);
        AssertThat(Next(new Vector2(4.3f, 9), target)).IsEqual(target);
    }

    [TestCase]
    public void BlockedLine_GoesRoundTheShorterSide()
    {
        // The middle block spans x = -1.5 to 1.5.
        AssertThat(Next(new Vector2(0.5f, 2), new Vector2(0.5f, -2)).X).IsGreater(1.8f);
        AssertThat(Next(new Vector2(-0.5f, 2), new Vector2(-0.5f, -2)).X).IsLess(-1.8f);
    }

    [TestCase]
    public void FollowingWaypoints_AlwaysArrives()
    {
        var rng = new Random(0);
        Vector2 Draw()
        {
            while (true)
            {
                var point = new Vector2((float)rng.NextDouble() * 9 - 4.5f, (float)rng.NextDouble() * 19 - 9.5f);
                if (IsClear(point, 0.5f))
                {
                    return point;
                }
            }
        }

        for (int pair = 0; pair < 2000; pair++)
        {
            Vector2 target = Draw();
            AssertThat(Walk(Draw(), target).DistanceTo(target)).IsLessEqual(ArrivalDistance);
        }
    }

    // Touching a face of the middle block, and touching its corner diagonally.
    [TestCase(0.0f, 0.75f)]
    [TestCase(1.75f, 0.0f)]
    [TestCase(1.68f, 0.68f)]
    [TestCase(-1.68f, -0.68f)]
    public void HuggingABlock_IsReachedAndEscaped(float x, float z)
    {
        // Leaving a corner diagonally can cut it by 5 cm; a real body slides along the block.
        const float gap = 0.15f;
        var hugging = new Vector2(x, z);
        foreach (Vector2 elsewhere in new[] { new Vector2(0, 3), new Vector2(0, -3), new Vector2(4, 0) })
        {
            AssertThat(Walk(elsewhere, hugging, gap).DistanceTo(hugging)).IsLessEqual(ArrivalDistance);
            AssertThat(Walk(hugging, elsewhere, gap).DistanceTo(elsewhere)).IsLessEqual(ArrivalDistance);
        }
    }
}
