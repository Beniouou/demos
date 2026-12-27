using System.Collections.Generic;
using System.Linq;
using System.Text;
using Demos.Application;
using Demos.Domain.Population;
using Godot;

namespace Demos.Game;

/// <summary>
/// Économie → Service commun (27 décembre 2026) : pour chaque entité qui a voté la loi, le surplus de production au choix du
/// joueur, puis, commune par commune, les membres, ce qu'ils reçoivent, ce que coûtent les achats et ce qui manque. Sans la loi,
/// la page l'explique. En bas, un raccourci prépare la loi au niveau choisi ; elle se vote dans l'Éditeur de lois.
/// </summary>
public partial class CommonServicePage : VBoxContainer, IMenuPage
{
    private readonly GameView _view = null!;
    private readonly PlayerDesk _desk = null!;
    private readonly VBoxContainer _surpluses = null!;
    private readonly Label _warning = null!;
    private readonly RichTextLabel _text = null!;
    private readonly OptionButton _level = null!;
    private readonly Label _message = null!;
    private readonly List<LawLevelView> _levels = [];
    private string _entitiesShown = "-";

    public CommonServicePage(GameView view, PlayerDesk desk)
    {
        _view = view;
        _desk = desk;
        AddThemeConstantOverride("separation", 8);

        _surpluses = new VBoxContainer();
        _surpluses.AddThemeConstantOverride("separation", 4);
        AddChild(_surpluses);

        _warning = Wrapping(UiTheme.Danger);
        AddChild(_warning);

        _text = new HintText
        {
            BbcodeEnabled = true,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            SelectionEnabled = false,
        };
        _text.AddThemeColorOverride("default_color", UiTheme.Text);
        AddChild(_text);

        var law = new HBoxContainer();
        law.AddThemeConstantOverride("separation", 8);
        var prepare = new Button
        {
            Text = "Préparer la loi pour", FocusMode = FocusModeEnum.None, Icon = IconRegistry.GetMenuIcon("Lois", 18),
            TooltipText = "Crée un brouillon de la loi « Service commun » à ce niveau, à régler et voter dans Politique → Éditeur de lois.",
        };
        prepare.Pressed += () =>
        {
            if (_level.Selected < 0 || _level.Selected >= _levels.Count)
                return;
            Say(_desk.DraftCommonService(_levels[_level.Selected].Id).Message);
        };
        law.AddChild(prepare);
        _level = new OptionButton { FocusMode = FocusModeEnum.None };
        law.AddChild(_level);
        AddChild(law);
        _message = Wrapping(UiTheme.Accent);
        AddChild(_message);
    }

    // Godot recrée les nœuds C# par ce constructeur sans paramètre (rechargement des scripts).
    public CommonServicePage() { }

    public void Refresh()
    {
        RefreshLevels();
        var entities = _view.CommonServices();
        RefreshSurpluses(entities);

        var warnings = string.Join("\n", entities.SelectMany(e => e.Communes.Select(c => CommonServiceText.Warning(e, c)))
            .Where(w => w is not null).Select(w => $"⚠ {w}"));
        if (_warning.Text != warnings)
            _warning.Text = warnings;
        _warning.Visible = warnings.Length > 0;

        // Le texte n'est remis que s'il a changé : sinon la fiche remonterait en haut à chaque image.
        var text = Describe(entities);
        if (text != _text.Text)
            _text.Text = text;
    }

    private void RefreshLevels()
    {
        var levels = _view.LawLevels();
        if (levels.SequenceEqual(_levels))
            return;
        var chosen = _level.Selected >= 0 && _level.Selected < _levels.Count ? _levels[_level.Selected].Id : null;
        _levels.Clear();
        _levels.AddRange(levels);
        _level.Clear();
        foreach (var level in levels)
            _level.AddItem(level.Name);
        if (levels.Count > 0)
            _level.Select(System.Math.Max(0, _levels.FindIndex(l => l.Id == chosen)));
    }

