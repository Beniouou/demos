using System;
using System.Linq;
using Demos.Application;
using Demos.Domain.Acts;
using Godot;

namespace Demos.Game;

/// <summary>
/// Savoir → L'Athanor (maquette du 30 novembre 2026) : à l'acte I, les conditions de la sortie de l'exil ; à l'acte II,
/// l'avancée de la recherche (points de pensée et ce qui les change), la question en cours, ses réponses et leurs
/// épreuves, le chemin parcouru et la voix de la pensée ; à la fin, le rappel du choix du Grand Œuvre.
/// </summary>
public partial class AthanorPage : VBoxContainer, IMenuPage
{
    /// <summary>Le joueur veut revoir les trois voix (l'écran du choix du Grand Œuvre).</summary>
    public static event Action? ChoiceRequested;

    private readonly GameView _view = null!;
    private readonly PlayerDesk _desk = null!;
    private readonly Action<string> _message = null!;
    private string _shape = "";

    public AthanorPage() { }

    public AthanorPage(GameView view, PlayerDesk desk, Action<string> message)
    {
        _view = view;
        _desk = desk;
        _message = message;
        AddThemeConstantOverride("separation", 12);
        SizeFlagsHorizontal = SizeFlags.ExpandFill;
        SizeFlagsVertical = SizeFlags.ExpandFill;
        Refresh();
    }

    /// <summary>Redemande le dessin au prochain rafraîchissement (après une action du joueur).</summary>
    private void Redraw()
    {
        _shape = "";
        Refresh();
    }

