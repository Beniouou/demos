using System.Collections.Generic;
using System.Linq;
using Demos.Application;
using Demos.Domain.Population;
using Godot;
using Orientation = Demos.Domain.Politics.Orientation;

namespace Demos.Game;

/// <summary>
/// Barre du haut, toujours visible : date et saison, pause et vitesses, trésor de l'État, caisse de la commune choisie et
/// bouton « Ressources » (ses stocks par propriétaire, au clic ; décidé le 8 décembre 2026), habitants, légitimité des six
/// pôles. Chaque chiffre a sa flèche de tendance sur 30 jours, le chiffre de l'écart au survol, et le trésor le détail de
/// ses entrées et sorties (décidé le 16 décembre 2026, Socle, « Lecture de la nation »).
/// </summary>
public partial class TopBar : PanelContainer
{
    public event System.Action? PauseToggled;
    public event System.Action<int>? SpeedChosen;

    private Button _pause = null!;
    private readonly List<Button> _speeds = [];
    private Label _date = null!;
    private Label _season = null!;
    private Control _treasuryBox = null!;
    private Label _treasury = null!;
    private Label _treasuryTrend = null!;
    private Control _fundBox = null!;
    private Label _communeName = null!;
    private Label _communeFund = null!;
    private Label _fundTrend = null!;
    private Button _resourcesButton = null!;
    private Control _residentsBox = null!;
    private Label _residents = null!;
    private Label _residentsTrend = null!;
    private Control _unemploymentBox = null!;
    private Label _unemployment = null!;
    private Label _unemploymentTrend = null!;
    private ResourcesPopup? _resources;
    private CommuneFocus? _focus;
    private readonly Dictionary<Orientation, Label> _legitimacy = [];
    private readonly Dictionary<Orientation, Label> _legitimacyTrend = [];
    private readonly Dictionary<Orientation, Control> _legitimacyChip = [];

    /// <summary>Le jour et la commune des tendances affichées : elles ne se recalculent que quand l'un d'eux change.</summary>
    private (System.DateOnly Day, string? Commune, int Records) _trendKey;

    /// <summary>Le relevé des chiffres de la barre sur 30 jours, pour leurs tendances (pris par <see cref="Main"/> chaque jour joué).</summary>
    public TrendHistory Trends { get; } = new();

    /// <summary>Branche la caisse et le volet des ressources sur la commune choisie (celle du menu Communes).</summary>
    public void AttachResources(GameView view, CommuneFocus focus)
    {
        _focus = focus;
        _resources = new ResourcesPopup(view, focus);
        AddChild(_resources);
        _resourcesButton.Disabled = false;
        // Le premier relevé des tendances : celui du début de la partie.
        Trends.Record(view);
    }

    /// <summary>Ouvre le volet sous le bouton, ou le ferme s'il est ouvert.</summary>
    private void ToggleResources()
    {
        if (_resources is null)
            return;
        if (_resources.Visible)
        {
            _resources.Hide();
            return;
        }
        var origin = _resourcesButton.GetScreenPosition() + new Vector2(0, _resourcesButton.Size.Y + 4);
        _resources.Popup(new Rect2I((Vector2I)origin, _resources.Size));
    }

    public void Init(IReadOnlyList<string> speedLabels)
    {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 8);
        AddChild(row);

        _pause = new Button { FocusMode = FocusModeEnum.None, CustomMinimumSize = new Vector2(110, 0), TooltipText = "Espace" };
        _pause.Pressed += () => PauseToggled?.Invoke();
        row.AddChild(_pause);

        // Les boutons de vitesse forment un groupe : un seul enfoncé à la fois.
        var group = new ButtonGroup();
        for (var index = 0; index < speedLabels.Count; index++)
        {
            var speed = index;
            var button = new Button
            {
                Text = speedLabels[index],
                ToggleMode = true,
                ButtonGroup = group,
                FocusMode = FocusModeEnum.None,
                TooltipText = $"Touche {index + 1}",
            };
            button.Pressed += () => SpeedChosen?.Invoke(speed);
            _speeds.Add(button);
            row.AddChild(button);
        }

