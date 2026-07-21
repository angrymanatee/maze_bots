using System;
using Godot;

namespace MazeBots;

public partial class HUD : CanvasLayer
{
    private GameRunner gameRunner;
    private Health health;
    private BasicRangedAttack rangedAttack;

    private Label timeLabel;
    private Label healthLabel;
    private Label ammoLabel;
    private Label resultLabel;

    private bool gameEnded;

    public override void _Ready()
    {
        base._Ready();

        timeLabel = GetNode<Label>("Margin/VBox/TimeLabel");
        healthLabel = GetNode<Label>("Margin/VBox/HealthLabel");
        ammoLabel = GetNode<Label>("Margin/VBox/AmmoLabel");
        resultLabel = GetNode<Label>("Margin/VBox/ResultLabel");

        gameRunner = (GameRunner)GetTree().GetFirstNodeInGroup("GameRunner");
        var player = (Player)GetTree().GetFirstNodeInGroup("Player");
        health = player.GetNode<Health>("Health");
        rangedAttack = player.GetNode<BasicRangedAttack>("BasicRangedAttack");

        health.HealthChanged += OnHealthChanged;
        rangedAttack.AmmoChanged += OnAmmoChanged;
        gameRunner.GameEnded += OnGameEnded;

        // Signals only fire on change, so read the current values directly once up front.
        // (Health/BasicRangedAttack are ready here because the Player subtree, nested under
        // GameRunner's "Map" child, finishes _Ready before HUD -- an earlier sibling. But
        // GameRunner itself is HUD's *parent*, and Godot runs a node's _Ready only after all
        // its children's, so gameRunner.TimeRemaining isn't safe to read yet here; _Process
        // picks it up on the first frame instead, before anything is drawn.)
        OnHealthChanged(health.CurrentHealth, health.MaxHealth);
        OnAmmoChanged(rangedAttack.CurrentAmmo, rangedAttack.MaxAmmo);
    }

    public override void _Process(double delta)
    {
        base._Process(delta);
        if (gameEnded) return;
        UpdateTimeLabel(gameRunner.TimeRemaining);
    }

    private void UpdateTimeLabel(float secondsRemaining)
    {
        timeLabel.Text = FormatTime(secondsRemaining);
    }

    private void OnHealthChanged(float current, float max)
    {
        healthLabel.Text = $"Health: {current:0}/{max:0}";
    }

    private void OnAmmoChanged(int current, int max)
    {
        ammoLabel.Text = $"Ammo: {current}/{max}";
    }

    private void OnGameEnded(GameResult result, Team winningTeam)
    {
        gameEnded = true;
        resultLabel.Text = result switch
        {
            GameResult.Won => "You win!",
            GameResult.TimedOut => "Time's up!",
            _ => "",
        };
        resultLabel.Visible = true;
    }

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
