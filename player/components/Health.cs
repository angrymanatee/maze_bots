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

    // Null until explicitly set, so a freshly-constructed Health tracks MaxHealth by default
    // instead of reporting a made-up value. Godot applies exported properties (MaxHealth) before
    // _Ready() runs, so without this, the window between property application and _Ready() would
    // read/emit CurrentHealth against whatever this field happened to be initialized to.
    private float? _CurrentHealth;
    public float CurrentHealth
    {
        get => _CurrentHealth ?? MaxHealth;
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
