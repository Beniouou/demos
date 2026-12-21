using System.Text.RegularExpressions;
using Demos.Application;

namespace Demos.Tests.Tools;

/// <summary>
/// La commande « simuler » de l'outil d'équilibrage et les fichiers .bat du dossier demos. Avant le 21 décembre 2026,
/// l'exemple de simuler.bat (« commune=1500 », écrit du temps des lieues) posait la 2e commune hors de la carte, et le
/// rapport accusait à tort les matériaux, l'argent ou la légitimité.
/// </summary>
public sealed class SimulationToolTests
{
    private static string Root => Path.GetFullPath(Path.Combine(GameData.Folder, "..", ".."));

    [Theory]
    [InlineData("commune", SimulationReport.DefaultSecondCommuneDistance)]
    [InlineData("commune=150", 150.0)]
    [InlineData("Commune=12.5", 12.5)]
    public void Une_distance_lisible_est_lue_en_km(string argument, double expected)
    {
        Assert.Equal(expected, SimulationReport.ParseSecondCommune(argument, out var error));
        Assert.Null(error);
    }

    [Theory]
    [InlineData("commune=abc")]
    [InlineData("commune=0")]
    [InlineData("commune=-20")]
    [InlineData("commune=")]
    [InlineData("communes")]
    public void Une_distance_illisible_donne_une_erreur(string argument)
    {
        Assert.Null(SimulationReport.ParseSecondCommune(argument, out var error));
        Assert.NotNull(error);
    }

    [Fact]
    public void Une_commune_hors_de_la_carte_est_dite_hors_de_la_carte()
    {
        var simulation = PrototypeScenario.Create(GameData.Content());

        var note = SimulationReport.FoundSecondCommune(simulation, 1500);

        Assert.Contains("hors de la carte", note);
        Assert.DoesNotContain("insuffisants", note);
    }

    [Fact]
    public void Les_distances_donnees_en_exemple_dans_simuler_bat_tombent_sur_la_carte()
    {
        var text = File.ReadAllText(Path.Combine(Root, "simuler.bat"));
        var distances = Regex.Matches(text, @"commune=(\d+)").Select(m => double.Parse(m.Groups[1].Value)).ToList();
        distances.Add(SimulationReport.DefaultSecondCommuneDistance);
        Assert.DoesNotContain("lieue", text);

        var world = PrototypeScenario.Create(GameData.Content()).World;
        var capital = world.CommunePositions[world.CapitalId!];
        foreach (var distance in distances)
        {
            var site = new Demos.Domain.Map.Point2D(capital.X - Demos.Domain.Map.MapScale.ToUnits(distance), capital.Y);
            Assert.True(world.CommuneSiteProblem(site) is null, $"commune={distance} : {world.CommuneSiteProblem(site)}");
        }
    }

    public static TheoryData<string> BatchFiles()
    {
        var data = new TheoryData<string>();
        foreach (var file in Directory.GetFiles(Root, "*.bat"))
            data.Add(Path.GetFileName(file));
        return data;
    }

    [Theory]
    [MemberData(nameof(BatchFiles))]
    public void Les_fichiers_bat_sont_en_ascii_avec_des_fins_de_ligne_crlf(string fileName)
    {
        var bytes = File.ReadAllBytes(Path.Combine(Root, fileName));
        Assert.True(bytes.All(b => b < 128), $"{fileName} contient un caractère non ASCII (accent ?) : cmd le lit mal avec chcp 65001.");
        for (var i = 0; i < bytes.Length; i++)
            if (bytes[i] == '\n')
                Assert.True(i > 0 && bytes[i - 1] == '\r', $"{fileName} : fin de ligne LF seule à l'octet {i} (CRLF attendu).");
    }
}
