using Demos.Game;

namespace Demos.Tests.Game;

/// <summary>La légitimité de la barre du haut s'abrège quand la place manque (27 décembre 2026).</summary>
public class LegitimacyFitTests
{
    [Theory]
    [InlineData(8.64, 0, "8,6")]
    [InlineData(-0.01, 0, "0")]
    [InlineData(-12.3, 0, "−12,3")]
    [InlineData(300.4, 1, "300")]
    [InlineData(-0.4, 1, "0")]
    [InlineData(300.4, 2, "300")]
    [InlineData(1234, 2, "1,2 k")]
    [InlineData(999.7, 2, "1 k")]
    [InlineData(-9960, 2, "−10 k")]
    [InlineData(123_456, 2, "123 k")]
    public void Chaque_ecriture_est_plus_courte(double value, int level, string expected) =>
        Assert.Equal(expected, LegitimacyFit.Text(value, level));

    [Theory]
    [InlineData(300, 0)]
    [InlineData(299, 1)]
    [InlineData(199, 2)]
    [InlineData(10, 2)]
    public void La_plus_precise_qui_tient_est_choisie(float room, int expected) =>
        Assert.Equal(expected, LegitimacyFit.Choose([300, 200, 100], room));
}
