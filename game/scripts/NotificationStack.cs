using System.Collections.Generic;
using Godot;

namespace Demos.Game;

/// <summary>
/// Les notifications (décidé le 16 décembre 2026) : les événements importants (liseré doré) et le résultat des actions
/// du joueur (liseré neutre) s'empilent quelques secondes en bas
/// à droite de la carte, au plus quatre (le plus ancien part le premier). Un clic ouvre le sujet de l'événement et ferme
/// la notification ; la souris dessus la retient. Sur une page en plein écran, seuls les événements importants se montrent
/// (décidé le 22 décembre 2026). Les événements restent dans le journal, pas les résultats d'action.
/// </summary>
public partial class NotificationStack : VBoxContainer
{
    /// <summary>Le temps réel d'une notification à l'écran, en secondes (le jeu peut être en pause : elle part quand même).</summary>
    private const double Lifetime = 7;
    private const int MaxVisible = 4;
    private const float CardWidth = 360;

    private readonly List<Card> _cards = [];
    private bool _importantOnly;

    /// <summary>Vrai sur une page en plein écran : les autres notifications vieillissent cachées et reviennent avec la carte.</summary>
    public bool ImportantOnly
    {
        get => _importantOnly;
        set
        {
            if (_importantOnly == value)
                return;
            _importantOnly = value;
            foreach (var card in _cards)
                card.Panel.Visible = IsShown(card.Entry);
        }
    }

    private bool IsShown(JournalEntry entry) => !_importantOnly || entry.Weight == EventWeight.Important;

    private sealed record Card(PanelContainer Panel, JournalEntry Entry)
    {
        public double Age { get; set; }
        public bool Hovered { get; set; }
    }

    public NotificationStack()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        Alignment = AlignmentMode.End;
        GrowHorizontal = GrowDirection.Begin;
        GrowVertical = GrowDirection.Begin;
        AddThemeConstantOverride("separation", 6);
    }

    /// <summary>Place la pile en bas à droite de son parent.</summary>
    public void PlaceBottomRight(float bottomMargin)
    {
        AnchorLeft = 1;
        AnchorRight = 1;
        AnchorTop = 1;
        AnchorBottom = 1;
        OffsetRight = -12;
        OffsetLeft = -12 - CardWidth;
        OffsetBottom = -bottomMargin;
        OffsetTop = -bottomMargin;
    }

    public void Show(JournalEntry entry)
    {
        var panel = new PanelContainer
        {
            CustomMinimumSize = new Vector2(CardWidth, 0),
            MouseFilter = MouseFilterEnum.Stop,
            Visible = IsShown(entry),
            MouseDefaultCursorShape = entry.Open is null ? CursorShape.Arrow : CursorShape.PointingHand,
            TooltipText = entry.Open is null ? "" : "Cliquer pour voir",
        };
        panel.AddThemeStyleboxOverride("panel", Style(entry.Weight));

        var column = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        column.AddThemeConstantOverride("separation", 2);
        panel.AddChild(column);
        var date = UiTheme.Caption(WorldText.DayLabel(entry.Date));
        date.MouseFilter = MouseFilterEnum.Ignore;
        column.AddChild(date);
        var text = new Label
        {
            Text = entry.Text,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            CustomMinimumSize = new Vector2(CardWidth - 24, 0),
            MouseFilter = MouseFilterEnum.Ignore,
        };
        text.AddThemeColorOverride("font_color", UiTheme.Text);
        column.AddChild(text);

        var card = new Card(panel, entry);
        panel.MouseEntered += () => card.Hovered = true;
        panel.MouseExited += () => card.Hovered = false;
        panel.GuiInput += input =>
        {
            if (input is not InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left })
                return;
            Remove(card);
            entry.Open?.Invoke();
        };

        AddChild(panel);
        _cards.Add(card);
        // Trop de notifications : d'abord la plus ancienne des cachées, pour ne pas chasser une importante, sinon la plus ancienne.
        while (_cards.Count > MaxVisible)
            Remove(_cards.Find(c => !IsShown(c.Entry)) ?? _cards[0]);
    }

    public override void _Process(double delta)
    {
        for (var index = _cards.Count - 1; index >= 0; index--)
        {
            var card = _cards[index];
            if (!card.Hovered)
                card.Age += delta;
            if (card.Age >= Lifetime)
                Remove(card);
            else
                // La dernière seconde, la notification s'efface.
                card.Panel.Modulate = new Color(1, 1, 1, (float)System.Math.Clamp(Lifetime - card.Age, 0, 1));
        }
    }

    private void Remove(Card card)
    {
        if (!_cards.Remove(card))
            return;
        card.Panel.QueueFree();
    }

    private static StyleBoxFlat Style(EventWeight weight)
    {
        var style = new StyleBoxFlat
        {
            BgColor = UiTheme.Raised,
            BorderColor = weight == EventWeight.Important ? UiTheme.Accent : UiTheme.Border,
            ContentMarginLeft = 12,
            ContentMarginRight = 12,
            ContentMarginTop = 8,
            ContentMarginBottom = 8,
            ShadowColor = new Color(0, 0, 0, 0.35f),
            ShadowSize = 6,
        };
        style.SetBorderWidthAll(1);
        style.BorderWidthLeft = 4;
        style.SetCornerRadiusAll(4);
        return style;
    }
}
