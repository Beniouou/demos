using System.Collections.Generic;
using System.Linq;
using Demos.Application;
using Godot;
using Orientation = Demos.Domain.Politics.Orientation;

namespace Demos.Game;

/// <summary>
/// Barre du haut, toujours visible : date et saison, pause et vitesses, le lieu choisi (décidé le 26 décembre 2026 : toute la
/// nation ou une commune, <see cref="BarPlace"/>) et ce qui parle de lui — son argent (trésor de l'État ou caisse de la commune),
/// ses habitants, un indicateur au choix (<see cref="BarIndicator"/>) et ses ressources —, puis la légitimité des six pôles.
/// Chaque chiffre a sa flèche de tendance sur 30 jours, l'écart au survol, et un clic ouvre sa page.
/// </summary>
public partial class TopBar : PanelContainer
{
    public event System.Action? PauseToggled;
    public event System.Action<int>? SpeedChosen;

    // Largeurs fixes (proposition) : la barre ne bouge pas quand on change de lieu ou d'indicateur.
    private const float MoneyWidth = 104;
    private const float ResidentsWidth = 86;
    private const float IndicatorWidth = 104;
    private const float PlaceNameWidth = 170;
    private const float PlaceNameMinWidth = 60;
    // La légitimité s'abrège avant que le nom du lieu descende sous cette largeur (« Toute la nation » s'y lit en entier ; proposition).
    private const float PlaceNameReadableWidth = 124;
    private const ulong RefreshEveryMs = 250;

    private Button _pause = null!;
    private readonly List<Button> _speeds = [];
    private Label _date = null!;
    private Label _season = null!;
    private HBoxContainer _row = null!;
    private Button _nation = null!;
    private Button _previous = null!;
    private Button _next = null!;
    private Button _placeName = null!;
    private Button _placeOpen = null!;
    private Control _placeBox = null!;
    private BarFigure _money = null!;
    private BarFigure _residents = null!;
    private BarFigure _indicatorFigure = null!;
    private Button _resourcesButton = null!;
    private ResourcesPopup? _resources;
    private PlacePopup? _places;
    private IndicatorPopup? _indicators;
    private GameView? _view;
    private MainMenu? _menu;
    private BarPlace? _place;
    private BarIndicator _indicator = BarIndicator.Unemployment;
    private readonly Dictionary<Orientation, Label> _legitimacy = [];
    private readonly Dictionary<Orientation, Label> _legitimacyTrend = [];
    private readonly Dictionary<Orientation, Control> _legitimacyChip = [];

    /// <summary>Ce que montre la partie du lieu : elle se refait quand il change, chaque jour, et quatre fois par seconde.</summary>
    private (System.DateOnly Day, string? Commune, BarIndicator Indicator)? _shown;
    private ulong _shownAt;

    /// <summary>Le relevé des chiffres de la barre sur 30 jours, pour leurs tendances (pris par <see cref="Main"/> chaque jour joué).</summary>
    public TrendHistory Trends { get; } = new();

    /// <summary>Branche la barre sur la partie et sur les menus : la commune choisie est la leur, et les clics ouvrent leurs pages.</summary>
    public void Attach(GameView view, MainMenu menu)
    {
        _view = view;
        _menu = menu;
        _place = new BarPlace(menu.Focus);
        _resources = new ResourcesPopup(view, _place);
        _places = new PlacePopup(view, _place, () => _indicator);
        _indicators = new IndicatorPopup(view, _place, () => _indicator, chosen => _indicator = chosen);
        AddChild(_resources);
        AddChild(_places);
        AddChild(_indicators);
        // Le premier relevé des tendances : celui du début de la partie.
        Trends.Record(view);
    }

    /// <summary>Les chiffres d'un lieu (null : toute la nation).</summary>
    public static PlaceFigures FiguresOf(GameView view, string? communeId) =>
        PlaceFigures.Of(view.Communes().Where(c => communeId is null || c.Id == communeId).ToList());

