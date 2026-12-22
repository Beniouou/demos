using System.Collections.Generic;
using System.Linq;
using System.Text;
using Demos.Application;
using Demos.Domain.Politics;
using Godot;
using Rank = Demos.Domain.Population.Rank;

namespace Demos.Game;

/// <summary>
/// Économie → Impôts (ancien Ressources → Revenus), en lecture seule : les impôts se règlent par les lois (brique « Impôt sur la richesse »), plus
/// ici. À gauche, le choix de l'entité politique (l'État ou une commune), son trésor ou sa caisse, ses taux de base et les
/// lois sur l'impôt qui s'y appliquent. À droite, pour chaque classe, son impôt du jour selon les lois et ce qu'elle a
/// payé depuis le début de la saison. Un raccourci prépare une loi d'impôt au niveau de l'entité choisie : le brouillon
/// se règle et se vote dans Politique → Éditeur de lois.
/// </summary>
public partial class RevenuePage : HBoxContainer, IMenuPage
{
    private readonly GameView _view = null!;
    private readonly PlayerDesk _desk = null!;
    private OptionButton _entity = null!;
    private readonly List<string> _entityIds = [];
    private RichTextLabel _summary = null!;
    private RichTextLabel _classes = null!;
    private Button _taxLaw = null!;
    private Label _message = null!;

