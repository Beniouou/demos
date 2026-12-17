using System.Collections.Generic;
using System.Linq;
using Demos.Application;
using Godot;

namespace Demos.Game;

/// <summary>
/// Le dessin du tableau politique (17 décembre 2026), façon Democracy, en lecture seule : quatre colonnes (lois en vigueur
/// rangées par domaine ; groupes ; pôles puis besoins ; budget puis trésor) et les liens de <see cref="PoliticalBoardView"/>
/// en courbes. Tous les liens sont tracés pâles ; au survol d'un élément, seuls ses liens restent vifs et les éléments qui
/// ne lui sont pas liés pâlissent ; un clic garde l'élément choisi (un clic dans le vide le retire).
/// </summary>
public partial class PoliticalBoardCanvas : Control
{
    private const float Header = 24;
    private const float Gap = 4;

    private PoliticalBoardView? _board;
    private IReadOnlyDictionary<string, string> _domains = new Dictionary<string, string>();
    private readonly Dictionary<string, Rect2> _boxes = [];
    private string? _hovered;

    // Les bâtiments : une case par catégorie, et dans chacune un menu qui choisit un bâtiment (17 décembre 2026). Un
    // bâtiment choisi prend la place de sa catégorie : ses liens remplacent ceux de la catégorie.
    private readonly Dictionary<string, string> _chosen = [];
    private readonly Dictionary<string, OptionButton> _menus = [];
    private readonly Dictionary<string, List<string?>> _menuIds = [];
    private string _menusKey = "";

    /// <summary>L'élément choisi d'un clic (clé de <see cref="BoardNode"/>), ou null.</summary>
    public string? Selected { get; private set; }

    /// <summary>Le choix a changé (null : plus rien de choisi).</summary>
    public event System.Action<string?>? SelectionChanged;

    public PoliticalBoardCanvas()
    {
        CustomMinimumSize = new Vector2(640, 380);
        SizeFlagsHorizontal = SizeFlags.ExpandFill;
        SizeFlagsVertical = SizeFlags.ExpandFill;
        MouseFilter = MouseFilterEnum.Stop;
        ClipContents = true;
    }

    /// <summary>L'élément éclairé : celui sous la souris, sinon celui choisi.</summary>
    public string? Active => _hovered ?? Selected;

    /// <summary>La disposition : cercle à secteurs (par défaut) ou colonnes (17 décembre 2026).</summary>
    public BoardLayout Layout { get; private set; } = BoardLayout.Circle;

    /// <summary>Le zoom : l'élément choisi au centre, ses voisins autour.</summary>
    public bool Zoom { get; private set; }

    public void SetLayout(BoardLayout layout)
    {
        Layout = layout;
        QueueRedraw();
    }

    public void SetZoom(bool zoom)
    {
        Zoom = zoom;
        QueueRedraw();
    }

    /// <summary>Choisit un bâtiment d'une catégorie (ou toute la catégorie, null), comme dans le menu de sa case.</summary>
    public void ChooseBuilding(string category, string? buildingId) => OnMenu(category, buildingId);

    /// <summary>La catégorie d'un élément « categorie:… » ou « batiment:… », ou null.</summary>
    public string? CategoryOf(string? node) =>
        node is null || _board is null ? null
        : _board.BuildingOf(node) is { } building ? building.Category
        : _board.Categories.FirstOrDefault(c => BoardNode.Category(c.Name) == node)?.Name;

    public void SetBoard(PoliticalBoardView board, IReadOnlyDictionary<string, string> domains)
    {
        _board = board;
        _domains = domains;
        foreach (var (category, id) in _chosen.ToList())
            if (board.BuildingOf(BoardNode.Building(id)) is not { } chosen || chosen.Category != category)
                _chosen.Remove(category);
        UpdateMenus(board);
        // Un élément qui n'est plus sur le tableau (loi abrogée, autre commune) n'est plus choisi.
        if (Selected is not null && !Contains(board, Selected))
        {
            Selected = null;
            SelectionChanged?.Invoke(null);
        }
        QueueRedraw();
    }

    /// <summary>Choisit un élément comme d'un clic (essai « --tableau &lt;clé&gt; »), s'il est sur le tableau.</summary>
    public bool Select(string node)
    {
        if (_board is null || !Contains(_board, node))
            return false;
        if (_board.BuildingOf(node) is { } building)
            Choose(building.Category, building.Id);
        Selected = node;
        QueueRedraw();
        SelectionChanged?.Invoke(node);
        return true;
    }

