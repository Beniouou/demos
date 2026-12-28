using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Demos.Game;

/// <summary>
/// Les logos d'alerte posés sur l'onglet « Alertes » du coin de la carte (décidé le 16 décembre 2026, Socle, « Lecture de
/// la nation » ; onglet décidé le 17 décembre 2026, il remplace les pastilles et leurs bulles) : un petit logo par sorte
/// d'alerte, suivi du nombre de cas en rouge. Le détail de chaque cas est dans l'onglet (<see cref="TrackerPanel"/>). Les
/// alertes disent ce qui se passe, jamais quoi faire.
/// </summary>
public partial class AlertBadges : HBoxContainer
{
    /// <summary>Taille d'un logo sur l'onglet, en pixels.</summary>
    public const int IconSize = 18;

    private readonly Dictionary<AlertKind, (Control Icon, Label Count)> _badges = [];

    public AlertBadges()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        AddThemeConstantOverride("separation", 4);
    }

    /// <summary>Montre un logo et un nombre par sorte d'alerte, dans l'ordre des sortes.</summary>
    public void Show(IReadOnlyDictionary<AlertKind, List<NationAlert>> alerts)
    {
        foreach (var kind in System.Enum.GetValues<AlertKind>())
        {
            var cases = alerts.GetValueOrDefault(kind);
            if (cases is null || cases.Count == 0)
            {
                if (_badges.Remove(kind, out var gone))
                {
                    gone.Icon.QueueFree();
                    gone.Count.QueueFree();
                }
                continue;
            }
            if (!_badges.TryGetValue(kind, out var badge))
            {
                badge = (Icon(kind, cases, IconSize), Count());
                _badges[kind] = badge;
                AddChild(badge.Icon);
                AddChild(badge.Count);
            }
            else if (kind == AlertKind.PoleDebt && badge.Icon is TextureRect rect)
                rect.Texture = PoleIcon(cases, IconSize);
            MoveChild(badge.Icon, -1);
            MoveChild(badge.Count, -1);
            badge.Count.Text = $"{cases.Count}";
        }
    }

    /// <summary>
    /// Le logo d'une sorte d'alerte : pain, ouvrier (chômage), habitants (besoin en creux), trésor, logistique, insigne du pôle le plus endetté, « § » pour la jauge de La
    /// Promesse (faute d'icône).
    /// </summary>
    public static Control Icon(AlertKind kind, IReadOnlyList<NationAlert> cases, int size)
    {
        var texture = kind switch
        {
            AlertKind.Hunger => IconRegistry.GetProductIcon("pain", size),
            AlertKind.Unemployment => IconRegistry.GetRankIcon(Demos.Domain.Population.Rank.Workers, size),
            AlertKind.NeedDip => IconRegistry.GetMenuIcon("Population", size),
            AlertKind.EmptyTreasury or AlertKind.EmptyFund => IconRegistry.GetTreasuryIcon(size),
            AlertKind.BlockedLine => IconRegistry.GetCategoryIcon("Logistique", size),
            AlertKind.WornLand => IconRegistry.GetCategoryIcon("Extraction", size),
            AlertKind.PoleDebt => PoleIcon(cases, size),
            _ => null,
        };
        if (texture is null)
        {
            var glyph = new Label
            {
                Text = kind == AlertKind.PromiseGauge ? StatusText.PromiseGlyph : "!",
                MouseFilter = MouseFilterEnum.Ignore,
                VerticalAlignment = VerticalAlignment.Center,
            };
            glyph.AddThemeFontSizeOverride("font_size", size);
            glyph.AddThemeColorOverride("font_color", UiTheme.Text);
            return glyph;
        }
        return new TextureRect
        {
            Texture = texture,
            StretchMode = TextureRect.StretchModeEnum.KeepCentered,
            CustomMinimumSize = new Vector2(size, size),
            MouseFilter = MouseFilterEnum.Ignore,
        };
    }

    private static Label Count()
    {
        var count = new Label { MouseFilter = MouseFilterEnum.Ignore, VerticalAlignment = VerticalAlignment.Center };
        count.AddThemeFontSizeOverride("font_size", UiTheme.FontSize - 2);
        count.AddThemeColorOverride("font_color", UiTheme.Danger);
        return count;
    }

    /// <summary>L'insigne du pôle le plus endetté.</summary>
    private static Texture2D? PoleIcon(IReadOnlyList<NationAlert> cases, int size) =>
        cases.FirstOrDefault(a => a.Pole is not null)?.Pole is { } pole ? IconRegistry.GetPoleIcon(pole, size) : null;
}
