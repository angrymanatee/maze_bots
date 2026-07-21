using Godot;

namespace MazeBots;

public partial class Health : Label3D
{
    [Signal] public delegate void HealthChangedEventHandler(float current, float max);

    private float _MaxHealth;
    [Export]
    public float MaxHealth
    {
        get => _MaxHealth;
        set
        {
            _MaxHealth = value;
            UpdateDisplay();
        }
    }

    private float _CurrentHealth = 1.0f;
    public float CurrentHealth
    {
        get => _CurrentHealth;
        set
        {
            _CurrentHealth = value;
            UpdateDisplay();
        }
    }

    public override void _Ready()
    {
        base._Ready();
        CurrentHealth = MaxHealth;
    }

    public static string FormatHealthText(float current, float max) => $"{current:0}/{max:0}";

    private void UpdateDisplay()
    {
        Text = FormatHealthText(CurrentHealth, MaxHealth);
        float healthFraction = MaxHealth > 0 ? CurrentHealth / MaxHealth : 0.0f;
        if (healthFraction > 0.7)
        {
            Modulate = Color.Color8(100, 255, 100, 200);
        }
        else if (healthFraction > 0.3)
        {
            Modulate = Color.Color8(255, 255, 100, 200);
        }
        else
        {
            Modulate = Color.Color8(255, 100, 100, 200);
        }
        EmitSignal(SignalName.HealthChanged, CurrentHealth, MaxHealth);
    }
}
