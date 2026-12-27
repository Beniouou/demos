using System.Collections.Generic;
using System.Linq;
using Demos.Application;
using Godot;

namespace Demos.Game;

/// <summary>
/// Choisir une structure en descendant la hiérarchie du jeu, en trois menus déroulants : entité politique (l'État, une
/// préfecture ou une commune, en retrait sous ce qui la contient) → organisme → bâtiment. Les bâtiments sont rangés sous des intertitres par catégorie (Extraction,
/// Production…), avec le carré de couleur de leur propriétaire. Avec « tous » permis (filtre du code civil), chaque
/// menu commence par « Toutes » ou « Tous » ; sinon (Production), on choisit toujours une entité et un bâtiment.
/// Le menu des organismes est grisé tant que l'entité n'en a pas (Politique → Organisme les crée). Les bâtiments confiés à un
/// organisme de préfecture ou du pays restent sous leur commune, sans organisme ici.
/// </summary>
public sealed class StructurePicker
{
    /// <summary>Le choix « Sans organisme » : les bâtiments rattachés directement à l'entité politique.</summary>
    public const string WithoutOrganization = "";

    // Un intertitre du menu des bâtiments occupe une ligne sans être un choix.
    private const string Separator = "\0intertitre";

    private readonly bool _allowAll;
    private readonly OptionButton _entity;
    private readonly OptionButton _organization;
    private readonly OptionButton _building;
    private readonly List<string?> _entityIds = [];
    private readonly List<string?> _organizationIds = [];
    private readonly List<string?> _buildingIds = [];
    private IReadOnlyList<StructureNode> _roots = [];
    private string _shape = "";

    /// <summary>Un choix a changé (entité, organisme ou bâtiment).</summary>
    public event System.Action? Changed;

    public StructurePicker(VBoxContainer column, bool allowAll)
    {
        _allowAll = allowAll;
        _entity = Menu(column, "Entité");
        _entity.TooltipText = "Entité politique : l'État ou une commune";
        _organization = Menu(column, "Organisme");
        _building = Menu(column, "Bâtiment");

        _entity.ItemSelected += _ =>
        {
            FillOrganizations(null);
            FillBuildings(null);
            Changed?.Invoke();
        };
        _organization.ItemSelected += _ =>
        {
            FillBuildings(null);
            Changed?.Invoke();
        };
        _building.ItemSelected += _ =>
        {
            // Un intertitre ne se choisit pas : on garde le bâtiment juste en dessous.
            if (_building.Selected >= 0 && _buildingIds[_building.Selected] == Separator)
                _building.Select(System.Math.Min(_building.Selected + 1, _building.ItemCount - 1));
            Changed?.Invoke();
        };
    }

    /// <summary>L'entité politique choisie, ou null pour toutes.</summary>
    public string? EntityId => Pick(_entity, _entityIds);

    /// <summary>L'organisme choisi, <see cref="WithoutOrganization"/> pour les bâtiments sans organisme, ou null pour tous.</summary>
    public string? OrganizationId => Pick(_organization, _organizationIds);

    /// <summary>Le bâtiment choisi, ou null pour tous.</summary>
    public string? BuildingId => Pick(_building, _buildingIds) is { } id && id != Separator ? id : null;

    /// <summary>La structure la plus précise choisie (bâtiment, puis organisme, puis entité), ou null pour toutes.</summary>
    public string? MostPrecise => BuildingId ?? (OrganizationId is { Length: > 0 } organization ? organization : null) ?? EntityId;

    /// <summary>
    /// Fixe l'entité : la commune du menu Communes. Le menu « Entité » est caché, les organismes et les bâtiments sont
    /// ceux de cette commune ; quand elle change, ils sont refaits.
    /// </summary>
    public void FixEntity(string? entityId)
    {
        if (_entity.GetParent() is Control row)
            row.Visible = false;
        if (entityId is null || entityId == EntityId)
            return;
        FillEntities(entityId);
        FillOrganizations(null);
        FillBuildings(null);
        Changed?.Invoke();
    }

    /// <summary>
    /// Les entités politiques comme lieux de la pastille de l'en-tête (Code civil, forme des menus, 22 décembre 2026) : le menu
    /// « Entité » de la page est caché, la pastille le remplace ; « Toutes les entités » y devient « Toute la nation ».
    /// </summary>
    public IReadOnlyList<PlaceOption> EntityPlaces()
    {
        if (_entity.GetParent() is Control row)
            row.Visible = false;
        var places = new List<PlaceOption>();
        if (_allowAll)
            places.Add(PlaceOption.Nation);
        foreach (var (node, depth) in EntitiesWithDepth())
            places.Add(new PlaceOption(node.Id, new string(' ', 4 * depth) + node.Name
                + (node.Kind == StructureNodeKind.Prefecture ? " (préfecture)" : ""), EntityIcon(node)));
        return places;
    }