    public RevenuePage(GameView view, PlayerDesk desk)
    {
        _view = view;
        _desk = desk;
        AddThemeConstantOverride("separation", 12);

        var left = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ExpandFill };
        left.AddThemeConstantOverride("separation", 8);
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 8);
        row.AddChild(new Label { Text = "Entité", CustomMinimumSize = new Vector2(90, 0), TooltipText = "Entité politique : l'État ou une commune" });
        _entity = new OptionButton
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            FocusMode = FocusModeEnum.None,
            FitToLongestItem = false,
            ClipText = true,
        };
        row.AddChild(_entity);
        left.AddChild(row);
        _entity.ItemSelected += _ => _message.Visible = false;
        _summary = Sheet();
        left.AddChild(_summary);
        _taxLaw = new Button { FocusMode = FocusModeEnum.None, Icon = IconRegistry.GetMenuIcon("Lois", 18), TooltipText = "Crée un brouillon de loi d'impôt à ce niveau, à régler et voter dans Politique → Éditeur de lois." };
        _taxLaw.Pressed += () =>
        {
            if (SelectedEntity() is not { } entityId)
                return;
            _message.Text = _desk.DraftTaxLaw(entityId).Message;
            _message.Visible = true;
        };
        left.AddChild(_taxLaw);
        _message = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart, Visible = false };
        _message.AddThemeColorOverride("font_color", UiTheme.Accent);
        left.AddChild(_message);
        AddChild(left);

        AddChild(new VSeparator());
        _classes = Sheet();
        AddChild(_classes);
    }

    // Godot recrée les nœuds C# par ce constructeur sans paramètre (rechargement des scripts).
    public RevenuePage() { }

    public void Refresh()
    {
        var communes = _view.Communes();
        FillEntities(communes);
        var entityId = SelectedEntity();
        var commune = communes.FirstOrDefault(c => c.Id == entityId);
        _taxLaw.Text = commune is null ? "Préparer une loi d'impôt pour l'État" : $"Préparer une loi d'impôt pour {commune.Name}";
        _taxLaw.Disabled = entityId is null;

        // Le texte n'est remis que s'il a changé : sinon la fiche remonterait en haut à chaque image.
        var summary = Summary(entityId, commune);
        if (summary != _summary.Text)
            _summary.Text = summary;
        // L'État prélève dans toutes les communes ; une commune, chez elle seulement.
        _classes.Text = Classes(commune is null ? communes : [commune], commune is not null);
    }

    private string? SelectedEntity() =>
        _entity.Selected >= 0 && _entity.Selected < _entityIds.Count ? _entityIds[_entity.Selected] : null;

    /// <summary>L'État puis chaque commune ; refait quand une commune est fondée, le choix en cours gardé.</summary>
    private void FillEntities(IReadOnlyList<CommuneView> communes)
    {
        var state = _view.StructureTree().FirstOrDefault();
        var entities = new List<(string Id, string Name)>();
        if (state is not null)
            entities.Add((state.Id, state.Name));
        entities.AddRange(communes.Select(c => (c.Id, c.Name)));
        if (entities.Select(e => e.Id).SequenceEqual(_entityIds))
            return;

        var selected = _entity.Selected >= 0 && _entity.Selected < _entityIds.Count ? _entityIds[_entity.Selected] : null;
        _entityIds.Clear();
        _entityIds.AddRange(entities.Select(e => e.Id));
        _entity.Clear();
        foreach (var (id, name) in entities)
        {
            var icon = id == state?.Id
                ? IconRegistry.GetMenuIcon("Structure", 16)
                : IconRegistry.GetBuildingIcon("mairie", null, 16);
            if (icon is not null)
                _entity.AddIconItem(icon, name);
            else
                _entity.AddItem(name);
        }
        _entity.Select(System.Math.Max(0, selected is null ? 0 : _entityIds.IndexOf(selected)));
    }

    private string Summary(string? entityId, CommuneView? commune)
    {
        var text = new StringBuilder();
        if (commune is null)
        {
            // Le trésor ne s'affiche plus ici : barre du haut et Budget seulement (22 décembre 2026, pas de doublons).
            text.Append(SheetText.Heading("IMPÔT D'ÉTAT"));
            text.AppendLine($"Impôt d'État de base : {RateText.WealthPerMonth(_view.StateTaxRate)}, dans toutes les communes");
        }
        else
        {
            text.Append(SheetText.Heading($"CAISSE DE {commune.Name.ToUpperInvariant()}"));
            text.AppendLine($"Solde : {commune.Fund:N0}");
            text.AppendLine($"Impôt communal de base : {RateText.WealthPerMonth(commune.TaxRate)}");
            text.AppendLine(SheetText.Muted("S'y ajoute l'impôt d'État, versé au trésor : ")
                + RateText.WealthPerMonth(_view.StateTaxRate) + SheetText.Muted("."));
        }

        text.Append(SheetText.Section("Lois sur l'impôt"));
        var laws = entityId is null ? [] : _view.LawsApplyingTo(entityId)
            .Where(l => l.Bricks?.Any(b => b.Id == Bricks.Tax) == true)
            .ToList();
        if (laws.Count == 0)
            text.AppendLine(SheetText.Muted("Aucune : chacun paie le taux de base. Les impôts se changent par une loi (domaine Impôts)."));
        foreach (var law in laws)
        {
            text.AppendLine($"{SheetText.Escape(law.Name)}  {SheetText.Muted($"({law.StructureName})")}  {SheetText.Chips(law.Orientations)}");
            foreach (var brick in law.Bricks!.Where(b => b.Id == Bricks.Tax))
                text.AppendLine($"    {SheetText.Escape(SheetText.Subject(brick.Subject))} : {SheetText.Value(BrickFamily.Modifier, brick.Value)}");
        }

        // Le relevé entier du trésor (recettes, dépenses, solde) est passé dans Économie → Budget le 22 décembre 2026 (pas de
        // doublons) ; il reste ici ce que les impôts ont rapporté au trésor.
        text.Append(SheetText.Section("Ce que rapportent les impôts", "Ce que l'impôt d'État et la TVA ont fait entrer au trésor de l'État, "
            + "d'après le relevé des mouvements du trésor. Toutes les recettes et dépenses, et le solde, sont dans Économie → Budget."));
        text.Append(commune is null
            ? Collected(_view.TreasuryFlows())
            : SheetText.Muted("Le relevé des mouvements ne suit que le trésor de l'État : choisissez l'État pour voir ce que "
                + "rapporte l'impôt d'État.") + "\n");
        return text.ToString();
    }

    /// <summary>Ce que l'impôt d'État et la TVA ont rapporté sur les jours du relevé (30 au plus).</summary>
    private static string Collected(TreasuryFlowsView flows)
    {
        if (flows.Flows.Count == 0)
            return SheetText.Muted("Pas encore de relevé : il commence après la première journée jouée.") + "\n";
        var span = flows.Days > 1 ? $"sur les {flows.Days} derniers jours" : "aujourd'hui";
        double In(TreasuryFlow flow) => flows.Flows.Where(f => f.Flow == flow).Sum(f => f.In);
        return $"{TrendText.FlowName(TreasuryFlow.Taxes)} : +{In(TreasuryFlow.Taxes):N0} · {TrendText.FlowName(TreasuryFlow.Vat)} : +{In(TreasuryFlow.Vat):N0} "
            + SheetText.Muted($"({span}).") + "\n";
    }

    private string Classes(IReadOnlyList<CommuneView> communes, bool withCommuneTax)
    {
        var text = new StringBuilder(SheetText.Heading("IMPÔT DE CHAQUE CLASSE"));
        text.AppendLine(SheetText.Muted(withCommuneTax
            ? "Ce que prend l'impôt (État + commune) en un mois, selon les lois (le taux par jour au survol), et impôts payés depuis le début de la saison."
            : "Ce que prend l'impôt d'État en un mois, selon les lois (le taux par jour au survol), et impôts payés depuis le début de la saison (État et commune)."));
        foreach (var commune in communes)
        {
            text.Append(SheetText.Section(commune.Name));
            foreach (var socialClass in commune.Classes.OrderBy(c => c.Rank))
            {
                // Les lois multiplient l'impôt d'État et l'impôt communal de la classe par le même facteur.
                var stateRate = socialClass.TaxFactor * _view.StateTaxRate;
                var rate = withCommuneTax ? stateRate + socialClass.TaxFactor * commune.TaxRate : stateRate;
                var change = socialClass.TaxFactor == 1 ? "" : SheetText.Muted($"  ({socialClass.TaxFactor - 1:+0 %;−0 %} par les lois)");
                text.AppendLine($"{SheetText.Escape(socialClass.Name)}");
                text.AppendLine($"    {RankName(socialClass.Rank)} · {RateText.WealthPerMonth(rate)}{change} · payé cette saison : {socialClass.SeasonTaxes:N0}");
            }
        }
        return text.ToString();
    }

    private static string RankName(Rank rank) => rank switch
    {
        Rank.Workers => "ouvriers",
        Rank.Intermediate => "professions intermédiaires",
        _ => "cadres",
    };

    private static RichTextLabel Sheet()
    {
        var sheet = new HintText
        {
            BbcodeEnabled = true,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            SelectionEnabled = false,
        };
        sheet.AddThemeColorOverride("default_color", UiTheme.Text);
        return sheet;
    }
}
