using System;
using System.Collections.Generic;
using Orientation = Demos.Domain.Politics.Orientation;
using Godot;

namespace Demos.Game;

/// <summary>
/// La fenêtre « Bilan de l'an N » (décidé le 16 décembre 2026, Socle « Retour au joueur ») : au 1er janvier, le jeu se met
/// en pause et montre l'année écoulée, chiffres du début et de la fin de l'année côte à côte (trésor, caisses, habitants,
/// emplois, chômeurs, adhésion, légitimité par pôle, jauge de La Promesse), avec des boutons vers les pages de détail. Elle
/// informe sans rien proposer (principe 1).
/// </summary>
public partial class YearReviewDialog : AcceptDialog
{
    private GridContainer _grid = null!;
    private Label _title = null!;
    private Button? _promiseButton;
    private readonly Dictionary<string, Action> _links = [];

    public void Init(Action openBudget, Action openPopulation, Action openLegitimacy, Action openPromise)
    {
        Theme = UiTheme.Create();
        Title = "Bilan de l'année";
        OkButtonText = "Fermer";
        Exclusive = false;

        var column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", 10);
        AddChild(column);
        _title = UiTheme.Title("");
        column.AddChild(_title);
        _grid = new GridContainer { Columns = 4, CustomMinimumSize = new Vector2(560, 0) };
        _grid.AddThemeConstantOverride("h_separation", 24);
        _grid.AddThemeConstantOverride("v_separation", 4);
        column.AddChild(_grid);
        column.AddChild(UiTheme.Caption("Le jeu est en pause : fermez cette fenêtre, puis Espace pour reprendre."));

        // Godot place chaque bouton ajouté à gauche des précédents : dans l'ordre inverse de l'affichage.
        _promiseButton = Link("promesse", "La Promesse", openPromise);
        Link("legitimite", "Légitimité", openLegitimacy);
        Link("population", "Population", openPopulation);
        Link("budget", "Budget", openBudget);
        CustomAction += action =>
        {
            Hide();
            if (_links.TryGetValue(action.ToString(), out var open))
                open();
        };
    }

    private Button Link(string action, string text, Action open)
    {
        _links[action] = open;
        return AddButton(text, false, action);
    }

    /// <summary>Montre le bilan de l'année : le relevé du 1er janvier et celui de la fin de l'année.</summary>
    public void ShowReview(PeriodSnapshot start, PeriodSnapshot end)
    {
        var year = start.Date.Year;
        Title = $"Bilan de l'an {year}";
        _title.Text = $"L'an {year} en chiffres";
        foreach (var child in _grid.GetChildren())
            child.QueueFree();

        // Le relevé de début est celui du 1er janvier (en première année, celui du premier jour joué).
        Header("", WorldText.DayLabel(start.Date), "Fin de l'année", "Écart");
        Row("Trésor de l'État", start.Treasury, end.Treasury);
        Row("Caisses des communes", start.CommuneFundsTotal, end.CommuneFundsTotal);
        Row("Habitants", start.Residents, end.Residents);
        Cells("Emplois pourvus", $"{start.JobsFilled:N0} / {start.Jobs:N0}", $"{end.JobsFilled:N0} / {end.Jobs:N0}",
            ReviewText.Change(end.JobsFilled - start.JobsFilled), end.JobsFilled - start.JobsFilled);
        Row("Chômeurs", start.Unemployed, end.Unemployed, higherIsBetter: false);
        Cells("Adhésion moyenne", $"{start.Adhesion:P0}", $"{end.Adhesion:P0}", ReviewText.PointsChange(end.Adhesion - start.Adhesion),
            end.Adhesion - start.Adhesion);
        foreach (var pole in Orientation.All)
            Row($"Légitimité {pole.Code}", start.Legitimacy.GetValueOrDefault(pole), end.Legitimacy.GetValueOrDefault(pole));
        if (end.PromiseGauge is { } gauge)
        {
            var before = start.PromiseGauge ?? gauge;
            Cells("Jauge de La Promesse", $"{before:P0}", $"{gauge:P0}", ReviewText.PointsChange(gauge - before), gauge - before);
        }
        if (_promiseButton is not null)
            _promiseButton.Visible = end.PromiseGauge is not null;

        PopupCentered();
    }

    private void Header(params string[] texts)
    {
        foreach (var text in texts)
            _grid.AddChild(UiTheme.Caption(text));
    }

    private void Row(string label, double start, double end, bool higherIsBetter = true) =>
        Cells(label, $"{start:N0}", $"{end:N0}", ReviewText.Change(end - start), higherIsBetter ? end - start : start - end);

    /// <summary>Une ligne : libellé, début, fin, écart (vert s'il va dans le bon sens, rouge sinon).</summary>
    private void Cells(string label, string start, string end, string change, double better)
    {
        _grid.AddChild(new Label { Text = label });
        _grid.AddChild(new Label { Text = start, HorizontalAlignment = HorizontalAlignment.Right });
        _grid.AddChild(new Label { Text = end, HorizontalAlignment = HorizontalAlignment.Right });
        var gap = new Label { Text = change, HorizontalAlignment = HorizontalAlignment.Right };
        if (change != "0" && Math.Abs(better) > 1e-9)
            gap.AddThemeColorOverride("font_color", better > 0 ? Better : UiTheme.Danger);
        _grid.AddChild(gap);
    }

    private static readonly Color Better = new("#46a758");
}
