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

    public void SetBoard(PoliticalBoardView board, IReadOnlyDictionary<string, string> domains)
    {
        _board = board;
        _domains = domains;
        // Un élément qui n'est plus sur le tableau (loi abrogée, autre commune) n'est plus choisi.
        if (Selected is not null && !Contains(board, Selected))
        {
            Selected = null;
            SelectionChanged?.Invoke(null);
        }
        QueueRedraw();
    }

    /// <summary>Choisit un élément comme d'un clic (essai « --tableau &lt;clé&gt; »), s'il est sur le tableau.</summary>
    public void Select(string node)
    {
        if (_board is null || !Contains(_board, node))
            return;
        Selected = node;
        QueueRedraw();
        SelectionChanged?.Invoke(node);
    }

    private static bool Contains(PoliticalBoardView board, string node) =>
        node == BoardNode.Treasury
        || board.Laws.Any(l => BoardNode.Law(l.Id) == node)
        || board.Groups.Any(g => BoardNode.Group(g.Name) == node)
        || board.Poles.Any(p => BoardNode.Pole(p.Pole) == node)
        || board.Needs.Any(n => BoardNode.Need(n.NeedId) == node)
        || board.Budget.Any(b => BoardNode.Budget(b.Item) == node);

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

        // Groupes.
        var groupHeight = board.Groups.Count == 0 ? 0 : System.Math.Clamp((bottom - Header) / board.Groups.Count - Gap, 22, 46);
        y = Header;
        foreach (var group in board.Groups)
        {
            _boxes[BoardNode.Group(group.Name)] = new Rect2(groups.X, y, groups.W, groupHeight);
            y += groupHeight + Gap;
        }

        // Pôles en haut, besoins dessous.
        const float poleHeight = 26;
        y = Header;
        foreach (var pole in board.Poles)
        {
            _boxes[BoardNode.Pole(pole.Pole)] = new Rect2(poles.X, y, poles.W, poleHeight);
            y += poleHeight + Gap;
        }
        var needsTitle = y + 22;
        var needHeight = board.Needs.Count == 0 ? 0 : System.Math.Clamp((bottom - needsTitle - 4) / board.Needs.Count - Gap, 14, 24);
        y = needsTitle + 6;
        foreach (var need in board.Needs.OrderBy(n => n.Coverage))
        {
            _boxes[BoardNode.Need(need.NeedId)] = new Rect2(poles.X, y, poles.W, needHeight);
            y += needHeight + Gap;
        }

        // Budget en haut, trésor dessous.
        const float budgetHeight = 38;
        y = Header;
        foreach (var line in board.Budget)
        {
            _boxes[BoardNode.Budget(line.Item)] = new Rect2(budget.X, y, budget.W, budgetHeight);
            y += budgetHeight + Gap;
        }
        var treasuryTitle = y + 22;
        _boxes[BoardNode.Treasury] = new Rect2(budget.X, treasuryTitle + 6, budget.W, board.Treasury.CommuneFund is null ? 38 : 54);

        // Ce qui est éclairé : l'élément actif et ceux qui lui sont liés.
        var active = Active;
        var linked = active is null ? null : board.LinksOf(active).SelectMany(l => new[] { l.From, l.To }).Append(active).ToHashSet();

        DrawLinks(board, active);

        foreach (var (text, headY) in domainHeads)
            DrawString(font, new Vector2(laws.X, headY), text.ToUpperInvariant(), HorizontalAlignment.Left, laws.W, small - 1, UiTheme.Muted);
        DrawString(font, new Vector2(poles.X, needsTitle), PoliticalBoardText.Needs, HorizontalAlignment.Left, -1, size - 1, UiTheme.Accent);
        DrawString(font, new Vector2(budget.X, treasuryTitle), PoliticalBoardText.Treasury, HorizontalAlignment.Left, -1, size - 1, UiTheme.Accent);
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
            Text($"{FlowText.NeedName(need.NeedId)}  {need.Coverage:P0}", rect.Position + new Vector2(6, rect.Size.Y / 2 + fontSize / 2f - 2),
                rect.Size.X - 12, fontSize, need.Coverage < 0.8 ? UiTheme.Danger : UiTheme.Text, node);
            Bar(rect, need.Coverage, UiTheme.ModeNeeds, node);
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
            if (treasury.CommuneFund is { } fund)
                Text($"Caisse : {fund:N0}", rect.Position + new Vector2(6, 47), rect.Size.X - 12, small - 1, fund <= 0 ? UiTheme.Danger : UiTheme.Muted, node);
        }
    }

    /// <summary>Les liens, en courbes : pâles, sauf ceux de l'élément actif (et rien d'autre quand un élément est actif).</summary>
    private void DrawLinks(PoliticalBoardView board, string? active)
    {
        // L'épaisseur suit la valeur du lien, comparée aux autres liens de sa sorte.
        var max = board.Links.GroupBy(l => l.Kind).ToDictionary(g => g.Key, g => System.Math.Max(1e-9, g.Max(l => l.Value)));

        foreach (var link in board.Links.OrderBy(l => active is not null && (l.From == active || l.To == active)))
        {
            if (!_boxes.TryGetValue(link.From, out var from) || !_boxes.TryGetValue(link.To, out var to))
                continue;
            var lit = active is not null && (link.From == active || link.To == active);
            if (active is not null && !lit)
                continue;

            var color = link.Kind switch
            {
                BoardLinkKind.LawGroup => link.Share >= 0.5 ? UiTheme.Rising : UiTheme.Danger,
                BoardLinkKind.LawPole or BoardLinkKind.GroupPole or BoardLinkKind.BudgetPole => UiTheme.PoleColor(Pole(board, link.To)),
                _ => UiTheme.ModeNeeds,
            };
            var alpha = lit ? 0.9f : link.Kind == BoardLinkKind.LawPole ? 0.08f : 0.16f;
            var width = (float)(1 + 3 * System.Math.Sqrt(link.Value / max[link.Kind])) * (lit ? 1.4f : 1f);

            // Du bord droit de la source au bord gauche de la cible ; un poste du budget est à droite de son pôle.
            var leftwards = link.Kind == BoardLinkKind.BudgetPole;
            var start = leftwards ? new Vector2(from.Position.X, from.GetCenter().Y) : new Vector2(from.End.X, from.GetCenter().Y);
            var end = leftwards ? new Vector2(to.End.X, to.GetCenter().Y) : new Vector2(to.Position.X, to.GetCenter().Y);
            var points = Curve(start, end);
            if (link.Kind == BoardLinkKind.BudgetPole)
            {
                for (var i = 0; i + 1 < points.Length; i += 2)
                    DrawLine(points[i], points[i + 1], color with { A = alpha }, width, true);
            }
            else
            {
                DrawPolyline(points, color with { A = alpha }, width, true);
            }

            // Le sens de l'influence (17 décembre 2026) : la loi et le groupe agissent sur la cible ; le pôle paie la hausse
            // du poste du budget, donc la flèche va du pôle au poste ; le besoin le moins couvert n'est qu'une indication.
            switch (link.Kind)
            {
                case BoardLinkKind.BudgetPole:
                    Arrowhead(points[1], points[0], color with { A = lit ? 0.95f : alpha * 1.5f }, width);
                    break;
                case BoardLinkKind.GroupNeed:
                    break;
                default:
                    Arrowhead(points[^2], points[^1], color with { A = lit ? 0.95f : alpha * 1.5f }, width);
                    break;
            }
        }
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