    /// <summary>Un curseur par entité, refait seulement quand les entités changent (sinon il échapperait à la souris).</summary>
    private void RefreshSurpluses(IReadOnlyList<CommonServiceEntityView> entities)
    {
        var key = string.Join("|", entities.Select(e => $"{e.PayerId}/{e.Name}"));
        if (key == _entitiesShown)
            return;
        _entitiesShown = key;
        foreach (var child in _surpluses.GetChildren())
        {
            _surpluses.RemoveChild(child);
            child.QueueFree();
        }

        foreach (var entity in entities)
        {
            var row = new HBoxContainer();
            row.AddThemeConstantOverride("separation", 8);
            row.AddChild(new Label
            {
                Text = $"Surplus, {entity.Name}", TooltipText = GlossaryText.Wrap(CommonServiceText.SurplusHint, GlossaryText.TooltipLine),
                MouseFilter = MouseFilterEnum.Pass,
            });
            var slider = new HSlider
            {
                MinValue = 0, MaxValue = entity.SurplusMax, Step = 0.01, Value = entity.Surplus, CustomMinimumSize = new Vector2(200, 0),
                SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ShrinkCenter, FocusMode = FocusModeEnum.None,
            };
            var value = new Label { Text = CommonServiceText.Surplus(entity.Surplus), CustomMinimumSize = new Vector2(180, 0) };
            slider.ValueChanged += surplus =>
            {
                value.Text = CommonServiceText.Surplus(surplus);
                Say(_desk.SetCommonServiceSurplus(entity.PayerId, surplus));
            };
            row.AddChild(slider);
            row.AddChild(value);
            _surpluses.AddChild(row);
        }
    }

    private string Describe(IReadOnlyList<CommonServiceEntityView> entities)
    {
        var text = new StringBuilder();
        if (CommonServiceText.Voted(_view.VotedCommonServiceLaws(), _desk.NextEnactmentDay()) is { } voted)
            text.AppendLine(SheetText.Escape(voted)).AppendLine();
        if (entities.Count == 0)
            text.AppendLine("Aucune loi « Service commun » n'est en vigueur.").AppendLine();

        foreach (var entity in entities)
        {
            text.Append(SheetText.Part(entity.Name));
            text.AppendLine(SheetText.Muted(CommonServiceText.Payer(entity)));
            foreach (var commune in entity.Communes)
            {
                // Une loi de la commune : son nom est déjà en titre.
                if (commune.CommuneId != entity.PayerId)
                    text.Append(SheetText.Section(commune.Name));
                text.Append(Commune(commune));
            }
        }

        text.Append(SheetText.Section("La règle"));
        text.Append(SheetText.Muted(CommonServiceText.Rule));
        return text.ToString();
    }

    private static string Commune(CommonServiceCommuneView commune)
    {
        if (!commune.HasDay)
            return SheetText.Muted("Pas encore de relevé : il commence après la première journée sous la loi.") + "\n";
        var ranks = string.Join(", ", commune.MembersByRank.OrderBy(r => r.Key)
            .Select(r => $"{ClassTransitions.RankName(r.Key).ToLowerInvariant()} {r.Value:N0}"));
        var table = new StringBuilder("[table=2]");
        Row("Membres", $"{commune.Members:N0} sur {commune.Residents:N0} habitants ({ranks})");
        Row("Part promise", $"{commune.Share:P0} des besoins d'un ouvrier");
        Row("Part reçue", $"{System.Math.Floor(commune.Served * 100 + 1e-6):0} %", CommonServiceText.ServedHint);
        Row("Distribué par jour", $"{commune.Given:N0}", "Valeur des biens donnés le dernier jour, au prix du marché.");
        Row("dont acheté", $"{commune.Bought:N0}", "Ce qui a été payé aux SCOP et au privé ; le reste vient du stock public.");
        Row("Manque par jour", commune.Lacking >= 0.5 ? $"{commune.Lacking:N0}, dont {commune.Unfunded:N0} faute d'argent" : "rien");
        Row("Caisse de la commune", $"{commune.Fund:N0}");
        Row("La caisse tient, sans recette", CommonServiceText.FundDays(commune), CommonServiceText.FundDaysHint);
        return table.Append("[/table]\n").ToString();

        void Row(string label, string value, string? hint = null) => table.Append(
            $"[cell padding=0,2,18,2]{(hint is null ? SheetText.Muted(label) : SheetText.Muted(label, hint))}[/cell][cell expand=1 padding=0,2,0,2]{SheetText.Escape(value)}[/cell]");
    }

    private void Say(string message)
    {
        _message.Text = message;
        _message.Visible = message.Length > 0;
    }

    private static Label Wrapping(Color color)
    {
        var label = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart, Visible = false };
        label.AddThemeColorOverride("font_color", color);
        return label;
    }
}
