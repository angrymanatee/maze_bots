using GdUnit4;
using Godot;
using static GdUnit4.Assertions;

namespace MazeBots;

[TestSuite]
public class HealthTests
{
    [TestCase]
    [RequireGodotRuntime]
    public void Text_ReflectsCurrentAndMaxHealth()
    {
        var health = AutoFree(new Health());
        health.MaxHealth = 100f;
        health.CurrentHealth = 75f;
        AssertThat(health.Text).IsEqual("75/100");
    }

    [TestCase]
    [RequireGodotRuntime]
    public void CurrentHealth_CanBeSetBelowMax()
    {
        var health = AutoFree(new Health());
        health.MaxHealth = 100f;
        health.CurrentHealth = 30f;
        AssertThat(health.Text).IsEqual("30/100");
    }

    [TestCase]
    [RequireGodotRuntime]
    public void HighHealth_ModulateIsGreen()
    {
        var health = AutoFree(new Health());
        health.MaxHealth = 100f;
        health.CurrentHealth = 80f;
        AssertThat(health.Modulate).IsEqual(Color.Color8(100, 255, 100, 200));
    }

    [TestCase]
    [RequireGodotRuntime]
    public void MidHealth_ModulateIsYellow()
    {
        var health = AutoFree(new Health());
        health.MaxHealth = 100f;
        health.CurrentHealth = 50f;
        AssertThat(health.Modulate).IsEqual(Color.Color8(255, 255, 100, 200));
    }

    [TestCase]
    [RequireGodotRuntime]
    public void LowHealth_ModulateIsRed()
    {
        var health = AutoFree(new Health());
        health.MaxHealth = 100f;
        health.CurrentHealth = 20f;
        AssertThat(health.Modulate).IsEqual(Color.Color8(255, 100, 100, 200));
    }

    [TestCase]
    [RequireGodotRuntime]
    public void ExactlySeventyPercent_ModulateIsYellow()
    {
        var health = AutoFree(new Health());
        health.MaxHealth = 100f;
        health.CurrentHealth = 70f;
        AssertThat(health.Modulate).IsEqual(Color.Color8(255, 255, 100, 200));
    }

    [TestCase]
    [RequireGodotRuntime]
    public void TwentyFivePercent_ModulateIsRed()
    {
        var health = AutoFree(new Health());
        health.MaxHealth = 100f;
        health.CurrentHealth = 25f;
        AssertThat(health.Modulate).IsEqual(Color.Color8(255, 100, 100, 200));
    }
}
