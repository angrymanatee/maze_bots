using System;
using Godot;

namespace MazeBots;

public partial class HUD : CanvasLayer
{
    private GameRunnerBase gameRunner;
    private Health health;
    private BasicRangedAttack rangedAttack;

    private Label timeLabel;
    private Label healthLabel;
    private Label ammoLabel;
    private Label resultLabel;

    private int lastDisplayedSeconds = -1;

    /// How many round endings have been shown.
    public int ResultUpdates { get; private set; }

    public override void _Ready()
    {
        base._Ready();

        timeLabel = GetNode<Label>("Margin/VBox/TimeLabel");
        healthLabel = GetNode<Label>("Margin/VBox/HealthLabel");
        ammoLabel = GetNode<Label>("Margin/VBox/AmmoLabel");
        resultLabel = GetNode<Label>("Margin/VBox/ResultLabel");
    }

    /// For games whose hero never runs out.
    public void HideAmmo() => ammoLabel.Visible = false;

    // Called by GameRunnerBase._Ready() once its Player(s) are spawned. GameRunnerBase
    // owns discovering/spawning Player, so it pushes the reference in rather than HUD
    // searching for it -- and it has to be pushed rather than read in HUD's own _Ready(),
    // since HUD's _Ready() (a child of GameRunnerBase) runs before GameRunnerBase's own
    // _Ready() (Godot runs children's _Ready() before their parent's).
    public void Bind(GameRunnerBase runner, Player player)
    {
        // Called every round with the same game but a new player.
        if (gameRunner != runner)
        {
            gameRunner = runner;
            gameRunner.GameEnded += OnGameEnded;
        }

        if (player == null)
        {
            GD.PushError("HUD.Bind() called with a null Player; health/ammo display will stay blank.");
            return;
        }
        health = player.Health;
        rangedAttack = player.RangedAttack;

        health.HealthChanged += (_, _) => ShowHealth();
        rangedAttack.AmmoChanged += (_, _) => ShowAmmo();

        // Signals only fire on change, so read the current values directly once up front.
        ShowHealth();
        ShowAmmo();
    }

    public override void _Process(double delta)
    {
        base._Process(delta);
        if (gameRunner == null || gameRunner.Result != GameResult.InProgress) return;
        UpdateTimeLabel(gameRunner.TimeRemaining);
    }

    private void UpdateTimeLabel(float secondsRemaining)
    {
        int wholeSeconds = Math.Max(0, (int)Math.Floor(secondsRemaining));
        if (wholeSeconds == lastDisplayedSeconds) return;
        lastDisplayedSeconds = wholeSeconds;
        timeLabel.Text = FormatTime(secondsRemaining);
    }

    // These read the bound player rather than the signal's values. The hit that kills a player
    // starts the next round first and only then reaches the HUD, with the old player's health.
    private void ShowHealth() =>
        healthLabel.Text = $"Health: {Health.FormatHealthText(health.CurrentHealth, health.MaxHealth)}";

    private void ShowAmmo() => ammoLabel.Text = $"Ammo: {rangedAttack.CurrentAmmo}/{rangedAttack.MaxAmmo}";

    private void OnGameEnded(GameResult result, Player winner)
    {
        ResultUpdates++;
        resultLabel.Text = FormatResult(result);
        resultLabel.Visible = true;
    }

    // Worded as the last round because the next one starts at once.
    public static string FormatResult(GameResult result) => "Last round: " + result switch
    {
        GameResult.Won => "You win!",
        GameResult.TimedOut => "Time's up!",
        GameResult.Died => "You died!",
        GameResult.Defended => "Defender held out",
        _ => "",
    };

    // No Godot engine calls here (plain System.Math), so this is unit-testable
    // without a running Godot runtime.
    public static string FormatTime(float secondsRemaining)
    {
        float clamped = Math.Max(secondsRemaining, 0f);
        int totalSeconds = (int)Math.Floor(clamped);
        int minutes = totalSeconds / 60;
        int seconds = totalSeconds % 60;
        return $"{minutes}:{seconds:00}";
    }
}