    private static bool Contains(PoliticalBoardView board, string node) =>
        node is BoardNode.Treasury or BoardNode.CommuneFunds
        || board.Categories.Any(c => BoardNode.Category(c.Name) == node)
        || board.BuildingOf(node) is not null
        || board.Laws.Any(l => BoardNode.Law(l.Id) == node)
        || board.Groups.Any(g => BoardNode.Group(g.Name) == node)
        || board.Poles.Any(p => BoardNode.Pole(p.Pole) == node)
        || board.Needs.Any(n => BoardNode.Need(n.NeedId) == node)
        || board.Budget.Any(b => BoardNode.Budget(b.Item) == node);

    /// <summary>Refait les menus des catégories quand les bâtiments changent, et y remet le bâtiment choisi.</summary>
    private void UpdateMenus(PoliticalBoardView board)
    {
        var key = string.Join("|", board.Categories.Select(c => c.Name + ":" + string.Join(",", c.Buildings.Select(b => b.Id + b.DaysLeft))));
        if (key != _menusKey)
        {
            _menusKey = key;
            foreach (var menu in _menus.Values)
                menu.QueueFree();
            _menus.Clear();
            _menuIds.Clear();
            var severalCommunes = board.CommuneId is null && board.Categories.SelectMany(c => c.Buildings).Select(b => b.CommuneName).Distinct().Count() > 1;
            foreach (var category in board.Categories)
            {
                var menu = new OptionButton { FocusMode = FocusModeEnum.None, ClipText = true, FitToLongestItem = false, TooltipText = PoliticalBoardText.MenuTooltip };
                menu.AddThemeFontSizeOverride("font_size", UiTheme.FontSize - 4);
                var ids = new List<string?> { null };
                menu.AddItem(PoliticalBoardText.AllBuildings(category));
                foreach (var building in category.Buildings)
                {
                    menu.AddItem(PoliticalBoardText.BuildingItem(building, severalCommunes));
                    ids.Add(building.Id);
                }
                var name = category.Name;
                menu.ItemSelected += index => OnMenu(name, ids[(int)index]);
                AddChild(menu);
                _menus[name] = menu;
                _menuIds[name] = ids;
            }
        }
        foreach (var (category, menu) in _menus)
            menu.Select(_chosen.TryGetValue(category, out var id) ? System.Math.Max(0, _menuIds[category].IndexOf(id)) : 0);
    }

    private void Choose(string category, string? buildingId)
    {
        if (buildingId is null)
            _chosen.Remove(category);
        else
            _chosen[category] = buildingId;
        if (_menus.TryGetValue(category, out var menu))
            menu.Select(System.Math.Max(0, _menuIds[category].IndexOf(buildingId)));
    }

    private void OnMenu(string category, string? buildingId)
    {
        Choose(category, buildingId);
        Selected = buildingId is null ? BoardNode.Category(category) : BoardNode.Building(buildingId);
        QueueRedraw();
        SelectionChanged?.Invoke(Selected);
    }

    /// <summary>Les liens tracés : ceux des catégories, sauf là où un bâtiment est choisi, dont les liens prennent la place.</summary>
    private List<BoardLinkView> ShownLinks(PoliticalBoardView board)
    {
        var categories = _chosen.Keys.Select(BoardNode.Category).ToHashSet();
        var buildings = _chosen.Values.Select(BoardNode.Building).ToHashSet();
        return board.Links.Where(l => !categories.Contains(l.From) && !categories.Contains(l.To))
            .Concat(board.BuildingLinks.Where(l => buildings.Contains(l.From) || buildings.Contains(l.To)))
            .ToList();
    }

    private string? NodeAt(Vector2 position) => _boxes.FirstOrDefault(b => b.Value.HasPoint(position)).Key;