    public void Refresh()
    {
        var acts = _view.Acts();
        System.Collections.Generic.IReadOnlyList<ExileNeedView> exileNeeds = acts.Act == Act.Exile ? _view.ExileNeedsThisMonth() : [];
        var shape = string.Join(",", exileNeeds.Select(n => $"{n.NeedId}:{n.Average:P0}")) + $"|{acts.Act}|{acts.ExileOver}|{acts.Thought:0}|{acts.Proposals.Count}|{acts.AthanorBuilt}|"
            + string.Join(",", acts.ExileConditions.Select(c => c.Met))
            + string.Join(",", acts.Questions.Select(q => $"{q.AnswerId}:{q.Trial?.Id}:{q.Trial?.Done}:{string.Join("", q.Trial?.Conditions.Select(c => c.Held ? "1" : "0") ?? [])}"));
        if (shape == _shape)
            return;
        _shape = shape;
        foreach (var child in GetChildren())
            child.QueueFree();

        if (!acts.Loaded)
        {
            AddChild(UiTheme.Caption("Le contenu des trois actes (grand-oeuvre.json) n'est pas chargé."));
            return;
        }

        var scroll = new ScrollContainer { SizeFlagsVertical = SizeFlags.ExpandFill, HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        AddChild(scroll);
        var column = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        column.AddThemeConstantOverride("separation", 12);
        scroll.AddChild(column);

        column.AddChild(UiTheme.Section(acts.Act switch
        {
            Act.Exile => "Acte I · l'œuvre au noir",
            Act.Research => "Acte II · l'œuvre au blanc",
            _ => "Acte III · l'œuvre au rouge",
        }));
        column.AddChild(UiTheme.Title("L'Athanor"));

        if (acts.Act == Act.Exile)
        {
            BuildExile(column, acts, exileNeeds);
            return;
        }

        BuildProgress(column, acts);
        if (acts.Proposals.Count > 0)
        {
            column.AddChild(Wrapped("La recherche est finie : les trois voix ont proposé leurs Grands Œuvres."));
            var open = new Button { Text = "Revoir les trois voix", SizeFlagsHorizontal = SizeFlags.ShrinkBegin };
            open.Pressed += () => ChoiceRequested?.Invoke();
            column.AddChild(open);
        }
        else if (acts.Questions.Count > 0)
            BuildQuestion(column, acts.Questions[^1], acts.QuestionCount);

        BuildPath(column, acts);
    }

    private static void BuildExile(VBoxContainer column, ActsView acts, System.Collections.Generic.IReadOnlyList<ExileNeedView> needs)
    {
        column.AddChild(Wrapped("Le fourneau des alchimistes, où l'œuvre au noir devient blanche. Il se bâtit une fois l'exil derrière vous :"));
        foreach (var (text, met) in acts.ExileConditions)
            column.AddChild(Check(text, met));
        // Le mois en cours (22 décembre 2026, Socle, « Données affichées, Société ») : la règle compte la moyenne du mois.
        if (needs.Count > 0)
            column.AddChild(Wrapped(ExileMonth(needs)));
        column.AddChild(Wrapped(acts.ExileOver
            ? "L'exil est derrière vous : bâtissez l'Athanor (Économie → Construire). L'acte II commencera quand il sera achevé."
            : "Quand tout est rempli, l'Athanor devient constructible."));
    }

    /// <summary>« Ce mois-ci : Se nourrir 96 %, Se loger 100 %, Se distraire 72 %. Sous les 90 % : Se distraire… »</summary>
    private static string ExileMonth(System.Collections.Generic.IReadOnlyList<ExileNeedView> needs)
    {
        var threshold = needs[0].Threshold;
        var text = "Ce mois-ci, en moyenne : " + string.Join(", ", needs.Select(n => $"{FlowText.NeedName(n.NeedId)} {n.Average:P0}")) + ". ";
        var below = needs.Where(n => !n.Met).ToList();
        return below.Count == 0
            ? text + $"Tous sont à {threshold:P0} ou plus : le mois comptera s'il finit ainsi."
            : text + $"Sous les {threshold:P0} : {string.Join(", ", below.Select(n => FlowText.NeedName(n.NeedId)))}. S'il finit ainsi, le mois ne comptera pas et le compte repartira de zéro.";
    }

    private static void BuildProgress(VBoxContainer column, ActsView acts)
    {
        var header = new HBoxContainer();
        column.AddChild(header);
        header.AddChild(new Label { Text = "Avancée de la recherche", SizeFlagsHorizontal = SizeFlags.ExpandFill });
        var rank = acts.Questions.Count;
        header.AddChild(UiTheme.Caption($"{acts.Thought:N0} / {acts.ThoughtTotal:N0} points de pensée · question {rank} sur {acts.QuestionCount}"));
        column.AddChild(new GaugeBar(acts.Thought / Math.Max(1, acts.ThoughtTotal), null, UiTheme.Text) { CustomMinimumSize = new Vector2(0, 12) });
        var (baseRate, needs, adhesion, cap) = acts.Rate;
        var days = acts.ThoughtToday > 0 ? (acts.ThoughtTotal - acts.Thought) / acts.ThoughtToday : double.PositiveInfinity;
        column.AddChild(Wrapped($"+{acts.ThoughtToday:0.0} par jour (plafond {cap:0.0}) : Athanor et {acts.Universities} université{(acts.Universities > 1 ? "s" : "")} {baseRate:0.0}, "
            + $"besoins couverts ×{needs:0.00}, adhésion ×{adhesion:0.00}"
            + (double.IsFinite(days) && days > 0 ? $" ; encore {days / 30:0} mois environ." : ".")));
    }

    private void BuildQuestion(VBoxContainer column, QuestionView question, int count)
    {
        column.AddChild(new HSeparator());
        column.AddChild(UiTheme.Section($"Question {question.Rank + 1} sur {count}"));
        var title = new Label { Text = question.Text };
        title.AddThemeFontSizeOverride("font_size", 26);
        column.AddChild(title);

        if (question.AnswerId is null)
        {
            var row = new HBoxContainer();
            row.AddThemeConstantOverride("separation", 10);
            column.AddChild(row);
            foreach (var answer in question.Answers)
                row.AddChild(AnswerCard(answer));
            column.AddChild(Wrapped("La pensée est libre : une réponse compte pour les Œuvres que La Promesse n'exclut pas. "
                + "Après la réponse, choisissez son épreuve ; la question suivante vient quand elle est faite."));
            return;
        }

        var given = question.Answers.First(a => a.Id == question.AnswerId);
        column.AddChild(Wrapped($"Votre réponse : « {given.Text} »."));
        if (question.Trial is null)
        {
            column.AddChild(Wrapped("Choisissez son épreuve :"));
            foreach (var trial in given.Trials)
            {
                var button = new Button { Text = trial.Text, SizeFlagsHorizontal = SizeFlags.ShrinkBegin };
                var id = trial.Id;
                button.Pressed += () =>
                {
                    _message(_desk.ChooseTrial(id));
                    Redraw();
                };
                column.AddChild(button);
            }
            return;
        }

        column.AddChild(Wrapped($"Épreuve : {question.Trial.Text}"));
        foreach (var (text, held) in question.Trial.Conditions)
            column.AddChild(Check(text, held));
        if (question.Trial.Done)
            column.AddChild(Wrapped("L'épreuve est faite : la question suivante viendra au prochain quart de la recherche."));
    }

    private Control AnswerCard(AnswerView answer)
    {
        var button = new Button
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            CustomMinimumSize = new Vector2(0, 150),
            Disabled = answer.Problem is not null,
            TooltipText = answer.Problem ?? "",
        };
        var box = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        box.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect, LayoutPresetMode.KeepSize, 10);
        button.AddChild(box);
        box.AddChild(new Label { Text = answer.Text, AutowrapMode = TextServer.AutowrapMode.WordSmart, MouseFilter = MouseFilterEnum.Ignore });
        var works = string.Join(" · ", answer.Works.Select(w => w.Excluded ? $"{w.Name} (exclu par {w.ExcludedBy})" : w.Name));
        box.AddChild(Small($"Appelle : {works}"));
        box.AddChild(Small($"Épreuves : {string.Join(", ou ", answer.Trials.Select(t => t.Text.ToLowerInvariant()))}"));
        var id = answer.Id;
        button.Pressed += () =>
        {
            _message(_desk.AnswerQuestion(id));
            Redraw();
        };
        return button;
    }

    private static void BuildPath(VBoxContainer column, ActsView acts)
    {
        var answered = acts.Questions.Where(q => q.AnswerId is not null).ToList();
        if (answered.Count > 0)
        {
            column.AddChild(new HSeparator());
            column.AddChild(UiTheme.Section("Le chemin parcouru"));
            foreach (var question in answered)
            {
                var answer = question.Answers.First(a => a.Id == question.AnswerId);
                var trial = question.Trial is { } t ? (t.Done ? $" · épreuve faite : {t.Text.ToLowerInvariant()}" : $" · épreuve en cours : {t.Text.ToLowerInvariant()}") : "";
                column.AddChild(Wrapped($"{question.Rank + 1}. {question.Text} « {answer.Text} »{trial}"));
            }
        }

        column.AddChild(UiTheme.Section("La voix de la pensée"));
        if (acts.ThoughtVoice.Count == 0)
            column.AddChild(UiTheme.Caption("Aucune réponse encore."));
        foreach (var (name, votes) in acts.ThoughtVoice)
            column.AddChild(UiTheme.Caption($"{name} : {votes} réponse{(votes > 1 ? "s" : "")}"));
        column.AddChild(UiTheme.Caption("À égalité, la voix de l'histoire départage."));
    }

    internal static Label Check(string text, bool met)
    {
        var label = Wrapped($"{(met ? "✓" : "·")} {text}");
        label.AddThemeColorOverride("font_color", met ? new Color("#2e9e4f") : UiTheme.Muted);
        return label;
    }

    internal static Label Wrapped(string text) =>
        new() { Text = text, AutowrapMode = TextServer.AutowrapMode.WordSmart, SizeFlagsHorizontal = SizeFlags.ExpandFill };

    private static Label Small(string text)
    {
        var label = UiTheme.Caption(text);
        label.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        label.MouseFilter = MouseFilterEnum.Ignore;
        label.AddThemeFontSizeOverride("font_size", UiTheme.FontSize - 2);
        return label;
    }
}