    /// <summary>Choisit l'entité politique (la pastille de l'en-tête) ; l'organisme et le bâtiment repartent de « tous ».</summary>
    public void SelectEntity(string? entityId)
    {
        if (entityId == EntityId)
            return;
        FillEntities(entityId);
        FillOrganizations(null);
        FillBuildings(null);
        Changed?.Invoke();
    }

    /// <summary>Met à jour les menus quand une commune, un organisme ou un bâtiment apparaît ; les choix sont gardés.</summary>
    public void Refresh(IReadOnlyList<StructureNode> roots)
    {
        var shape = Shape(roots);
        if (shape == _shape)
            return;

        _shape = shape;
        _roots = roots;
        var (entity, organization, building) = (EntityId, OrganizationId, BuildingId);
        FillEntities(entity);
        FillOrganizations(organization);
        FillBuildings(building);
    }

    /// <summary>Choisit un bâtiment par son identifiant, avec son entité et son organisme.</summary>
    public void SelectBuilding(string buildingId)
    {
        foreach (var entity in Entities())
        {
            var organization = entity.Children.FirstOrDefault(o => o.Kind == StructureNodeKind.Organization
                && o.Children.Any(b => b.Id == buildingId));
            if (organization is null && entity.Children.All(b => b.Id != buildingId))
                continue;

            FillEntities(entity.Id);
            FillOrganizations(organization?.Id);
            FillBuildings(buildingId);
            return;
        }
    }

    private void FillEntities(string? selected)
    {
        var entities = EntitiesWithDepth();
        // Sans « toutes », on commence par la première entité qui a des bâtiments (l'État n'en a pas d'ordinaire).
        if (!_allowAll && selected is null)
            selected = entities.FirstOrDefault(e => e.Node.Children.Any(c => c.Kind is StructureNodeKind.Building or StructureNodeKind.Organization)).Node?.Id;
        // Le retrait montre la hiérarchie : une commune sous sa préfecture, une préfecture sous l'État.
        Fill(_entity, _entityIds, selected,
            _allowAll ? [ ((string?)null, PlaceOption.NationName, IconRegistry.GetMenuIcon("Structure", 16)) ] : [],
            entities.Select(e => ((string?)e.Node.Id, new string(' ', 4 * e.Depth) + e.Node.Name
                + (e.Node.Kind == StructureNodeKind.Prefecture ? " (préfecture)" : ""),
                EntityIcon(e.Node))));
    }

    private static Texture2D? EntityIcon(StructureNode node) => node.Kind switch
    {
        StructureNodeKind.Prefecture => IconRegistry.GetBuildingIcon("prefecture", null, 16),
        StructureNodeKind.Commune => IconRegistry.GetBuildingIcon("mairie", null, 16),
        _ => IconRegistry.GetMenuIcon("Structure", 16),
    };

    private void FillOrganizations(string? selected)
    {
        var organizations = SelectedEntity()?.Children.Where(c => c.Kind == StructureNodeKind.Organization).ToList() ?? [];
        var allOrgIcon = IconRegistry.GetMenuIcon("Structure", 16);
        Fill(_organization, _organizationIds, selected,
            organizations.Count == 0
                ? [ ((string?)null, "Tous les organismes", allOrgIcon) ]
                : [((string?)null, "Tous les organismes", allOrgIcon), ((string?)WithoutOrganization, "Sans organisme", (Texture2D?)null)],
            organizations.Select(o => ((string?)o.Id, o.Name, allOrgIcon)));
        _organization.Disabled = organizations.Count == 0;
        _organization.TooltipText = organizations.Count == 0 ? "Aucun organisme ici : ils se créent dans Politique → Organisme." : "";
    }

