using GdUnit4;
using Godot;
using static GdUnit4.Assertions;

namespace MazeBots;

[TestSuite]
public class HealthTests
{
    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public void Text_ReflectsCurrentAndMaxHealth()
    {
        var health = AutoFree(new Health());
        health.MaxHealth = 100f;
        health.CurrentHealth = 75f;
        AssertThat(health.Text).IsEqual("75/100");
    }

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public void CurrentHealth_CanBeSetBelowMax()
    {
        var health = AutoFree(new Health());
        health.MaxHealth = 100f;
        health.CurrentHealth = 30f;
        AssertThat(health.Text).IsEqual("30/100");
    }

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public void HighHealth_ModulateIsGreen()
    {
        var health = AutoFree(new Health());
        health.MaxHealth = 100f;
        health.CurrentHealth = 80f;
        AssertThat(health.Modulate).IsEqual(Color.Color8(100, 255, 100, 200));
    }

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public void MidHealth_ModulateIsYellow()
    {
        var health = AutoFree(new Health());
        health.MaxHealth = 100f;
        health.CurrentHealth = 50f;
        AssertThat(health.Modulate).IsEqual(Color.Color8(255, 255, 100, 200));
    }

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public void LowHealth_ModulateIsRed()
    {
        var health = AutoFree(new Health());
        health.MaxHealth = 100f;
        health.CurrentHealth = 20f;
        AssertThat(health.Modulate).IsEqual(Color.Color8(255, 100, 100, 200));
    }

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public void ExactlySeventyPercent_ModulateIsYellow()
    {
        var health = AutoFree(new Health());
        health.MaxHealth = 100f;
        health.CurrentHealth = 70f;
        AssertThat(health.Modulate).IsEqual(Color.Color8(255, 255, 100, 200));
    }

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public void TwentyFivePercent_ModulateIsRed()
    {
        var health = AutoFree(new Health());
        health.MaxHealth = 100f;
        health.CurrentHealth = 25f;
        AssertThat(health.Modulate).IsEqual(Color.Color8(255, 100, 100, 200));
    }

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public void CurrentHealth_Change_EmitsHealthChanged()
    {
        var health = AutoFree(new Health());
        health.MaxHealth = 100f;

        float capturedCurrent = -1f, capturedMax = -1f;
        health.HealthChanged += (current, max) =>
        {
            capturedCurrent = current;
            capturedMax = max;
        };

        health.CurrentHealth = 40f;

        AssertThat(capturedCurrent).IsEqual(40f);
        AssertThat(capturedMax).IsEqual(100f);
    }

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public void MaxHealth_SetBeforeReady_NeverReportsBogusCurrent()
    {
        // Mirrors what Godot's scene loader does: it applies exported properties (MaxHealth)
        // directly, before _Ready() ever runs. A freshly-constructed, not-yet-ready Health must
        // not report a CurrentHealth left over from field-initializer state.
        var health = AutoFree(new Health());

        float capturedCurrent = -1f;
        health.HealthChanged += (current, max) => capturedCurrent = current;

        health.MaxHealth = 10f;

        AssertThat(health.Text).IsEqual("10/10");
        AssertThat(capturedCurrent).IsEqual(10f);
    }

    [TestCase]
    public void FormatHealthText_RoundsToWholeNumbers()
    {
        AssertThat(Health.FormatHealthText(8.5f, 10f)).IsEqual("9/10");
        AssertThat(Health.FormatHealthText(75f, 100f)).IsEqual("75/100");
    }

    [TestCase]
    [RequireGodotRuntime]
    [TestCategory("Integration")]
    public void MaxHealth_Change_EmitsHealthChanged()
    {
        var health = AutoFree(new Health());
        health.CurrentHealth = 50f;

        float capturedCurrent = -1f, capturedMax = -1f;
        health.HealthChanged += (current, max) =>
        {
            capturedCurrent = current;
            capturedMax = max;
        };

        health.MaxHealth = 200f;

        AssertThat(capturedCurrent).IsEqual(50f);
        AssertThat(capturedMax).IsEqual(200f);
    }
}
