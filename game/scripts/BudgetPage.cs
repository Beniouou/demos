using System.Collections.Generic;
using System.Linq;
using System.Text;
using Demos.Application;
using Demos.Domain.Economy;
using Godot;

namespace Demos.Game;

/// <summary>
/// Économie → Budget (décidé le 25 novembre 2026) : en haut, poste par poste, l'enveloppe votée, ce qui est dépensé
/// depuis le 1er janvier, ce qui reste et la dépense de l'année au rythme actuel ; puis le brouillon du prochain budget,
/// son coût en légitimité et le vote ; en bas, la caisse de chaque commune et sa dotation du mois.
/// </summary>
public partial class BudgetPage : ScrollContainer, IMenuPage
{
    private readonly GameView _view = null!;
    private readonly PlayerDesk _desk = null!;
    private readonly RichTextLabel _summary = null!;
    private readonly RichTextLabel _month = null!;
    private readonly Dictionary<BudgetItem, SpinBox> _spins = [];
    private readonly Dictionary<BudgetItem, Label> _voted = [];
    private readonly Dictionary<BudgetItem, Label> _costs = [];
    private readonly Label _totalCost = null!;
    private readonly Button _vote = null!;
    private readonly Button _cancel = null!;
    private readonly Button _reset = null!;
    private readonly RichTextLabel _pending = null!;
    private readonly Label _message = null!;
    private readonly RichTextLabel _funds = null!;
    private string _summaryText = "", _monthText = "", _fundsText = "", _pendingText = "";
    private bool _filling;

    public BudgetPage(GameView view, PlayerDesk desk)
    {
        _view = view;
        _desk = desk;
        HorizontalScrollMode = ScrollMode.Disabled;
        var content = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        content.AddThemeConstantOverride("separation", 8);
        // Une marge à droite pour la barre de défilement : la colonne « Coût » passait dessous (22 décembre 2026).
        var margin = new MarginContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        margin.AddThemeConstantOverride("margin_right", 18);
        margin.AddChild(content);
        AddChild(margin);

        _summary = LegitimacyPage.Text();
        content.AddChild(_summary);

        _month = LegitimacyPage.Text();
        content.AddChild(_month);

        var draftTitle = LegitimacyPage.Text();
        draftTitle.Text = SheetText.Section("Prochain budget", BudgetText.Draft);
        content.AddChild(draftTitle);

        var grid = new GridContainer { Columns = 4 };
        grid.AddThemeConstantOverride("h_separation", 16);
        grid.AddThemeConstantOverride("v_separation", 4);
        foreach (var header in new[] { "Poste", "Voté", "Nouveau", "Coût" })
            grid.AddChild(UiTheme.Caption(header));
        foreach (var item in BudgetItems.All)
        {
            var name = LegitimacyPage.Text();
            name.Text = SheetText.Hint(BudgetText.Label(item), BudgetText.Hint(item));
            name.CustomMinimumSize = new Vector2(220, 0);
            grid.AddChild(name);

            var voted = new Label { HorizontalAlignment = HorizontalAlignment.Right, CustomMinimumSize = new Vector2(90, 0) };
            _voted[item] = voted;
            grid.AddChild(voted);

            var perResident = BudgetItems.IsPerResident(item);
            var spin = new SpinBox
            {
                MinValue = 0,
                MaxValue = 100_000_000,
                Step = perResident ? 1 : 1_000,
                Suffix = perResident ? "/hab." : "",
                AllowGreater = true,
                CustomMinimumSize = new Vector2(140, 0),
                Alignment = HorizontalAlignment.Right,
            };
            var budgetItem = item;
            spin.ValueChanged += value =>
            {
                if (_filling)
                    return;
                _desk.SetBudgetDraft(budgetItem, value);
                _message.Visible = false;
                Refresh();
            };
            _spins[item] = spin;
            grid.AddChild(spin);

            var cost = new Label { TooltipText = BudgetText.Cost };
            _costs[item] = cost;
            grid.AddChild(cost);
        }
        content.AddChild(grid);

        _totalCost = new Label { TooltipText = BudgetText.Cost };
        content.AddChild(_totalCost);

        var buttons = new HBoxContainer();
        buttons.AddThemeConstantOverride("separation", 8);
        _vote = new Button { Text = "Voter le budget", FocusMode = FocusModeEnum.None, Icon = IconRegistry.GetMenuIcon("Lois", 18) };
        _vote.Pressed += () => Say(_desk.VoteBudget());
        buttons.AddChild(_vote);
        _reset = new Button { Text = "Repartir du budget en vigueur", FocusMode = FocusModeEnum.None };
        _reset.Pressed += () =>
        {
            _desk.ResetBudgetDraft();
            _message.Visible = false;
            Refresh();
        };
        buttons.AddChild(_reset);
        _cancel = new Button { Text = "Annuler le vote", FocusMode = FocusModeEnum.None };
        _cancel.Pressed += () => Say(_desk.CancelBudgetVote());
        buttons.AddChild(_cancel);
        content.AddChild(buttons);

        _message = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart, Visible = false };
        _message.AddThemeColorOverride("font_color", UiTheme.Accent);
        content.AddChild(_message);

