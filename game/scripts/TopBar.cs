using System.Collections.Generic;
using System.Linq;
using Demos.Application;
using Godot;
using Orientation = Demos.Domain.Politics.Orientation;

namespace Demos.Game;

/// <summary>
/// Barre du haut, toujours visible : date et saison, pause et vitesses, trésor de l'État, caisse de la commune choisie et
/// bouton « Ressources » (ses stocks par propriétaire, au clic ; décidé le 8 décembre 2026), légitimité des six pôles.
/// </summary>
public partial class TopBar : PanelContainer
{
    public event System.Action? PauseToggled;
    public event System.Action<int>? SpeedChosen;

    private Button _pause = null!;
    private readonly List<Button> _speeds = [];
    private Label _date = null!;
    private Label _season = null!;
    private Label _treasury = null!;
    private Label _communeName = null!;
    private Label _communeFund = null!;
    private Button _resourcesButton = null!;
    private ResourcesPopup? _resources;
    private CommuneFocus? _focus;
    private readonly Dictionary<Orientation, Label> _legitimacy = [];

    /// <summary>Branche la caisse et le volet des ressources sur la commune choisie (celle du menu Communes).</summary>
    public void AttachResources(GameView view, CommuneFocus focus)
    {
        _focus = focus;
        _resources = new ResourcesPopup(view, focus);
        AddChild(_resources);
        _resourcesButton.Disabled = false;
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

        var treasuryIcon = IconRegistry.GetResourceIcon("tresor", 18);
        if (treasuryIcon != null)
        {
            row.AddChild(new TextureRect
            {
                Texture = treasuryIcon,
                CustomMinimumSize = new Vector2(treasuryIcon.GetWidth(), treasuryIcon.GetHeight()),
                SizeFlagsVertical = SizeFlags.ShrinkCenter,
                MouseFilter = MouseFilterEnum.Ignore,
            });
        }
        row.AddChild(UiTheme.Caption("Trésor"));
        _treasury = UiTheme.Title("");
        row.AddChild(_treasury);

        // La caisse de la commune choisie, à côté du trésor, et le volet des stocks, déroulé au clic seulement (décidé le
        // 8 décembre 2026).
        row.AddChild(new VSeparator());
        _communeName = UiTheme.Caption("Caisse");
        row.AddChild(_communeName);
        _communeFund = UiTheme.Title("");
        row.AddChild(_communeFund);
        _resourcesButton = new Button
        {
            Text = "Ressources ▾",
            FocusMode = FocusModeEnum.None,
            TooltipText = "Les stocks de la commune choisie : État, commune, privé et SCOP",
            Disabled = true,
        };
        _resourcesButton.Pressed += ToggleResources;
        row.AddChild(_resourcesButton);

        // La légitimité des six pôles, compacte (16 décembre 2026) : ni le mot « Légitimité » ni le code du pôle, que la bulle
        // de chaque pastille donne (l'insigne dit le pôle), et des pastilles serrées, pour que la barre tienne en 1600 px avec
        // le bouton du journal.
        row.AddChild(new VSeparator());
        var poles = new HBoxContainer { TooltipText = "Légitimité des six pôles", MouseFilter = MouseFilterEnum.Pass };
        poles.AddThemeConstantOverride("separation", 6);
        row.AddChild(poles);
        foreach (var pole in Orientation.All)
            poles.AddChild(LegitimacyChip(pole));
    }

    /// <summary>Le bouton du journal (16 décembre 2026), juste après la date et la saison.</summary>
    public void AddJournalButton(Button button)
    {
        var row = _season.GetParent();
        row.AddChild(button);
        row.MoveChild(button, _season.GetIndex() + 1);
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
            _communeFund.Text = $"{fund:N0}";
            _communeFund.AddThemeColorOverride("font_color", fund < 0 ? UiTheme.Danger : UiTheme.Text);
        }

        for (var index = 0; index < _speeds.Count; index++)
            _speeds[index].SetPressedNoSignal(index == speedIndex);

        foreach (var (pole, label) in _legitimacy)
            label.Text = $"{view.LegitimacyOf(pole):F0}";
    }

    /// <summary>Une pastille avec l'insigne du pôle et sa légitimité ; le code et le nom du pôle s'affichent au survol.</summary>
    private Control LegitimacyChip(Orientation pole)
    {
        var chip = new HBoxContainer { TooltipText = $"Légitimité {pole.Code} ({WorldText.PoleName(pole)})", MouseFilter = MouseFilterEnum.Pass };
        chip.AddThemeConstantOverride("separation", 3);
        var poleIcon = IconRegistry.GetPoleIcon(pole, 16);
        if (poleIcon != null)
        {
            chip.AddChild(new TextureRect
            {
                Texture = poleIcon,
                CustomMinimumSize = new Vector2(poleIcon.GetWidth(), poleIcon.GetHeight()),
                SizeFlagsVertical = SizeFlags.ShrinkCenter,
                MouseFilter = MouseFilterEnum.Ignore,
            });
        }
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
        return chip;
    }
}