    public override void _GuiInput(InputEvent @event)
    {
        if (@event is InputEventMouseMotion motion)
        {
            var node = NodeAt(motion.Position);
            if (node != _hovered)
            {
                _hovered = node;
                QueueRedraw();
            }
            TooltipText = node is not null && _board is not null ? PoliticalBoardText.Tooltip(_board, node, _domains) : "";
        }
        else if (@event is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } click)
        {
            var node = NodeAt(click.Position);
            Selected = node == Selected ? null : node;
            QueueRedraw();
            SelectionChanged?.Invoke(Selected);
            AcceptEvent();
        }
    }

    public override void _Notification(int what)
    {
        if (what == NotificationMouseExit && _hovered is not null)
        {
            _hovered = null;
            QueueRedraw();
        }
    }

    public override Control? _MakeCustomTooltip(string forText) => UiTheme.Tooltip(forText);

    public override void _Draw()
    {
        _boxes.Clear();
        if (_board is not { } board)
            return;
        // Les menus des catégories ne servent que dans les colonnes ; ailleurs, le bâtiment se choisit sous le schéma.
        foreach (var menu in _menus.Values)
            menu.Visible = Layout == BoardLayout.Columns && !Zoom;
        if (Zoom)
            DrawZoom(board);
        else if (Layout == BoardLayout.Circle)
            DrawCircle(board);
        else
            DrawColumns(board);
    }

    /// <summary>Les quatre colonnes : lois par domaine ; groupes puis bâtiments ; pôles puis besoins ; budget, trésor, caisses.</summary>
    private void DrawColumns(PoliticalBoardView board)
    {
        var font = GetThemeDefaultFont();
        var size = GetThemeDefaultFontSize();
        var small = size - 3;
        var width = Size.X;
        var bottom = Size.Y;

        // Les colonnes : x et largeur.
        var laws = (X: 0f, W: width * 0.25f);
        var groups = (X: width * 0.31f, W: width * 0.27f);
        var poles = (X: width * 0.65f, W: width * 0.15f);
        var budget = (X: width * 0.85f, W: width * 0.15f);

        void Title(string text, float x) => DrawString(font, new Vector2(x, 16), text, HorizontalAlignment.Left, -1, size - 1, UiTheme.Accent);
        Title(PoliticalBoardText.Laws, laws.X);
        Title(PoliticalBoardText.Groups, groups.X);
        Title(PoliticalBoardText.Poles, poles.X);
        Title(PoliticalBoardText.Budget, budget.X);

        // Lois, rangées par domaine.
        var byDomain = board.Laws.GroupBy(l => l.Domain).OrderBy(g => _domains.GetValueOrDefault(g.Key, g.Key)).ToList();
        var lawRows = board.Laws.Count + byDomain.Count;
        var lawHeight = lawRows == 0 ? 0 : System.Math.Clamp((bottom - Header) / lawRows - Gap, 12, 28);
        var y = Header;
        var domainHeads = new List<(string Text, float Y)>();
        foreach (var domain in byDomain)
        {
            domainHeads.Add((_domains.GetValueOrDefault(domain.Key, domain.Key), y + lawHeight - 4));
            y += lawHeight + Gap;
            foreach (var law in domain)
            {
                _boxes[BoardNode.Law(law.Id)] = new Rect2(laws.X + 10, y, laws.W - 10, lawHeight);
                y += lawHeight + Gap;
            }
        }

        // Groupes en haut, bâtiments par catégorie dessous.
        var groupsShare = board.Categories.Count == 0 ? 1f : 0.42f;
        var groupHeight = board.Groups.Count == 0 ? 0 : System.Math.Clamp((bottom - Header) * groupsShare / board.Groups.Count - Gap, 22, 46);
        y = Header;
        foreach (var group in board.Groups)
        {
            _boxes[BoardNode.Group(group.Name)] = new Rect2(groups.X, y, groups.W, groupHeight);
            y += groupHeight + Gap;
        }
        var buildingsTitle = y + 22;
        var categoryHeight = board.Categories.Count == 0 ? 0 : System.Math.Clamp((bottom - buildingsTitle - 4) / board.Categories.Count - Gap, 16, 30);
        y = buildingsTitle + 6;
        foreach (var category in board.Categories)
        {
            var rect = new Rect2(groups.X, y, groups.W, categoryHeight);
            _boxes[CategoryKey(category.Name)] = rect;
            // Le menu occupe la droite de la case.
            if (_menus.TryGetValue(category.Name, out var menu))
            {
                var menuWidth = groups.W * 0.42f;
                menu.Position = new Vector2(rect.End.X - menuWidth - 2, rect.Position.Y + 1);
                menu.Size = new Vector2(menuWidth, categoryHeight - 2);
            }
            y += categoryHeight + Gap;
        }

        // Pôles en haut, besoins dessous.
        const float poleHeight = 30;
        y = Header;
        foreach (var pole in board.Poles)
        {
            _boxes[BoardNode.Pole(pole.Pole)] = new Rect2(poles.X, y, poles.W, poleHeight);
            y += poleHeight + Gap;
        }
        var needsTitle = y + 22;
        var needHeight = board.Needs.Count == 0 ? 0 : System.Math.Clamp((bottom - needsTitle - 4) / board.Needs.Count - Gap, 14, 28);
        y = needsTitle + 6;
        foreach (var need in board.Needs)
        {
            _boxes[BoardNode.Need(need.NeedId)] = new Rect2(poles.X, y, poles.W, needHeight);
            y += needHeight + Gap;
        }

        // Budget en haut, trésor dessous.
        const float budgetHeight = 42;
        y = Header;
        foreach (var line in board.Budget)
        {
            _boxes[BoardNode.Budget(line.Item)] = new Rect2(budget.X, y, budget.W, budgetHeight);
            y += budgetHeight + Gap;
        }
        var treasuryTitle = y + 22;
        _boxes[BoardNode.Treasury] = new Rect2(budget.X, treasuryTitle + 6, budget.W, 38);
        _boxes[BoardNode.CommuneFunds] = new Rect2(budget.X, treasuryTitle + 6 + 38 + Gap, budget.W, 38);

        // Ce qui est éclairé : l'élément actif et ceux qui lui sont liés.
        var active = Active;
        var shown = ShownLinks(board);
        var linked = active is null ? null : shown.Where(l => l.From == active || l.To == active).SelectMany(l => new[] { l.From, l.To }).Append(active).ToHashSet();
        var activeGroup = active is null ? null : board.Groups.FirstOrDefault(g => BoardNode.Group(g.Name) == active);

        DrawLinks(board, shown, active);

        foreach (var (text, headY) in domainHeads)
            DrawString(font, new Vector2(laws.X, headY), text.ToUpperInvariant(), HorizontalAlignment.Left, laws.W, small - 1, UiTheme.Muted);
        DrawString(font, new Vector2(poles.X, needsTitle), PoliticalBoardText.Needs, HorizontalAlignment.Left, -1, size - 1, UiTheme.Accent);
        DrawString(font, new Vector2(budget.X, treasuryTitle), PoliticalBoardText.Treasury, HorizontalAlignment.Left, -1, size - 1, UiTheme.Accent);
        if (board.Categories.Count > 0)
            DrawString(font, new Vector2(groups.X, buildingsTitle), PoliticalBoardText.Buildings, HorizontalAlignment.Left, -1, size - 1, UiTheme.Accent);
        if (board.Laws.Count == 0)
            DrawString(font, new Vector2(laws.X, Header + 18), PoliticalBoardText.NoLaw, HorizontalAlignment.Left, laws.W, small, UiTheme.Muted);
        if (board.Groups.Count == 0)
            DrawString(font, new Vector2(groups.X, Header + 18), PoliticalBoardText.NoGroup, HorizontalAlignment.Left, groups.W, small, UiTheme.Muted);

        float Fade(string node) => linked is null || linked.Contains(node) ? 1f : 0.3f;

        Rect2 Box(string node)
        {
            var rect = _boxes[node];
            var fade = Fade(node);
            DrawRect(rect, (node == active ? UiTheme.Hover : UiTheme.Raised) with { A = fade }, filled: true);
            DrawRect(rect, (node == Selected ? UiTheme.Accent : UiTheme.Border) with { A = fade }, filled: false, width: node == Selected ? 2 : 1);
            return rect;
        }

        void Text(string text, Vector2 at, float maxWidth, int fontSize, Color color, string node) =>
            DrawString(font, at, text, HorizontalAlignment.Left, System.Math.Max(8, maxWidth), fontSize, color with { A = color.A * Fade(node) },
                TextServer.JustificationFlag.None);

        void Bar(Rect2 rect, double share, Color color, string node)
        {
            var bar = new Rect2(rect.Position.X + 1, rect.End.Y - 3, (rect.Size.X - 2) * (float)System.Math.Clamp(share, 0, 1), 2);
            DrawRect(bar, color with { A = Fade(node) }, filled: true);
        }

        foreach (var law in board.Laws)
        {
            var node = BoardNode.Law(law.Id);
            var rect = Box(node);
            var dots = law.Poles.Count * 10f;
            var fontSize = lawHeight >= 20 ? small : small - 2;
            Text(law.Name, new Vector2(rect.Position.X + 6, rect.Position.Y + rect.Size.Y / 2 + fontSize / 2f - 2), rect.Size.X - 12 - dots, fontSize,
                law.Efficiency < 0.999 ? UiTheme.Muted : UiTheme.Text, node);
            for (var i = 0; i < law.Poles.Count; i++)
                DrawCircle(new Vector2(rect.End.X - 8 - i * 10, rect.Position.Y + rect.Size.Y / 2), 3.5f,
                    UiTheme.PoleColor(law.Poles[i]) with { A = Fade(node) });
        }

        foreach (var group in board.Groups)
        {
            var node = BoardNode.Group(group.Name);
            var rect = Box(node);
            var twoLines = rect.Size.Y >= 34;
            Text(group.Name, rect.Position + new Vector2(6, twoLines ? 15 : rect.Size.Y / 2 + small / 2f - 2), rect.Size.X - 12, small, UiTheme.Text, node);
            var figures = $"{group.Adhesion:P0} · {PoliticalBoardText.Members(group.Members)}";
            if (twoLines)
                Text(figures, rect.Position + new Vector2(6, 31), rect.Size.X - 12, small - 1, UiTheme.Muted, node);
            Bar(rect, group.Adhesion, group.Adhesion >= 0.5 ? UiTheme.Rising : UiTheme.Danger, node);
        }

        foreach (var pole in board.Poles)
        {
            var node = BoardNode.Pole(pole.Pole);
            var rect = Box(node);
            var color = UiTheme.PoleColor(pole.Pole);
            DrawRect(new Rect2(rect.Position, new Vector2(4, rect.Size.Y)), color with { A = Fade(node) }, filled: true);
            if (IconRegistry.GetPoleIcon(pole.Pole, 14) is { } icon)
                DrawTextureRect(icon, new Rect2(rect.Position + new Vector2(8, (rect.Size.Y - 14) / 2), new Vector2(14, 14)), false, Colors.White with { A = Fade(node) });
            Text(PoliticalBoardText.PoleLabel(pole), rect.Position + new Vector2(26, rect.Size.Y / 2 + small / 2f - 2), rect.Size.X - 30, small,
                pole.Stock < 0 ? UiTheme.Danger : UiTheme.Text, node);
        }

        foreach (var need in board.Needs)
        {
            var node = BoardNode.Need(need.NeedId);
            var rect = Box(node);
            var fontSize = needHeight >= 20 ? small : small - 2;
            var baseline = rect.Position.Y + rect.Size.Y / 2 + fontSize / 2f - 2;
            // Pas de moyenne de la population : la part couverte du groupe éclairé, sinon le nombre de groupes en manque.
            string right;
            Color rightColor;
            if (activeGroup is not null && activeGroup.Needs.TryGetValue(need.NeedId, out var coverage))
            {
                right = $"{coverage:P0}";
                rightColor = NeedColor(coverage);
                Bar(rect, coverage, NeedColor(coverage), node);
            }
            else
            {
                right = need.Short > 0 ? PoliticalBoardText.ShortCount(need) : "";
                rightColor = UiTheme.Danger;
            }
            var rightWidth = right.Length == 0 ? 0 : font.GetStringSize(right, HorizontalAlignment.Left, -1, fontSize).X;
            Text(FlowText.NeedName(need.NeedId), new Vector2(rect.Position.X + 6, baseline), rect.Size.X - 16 - rightWidth, fontSize, UiTheme.Text, node);
            if (right.Length > 0)
                Text(right, new Vector2(rect.End.X - 6 - rightWidth, baseline), rightWidth + 2, fontSize, rightColor, node);
        }

        foreach (var line in board.Budget)
        {
            var node = BoardNode.Budget(line.Item);
            var rect = Box(node);
            Text(PoliticalBoardText.ShortBudgetName(line.Item), rect.Position + new Vector2(6, 15), rect.Size.X - 24, small, UiTheme.Text, node);
            DrawCircle(new Vector2(rect.End.X - 9, rect.Position.Y + 10), 3.5f, UiTheme.PoleColor(line.Pole) with { A = Fade(node) });
            Text(PoliticalBoardText.BudgetLabel(line), rect.Position + new Vector2(6, 31), rect.Size.X - 12, small - 1, UiTheme.Muted, node);
            Bar(rect, line.Voted > 0 ? line.Spent / line.Voted : 0, UiTheme.Accent, node);
        }

        {
            var node = BoardNode.Treasury;
            var rect = Box(node);
            var treasury = board.Treasury;
            Text($"{treasury.Balance:N0}", rect.Position + new Vector2(6, 15), rect.Size.X - 12, small, treasury.Balance < 0 ? UiTheme.Danger : UiTheme.Text, node);
            Text($"+{PoliticalBoardText.Money(treasury.In)} / −{PoliticalBoardText.Money(treasury.Out)}", rect.Position + new Vector2(6, 31),
                rect.Size.X - 12, small - 1, UiTheme.Muted, node);
        }

        {
            var node = BoardNode.CommuneFunds;
            var rect = Box(node);
            var fund = board.Treasury.CommuneFund;
            Text(PoliticalBoardText.FundsLabel(board), rect.Position + new Vector2(6, 15), rect.Size.X - 12, small - 1, UiTheme.Muted, node);
            Text($"{fund:N0}", rect.Position + new Vector2(6, 31), rect.Size.X - 12, small, fund <= 0 ? UiTheme.Danger : UiTheme.Text, node);
        }

        foreach (var category in board.Categories)
        {
            var node = CategoryKey(category.Name);
            var rect = Box(node);
            var fontSize = categoryHeight >= 22 ? small : small - 2;
            var x = rect.Position.X + 6;
            if (IconRegistry.GetCategoryIcon(category.Name, 14) is { } icon)
            {
                DrawTextureRect(icon, new Rect2(new Vector2(x, rect.Position.Y + (rect.Size.Y - 14) / 2), new Vector2(14, 14)), false, Colors.White with { A = Fade(node) });
                x += 18;
            }
            Text(PoliticalBoardText.CategoryLabel(category), new Vector2(x, rect.Position.Y + rect.Size.Y / 2 + fontSize / 2f - 2),
                rect.End.X - x - groups.W * 0.42f - 6, fontSize, UiTheme.Text, node);
            if (_menus.TryGetValue(category.Name, out var menu))
                menu.Modulate = Colors.White with { A = Fade(node) };
        }
    }

    /// <summary>La clé de la case d'une catégorie : celle du bâtiment choisi dans son menu, sinon celle de la catégorie.</summary>
    private string CategoryKey(string category) =>
        _chosen.TryGetValue(category, out var id) ? BoardNode.Building(id) : BoardNode.Category(category);

    /// <summary>Les liens, en courbes : pâles, sauf ceux de l'élément actif (et rien d'autre quand un élément est actif).</summary>
    private void DrawLinks(PoliticalBoardView board, IReadOnlyList<BoardLinkView> links, string? active)
    {
        // L'épaisseur suit la valeur du lien, comparée aux autres liens de sa sorte.
        var max = links.GroupBy(l => l.Kind).ToDictionary(g => g.Key, g => System.Math.Max(1e-9, g.Max(l => l.Value)));

        foreach (var link in links.OrderBy(l => active is not null && (l.From == active || l.To == active)))
        {
            if (!_boxes.TryGetValue(link.From, out var from) || !_boxes.TryGetValue(link.To, out var to))
                continue;
            var lit = active is not null && (link.From == active || link.To == active);
            if (active is not null && !lit)
                continue;
            // Hors survol, seuls les besoins en manque sont tracés vers les besoins ; les liens des lois et des caisses vers
            // les bâtiments seulement au survol (ils relieraient presque tout).
            if (!lit && link.Kind == BoardLinkKind.GroupNeed && link.Share >= GameView.FullCoverage)
                continue;
            if (!lit && link.Kind is BoardLinkKind.LawBuilding or BoardLinkKind.BuildingFund)
                continue;

            var color = LinkColor(board, link);
            var alpha = lit ? 0.9f : link.Kind == BoardLinkKind.LawPole ? 0.08f : link.Kind is BoardLinkKind.GroupBuilding or BoardLinkKind.BuildingNeed ? 0.12f : 0.16f;
            var width = (float)(1 + 3 * System.Math.Sqrt(link.Value / max[link.Kind])) * (lit ? 1.4f : 1f);

            Vector2[] points;
            if (link.Kind == BoardLinkKind.GroupBuilding)
            {
                // Les groupes sont au-dessus des bâtiments, dans la même colonne : la courbe passe par la droite.
                var start = new Vector2(from.End.X, from.GetCenter().Y);
                var end = new Vector2(to.End.X, to.GetCenter().Y);
                points = SideCurve(start, end, 24 + System.Math.Abs(end.Y - start.Y) * 0.12f);
            }
            else
            {
                // Du bord droit de la source au bord gauche de la cible ; un poste du budget est à droite de son pôle.
                var leftwards = link.Kind == BoardLinkKind.BudgetPole;
                var start = leftwards ? new Vector2(from.Position.X, from.GetCenter().Y) : new Vector2(from.End.X, from.GetCenter().Y);
                var end = leftwards ? new Vector2(to.End.X, to.GetCenter().Y) : new Vector2(to.Position.X, to.GetCenter().Y);
                points = Curve(start, end);
            }
            if (link.Kind is BoardLinkKind.BudgetPole or BoardLinkKind.BuildingFund)
            {
                for (var i = 0; i + 1 < points.Length; i += 2)
                    DrawLine(points[i], points[i + 1], color with { A = alpha }, width, true);
            }
            else
            {
                DrawPolyline(points, color with { A = alpha }, width, true);
            }

            // Le sens de l'influence (17 décembre 2026) : la loi, le groupe et le bâtiment agissent sur la cible ; le pôle paie
            // la hausse du poste du budget, donc la flèche va du pôle au poste. Sans flèche : la part d'un besoin couverte pour
            // un groupe (une indication) et la caisse du propriétaire (l'argent va dans les deux sens : salaires et ventes).
            switch (link.Kind)
            {
                case BoardLinkKind.BudgetPole:
                    Arrowhead(points[1], points[0], color with { A = lit ? 0.95f : alpha * 1.5f }, width);
                    break;
                case BoardLinkKind.GroupNeed or BoardLinkKind.BuildingFund:
                    break;
                default:
                    Arrowhead(points[^2], points[^1], color with { A = lit ? 0.95f : alpha * 1.5f }, width);
                    break;
            }
        }
    }

    /// <summary>Une courbe qui part à droite de <paramref name="start"/> et revient à droite de <paramref name="end"/> (même colonne).</summary>
    private static Vector2[] SideCurve(Vector2 start, Vector2 end, float bulge)
    {
        var c1 = start + new Vector2(bulge, 0);
        var c2 = end + new Vector2(bulge, 0);
        var points = new Vector2[25];
        for (var i = 0; i <= 24; i++)
        {
            var t = i / 24f;
            var u = 1 - t;
            points[i] = u * u * u * start + 3 * u * u * t * c1 + 3 * u * t * t * c2 + t * t * t * end;
        }
        return points;
    }

    /// <summary>Une pointe de flèche pleine en <paramref name="tip"/>, dans la direction <paramref name="from"/> → <paramref name="tip"/>.</summary>
    private void Arrowhead(Vector2 from, Vector2 tip, Color color, float width)
    {
        var direction = (tip - from).Normalized();
        if (direction == Vector2.Zero)
            return;
        var length = 7 + width * 1.5f;
        var back = tip - direction * length;
        var side = new Vector2(-direction.Y, direction.X) * length * 0.5f;
        DrawColoredPolygon([tip, back + side, back - side], color);
    }

    /// <summary>La couleur d'une part couverte : rouge sous le seuil des alertes de faim, orange sous 100 %, vert sinon.</summary>
    private static Color NeedColor(double coverage) =>
        coverage < NationStatus.HungerThreshold ? UiTheme.Danger : coverage < GameView.FullCoverage ? UiTheme.Accent : UiTheme.Rising;

    private static Demos.Domain.Politics.Orientation Pole(PoliticalBoardView board, string node) =>
        board.Poles.FirstOrDefault(p => BoardNode.Pole(p.Pole) == node)?.Pole ?? board.Poles[0].Pole;

    /// <summary>Une courbe de Bézier horizontale, en 24 segments.</summary>
    private static Vector2[] Curve(Vector2 start, Vector2 end)
    {
        var handle = System.Math.Abs(end.X - start.X) * 0.45f * System.Math.Sign(end.X - start.X);
        var c1 = start + new Vector2(handle, 0);
        var c2 = end - new Vector2(handle, 0);
        var points = new Vector2[25];
        for (var i = 0; i <= 24; i++)
        {
            var t = i / 24f;
            var u = 1 - t;
            points[i] = u * u * u * start + 3 * u * u * t * c1 + 3 * u * t * t * c2 + t * t * t * end;
        }
        return points;
    }
}
