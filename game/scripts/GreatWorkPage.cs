using System;
using System.Linq;
using Demos.Application;
using Demos.Domain.Acts;
using Godot;

namespace Demos.Game;

/// <summary>
/// Grand Œuvre → Le chantier (maquette du 30 novembre 2026) : les 3 étapes, les produits de l'étape en cours, l'œuvre
/// commune (les communes qui contribuent, celles qui manquent), l'ombre, l'état du pacte, les ruines et « Renoncer à
/// l'Œuvre… ». Avant l'acte III, ce qui l'amènera.
/// </summary>
public partial class GreatWorkPage : VBoxContainer, IMenuPage
{
    /// <summary>Le joueur veut relire l'épilogue.</summary>
    public static event Action? EpilogueRequested;

    private readonly GameView _view = null!;
    private readonly PlayerDesk _desk = null!;
    private readonly Action<string> _message = null!;
    private string _shape = "";

    public GreatWorkPage() { }

    public GreatWorkPage(GameView view, PlayerDesk desk, Action<string> message)
    {
        _view = view;
        _desk = desk;
        _message = message;
        AddThemeConstantOverride("separation", 12);
        SizeFlagsHorizontal = SizeFlags.ExpandFill;
        SizeFlagsVertical = SizeFlags.ExpandFill;
        Refresh();
    }

    private static string Plural(int count, string word) => $"{count} {word}{(count > 1 ? "s" : "")}";

    public void Refresh()
    {
        var acts = _view.Acts();
        var work = acts.Work;
        var shape = work is null ? $"{acts.Act}|{acts.Proposals.Count}"
            : $"{work.Id}|{work.Stage}|{work.Waiting}|{work.Completed}|{work.Ruins.Count}|"
              + string.Join(",", work.Stages.SelectMany(s => s.Products).Select(p => p.Delivered.ToString("0")))
              + string.Join(",", work.Contributors.Select(c => c.CommuneName));
        if (shape == _shape)
            return;
        _shape = shape;
        foreach (var child in GetChildren())
            child.QueueFree();

        AddChild(UiTheme.Section("Acte III · l'œuvre au rouge"));
        if (work is null)
        {
            AddChild(UiTheme.Title("Le Grand Œuvre"));
            AddChild(AthanorPage.Wrapped(acts.Proposals.Count > 0
                ? "Les trois voix ont parlé : choisissez le Grand Œuvre (Recherche → L'Athanor, « Revoir les trois voix »)."
                : "Le Grand Œuvre naîtra de la recherche de l'Athanor (acte II) : à sa fin, trois voix en proposeront chacune un."));
            return;
        }

        var header = new HBoxContainer();
        AddChild(header);
        var heading = new Label { Text = work.Name, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        heading.AddThemeFontSizeOverride("font_size", 26);
        header.AddChild(heading);
        header.AddChild(UiTheme.Caption(work.Completed ? "Achevé" : $"Étape {Math.Min(work.Stage + 1, work.Stages.Count)} sur {work.Stages.Count}"));

        var stages = new HBoxContainer();
        stages.AddThemeConstantOverride("separation", 10);
        AddChild(stages);
        foreach (var (stage, index) in work.Stages.Select((s, i) => (s, i)))
        {
            var label = AthanorPage.Wrapped($"{(stage.Done ? "✓ " : "")}Étape {index + 1} · {stage.Name}\n{stage.Communes} communes"
                + (stage.Defined ? "" : " · produits à créer"));
            label.AddThemeColorOverride("font_color", stage.Done ? new Color("#2e9e4f") : stage.Current ? UiTheme.Accent : UiTheme.Muted);
            stages.AddChild(label);
        }

        if (work.Completed)
        {
            AddChild(AthanorPage.Wrapped("Le Grand Œuvre est achevé."));
            var epilogue = new Button { Text = "Relire l'épilogue", SizeFlagsHorizontal = SizeFlags.ShrinkBegin };
            epilogue.Pressed += () => EpilogueRequested?.Invoke();
            AddChild(epilogue);
            return;
        }

        var current = work.Stages[work.Stage];
        AddChild(UiTheme.Section($"Ce que demande l'étape {work.Stage + 1}"));
        if (!current.Defined)
            AddChild(AthanorPage.Wrapped("Cette étape demande des produits de pointe dont les chaînes de production n'existent pas encore : elle attend."));
        foreach (var (name, delivered, needed) in current.Products)
        {
            var row = new HBoxContainer();
            AddChild(row);
            row.AddChild(new Label { Text = name, SizeFlagsHorizontal = SizeFlags.ExpandFill });
            row.AddChild(UiTheme.Caption($"{delivered:N0} / {needed:N0}"));
            AddChild(new GaugeBar(needed > 0 ? delivered / needed : 0, null, UiTheme.Accent) { CustomMinimumSize = new Vector2(0, 8) });
        }

        AddChild(UiTheme.Section($"L'œuvre commune : {Plural(work.Contributors.Count(c => c.Delivered > 0), "commune")} sur {current.Communes}"));
        foreach (var (commune, delivered) in work.Contributors)
            AddChild(UiTheme.Caption($"{commune} : {delivered:N0} livrés"));
        if (work.Contributors.Count < current.Communes)
        {
            var missing = AthanorPage.Wrapped($"Il manque {Plural(current.Communes - work.Contributors.Count, "commune")} : aucune ne peut livrer plus de "
                + $"1/{current.Communes} de chaque produit. Les produits sont pris dans le stock de l'État de chaque commune.");
            missing.AddThemeColorOverride("font_color", UiTheme.Danger);
            AddChild(missing);
        }

        AddChild(UiTheme.Section("L'ombre"));
        AddChild(AthanorPage.Wrapped(work.Shadow));
        AddChild(UiTheme.Section("Le pacte"));
        AddChild(AthanorPage.Wrapped(work.Waiting
            ? "Le pacte est déchiré : l'Œuvre attend. Ce qui est bâti reste ; refonder permet de le reprendre."
            : "Intact. S'il se déchire, l'Œuvre attend : ce qui est bâti reste."));
        if (work.Ruins.Count > 0)
            AddChild(UiTheme.Caption($"Ruines : {string.Join(", ", work.Ruins)}."));

        var renounce = new Button { Text = "Renoncer à l'Œuvre…", SizeFlagsHorizontal = SizeFlags.ShrinkBegin };
        renounce.AddThemeColorOverride("font_color", UiTheme.Danger);
        renounce.Pressed += () =>
        {
            var settings = Demos.Domain.Economy.Balance.Current;
            var confirm = new ConfirmationDialog
            {
                Title = "Renoncer au Grand Œuvre",
                DialogAutowrap = true,
                DialogText = $"Les classes qui l'avaient accepté perdront {settings.GreatWorkRenounceLoss:0.0#} d'adhésion, la jauge de la promesse "
                    + $"sera blessée ({settings.GreatWorkRenounceWound:0.00}), et ce qui est bâti restera en ruine. Vous choisirez parmi les autres Œuvres proposés.",
                OkButtonText = "Renoncer",
                CancelButtonText = "Revenir",
                MinSize = new Vector2I(480, 0),
            };
            AddChild(confirm);
            confirm.Confirmed += () =>
            {
                _message(_desk.RenounceGreatWork());
                _shape = "";
                Refresh();
            };
            confirm.PopupCentered();
        };
        AddChild(renounce);
    }
}