    /// <summary>Montre un lieu et déroule un volet (essais, captures : « --lieu », « --volet lieux|indicateur|ressources »).</summary>
    public void ShowForTest(string? communeId, string? popup)
    {
        _place?.Show(communeId);
        switch (popup)
        {
            case "lieux": Toggle(_places, _placeBox); break;
            case "indicateur": Toggle(_indicators, _indicatorFigure); break;
            case "ressources": Toggle(_resources, _resourcesButton); break;
        }
    }

    /// <summary>Ouvre un volet sous son bouton, dans la fenêtre, ou le ferme s'il est ouvert.</summary>
    private void Toggle(PopupPanel? popup, Control anchor)
    {
        if (popup is null)
            return;
        if (popup.Visible)
        {
            popup.Hide();
            return;
        }
        popup.Popup();
        // Aligné sur son bouton, juste sous la barre.
        var bar = GetScreenPosition();
        var left = Mathf.Max(0, Mathf.Min(anchor.GetScreenPosition().X, bar.X + Size.X - popup.Size.X - 8));
        popup.Position = new Vector2I((int)left, (int)(bar.Y + Size.Y + 2));
    }

    public void Init(IReadOnlyList<string> speedLabels)
    {
        _row = new HBoxContainer();
        _row.AddThemeConstantOverride("separation", 8);
        AddChild(_row);
        var row = _row;

        _pause = new Button { FocusMode = FocusModeEnum.None, CustomMinimumSize = new Vector2(110, 0), TooltipText = "Espace", SizeFlagsVertical = SizeFlags.ShrinkCenter };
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
                SizeFlagsVertical = SizeFlags.ShrinkCenter,
                TooltipText = $"Touche {index + 1}",
            };
            button.Pressed += () => SpeedChosen?.Invoke(speed);
            _speeds.Add(button);
            row.AddChild(button);
        }

        // La date, et la saison dessous (26 décembre 2026, pour gagner de la place).
        row.AddChild(new VSeparator());
        var calendar = new VBoxContainer { SizeFlagsVertical = SizeFlags.ShrinkCenter };
        calendar.AddThemeConstantOverride("separation", -3);
        row.AddChild(calendar);
        _date = new Label();
        _date.AddThemeFontSizeOverride("font_size", UiTheme.FontSize + 2);
        calendar.AddChild(_date);
        _season = UiTheme.Caption("");
        _season.AddThemeFontSizeOverride("font_size", UiTheme.SectionSize);
        calendar.AddChild(_season);

        row.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore });

        // Le lieu : un bouton pour la nation (et retour à la commune), puis ◀ nom ▾ ▶.
        _nation = new Button
        {
            ToggleMode = true,
            FocusMode = FocusModeEnum.None,
            SizeFlagsVertical = SizeFlags.ShrinkCenter,
            Icon = PlaceOption.Nation.Icon,
            Text = PlaceOption.Nation.Icon is null ? "Nation" : "",
        };
        _nation.Pressed += () => _place?.Toggle(_view!.CommuneNames());
        row.AddChild(_nation);

        var pill = new PanelContainer { SizeFlagsVertical = SizeFlags.ShrinkCenter };
        pill.AddThemeStyleboxOverride("panel", UiTheme.PlacePill());
        row.AddChild(pill);
        _placeBox = pill;
        var place = new HBoxContainer();
        place.AddThemeConstantOverride("separation", 0);
        pill.AddChild(place);
        _previous = Step("◀", "Lieu précédent", -1);
        place.AddChild(_previous);
        // Un nom trop long se coupe en « … » ; le nom entier est dans la bulle. La largeur suit la place qui reste (FitPlaceName).
        _placeName = BarFigure.Compact(new Button
        {
            ClipText = true,
            TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis,
            CustomMinimumSize = new Vector2(PlaceNameWidth, 30),
        }, 4);
        _placeName.Pressed += () => Toggle(_places, _placeBox);
        place.AddChild(_placeName);
        _placeOpen = BarFigure.Compact(new Button { Text = "▾", TooltipText = "Tous les lieux" }, 4);
        _placeOpen.Pressed += () => Toggle(_places, _placeBox);
        place.AddChild(_placeOpen);
        _next = Step("▶", "Lieu suivant", +1);
        place.AddChild(_next);

        // Ce qui parle du lieu : une seule case d'argent, les habitants, l'indicateur au choix et les ressources.
        _money = new BarFigure("Trésor", MoneyWidth);
        _money.Clicked += () => _menu?.OpenTab(MainMenu.EconomyMenu, "Budget");
        row.AddChild(_money);
        _residents = new BarFigure("Habitants", ResidentsWidth);
        _residents.Clicked += OpenResidents;
        row.AddChild(_residents);
        _indicatorFigure = new BarFigure("", IndicatorWidth, choice: true);
        _indicatorFigure.Clicked += () =>
        {
            var (column, descending) = PlaceFigures.ComparisonOf(_indicator);
            _menu?.ShowComparison(column, descending);
        };
        _indicatorFigure.NameClicked += () => Toggle(_indicators, _indicatorFigure);
        row.AddChild(_indicatorFigure);
        _resourcesButton = new Button
        {
            Text = "Ressources ▾",
            FocusMode = FocusModeEnum.None,
            SizeFlagsVertical = SizeFlags.ShrinkCenter,
            TooltipText = "Les stocks du lieu choisi : État, communes, privé et SCOP" + GlossaryText.Tooltip("ressources"),
        };
        _resourcesButton.Pressed += () => Toggle(_resources, _resourcesButton);
        row.AddChild(_resourcesButton);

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

    private Button Step(string text, string tooltip, int direction)
    {
        var button = BarFigure.Compact(new Button { Text = text, TooltipText = tooltip }, 6);
        button.Pressed += () => _place?.Step(_view!.CommuneNames(), direction);
        return button;
    }

    /// <summary>Les habitants du lieu : leur page pour une commune, leur évolution pour la nation.</summary>
    private void OpenResidents()
    {
        if (_view is null || _menu is null)
            return;
        if (_place?.CommuneId(_view.CommuneNames()) is { } communeId)
            _menu.ShowCommuneTab(communeId, "Habitants");
        else
            _menu.OpenTab(MainMenu.SocietyMenu, "Évolution");
    }

    public void Refresh(GameView view, bool paused, int speedIndex)
    {
        _pause.Text = paused ? "Reprendre" : "Pause";
        _date.Text = $"{view.Today:dd/MM/yyyy}";
        _season.Text = WorldText.SeasonName(view.Season);
        for (var index = 0; index < _speeds.Count; index++)
            _speeds[index].SetPressedNoSignal(index == speedIndex);
        FitLegitimacy(view);
        FitPlaceName();
        var communes = view.CommuneNames();
        var communeId = _place?.CommuneId(communes);
        // Le bouton de la nation suit le lieu même quand le clic n'a rien changé (aucune commune).
        _nation.SetPressedNoSignal(communeId is null);
        var key = (view.Today, communeId, _indicator);
        var now = Time.GetTicksMsec();
        if (key == _shown && now - _shownAt < RefreshEveryMs)
            return;
        var newDay = _shown?.Day != view.Today;
        _shown = key;
        _shownAt = now;
        RefreshPlace(view, communes, communeId);
        if (newDay)
            RefreshLegitimacyTrends(view);
    }

    private void RefreshPlace(GameView view, IReadOnlyList<(string Id, string Name)> communes, string? communeId)
    {
        var days = Trends.SpanDays(view.Today);
        var name = communeId is null ? PlaceOption.NationName : communes.First(c => c.Id == communeId).Name;
        _placeName.Text = name;
        _placeName.TooltipText = $"{name}\nClic : tous les lieux, avec leurs chiffres";
        _nation.TooltipText = communeId is null ? "Revenir à la commune choisie" : "Voir toute la nation";
        _nation.Disabled = _previous.Disabled = _next.Disabled = communes.Count == 0;

        // L'argent du lieu : le trésor de l'État pour la nation, la caisse pour une commune (décidé le 26 décembre 2026,
        // remplace les deux côte à côte du 8 décembre). Le trésor reste dans la bulle de la caisse et la liste des lieux.
        var treasury = view.TreasuryBalance;
        var treasuryChange = Trends.TreasuryChange(treasury);
        if (communeId is null)
        {
            _money.SetName("Trésor de l'État");
            _money.SetValue($"{treasury:N0}", treasury <= 0);
            _money.SetTrend(Direction(treasuryChange, treasury));
            _money.TooltipText = TrendText.Treasury(treasury, treasuryChange, days, view.TreasuryFlows()) + GlossaryText.Tooltip("tresor");
        }
        else
        {
            var fund = view.CommuneFundOf(communeId);
            var fundChange = Trends.CommuneFundChange(communeId, fund);
            _money.SetName("Caisse");
            _money.SetValue($"{fund:N0}", fund <= 0);
            _money.SetTrend(Direction(fundChange, fund));
            _money.TooltipText = TrendText.CommuneFund(name, fund, fundChange, days)
                + $"\nTrésor de l'État : {treasury:N0} ({TrendText.Over(treasuryChange, days)})" + GlossaryText.Tooltip("caisse");
        }

        var figures = FiguresOf(view, communeId);
        var place = communeId is null ? "toute la nation" : name;
        var residentsChange = Trends.ResidentsChange(communeId, figures.Residents);
        _residents.SetValue($"{figures.Residents:N0}", false);
        _residents.SetTrend(Direction(residentsChange, figures.Residents));
        _residents.TooltipText = TrendText.Residents(place, figures.Residents, residentsChange, days);

        var value = figures.Of(_indicator);
        var change = Trends.IndicatorChange(communeId, _indicator, value);
        _indicatorFigure.SetName($"{IndicatorText.Name(_indicator)} ▾", "Choisir l'indicateur montré ici");
        _indicatorFigure.SetValue(IndicatorText.Value(_indicator, value), figures.IsBad(_indicator));
        _indicatorFigure.SetTrend(IndicatorText.Direction(_indicator, change, value), _indicator switch
        {
            BarIndicator.Unemployment => true,
            BarIndicator.Storage => null,
            _ => false,
        });
        _indicatorFigure.TooltipText = IndicatorText.Tooltip(_indicator, place, value, change, days);
    }

    private void RefreshLegitimacyTrends(GameView view)
    {
        var days = Trends.SpanDays(view.Today);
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
    /// Écrit la légitimité des pôles aussi précisément que la place le permet, la même écriture pour les six ; le montant avec sa
    /// décimale reste dans la bulle. Mesuré sur la police, pour ne pas refaire la barre à chaque essai.
    /// </summary>
    private void FitLegitimacy(GameView view)
    {
        var label = _legitimacy.Values.First();
        var (font, size) = (label.GetThemeFont("font"), label.GetThemeFontSize("font_size"));
        var widths = Enumerable.Range(0, LegitimacyFit.Levels).Select(level => _legitimacy.Keys
            .Sum(pole => Mathf.Ceil(font.GetStringSize(LegitimacyFit.Text(view.LegitimacyOf(pole), level), fontSize: size).X))).ToList();
        var others = OthersWidth() - _legitimacy.Values.Sum(l => l.GetCombinedMinimumSize().X);
        var chosen = LegitimacyFit.Choose(widths, GetViewportRect().Size.X - others - PlaceNameReadableWidth);
        foreach (var (pole, text) in _legitimacy)
            text.Text = LegitimacyFit.Text(view.LegitimacyOf(pole), chosen);
    }

    /// <summary>Ce que la barre demande sans le nom du lieu.</summary>
    private float OthersWidth() =>
        _row.GetCombinedMinimumSize().X - _placeName.CustomMinimumSize.X + GetThemeStylebox("panel").GetMinimumSize().X;

    /// <summary>La largeur du nom du lieu : fixe si la barre tient dans la fenêtre, sinon ce qui reste.</summary>
    private void FitPlaceName()
    {
        var width = Mathf.Floor(Mathf.Clamp(GetViewportRect().Size.X - OthersWidth(), PlaceNameMinWidth, PlaceNameWidth));
        if (!Mathf.IsEqualApprox(width, _placeName.CustomMinimumSize.X))
            _placeName.CustomMinimumSize = new Vector2(width, _placeName.CustomMinimumSize.Y);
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
