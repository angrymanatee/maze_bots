using Godot;
using System.Linq;

namespace MazeBots;

public partial class MapBase : Node3D, IResettable
{
    private GameRunnerBase Game;
    private TerrainBase Terrain;

    public override void _Ready()
    {
        base._Ready();
        foreach (var game in GetChildren().OfType<GameRunnerBase>())
        {
            Game = game;
        }
        if (Game == null)
        {
            GD.PushError("No Game gound in tree");
        }

        foreach (var terrain in GetChildren().OfType<TerrainBase>())
        {
            Terrain = terrain;
        }
        if (Terrain == null)
        {
            GD.PushError("No Game gound in tree");
        }

        Game.GameEnded += GameEndedCallback;
    }

    public void Reset()
    {
        Game.Reset();
        Terrain.Reset();
    }

    public void GameEndedCallback(GameResult _result, Player _winner)
    {
        Reset();
    }
}