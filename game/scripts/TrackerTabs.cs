namespace Demos.Game;

/// <summary>Les onglets du panneau du coin de la carte.</summary>
public enum TrackerTab { Alerts, Tracked }

/// <summary>
/// L'état du panneau du coin de la carte (décidé le 17 décembre 2026, Socle, « Lecture de la nation ») : deux onglets,
/// Alertes et Suivi ; l'onglet Alertes n'existe que s'il y a des alertes. Un clic sur l'onglet choisi replie le panneau,
/// un clic sur l'autre le déplie sur lui. Une nouvelle alerte ne change pas d'onglet (l'onglet pulse). Calcul seul, sans
/// Godot : <see cref="TrackerPanel"/> l'affiche, les tests le vérifient.
/// </summary>
public sealed class TrackerTabs
{
    private bool _chosen;

    /// <summary>L'onglet montré.</summary>
    public TrackerTab Current { get; private set; } = TrackerTab.Tracked;

    /// <summary>Vrai quand le panneau est déplié.</summary>
    public bool Expanded { get; private set; } = true;

    /// <summary>Vrai quand l'onglet Alertes est là (au moins une alerte).</summary>
    public bool AlertsShown { get; private set; }

    /// <summary>
    /// Le nombre d'alertes a changé. Sans alerte, l'onglet disparaît et le panneau passe au Suivi. Tant que le joueur n'a
    /// choisi aucun onglet, les premières alertes s'ouvrent d'elles-mêmes ; ensuite, jamais.
    /// </summary>
    public void SetAlerts(int count)
    {
        var had = AlertsShown;
        AlertsShown = count > 0;
        if (!AlertsShown && Current == TrackerTab.Alerts)
            Current = TrackerTab.Tracked;
        else if (AlertsShown && !had && !_chosen)
            Current = TrackerTab.Alerts;
    }

    /// <summary>Un clic sur un onglet : replie s'il est déjà montré, sinon le montre, déplié.</summary>
    public void Click(TrackerTab tab)
    {
        if (tab == TrackerTab.Alerts && !AlertsShown)
            return;
        _chosen = true;
        if (tab == Current && Expanded)
        {
            Expanded = false;
            return;
        }
        Current = tab;
        Expanded = true;
    }

    /// <summary>Le bouton ▴ / ▾ : replie ou déplie l'onglet montré.</summary>
    public void ToggleFold()
    {
        _chosen = true;
        Expanded = !Expanded;
    }
}