    private void FillBuildings(string? selected)
    {
        var buildings = Buildings();
        var items = new List<(string? Id, string Name, Texture2D? Icon)>();
        if (_allowAll || buildings.Count == 0)
            items.Add((null, buildings.Count == 0 && !(_allowAll && EntityId is null) ? "Aucun bâtiment" : "Tous les bâtiments", null));
        foreach (var category in buildings.GroupBy(b => b.Category ?? "Autres"))
        {
            items.Add((Separator, category.Key, null));
            // Le carré du propriétaire, puis le logo du bâtiment.
            items.AddRange(category.Select(b => ((string?)b.Id, b.Name,
                (Texture2D?)IconRegistry.WithSquare(IconRegistry.GetBuildingIcon(b.TypeId, b.Category, 18), UiTheme.OwnershipColor(b.Ownership), 12))));
        }

        _buildingIds.Clear();
        _building.Clear();
        foreach (var (id, name, icon) in items)
        {
            _buildingIds.Add(id);
            if (id == Separator)
                _building.AddSeparator(name);
            else if (icon is not null)
                _building.AddIconItem(icon, name);
            else
                _building.AddItem(name);
        }

        // Le bâtiment gardé, sinon le premier choix qui n'est pas un intertitre.
        var index = _buildingIds.IndexOf(selected);
        if (index < 0 || selected == Separator)
            index = _buildingIds.FindIndex(id => id != Separator);
        if (index >= 0)
            _building.Select(index);
        _building.Disabled = _allowAll && EntityId is null;
    }

    /// <summary>
    /// Les entités politiques, de l'État aux communes en passant par les préfectures, dans l'ordre de la hiérarchie : une
    /// commune peut être dans une préfecture, elle-même dans une autre préfecture.
    /// </summary>
    private List<StructureNode> Entities() => EntitiesWithDepth().Select(e => e.Node).ToList();

    private List<(StructureNode Node, int Depth)> EntitiesWithDepth()
    {
        var found = new List<(StructureNode, int)>();
        void Visit(StructureNode node, int depth)
        {
            found.Add((node, depth));
            foreach (var child in node.Children.Where(IsEntity))
                Visit(child, depth + 1);
        }
        foreach (var root in _roots.Where(IsEntity))
            Visit(root, 0);
        return found;
    }

    private static bool IsEntity(StructureNode node) =>
        node.Kind is StructureNodeKind.State or StructureNodeKind.Prefecture or StructureNodeKind.Commune;

    private StructureNode? SelectedEntity() => EntityId is { } id ? Entities().FirstOrDefault(e => e.Id == id) : null;

    /// <summary>Les bâtiments de l'entité choisie, filtrés par l'organisme choisi.</summary>
    private List<StructureNode> Buildings()
    {
        if (SelectedEntity() is not { } entity)
            return [];

        var direct = entity.Children.Where(c => c.Kind == StructureNodeKind.Building);
        var inOrganizations = entity.Children.Where(c => c.Kind == StructureNodeKind.Organization)
            .Where(o => OrganizationId is null || o.Id == OrganizationId)
            .SelectMany(o => o.Children.Where(c => c.Kind == StructureNodeKind.Building));
        return OrganizationId switch
        {
            null => direct.Concat(inOrganizations).ToList(),
            WithoutOrganization => direct.ToList(),
            _ => inOrganizations.ToList(),
        };
    }

    private static void Fill(OptionButton menu, List<string?> ids, string? selected,
        IEnumerable<(string? Id, string Name, Texture2D? Icon)> first, IEnumerable<(string? Id, string Name, Texture2D? Icon)> items)
    {
        ids.Clear();
        menu.Clear();
        foreach (var (id, name, icon) in first.Concat(items))
        {
            ids.Add(id);
            if (icon is not null)
                menu.AddIconItem(icon, name);
            else
                menu.AddItem(name);
        }
        if (ids.Count > 0)
            menu.Select(System.Math.Max(0, ids.IndexOf(selected)));
    }

    private static string? Pick(OptionButton menu, List<string?> ids) =>
        menu.Selected >= 0 && menu.Selected < ids.Count ? ids[menu.Selected] : null;

    /// <summary>Ce qui oblige à refaire les menus : une structure en plus, renommée, ou qui change de propriétaire.</summary>
    private static string Shape(IEnumerable<StructureNode> nodes) =>
        string.Join(";", nodes.Select(n => $"{n.Id}:{n.Name}:{n.Ownership}({Shape(n.Children)})"));

    private static OptionButton Menu(VBoxContainer column, string label)
    {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 8);
        row.AddChild(new Label { Text = label, CustomMinimumSize = new Vector2(90, 0) });
        // Le menu ne prend pas la largeur de son plus long choix : sinon il élargirait sa boîte.
        var menu = new OptionButton
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            FocusMode = Control.FocusModeEnum.None,
            FitToLongestItem = false,
            ClipText = true,
        };
        row.AddChild(menu);
        column.AddChild(row);
        return menu;
    }
}
