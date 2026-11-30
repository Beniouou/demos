using System;
using System.Linq;
using Demos.Application;
using Demos.Domain.Acts;
using Godot;

namespace Demos.Game;

/// <summary>Le fond et la colonne communs aux écrans des actes : plein écran, fond sombre, jeu en pause.</summary>
public abstract partial class ActScreen : Control
{
    /// <summary>L'écran est fermé : le jeu peut reprendre.</summary>
    public event Action? Closed;

    protected ActScreen()
    {
        Theme = UiTheme.Create();
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(new ColorRect { Color = new Color(0.04f, 0.05f, 0.06f, 0.96f), AnchorRight = 1, AnchorBottom = 1 });
    }

    protected void Close()
    {
        Closed?.Invoke();
        QueueFree();
    }

    /// <summary>Les trois actes en haut de l'écran, l'acte en cours en clair.</summary>
    protected static HBoxContainer ActStrip(Act current)
    {
        var strip = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        strip.AddThemeConstantOverride("separation", 14);
        foreach (var (act, name) in new[] { (Act.Exile, "I. L'œuvre au noir"), (Act.Research, "II. L'œuvre au blanc"), (Act.GreatWork, "III. L'œuvre au rouge") })
        {
            var label = UiTheme.Section(name);
            if (act == current)
                label.AddThemeColorOverride("font_color", new Color("#f2efe6"));
            strip.AddChild(label);
        }
        return strip;
    }

    protected static Label Big(string text, int size)
    {
        var label = new Label { Text = text, HorizontalAlignment = HorizontalAlignment.Center, AutowrapMode = TextServer.AutowrapMode.WordSmart };
        label.AddThemeFontSizeOverride("font_size", size);
        label.AddThemeColorOverride("font_color", new Color("#f2efe6"));
        return label;
    }

    protected static Label Centered(string text)
    {
        var label = UiTheme.Caption(text);
        label.HorizontalAlignment = HorizontalAlignment.Center;
        label.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        return label;
    }
}

/// <summary>
/// L'annonce de l'acte II (maquette 1 du 30 novembre 2026) : l'exil est derrière nous, les conditions remplies, et
/// « Choisir où bâtir l'Athanor » ou « Plus tard ».
/// </summary>
public partial class ResearchAnnouncement : ActScreen
{
    /// <summary>Le joueur veut bâtir l'Athanor : ouvrir Communes → Construire.</summary>
    public event Action? BuildRequested;

    public ResearchAnnouncement() { }

    public ResearchAnnouncement(GameView view)
    {
        var center = new CenterContainer { AnchorRight = 1, AnchorBottom = 1 };
        AddChild(center);
        var column = new VBoxContainer { CustomMinimumSize = new Vector2(680, 0) };
        column.AddThemeConstantOverride("separation", 22);
        center.AddChild(column);

        column.AddChild(ActStrip(Act.Research));
        column.AddChild(Big("L'exil est derrière nous", 44));
        var people = view.Promise()?.PeopleName is { Length: > 0 } name ? $"Le peuple de {name}" : "Le peuple";
        column.AddChild(Centered($"{people} a mangé, s'est logé, a fêté son arrivée. Vient le temps de se demander où il va."));
        var conditions = new GridContainer { Columns = 2 };
        conditions.AddThemeConstantOverride("h_separation", 28);
        foreach (var (text, met) in view.Acts().ExileConditions)
            conditions.AddChild(AthanorPage.Check(text, met));
        column.AddChild(conditions);
        column.AddChild(Centered("Vous pouvez bâtir l'Athanor, le fourneau des alchimistes, où l'œuvre au noir devient blanche. "
            + "L'acte II commence quand il est bâti."));

        var buttons = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        buttons.AddThemeConstantOverride("separation", 12);
        column.AddChild(buttons);
        var build = new Button { Text = "Choisir où bâtir l'Athanor", CustomMinimumSize = new Vector2(240, 44) };
        build.Pressed += () =>
        {
            BuildRequested?.Invoke();
            Close();
        };
        buttons.AddChild(build);
        var later = new Button { Text = "Plus tard", CustomMinimumSize = new Vector2(140, 44) };
        later.Pressed += Close;
        buttons.AddChild(later);
    }
}

/// <summary>
/// Le choix du Grand Œuvre (maquette 3 du 30 novembre 2026) : « Que bâtirons-nous ? », une carte par voix avec ce qui
/// l'appelle, son ombre et les classes qui le rejettent. « Plus tard » laisse le choix ouvert (Recherche → L'Athanor).
/// </summary>
public partial class GreatWorkChoiceScreen : ActScreen
{
    public GreatWorkChoiceScreen() { }

    public GreatWorkChoiceScreen(GameView view, PlayerDesk desk, Action<string> message)
    {
        var center = new CenterContainer { AnchorRight = 1, AnchorBottom = 1 };
        AddChild(center);
        var column = new VBoxContainer { CustomMinimumSize = new Vector2(1100, 0) };
        column.AddThemeConstantOverride("separation", 18);
        center.AddChild(column);

        column.AddChild(Centered($"Fin de l'œuvre au blanc · An {view.ExileYearOf(view.Today)} de l'exil"));
        column.AddChild(Big("Que bâtirons-nous ?", 40));
        column.AddChild(Centered("Trois voix se sont fait entendre. Suivrez-vous votre passé, votre pensée ou votre peuple ?"));

        var cards = new HBoxContainer();
        cards.AddThemeConstantOverride("separation", 16);
        column.AddChild(cards);
        foreach (var proposal in view.Acts().Proposals)
            cards.AddChild(Card(proposal, () =>
            {
                message(desk.ChooseGreatWork(proposal.WorkId));
                Close();
            }));

        column.AddChild(Centered($"Les classes qui rejettent l'Œuvre choisi perdent {Demos.Domain.Economy.Balance.Current.GreatWorkRejectionLoss:0.0#} d'adhésion. "
            + "On pourra y renoncer plus tard, à un prix lourd."));
        var later = new Button { Text = "Plus tard", SizeFlagsHorizontal = SizeFlags.ShrinkCenter, CustomMinimumSize = new Vector2(140, 40) };
        later.Pressed += Close;
        column.AddChild(later);
    }

