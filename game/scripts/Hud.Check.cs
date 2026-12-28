using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Demos.Game;

/// <summary>
/// Essais de l'écran de jeu (17 décembre 2026) : « --essai-suivi » montre une alerte de chaque sorte et une longue liste du
/// suivi (captures), « --verifier-coin » (avec une fenêtre, pas en --headless : par exemple avec --write-movie) relève, une seconde après le
/// départ, ce qui se recouvre sur la carte et l'écrit en
/// « ERROR » (le contrôle de démarrage sans ligne « error » l'attrape).
/// </summary>
public partial class Hud
{
    /// <summary>Vrai pour l'essai « --essai-suivi » : des alertes et des lignes d'exemple s'ajoutent aux vraies.</summary>
    public bool SampleStatus { get; set; }

    private (List<NationAlert> Alerts, List<TrackedItem> Items) WithSamples(
        IReadOnlyList<NationAlert> alerts, IReadOnlyList<TrackedItem> items)
    {
        var allAlerts = alerts.ToList();
        var allItems = items.ToList();
        if (!SampleStatus)
            return (allAlerts, allItems);
        var link = new StatusLink(StatusLinkKind.MenuTab, Menu: MainMenu.PoliticsMenu);
        foreach (var kind in System.Enum.GetValues<AlertKind>())
            allAlerts.Add(new NationAlert(kind, "essai-" + kind, $"Exemple : {StatusText.KindTitle(kind)}", "", link));
        for (var index = 1; index <= 14; index++)
            allItems.Add(new TrackedItem(TrackedSection.Construction, $"Chantier d'essai {index} : {index} j", "", link,
                index / 15.0));
        return (allAlerts, allItems);
    }

    /// <summary>Essai « --essai-notifications » : un événement important et un résultat d'action (captures, 22 décembre 2026).</summary>
    public void ShowSampleNotifications()
    {
        _notifications.Show(new JournalEntry(_view.Today, "Exemple : événement important", EventWeight.Important));
        _notifications.Show(new JournalEntry(_view.Today, "Exemple : résultat d'une action", EventWeight.Action));
    }

    /// <summary>Relève, après une seconde, ce qui sort de l'écran ou se recouvre sur la carte.</summary>
    public void CheckOverlaysLater() =>
        GetTree().CreateTimer(1.0).Timeout += () =>
        {
            if (DisplayServer.GetName() == "headless")
            {
                GD.Print("Coin de la carte : pas de fenêtre (--headless), rien à vérifier.");
                return;
            }
            var problems = OverlayProblems();
            foreach (var problem in problems)
                GD.PrintErr($"ERROR: coin de la carte : {problem}");
            if (problems.Count == 0)
                GD.Print("Coin de la carte : rien ne se recouvre.");
        };

    /// <summary>Ce qui recouvre le bandeau de la pose, ou s'il sort de la carte (essai « --verifier-emplacement »).</summary>
    public List<string> BannerProblems()
    {
        var problems = new List<string>();
        var banner = new Rect2(Map.GlobalPosition + Map.BannerRect.Position, Map.BannerRect.Size);
        if (!Map.GetGlobalRect().Encloses(banner))
            problems.Add("le bandeau de la pose sort de la carte");
        if (banner.Intersects(_modeBar.GetGlobalRect()))
            problems.Add("la barre des modes recouvre le bandeau de la pose");
        var box = new Box(banner.Position.X, banner.Position.Y, banner.Size.X, banner.Size.Y);
        if (banner.Intersects(_tracker.GetGlobalRect()) || (_tracker.ShownList is { } list && box.Overlaps(list)))
            problems.Add("le suivi recouvre le bandeau de la pose");
        return problems;
    }

    private List<string> OverlayProblems()
    {
        static Box Of(Control control)
        {
            var rect = control.GetGlobalRect();
            return new Box(rect.Position.X, rect.Position.Y, rect.Size.X, rect.Size.Y);
        }

        var problems = new List<string>();
        var screen = GetViewportRect();
        var map = Of(Map);
        if (map.Right > screen.End.X + 0.5f)
            problems.Add($"la carte dépasse la fenêtre ({map.Right:0} px pour {screen.End.X:0})");
        var corner = Of(_tracker);
        var mode = Of(_modeBar);
        if (!corner.Inside(map))
            problems.Add($"le coin du suivi sort de la carte ({corner} dans {map})");
        if (corner.Overlaps(mode))
            problems.Add("le coin du suivi recouvre la barre des modes");
        // Dépliée, la liste se voit, menu ouvert ou non (17 décembre 2026).
        if (_tracker.Expanded && _tracker.ShownList is null)
            problems.Add(Menu.IsOpen ? "la liste du suivi dépliée est cachée par le menu ouvert" : "la liste du suivi dépliée est cachée");
        if (_tracker.ShownList is { } list)
        {
            if (_notifications.Size.Y > 0 && list.Overlaps(Of(_notifications)))
                problems.Add("la liste du suivi passe sous les notifications");
            if (list.Overlaps(mode))
                problems.Add("la liste du suivi recouvre la barre des modes");
        }
        return problems;
    }
}