        row.AddChild(new VSeparator());
        _date = UiTheme.Title("");
        row.AddChild(_date);
        _season = UiTheme.Caption("");
        row.AddChild(_season);

        row.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill });

        // Le trésor : pour tenir en 1600 px avec les flèches, le mot « Trésor » ne s'écrit que sans icône (il est dans la bulle).
        _treasuryBox = Group(row);
        var treasuryIcon = IconRegistry.GetResourceIcon("tresor", 18);
        _treasuryBox.AddChild(treasuryIcon != null ? Icon(treasuryIcon) : UiTheme.Caption("Trésor"));
        _treasury = UiTheme.Title("");
        _treasuryBox.AddChild(_treasury);
        _treasuryTrend = UiTheme.TrendArrow();
        _treasuryBox.AddChild(_treasuryTrend);

        // La caisse de la commune choisie, à côté du trésor, et le volet des stocks, déroulé au clic seulement (décidé le
        // 8 décembre 2026).
        row.AddChild(new VSeparator());
        _fundBox = Group(row);
        // Le nom de la commune se coupe en « … » quand la place manque (largeur donnée par FitCommuneName) : un nom long ou
        // de grands chiffres ne poussent plus l'écran au-delà de la fenêtre (17 décembre 2026 : à 1 611 px, le coin du suivi
        // sortait de l'écran). Le nom entier est dans la bulle de la caisse.
        _communeName = UiTheme.Caption("Caisse");
        _communeName.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
        _fundBox.AddChild(_communeName);
        _communeFund = UiTheme.Title("");
        _fundBox.AddChild(_communeFund);
        _fundTrend = UiTheme.TrendArrow();
        _fundBox.AddChild(_fundTrend);
        _resourcesButton = new Button
        {
            Text = "Ressources ▾",
            FocusMode = FocusModeEnum.None,
            TooltipText = "Les stocks de la commune choisie : État, commune, privé et SCOP" + GlossaryText.Tooltip("ressources"),
            Disabled = true,
        };
        _resourcesButton.Pressed += ToggleResources;
        row.AddChild(_resourcesButton);

        // Les habitants de la nation (16 décembre 2026), pour leur tendance.
        row.AddChild(new VSeparator());
        _residentsBox = Group(row);
        var residentsIcon = IconRegistry.GetMenuIcon("Population", 18);
        _residentsBox.AddChild(residentsIcon != null ? Icon(residentsIcon) : UiTheme.Caption("Habitants"));
        _residents = new Label { MouseFilter = MouseFilterEnum.Ignore };
        _residentsBox.AddChild(_residents);
        _residentsTrend = UiTheme.TrendArrow();
        _residentsBox.AddChild(_residentsTrend);

        // Le taux de chômage de la nation, après les habitants, avec sa tendance (22 décembre 2026, Socle, « Données affichées,
        // Société »).
        _unemploymentBox = Group(row);
        _unemploymentBox.AddChild(UiTheme.Caption("Chômage"));
        _unemployment = new Label { MouseFilter = MouseFilterEnum.Ignore };
        _unemploymentBox.AddChild(_unemployment);
        _unemploymentTrend = UiTheme.TrendArrow();
        _unemploymentBox.AddChild(_unemploymentTrend);

        // La légitimité des six pôles, compacte (16 décembre 2026) : ni le mot « Légitimité » ni le code du pôle, que la bulle
        // de chaque pastille donne (l'insigne dit le pôle), et des pastilles serrées, pour que la barre tienne en 1600 px avec
        // les flèches (le bouton du journal est passé dans la colonne de gauche le 17 décembre 2026).
        row.AddChild(new VSeparator());
        var poles = new HBoxContainer { TooltipText = "Légitimité des six pôles", MouseFilter = MouseFilterEnum.Pass };
        poles.AddThemeConstantOverride("separation", 6);
        row.AddChild(poles);
        foreach (var pole in Orientation.All)
            poles.AddChild(LegitimacyChip(pole));
    }

    public void Refresh(GameView view, bool paused, int speedIndex)
    {
        _pause.Text = paused ? "Reprendre" : "Pause";
        _date.Text = $"{view.Today:dd/MM/yyyy}";
        _season.Text = WorldText.SeasonName(view.Season);
        _treasury.Text = $"{view.TreasuryBalance:N0}";
        _treasury.AddThemeColorOverride("font_color", view.TreasuryBalance < 0 ? UiTheme.Danger : UiTheme.Text);

        var communes = view.CommuneNames();
        var commune = communes.FirstOrDefault(c => c.Id == _focus?.Id);
        if (commune.Id is null && communes.Count > 0)
            commune = communes[0];
        if (commune.Id is { } communeId)
        {
            var fund = view.CommuneFundOf(communeId);
            _communeName.Text = $"Caisse de {commune.Name}";
            FitCommuneName();
            _communeFund.Text = $"{fund:N0}";
            _communeFund.AddThemeColorOverride("font_color", fund < 0 ? UiTheme.Danger : UiTheme.Text);
        }
        _residents.Text = $"{view.TotalResidents:N0}";
        var unemployment = view.UnemploymentRate();
        _unemployment.Text = RateText.Percent(unemployment);
        _unemployment.AddThemeColorOverride("font_color", unemployment > ClassTransitions.UnemploymentThreshold ? UiTheme.Danger : UiTheme.Text);

        for (var index = 0; index < _speeds.Count; index++)
            _speeds[index].SetPressedNoSignal(index == speedIndex);

        foreach (var (pole, label) in _legitimacy)
            label.Text = LegitimacyText.Amount(view.LegitimacyOf(pole));

        // Les tendances et les bulles changent au plus une fois par jour (ou quand on choisit une autre commune), et à
        // chaque action qui touche au trésor en pause : le relevé du trésor compte ses mouvements.
        var flows = view.TreasuryFlows();
        var key = (view.Today, commune.Id, flows.Flows.Count + (int)flows.Out + (int)flows.In);
        if (key != _trendKey)
        {
            _trendKey = key;
            RefreshTrends(view, commune.Id, commune.Name, flows);
        }
    }

    /// <summary>Les flèches et les bulles : l'écart de chaque chiffre avec le plus ancien relevé des 30 derniers jours.</summary>
    private void RefreshTrends(GameView view, string? communeId, string? communeName, TreasuryFlowsView flows)
    {
        var days = Trends.SpanDays(view.Today);

        var treasury = view.TreasuryBalance;
        var treasuryChange = Trends.TreasuryChange(treasury);
        UiTheme.ShowTrend(_treasuryTrend, Direction(treasuryChange, treasury));
        _treasuryBox.TooltipText = TrendText.Treasury(treasury, treasuryChange, days, flows) + GlossaryText.Tooltip("tresor");

        if (communeId is not null)
        {
            var fund = view.CommuneFundOf(communeId);
            var fundChange = Trends.CommuneFundChange(communeId, fund);
            UiTheme.ShowTrend(_fundTrend, Direction(fundChange, fund));
            _fundBox.TooltipText = TrendText.CommuneFund(communeName ?? communeId, fund, fundChange, days) + GlossaryText.Tooltip("caisse");
        }

        var residents = view.TotalResidents;
        var residentsChange = Trends.ResidentsChange(residents);
        UiTheme.ShowTrend(_residentsTrend, Direction(residentsChange, residents));
        _residentsBox.TooltipText = TrendText.Residents(residents, residentsChange, days);

        var unemployment = view.UnemploymentRate();
        var unemploymentChange = Trends.UnemploymentChange(unemployment);
        UiTheme.ShowTrend(_unemploymentTrend, unemploymentChange is { } shift ? TrendText.RateDirectionOf(shift) : null, upIsBad: true);
        _unemploymentBox.TooltipText = TrendText.Unemployment(unemployment, unemploymentChange, days, ClassTransitions.UnemploymentThreshold)
            + GlossaryText.Tooltip("chomage");

        foreach (var pole in Orientation.All)
        {
            var stock = view.LegitimacyOf(pole);
            var change = Trends.LegitimacyChange(pole, stock);
            UiTheme.ShowTrend(_legitimacyTrend[pole], Direction(change, stock));
            _legitimacyChip[pole].TooltipText = TrendText.Legitimacy(pole.Code, WorldText.PoleName(pole), stock, change, days) + GlossaryText.Tooltip("legitimite");
        }
    }

    private static TrendText.Direction? Direction(double? change, double now) =>
        change is { } value ? TrendText.DirectionOf(value, now) : null;

    /// <summary>
    /// La largeur du nom de la caisse : tout le texte si la barre tient dans la fenêtre, sinon ce qui reste (40 px au moins).
    /// </summary>
    private void FitCommuneName()
    {
        var natural = _communeName.GetThemeFont("font")
            .GetStringSize(_communeName.Text, HorizontalAlignment.Left, -1, _communeName.GetThemeFontSize("font_size")).X;
        var row = (Control)_fundBox.GetParent();
        var others = row.GetCombinedMinimumSize().X - _communeName.GetCombinedMinimumSize().X
            + GetThemeStylebox("panel").GetMinimumSize().X;
        var width = Mathf.Ceil(Mathf.Clamp(GetViewportRect().Size.X - others, 40, natural));
        if (!Mathf.IsEqualApprox(width, _communeName.CustomMinimumSize.X))
            _communeName.CustomMinimumSize = new Vector2(width, 0);
    }

    /// <summary>Un groupe serré (icône, chiffre, flèche) qui porte une bulle.</summary>
    private static Control Group(HBoxContainer row)
    {
        var box = new HBoxContainer { MouseFilter = MouseFilterEnum.Pass };
        box.AddThemeConstantOverride("separation", 3);
        row.AddChild(box);
        return box;
    }

    private static TextureRect Icon(Texture2D texture) => new()
    {
        Texture = texture,
        CustomMinimumSize = new Vector2(texture.GetWidth(), texture.GetHeight()),
        SizeFlagsVertical = SizeFlags.ShrinkCenter,
        MouseFilter = MouseFilterEnum.Ignore,
    };

    /// <summary>Une pastille avec l'insigne du pôle, sa légitimité et sa flèche ; le code, le nom et l'écart s'affichent au survol.</summary>
    private Control LegitimacyChip(Orientation pole)
    {
        var chip = new HBoxContainer { TooltipText = $"Légitimité {pole.Code} ({WorldText.PoleName(pole)})", MouseFilter = MouseFilterEnum.Pass };
        chip.AddThemeConstantOverride("separation", 2);
        var poleIcon = IconRegistry.GetPoleIcon(pole, 16);
        if (poleIcon != null)
            chip.AddChild(Icon(poleIcon));
        else
        {
            chip.AddChild(new ColorRect
            {
                Color = UiTheme.PoleColor(pole),
                CustomMinimumSize = new Vector2(10, 10),
                SizeFlagsVertical = SizeFlags.ShrinkCenter,
                MouseFilter = MouseFilterEnum.Ignore,
            });
        }
        var label = new Label { MouseFilter = MouseFilterEnum.Ignore };
        chip.AddChild(label);
        _legitimacy[pole] = label;
        var arrow = UiTheme.TrendArrow();
        chip.AddChild(arrow);
        _legitimacyTrend[pole] = arrow;
        _legitimacyChip[pole] = chip;
        return chip;
    }
}
