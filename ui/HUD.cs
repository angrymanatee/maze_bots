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

    private int lastDisplayedSeconds = -1;

    public override void _Ready()
    {
        base._Ready();

        timeLabel = GetNode<Label>("Margin/VBox/TimeLabel");
        healthLabel = GetNode<Label>("Margin/VBox/HealthLabel");
        ammoLabel = GetNode<Label>("Margin/VBox/AmmoLabel");
        resultLabel = GetNode<Label>("Margin/VBox/ResultLabel");

        // GameRunner is HUD's parent by scene construction (see GameRunner.tscn), so
        // GameRunner pushes itself in via Bind() once it's ready, rather than HUD
        // reaching out to find it -- see Bind() below for why.
        var player = GetTree().GetFirstNodeInGroup("Player") as Player;
        if (player == null)
        {
            GD.PushError("HUD found no node in the \"Player\" group; health/ammo display will stay blank.");
            return;
        }
        health = player.GetNode<Health>("Health");
        rangedAttack = player.GetNode<BasicRangedAttack>("BasicRangedAttack");

        health.HealthChanged += OnHealthChanged;
        rangedAttack.AmmoChanged += OnAmmoChanged;

        // Signals only fire on change, so read the current values directly once up front.
        // (Health/BasicRangedAttack are ready here because the Player subtree, nested under
        // GameRunner's "Map" child, finishes _Ready before HUD -- an earlier sibling.)
        OnHealthChanged(health.CurrentHealth, health.MaxHealth);
        OnAmmoChanged(rangedAttack.CurrentAmmo, rangedAttack.MaxAmmo);
    }

    // Called by GameRunner._Ready() (its children's _Ready() -- including this one --
    // already ran by the time GameRunner's own _Ready() runs, so gameRunner.TimeRemaining
    // isn't safe to read yet here; _Process picks it up on the first frame instead).
    public void Bind(GameRunner runner)
    {
        gameRunner = runner;
        gameRunner.GameEnded += OnGameEnded;
    }

    public override void _Process(double delta)
    {
        base._Process(delta);
        if (gameRunner.Result != GameResult.InProgress) return;
        UpdateTimeLabel(gameRunner.TimeRemaining);
    }

    private void UpdateTimeLabel(float secondsRemaining)
    {
        int wholeSeconds = Math.Max(0, (int)Math.Floor(secondsRemaining));
        if (wholeSeconds == lastDisplayedSeconds) return;
        lastDisplayedSeconds = wholeSeconds;
        timeLabel.Text = FormatTime(secondsRemaining);
    }

    private void OnHealthChanged(float current, float max)
    {
        healthLabel.Text = $"Health: {Health.FormatHealthText(current, max)}";
    }

    private void OnAmmoChanged(int current, int max)
    {
        ammoLabel.Text = $"Ammo: {current}/{max}";
    }

    private void OnGameEnded(GameResult result, Team winningTeam)
    {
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
