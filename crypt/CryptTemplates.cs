using System.Linq;
using Godot;

namespace MazeBots;

/// Hand-made cover arrangements for one room, centred on the origin.
///
/// A room asking for N blocks takes the first N, so each list runs from most to least
/// important and every prefix has to play well. Blocks stay within 3.5 m of the centre, which
/// leaves a clear lane along the walls and in front of every door, and at least 1 m apart.
public static class CryptTemplates
{
    public const int BlocksPerTemplate = 4;

    private static readonly Rect2[][] All =
    {
        // Pillars
        new Rect2[]
        {
            new(-3.5f, -3.5f, 1.5f, 1.5f), new(2.0f, 2.0f, 1.5f, 1.5f),
            new(2.0f, -3.5f, 1.5f, 1.5f), new(-3.5f, 2.0f, 1.5f, 1.5f),
        },
        // Ring, open at the corners
        new Rect2[]
        {
            new(-3.5f, -1.75f, 1.0f, 3.5f), new(2.5f, -1.75f, 1.0f, 3.5f),
            new(-1.5f, -3.5f, 3.0f, 1.0f), new(-1.5f, 2.5f, 3.0f, 1.0f),
        },
        // Centre block with outposts
        new Rect2[]
        {
            new(-1.0f, -1.0f, 2.0f, 2.0f), new(-3.5f, -3.5f, 1.5f, 1.0f),
            new(2.0f, 2.5f, 1.5f, 1.0f), new(2.0f, -3.5f, 1.5f, 1.0f),
        },
        // Zigzag
        new Rect2[]
        {
            new(-3.5f, -2.5f, 3.5f, 1.0f), new(0.0f, 1.5f, 3.5f, 1.0f),
            new(2.5f, -3.5f, 1.0f, 2.0f), new(-3.5f, 1.5f, 1.0f, 2.0f),
        },
    };

    public static int Count => All.Length;

    /// The first `blocks` blocks of a template, turned by quarter turns and moved to `centre`.
    public static Rect2[] Place(int template, int quarterTurns, int blocks, Vector2 centre) =>
        All[template]
            .Take(blocks)
            .Select(block => Turn(block, quarterTurns))
            .Select(block => new Rect2(block.Position + centre, block.Size))
            .ToArray();

    private static Rect2 Turn(Rect2 block, int quarterTurns)
    {
        for (int turn = 0; turn < quarterTurns; turn++)
        {
            block = new Rect2(-block.End.Y, block.Position.X, block.Size.Y, block.Size.X);
        }
        return block;
    }
}