        _pending = LegitimacyPage.Text();
        content.AddChild(_pending);

        _funds = LegitimacyPage.Text();
        content.AddChild(_funds);

        BuildAid(content);
    }

    // ---- Aider une commune pauvre (décidé le 8 décembre 2026) -------------------------------------------------------

    private OptionButton _aidCommune = null!;
    private SpinBox _supplementAmount = null!;
    private SpinBox _supplementMonths = null!;
    private Button _stopSupplement = null!;
    private SpinBox _loanAmount = null!;
    private Button _lend = null!;
    private Label _loanTerms = null!;
    private string _aidCommunesShown = "";

    private void BuildAid(VBoxContainer content)
    {
        var title = LegitimacyPage.Text();
        title.Text = SheetText.Section("Aider une commune", BudgetText.Aid);
        content.AddChild(title);

        var communeRow = new HBoxContainer();
        communeRow.AddThemeConstantOverride("separation", 8);
        communeRow.AddChild(new Label { Text = "Commune" });
        _aidCommune = new OptionButton { FocusMode = FocusModeEnum.None, CustomMinimumSize = new Vector2(200, 0) };
        communeRow.AddChild(_aidCommune);
        content.AddChild(communeRow);

        var supplementRow = new HBoxContainer();
        supplementRow.AddThemeConstantOverride("separation", 8);
        supplementRow.AddChild(new Label { Text = "Rallonge" });
        _supplementAmount = new SpinBox { MinValue = 0, MaxValue = 10_000, Step = 1, Suffix = "/hab./an", AllowGreater = true, CustomMinimumSize = new Vector2(150, 0) };
        supplementRow.AddChild(_supplementAmount);
        supplementRow.AddChild(new Label { Text = "pendant" });
        _supplementMonths = new SpinBox { MinValue = 1, MaxValue = 120, Step = 1, Value = 6, Suffix = "mois", CustomMinimumSize = new Vector2(110, 0) };
        supplementRow.AddChild(_supplementMonths);
        var grant = new Button { Text = "Accorder la rallonge", FocusMode = FocusModeEnum.None };
        grant.Pressed += () =>
        {
            if (AidCommune() is { } communeId)
                Say(_desk.SetCommuneSupplement(communeId, _supplementAmount.Value, (int)_supplementMonths.Value));
        };
        supplementRow.AddChild(grant);
        _stopSupplement = new Button { Text = "Arrêter", FocusMode = FocusModeEnum.None };
        _stopSupplement.Pressed += () =>
        {
            if (AidCommune() is { } communeId)
                Say(_desk.SetCommuneSupplement(communeId, 0, 0));
        };
        supplementRow.AddChild(_stopSupplement);
        content.AddChild(supplementRow);

        var loanRow = new HBoxContainer();
        loanRow.AddThemeConstantOverride("separation", 8);
        loanRow.AddChild(new Label { Text = "Prêt" });
        _loanAmount = new SpinBox { MinValue = 0, MaxValue = 100_000, Step = 1_000, CustomMinimumSize = new Vector2(150, 0) };
        loanRow.AddChild(_loanAmount);
        _lend = new Button { Text = "Prêter", FocusMode = FocusModeEnum.None };
        _lend.Pressed += () =>
        {
            if (AidCommune() is { } communeId)
                Say(_desk.LendToCommune(communeId, _loanAmount.Value));
        };
        loanRow.AddChild(_lend);
        _loanTerms = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        loanRow.AddChild(_loanTerms);
        content.AddChild(loanRow);
    }

    private string? AidCommune() =>
        _aidCommune.Selected >= 0 && _aidCommune.Selected < _aidCommune.ItemCount ? _aidCommune.GetItemMetadata(_aidCommune.Selected).AsString() : null;

    private void RefreshAid(BudgetView budget)
    {
        var shown = string.Join(";", budget.Communes.Select(c => $"{c.CommuneId}={c.Name}"));
        if (shown != _aidCommunesShown)
        {
            var selected = AidCommune();
            _aidCommunesShown = shown;
            _aidCommune.Clear();
            foreach (var commune in budget.Communes)
            {
                _aidCommune.AddItem(commune.Name);
                _aidCommune.SetItemMetadata(_aidCommune.ItemCount - 1, commune.CommuneId);
                if (commune.CommuneId == selected)
                    _aidCommune.Selected = _aidCommune.ItemCount - 1;
            }
            if (_aidCommune.Selected < 0 && _aidCommune.ItemCount > 0)
                _aidCommune.Selected = 0;
        }

        var current = budget.Communes.FirstOrDefault(c => c.CommuneId == AidCommune());
        _stopSupplement.Disabled = current?.Supplement is null;
        if (budget.LoanTerms is { } terms)
        {
            _loanAmount.MaxValue = terms.Ceiling;
            _lend.Disabled = current is null || current.Loan is not null;
            _loanTerms.Text = current?.Loan is { } loan
                ? $"Rembourse déjà {loan.Owed:N0} ({loan.MonthlyPayment:N0} par mois) : un prêt à la fois."
                : $"Loi en vigueur : jusqu'à {terms.Ceiling:N0}, {terms.AnnualRate:P1} par an, sur {terms.Months} mois.";
        }
        else
        {
            _lend.Disabled = true;
            _loanTerms.Text = "Il faut d'abord une loi « Prêts aux communes » (domaine Monnaie, pôle LI).";
        }
    }

    // Godot recrée les nœuds C# par ce constructeur sans paramètre (rechargement des scripts).
    public BudgetPage() { }

    private void Say(string message)
    {
        _message.Text = message;
        _message.Visible = true;
        Refresh();
    }

    public void Refresh()
    {
        var budget = _view.Budget();

        // Les textes ne sont remis que s'ils ont changé : sinon la page remonterait en haut à chaque image.
        Set(_summary, ref _summaryText, Summary(budget));
        Set(_month, ref _monthText, Month(_view.TreasuryOutlook()));
        Set(_pending, ref _pendingText, Pending(budget));
        Set(_funds, ref _fundsText, Funds(budget));

        _filling = true;
        foreach (var line in budget.Lines)
        {
            _voted[line.Item].Text = Amount(line, line.Voted);
            var spin = _spins[line.Item];
            if (!spin.GetLineEdit().HasFocus() && System.Math.Abs(spin.Value - line.Draft) > 0.5)
                spin.Value = line.Draft;
            _costs[line.Item].Text = line.Cost > 0 ? $"{line.Cost:0.#} {line.Pole.Code}" : "–";
        }
        _filling = false;

        _totalCost.Text = budget.DraftChanged
            ? $"Coût du vote : {(budget.DraftCost.Count == 0 ? "rien (aucun poste n'augmente)" : string.Join(", ", budget.DraftCost.Select(c => $"{c.Value:0.#} {c.Key.Code}")))}"
            : "Le prochain budget est celui en vigueur.";
        _vote.Disabled = budget.Pending is not null || !budget.DraftChanged;
        _reset.Disabled = !budget.DraftChanged;
        _cancel.Visible = budget.Pending is not null;
        RefreshAid(budget);
    }

    /// <summary>Une enveloppe, ou un montant par habitant pour les dotations.</summary>
    private static string Amount(BudgetLineView line, double value) => line.PerResident ? $"{value:N0} /hab." : $"{value:N0}";

    private static void Set(RichTextLabel label, ref string shown, string text)
    {
        if (text == shown)
            return;
        shown = text;
        label.Text = text;
    }

    private static string Summary(BudgetView budget)
    {
        var text = new StringBuilder(SheetText.Part($"Budget de l'État — {budget.Year}"));
        text.AppendLine($"Trésor : {budget.Treasury:N0}   " + SheetText.Muted($"dépenses comptées depuis le {WorldText.DayLabel(budget.CountedSince)}"));
        text.Append("[table=5]");
        foreach (var (header, hint) in new[]
                 {
                     ("Poste", ""), ("Voté (an)", BudgetText.Voted), ("Dépensé", BudgetText.Spent),
                     ("Disponible", BudgetText.Available), ("Rythme annuel", BudgetText.Projected),
                 })
            text.Append(PopulationText.Cell(hint == "" ? header : SheetText.Hint(header, hint), header: true));
        foreach (var line in budget.Lines)
        {
            var short_ = !line.PerResident && line.Projected > line.Voted + 0.5;
            text.Append(PopulationText.Cell(SheetText.Hint(BudgetText.Label(line.Item), BudgetText.Hint(line.Item))));
            text.Append(PopulationText.Cell(line.PerResident
                ? SheetText.Hint($"{line.VotedTotal:N0}", line.Item == BudgetItem.Prefectures
                    ? $"{line.Voted:N0} par an et par habitant des préfectures dont le siège est bâti."
                    : $"{line.Voted:N0} par habitant et par an × {budget.Residents:N0} habitants aujourd'hui.")
                : $"{line.VotedTotal:N0}"));
            text.Append(PopulationText.Cell($"{line.Spent:N0}"));
            text.Append(PopulationText.Cell($"{line.Available:N0}"));
            text.Append(PopulationText.Cell(short_
                ? $"[color=#{UiTheme.Danger.ToHtml(false)}]{line.Projected:N0} ⚠[/color]"
                : $"{line.Projected:N0}"));
        }
        text.Append(PopulationText.Cell("Total", header: true));
        text.Append(PopulationText.Cell($"{budget.Lines.Sum(l => l.VotedTotal):N0}"));
        text.Append(PopulationText.Cell($"{budget.Lines.Sum(l => l.Spent):N0}"));
        text.Append(PopulationText.Cell($"{budget.Lines.Sum(l => l.Available):N0}"));
        text.Append(PopulationText.Cell($"{budget.Lines.Sum(l => l.Projected):N0}"));
        text.Append("[/table]");
        return text.ToString();
    }

    /// <summary>
    /// Le mois du trésor (22 décembre 2026, Socle, « Données affichées, Économie ») : les recettes puis les dépenses par motif,
    /// tirées du relevé des mouvements du trésor (30 derniers jours, le même que la bulle du trésor), le solde du mois et,
    /// au rythme actuel, le jour où le trésor serait vide (ou « le trésor monte »).
    /// </summary>
    private static string Month(TreasuryOutlookView outlook)
    {
        var flows = outlook.Flows;
        var text = new StringBuilder(SheetText.Section("Recettes et dépenses du mois", BudgetText.Month));
        if (flows.Flows.Count == 0)
            return text.Append(SheetText.Muted("Pas encore de relevé : il commence après la première journée jouée.")).ToString();
        var since = flows.Since is { } start && flows.Days > 1 ? $", depuis le {WorldText.DayLabel(start)}" : "";
        text.AppendLine(SheetText.Muted(flows.Days > 1 ? $"Sur les {flows.Days} derniers jours{since}." : "Aujourd'hui seulement."));

        static string Cell(string value, bool right = false) =>
            right ? $"[cell padding=0,0,16,2][right]{value}[/right][/cell]" : $"[cell padding=0,0,16,2]{value}[/cell]";
        text.Append("[table=2]");
        text.Append(Cell("[b]Recettes[/b]")).Append(Cell($"[b]+{flows.In:N0}[/b]", true));
        foreach (var flow in flows.Flows.Where(f => f.In >= 0.5).OrderByDescending(f => f.In))
            text.Append(Cell($"   {SheetText.Escape(TrendText.FlowName(flow.Flow))}")).Append(Cell($"+{flow.In:N0}", true));
        text.Append(Cell("[b]Dépenses[/b]")).Append(Cell($"[b]−{flows.Out:N0}[/b]", true));
        foreach (var flow in flows.Flows.Where(f => f.Out >= 0.5).OrderByDescending(f => f.Out))
            text.Append(Cell($"   {SheetText.Escape(TrendText.FlowName(flow.Flow))}")).Append(Cell($"−{flow.Out:N0}", true));
        var net = outlook.Net;
        var color = (net < 0 ? UiTheme.Danger : UiTheme.Rising).ToHtml(false);
        text.Append(Cell(SheetText.Hint("[b]Solde du mois[/b]", BudgetText.MonthBalance)))
            .Append(Cell($"[b][color=#{color}]{(net < 0 ? "−" : "+")}{System.Math.Abs(net):N0}[/color][/b]", true));
        text.AppendLine("[/table]");

        var perMonth = outlook.DailyNet * TreasuryLedger.Days;
        if (outlook.Rising)
            text.AppendLine($"[color=#{UiTheme.Rising.ToHtml(false)}]Au rythme actuel, le trésor monte[/color] "
                + SheetText.Muted($"(≈ +{perMonth:N0} par mois)."));
        else if (outlook.EmptyOn is { } empty)
            text.AppendLine($"[color=#{UiTheme.Danger.ToHtml(false)}]Au rythme actuel, le trésor serait vide le {WorldText.DayLabel(empty)}[/color] "
                + SheetText.Muted($"(≈ −{-perMonth:N0} par mois)."));
        else
            text.AppendLine($"Au rythme actuel, le trésor baisse, mais ne serait pas vide avant un siècle "
                + SheetText.Muted($"(≈ −{-perMonth:N0} par mois)."));
        return text.ToString();
    }

    private static string Pending(BudgetView budget)
    {
        if (budget.Pending is not { } pending)
            return "";
        var text = new StringBuilder(SheetText.Section("Budget voté, en vigueur le 1er du mois prochain"));
        text.AppendLine(string.Join("   ", BudgetItems.All.Select(i =>
            $"{BudgetText.Name(i)} {pending[i]:N0}{(BudgetItems.IsPerResident(i) ? " par habitant" : "")}")));
        if (budget.PendingPaid.Count > 0)
            text.AppendLine(SheetText.Muted("Payé : " + string.Join(", ", budget.PendingPaid.Select(c => $"{c.Value:0.#} {c.Key.Code}"))
                + " (rendu si le vote est annulé)."));
        return text.ToString();
    }

    private static string Funds(BudgetView budget)
    {
        var text = new StringBuilder(SheetText.Section("Caisses des communes", BudgetText.Funds));
        if (budget.Communes.Count == 0)
            return text.Append(SheetText.Muted("Aucune commune.")).ToString();
        text.Append("[table=6]");
        text.Append(PopulationText.Cell("Commune", header: true));
        text.Append(PopulationText.Cell("Habitants", header: true));
        text.Append(PopulationText.Cell("Caisse", header: true));
        text.Append(PopulationText.Cell("Dotation du mois", header: true));
        text.Append(PopulationText.Cell("Rallonge", header: true));
        text.Append(PopulationText.Cell("Prêt (reste dû)", header: true));
        foreach (var commune in budget.Communes)
        {
            text.Append(PopulationText.Cell(SheetText.Escape(commune.Name)));
            text.Append(PopulationText.Cell($"{commune.Residents:N0}"));
            text.Append(PopulationText.Cell($"{commune.Fund:N0}"));
            text.Append(PopulationText.Cell($"{commune.MonthlyGrant:N0}"));
            text.Append(PopulationText.Cell(commune.Supplement is { } supplement
                ? $"{supplement.PerResidentPerYear:N0} /hab./an, {supplement.MonthsLeft} mois"
                : "–"));
            text.Append(PopulationText.Cell(commune.Loan is { } loan
                ? $"{loan.Owed:N0} ({loan.MonthlyPayment:N0}/mois)"
                : "–"));
        }
        text.Append("[/table]");
        return text.ToString();
    }
}