    private static string VoiceName(Voice voice) => voice switch
    {
        Voice.History => "la voix de l'histoire",
        Voice.Thought => "la voix de la pensée",
        _ => "la voix du peuple",
    };

    private static Control Card(ProposalView proposal, Action chosen)
    {
        var panel = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, CustomMinimumSize = new Vector2(0, 380) };
        var margin = UiTheme.Margin(18);
        panel.AddChild(margin);
        var box = new VBoxContainer();
        box.AddThemeConstantOverride("separation", 10);
        margin.AddChild(box);

        var voices = string.Join(" et ", proposal.Voices.Select(VoiceName));
        var heading = UiTheme.Section(char.ToUpperInvariant(voices[0]) + voices[1..]);
        heading.AddThemeColorOverride("font_color", UiTheme.Accent);
        box.AddChild(heading);
        var title = new Label { Text = proposal.Name, AutowrapMode = TextServer.AutowrapMode.WordSmart };
        title.AddThemeFontSizeOverride("font_size", 24);
        box.AddChild(title);
        box.AddChild(AthanorPage.Wrapped(proposal.Reason));
        box.AddChild(Muted($"Son ombre : {proposal.Shadow}"));
        box.AddChild(new HSeparator());
        box.AddChild(new Label { Text = proposal.ExcludedBy.Count > 0 ? $"Rejeté par (pôle {string.Join(", ", proposal.ExcludedBy)})" : "Rejeté par" });
        if (proposal.Rejecters.Count == 0)
        {
            var nobody = new Label { Text = "Personne" };
            nobody.AddThemeColorOverride("font_color", new Color("#2e9e4f"));
            box.AddChild(nobody);
        }
        foreach (var (name, population) in proposal.Rejecters)
        {
            var row = new HBoxContainer();
            row.AddChild(new Label { Text = name, SizeFlagsHorizontal = SizeFlags.ExpandFill });
            var cost = new Label { Text = $"{population:N0} hab. · −{Demos.Domain.Economy.Balance.Current.GreatWorkRejectionLoss:0.0#}" };
            cost.AddThemeColorOverride("font_color", UiTheme.Danger);
            row.AddChild(cost);
            box.AddChild(row);
        }

        box.AddChild(new Control { SizeFlagsVertical = SizeFlags.ExpandFill });
        var choose = new Button { Text = $"Choisir {char.ToLowerInvariant(proposal.Name[0])}{proposal.Name[1..]}", CustomMinimumSize = new Vector2(0, 44) };
        choose.Pressed += chosen;
        box.AddChild(choose);
        return panel;
    }

    private static Label Muted(string text)
    {
        var label = AthanorPage.Wrapped(text);
        label.AddThemeColorOverride("font_color", UiTheme.Muted);
        return label;
    }
}

/// <summary>
/// L'épilogue (maquette 5 du 30 novembre 2026) : sur le papier du serment, les morceaux composés, puis « Continuer à
/// jouer » ou « Terminer la partie ».
/// </summary>
public partial class EpilogueScreen : ActScreen
{
    /// <summary>Le joueur termine la partie.</summary>
    public event Action? Ended;

    public EpilogueScreen() { }

    public EpilogueScreen(GameView view)
    {
        var center = new CenterContainer { AnchorRight = 1, AnchorBottom = 1 };
        AddChild(center);
        var paper = SignedText.PaperPanel(760);
        center.AddChild(paper);
        var column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", 16);
        paper.AddChild(column);

        var acts = view.Acts();
        var title = new Label { Text = $"{acts.Work?.Name ?? "Le Grand Œuvre"} · An {view.ExileYearOf(view.Today)} de l'exil".ToUpperInvariant(), HorizontalAlignment = HorizontalAlignment.Center };
        title.AddThemeColorOverride("font_color", new Color("#7a6a4f"));
        column.AddChild(title);
        foreach (var (part, text) in view.Epilogue() ?? [])
        {
            var label = new Label { Text = text, AutowrapMode = TextServer.AutowrapMode.WordSmart, CustomMinimumSize = new Vector2(680, 0) };
            label.AddThemeColorOverride("font_color", part == "Traces" ? new Color("#7a6a4f") : SignedText.InkColor);
            label.AddThemeFontSizeOverride("font_size", part == "Traces" ? UiTheme.FontSize : UiTheme.FontSize + 4);
            column.AddChild(label);
        }

        var buttons = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        buttons.AddThemeConstantOverride("separation", 12);
        column.AddChild(buttons);
        var keep = new Button { Text = "Continuer à jouer", CustomMinimumSize = new Vector2(180, 44) };
        keep.Pressed += Close;
        buttons.AddChild(keep);
        var end = new Button { Text = "Terminer la partie", CustomMinimumSize = new Vector2(180, 44) };
        end.Pressed += () =>
        {
            Ended?.Invoke();
            Close();
        };
        buttons.AddChild(end);
    }
}
