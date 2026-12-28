using System.Collections.Generic;
using System.Linq;
using Demos.Domain.Politics;

namespace Demos.Game;

/// <summary>
/// Ce que le joueur prépare dans Politique → Organisme (27 décembre 2026) : le formulaire de création, ou les réglages d'un
/// organisme avant « Appliquer ». Le budget suit celui que propose le moteur tant que le joueur n'y touche pas, puis garde son
/// chiffre. Sans Godot (testé dans Demos.Tests) ; aucune règle du jeu ici.
/// </summary>
public sealed class OrganizationDraft
{
    private readonly HashSet<string> _buildings = [];
    private bool _nameTouched;
    private string _territory = "";

    public OrganizationDomain Domain { get; private set; }

    public string? ManagerId { get; private set; }

    public string Name { get; private set; } = "";

    public IReadOnlyCollection<string> Buildings => _buildings;

    public OrganizationObjective Objective { get; set; }

    public OrganizationPriority ServeFirst { get; set; }

    public bool CanBuild { get; set; }

    public bool ChoosesFuels { get; set; }

    /// <summary>Le combustible préféré pour ses bâtiments (28 décembre 2026) ; sans effet pour l'énergie, dont l'objectif décide.</summary>
    public OrganizationHeating Heating { get; set; }

    public double Budget { get; private set; }

    /// <summary>Le dernier budget proposé par le moteur.</summary>
    public double Suggested { get; private set; }

    /// <summary>Vrai quand le joueur a fixé le budget : une nouvelle proposition ne l'écrase plus.</summary>
    public bool BudgetTouched { get; private set; }

    public OrganizationSettings Settings => new(Objective, Budget, ServeFirst, CanBuild, ChoosesFuels, Heating);

    /// <summary>Les réglages d'un organisme en place : son budget est celui du joueur, pas une proposition.</summary>
    public static OrganizationDraft Of(OrganizationDomain domain, OrganizationSettings settings) => new()
    {
        Domain = domain,
        Objective = settings.Objective,
        ServeFirst = settings.ServeFirst,
        CanBuild = settings.CanBuild,
        ChoosesFuels = settings.ChoosesFuels,
        Heating = settings.Heating,
        Budget = settings.MonthlyBudget,
        BudgetTouched = true,
    };

    /// <summary>
    /// Un autre domaine : ses bâtiments, ses réglages et son budget repartent de zéro ; le nom proposé suit s'il n'a pas été changé.
    /// </summary>
    public void SetDomain(OrganizationDomain domain)
    {
        if (Domain == domain)
            return;
        Domain = domain;
        _buildings.Clear();
        ServeFirst = OrganizationPriority.None;
        CanBuild = ChoosesFuels = false;
        Heating = OrganizationHeating.Cheapest;
        BudgetTouched = false;
        ProposeName();
    }

    /// <summary>
    /// Les choix que le moteur propose pour ce domaine : un réglage qui n'y est pas (autre domaine, Promesse perdue) prend celui par
    /// défaut, comme dans le moteur.
    /// </summary>
    public void Offer(IReadOnlyList<OrganizationObjective> objectives, IReadOnlyList<OrganizationPriority> priorities)
    {
        if (!objectives.Contains(Objective))
            Objective = objectives[0];
        if (!priorities.Contains(ServeFirst))
            ServeFirst = OrganizationPriority.None;
    }

    /// <summary>Un autre territoire : ses bâtiments sont à cocher de nouveau, et le nom proposé suit s'il n'a pas été changé.</summary>
    public void SetManager(string id, string territory)
    {
        if (ManagerId != id)
            _buildings.Clear();
        ManagerId = id;
        _territory = territory;
        ProposeName();
    }

    private void ProposeName()
    {
        if (!_nameTouched)
            Name = OrganizationText.ProposedName(Domain, _territory);
    }

    public void SetName(string name)
    {
        _nameTouched = true;
        Name = name;
    }

    public void Toggle(string buildingId, bool chosen)
    {
        if (chosen)
            _buildings.Add(buildingId);
        else
            _buildings.Remove(buildingId);
    }

    /// <summary>Retire les bâtiments qui ne peuvent plus être confiés (vendus, détruits ou pris entre-temps).</summary>
    public void KeepOnly(IEnumerable<string> available) => _buildings.IntersectWith(available.ToHashSet());

    /// <summary>La nouvelle proposition du moteur : elle remplit le budget, sauf si le joueur l'a fixé.</summary>
    public void Suggest(double budget)
    {
        Suggested = budget;
        if (!BudgetTouched)
            Budget = budget;
    }

    public void SetBudget(double budget)
    {
        BudgetTouched = true;
        Budget = budget;
    }

    /// <summary>« Reprendre le budget proposé » : le budget suit de nouveau la proposition.</summary>
    public void UseSuggested()
    {
        BudgetTouched = false;
        Budget = Suggested;
    }
}
