using System.Collections.Generic;
using System.Linq;
using Demos.Application;
using Godot;

namespace Demos.Game;

/// <summary>La disposition du schéma de la nation (17 décembre 2026).</summary>
public enum BoardLayout
{
    /// <summary>Un cercle coupé en secteurs, un par sorte d'élément, les liens en cordes (façon Democracy).</summary>
    Circle,

    /// <summary>Les quatre colonnes du premier tableau.</summary>
    Columns,
}

/// <summary>
/// Le cercle à secteurs et le zoom (17 décembre 2026, choix de l'utilisateur). Cercle : six secteurs teintés autour du
/// centre (Lois, Groupes, Bâtiments, Besoins, Économie, Pôles : les sortes qui se lient le plus sont voisines), chaque
/// élément une pastille sur une ellipse avec son nom vers l'extérieur, les liens en cordes qui passent près du centre.
/// Zoom : l'élément choisi au centre, ses voisins autour avec le chiffre du lien ; un clic sur un voisin le met au centre.
/// </summary>
public partial class PoliticalBoardCanvas
{
    private const float Dot = 6;

    private sealed record Sector(string Title, Color Tint);

    // L'ordre des secteurs, dans le sens des aiguilles d'une montre depuis le haut.
    private static readonly Sector[] Sectors =
    [
        new(PoliticalBoardText.Laws, new Color("#7f77dd")),
        new(PoliticalBoardText.Groups, new Color("#1d9e75")),
        new(PoliticalBoardText.Buildings, new Color("#4c8df6")),
        new(PoliticalBoardText.Needs, new Color("#2e8b57")),
        new(PoliticalBoardText.Economy, new Color("#d9a441")),
        new(PoliticalBoardText.Poles, new Color("#d85a30")),
    ];

    /// <summary>Un élément du cercle ou du zoom : sa clé, son secteur, son nom court et la couleur de sa pastille.</summary>
    private sealed record Item(string Key, int Sector, string Label, Color Color);

    /// <summary>Tous les éléments du schéma, secteur par secteur (un bâtiment choisi prend la place de sa catégorie).</summary>
    private List<Item> Items(PoliticalBoardView board)
    {
        var items = new List<Item>();
        foreach (var law in board.Laws.OrderBy(l => _domains.GetValueOrDefault(l.Domain, l.Domain)).ThenBy(l => l.Name))
            items.Add(new(BoardNode.Law(law.Id), 0, law.Name, law.Poles.Count > 0 ? UiTheme.PoleColor(law.Poles[0]) : UiTheme.Muted));
        foreach (var group in board.Groups)
            items.Add(new(BoardNode.Group(group.Name), 1, group.Name, group.Adhesion >= 0.5 ? UiTheme.Rising : UiTheme.Danger));
        foreach (var category in board.Categories)
        {
            var key = CategoryKey(category.Name);
            var label = board.BuildingOf(key) is { } building ? building.Name : PoliticalBoardText.CategoryLabel(category);
            items.Add(new(key, 2, label, UiTheme.OtherCommune));
        }
        foreach (var need in board.Needs)
            items.Add(new(BoardNode.Need(need.NeedId), 3, FlowText.NeedName(need.NeedId), need.Short > 0 ? UiTheme.Danger : UiTheme.Rising));
        foreach (var line in board.Budget)
            items.Add(new(BoardNode.Budget(line.Item), 4, PoliticalBoardText.ShortBudgetName(line.Item), UiTheme.PoleColor(line.Pole)));
        items.Add(new(BoardNode.Treasury, 4, $"{PoliticalBoardText.Treasury} {PoliticalBoardText.Money(board.Treasury.Balance)}",
            board.Treasury.Balance < 0 ? UiTheme.Danger : UiTheme.Accent));
        items.Add(new(BoardNode.CommuneFunds, 4, PoliticalBoardText.FundsLabel(board), UiTheme.CommuneOwned));
        foreach (var pole in board.Poles)
            items.Add(new(BoardNode.Pole(pole.Pole), 5, PoliticalBoardText.PoleLabel(pole), UiTheme.PoleColor(pole.Pole)));
        return items;
    }

    private void DrawCircle(PoliticalBoardView board)
    {
        var font = GetThemeDefaultFont();
        var small = GetThemeDefaultFontSize() - 3;
        var center = Size / 2;
        // Une ellipse : à pas d'angle égaux, les pastilles s'écartent en haut et en bas (où les noms sont côte à côte) et se
        // serrent sur les côtés (où ils sont l'un sous l'autre). La place pour les noms reste autour.
        var a = System.Math.Max(120, Size.X / 2 - 190);
        var b = System.Math.Max(100, Size.Y / 2 - 50);
        var items = Items(board);
        if (items.Count == 0)
            return;

        // Un pas vide entre deux secteurs, pour les séparer.
        var slots = items.Count + Sectors.Length;
        var step = Mathf.Tau / slots;
        var angles = new Dictionary<string, float>();
        var sectorRange = new Dictionary<int, (float From, float To)>();
        var slot = 0;
        foreach (var sector in items.GroupBy(i => i.Sector).OrderBy(g => g.Key))
        {
            var from = -Mathf.Pi / 2 + (slot - 0.5f) * step;
            foreach (var item in sector)
            {
                slot++;
                angles[item.Key] = -Mathf.Pi / 2 + slot * step;
            }
            sectorRange[sector.Key] = (from, -Mathf.Pi / 2 + (slot + 0.5f) * step);
            slot++;
        }
        Vector2 At(float angle, float scale = 1) => center + new Vector2(Mathf.Cos(angle) * a * scale, Mathf.Sin(angle) * b * scale);

        // Les secteurs teintés, et leur titre vers l'intérieur.
        foreach (var (sector, (from, to)) in sectorRange)
        {
            var points = new List<Vector2> { center };
            for (var i = 0; i <= 16; i++)
                points.Add(At(from + (to - from) * i / 16f, 1.06f));
            DrawColoredPolygon(points.ToArray(), Sectors[sector].Tint with { A = 0.07f });
            DrawLine(center, At(from, 1.06f), UiTheme.Border, 1);
            var title = Sectors[sector].Title;
            var titleWidth = font.GetStringSize(title, HorizontalAlignment.Left, -1, small).X;
            var place = At((from + to) / 2, 0.62f);
            DrawString(font, place - new Vector2(titleWidth / 2, -small / 2f), title, HorizontalAlignment.Left, -1, small, Sectors[sector].Tint with { A = 0.85f });
        }

        var active = Active;
        var shown = ShownLinks(board);
        var linked = active is null ? null : shown.Where(l => l.From == active || l.To == active).SelectMany(l => new[] { l.From, l.To }).Append(active).ToHashSet();
        float Fade(string node) => linked is null || linked.Contains(node) ? 1f : 0.25f;

        // Les liens en cordes : une courbe tirée vers le centre.
        var max = shown.GroupBy(l => l.Kind).ToDictionary(g => g.Key, g => System.Math.Max(1e-9, g.Max(l => l.Value)));
        foreach (var link in shown.OrderBy(l => active is not null && (l.From == active || l.To == active)))
        {
            if (!angles.TryGetValue(link.From, out var fromAngle) || !angles.TryGetValue(link.To, out var toAngle))
                continue;
            var lit = active is not null && (link.From == active || link.To == active);
            if (active is not null && !lit)
                continue;
            if (!lit && link.Kind is BoardLinkKind.LawBuilding or BoardLinkKind.BuildingFund)
                continue;
            if (!lit && link.Kind == BoardLinkKind.GroupNeed && link.Share >= GameView.FullCoverage)
                continue;
            var color = LinkColor(board, link) with { A = lit ? 0.9f : 0.07f };
            var width = (float)(1 + 3 * System.Math.Sqrt(link.Value / max[link.Kind])) * (lit ? 1.3f : 1f);
            var start = At(fromAngle);
            var end = At(toAngle);
            var control = center + ((start + end) / 2 - center) * 0.2f;
            start += (control - start).Normalized() * (Dot + 2);
            end += (control - end).Normalized() * (Dot + 2);
            var points = Quadratic(start, control, end);
            if (link.Kind is BoardLinkKind.BudgetPole or BoardLinkKind.BuildingFund)
                for (var i = 0; i + 1 < points.Length; i += 2)
                    DrawLine(points[i], points[i + 1], color, width, true);
            else
                DrawPolyline(points, color, width, true);
            if (lit)
                DrawArrow(link, points, color, width);
        }

        // Les pastilles et leurs noms, vers l'extérieur : à droite sur le côté droit, à gauche sur le côté gauche, au-dessus en
        // haut et au-dessous en bas (là, le nom se coupe à la place qu'il a).
        var spacingTop = a * step;
        var stagger = 0;
        // Les noms déjà posés : un nom du haut ou du bas s'en écarte.
        var placed = new List<Rect2>();
        foreach (var item in items)
        {
            var angle = angles[item.Key];
            var at = At(angle);
            var fade = Fade(item.Key);
            var isActive = item.Key == active;
            DrawCircle(at, Dot + (isActive ? 2 : 0), item.Color with { A = fade });
            if (item.Key == Selected)
                DrawArc(at, Dot + 4, 0, Mathf.Tau, 24, UiTheme.Accent, 2, true);
            var color = (isActive ? UiTheme.Accent : UiTheme.Text) with { A = fade };
            var cos = Mathf.Cos(angle);
            var sin = Mathf.Sin(angle);
            Rect2 hit;
            if (System.Math.Abs(cos) > 0.35f)
            {
                // Sur les côtés, le nom prend la place qui reste jusqu'au bord ; trop long, il passe sur deux lignes.
                var room = cos > 0 ? Size.X - (at.X + Dot + 5) - 4 : at.X - Dot - 5 - 4;
                var width = System.Math.Max(120, System.Math.Min(260, room));
                var lines = WrapLabel(font, item.Label, width, small);
                var textWidth = lines.Max(l => System.Math.Min(width, font.GetStringSize(l, HorizontalAlignment.Left, -1, small).X));
                var x = cos > 0 ? at.X + Dot + 5 : at.X - Dot - 5 - textWidth;
                var lineHeight = small + 2;
                var firstY = at.Y + small / 2f - 2 - (lines.Count - 1) * lineHeight / 2f;
                for (var i = 0; i < lines.Count; i++)
                    DrawString(font, new Vector2(cos > 0 ? x : x + textWidth - System.Math.Min(width, font.GetStringSize(lines[i], HorizontalAlignment.Left, -1, small).X), firstY + i * lineHeight),
                        lines[i], HorizontalAlignment.Left, width, small, color, TextServer.JustificationFlag.None);
                var half = 9 + (lines.Count - 1) * lineHeight / 2f;
                placed.Add(new Rect2(x - 3, firstY - small, textWidth + 6, lines.Count * lineHeight + 4));
                hit = new Rect2(System.Math.Min(x, at.X - Dot), at.Y - half, textWidth + Dot * 2 + 5, half * 2);
            }
            else
            {
                // En haut et en bas, un nom sur deux part un cran plus loin ; s'il touche encore un nom déjà posé (la pente de
                // l'ellipse rapproche deux crans voisins), il s'écarte d'un cran de plus, au plus quatre (corrigé le
                // 22 décembre 2026 : « Loi d'extension » et « Quotas d'extraction » se chevauchaient).
                var width = System.Math.Max(50, spacingTop * 2 - 8);
                var textWidth = System.Math.Min(width, font.GetStringSize(item.Label, HorizontalAlignment.Left, -1, small).X);
                var rowStep = small + 4;
                float BaseLine(int level) => sin < 0 ? at.Y - Dot - 5 - level * rowStep : at.Y + Dot + small + 3 + level * rowStep;
                Rect2 TextRect(float baseLine) => new(at.X - textWidth / 2 - 3, baseLine - small, textWidth + 6, small + 4);
                var level = stagger++ % 2;
                while (level < 4 && placed.Any(r => r.Intersects(TextRect(BaseLine(level)))))
                    level++;
                var y = BaseLine(level);
                placed.Add(TextRect(y));
                if (level > 0)
                    DrawLine(at + new Vector2(0, sin < 0 ? -Dot : Dot), new Vector2(at.X, sin < 0 ? y + 3 : y - small), UiTheme.Border with { A = fade }, 1);
                DrawString(font, new Vector2(at.X - textWidth / 2, y), item.Label, HorizontalAlignment.Left, width, small, color,
                    TextServer.JustificationFlag.None);
                var top = sin < 0 ? y - small - 2 : at.Y - Dot;
                var bottom = sin < 0 ? at.Y + Dot : y + 4;
                hit = new Rect2(at.X - textWidth / 2, top, textWidth, bottom - top);
            }
            _boxes[item.Key] = hit.Merge(new Rect2(at - new Vector2(Dot + 2, Dot + 2), new Vector2(Dot * 2 + 4, Dot * 2 + 4)));
        }
    }

    private void DrawZoom(PoliticalBoardView board)
    {
        var font = GetThemeDefaultFont();
        var size = GetThemeDefaultFontSize();
        var small = size - 3;
        var center = Size / 2;
        var items = Items(board).ToDictionary(i => i.Key);
        if (Selected is not { } focus || !items.TryGetValue(focus, out var middle))
        {
            var hint = PoliticalBoardText.ZoomHint;
            var hintWidth = font.GetStringSize(hint, HorizontalAlignment.Left, -1, size).X;
            DrawString(font, center - new Vector2(hintWidth / 2, 0), hint, HorizontalAlignment.Left, -1, size, UiTheme.Muted);
            return;
        }

        var links = ShownLinks(board).Where(l => l.From == focus || l.To == focus).ToList();
        var neighbours = links.Select(l => l.From == focus ? l.To : l.From).Distinct()
            .Where(items.ContainsKey).Select(k => items[k]).OrderBy(i => i.Sector).ThenBy(i => i.Label).ToList();

        // Le centre.
        var middleSize = new Vector2(260, 46);
        var middleRect = new Rect2(center - middleSize / 2, middleSize);

        // Les voisins sur une ellipse, à pas d'angle égaux depuis le haut.
        var a = System.Math.Max(160, Size.X / 2 - 110);
        var b = System.Math.Max(110, Size.Y / 2 - 30);
        // À intervalles égaux le long de l'ellipse (à angles égaux, les cases se chevaucheraient en haut et en bas).
        var places = AlongEllipse(center, a, b, neighbours.Count);
        var rects = new Dictionary<string, Rect2>();
        for (var i = 0; i < neighbours.Count; i++)
        {
            // Une case est aussi large que ses voisines le permettent : large sur les côtés (elles sont l'une sous l'autre),
            // étroite en haut et en bas (elles sont côte à côte).
            var width = 210f;
            foreach (var j in new[] { i - 1, i + 1 })
            {
                var other = places[(j + places.Count) % places.Count];
                if (j != i && (j + places.Count) % places.Count != i && System.Math.Abs(other.Y - places[i].Y) < 40)
                    width = System.Math.Min(width, System.Math.Abs(other.X - places[i].X) - 10);
            }
            width = System.Math.Max(96, width);
            rects[neighbours[i].Key] = new Rect2(places[i] - new Vector2(width / 2, 17), new Vector2(width, 34));
        }

        // Les liens, droits, du bord d'une case au bord de l'autre.
        var max = links.GroupBy(l => l.Kind).ToDictionary(g => g.Key, g => System.Math.Max(1e-9, g.Max(l => l.Value)));
        foreach (var link in links)
        {
            var other = link.From == focus ? link.To : link.From;
            if (!rects.TryGetValue(other, out var otherRect))
                continue;
            var lit = _hovered is null || _hovered == other || _hovered == focus;
            var color = LinkColor(board, link) with { A = lit ? 0.9f : 0.2f };
            var width = (float)(1.5 + 3 * System.Math.Sqrt(link.Value / max[link.Kind]));
            var fromRect = link.From == focus ? middleRect : otherRect;
            var toRect = link.From == focus ? otherRect : middleRect;
            var start = EdgePoint(fromRect, toRect.GetCenter());
            var end = EdgePoint(toRect, fromRect.GetCenter());
            var points = new[] { start, start.Lerp(end, 0.5f), end };
            if (link.Kind is BoardLinkKind.BudgetPole or BoardLinkKind.BuildingFund)
            {
                var dashes = Quadratic(start, (start + end) / 2, end);
                for (var i = 0; i + 1 < dashes.Length; i += 2)
                    DrawLine(dashes[i], dashes[i + 1], color, width, true);
            }
            else
            {
                DrawLine(start, end, color, width, true);
            }
            DrawArrow(link, points, color, width);
        }

        // Les cases : le centre, puis chaque voisin avec le chiffre de son lien.
        void Chip(Rect2 rect, Item item, string? figure, bool isMiddle)
        {
            var hovered = _hovered == item.Key;
            DrawRect(rect, hovered ? UiTheme.Hover : UiTheme.Raised, filled: true);
            DrawRect(rect, isMiddle ? UiTheme.Accent : Sectors[item.Sector].Tint with { A = 0.7f }, filled: false, width: isMiddle ? 2 : 1);
            DrawCircle(rect.Position + new Vector2(10, rect.Size.Y / 2), 4, item.Color);
            var fontSize = isMiddle ? size : small;
            var textWidth = rect.Size.X - 24;
            var nameY = figure is null ? rect.Position.Y + rect.Size.Y / 2 + fontSize / 2f - 2 : rect.Position.Y + fontSize + 3;
            DrawString(font, new Vector2(rect.Position.X + 18, nameY), item.Label, HorizontalAlignment.Left, textWidth, fontSize, UiTheme.Text,
                TextServer.JustificationFlag.None);
            if (figure is not null)
                DrawString(font, new Vector2(rect.Position.X + 18, rect.End.Y - 5), figure, HorizontalAlignment.Left, textWidth, small - 1, UiTheme.Muted,
                    TextServer.JustificationFlag.None);
            _boxes[item.Key] = rect;
        }

        Chip(middleRect, middle, neighbours.Count == 0 ? PoliticalBoardText.NoLink : $"{neighbours.Count} lien(s)", isMiddle: true);
        foreach (var neighbour in neighbours)
        {
            var figures = links.Where(l => l.From == neighbour.Key || l.To == neighbour.Key).Select(PoliticalBoardText.LinkFigure);
            Chip(rects[neighbour.Key], neighbour, string.Join(" · ", figures), isMiddle: false);
        }
    }

    /// <summary><paramref name="count"/> points à intervalles égaux le long d'une ellipse, depuis le haut, dans le sens des aiguilles d'une montre.</summary>
    private static List<Vector2> AlongEllipse(Vector2 center, float a, float b, int count)
    {
        const int samples = 720;
        var points = new Vector2[samples + 1];
        var lengths = new float[samples + 1];
        for (var i = 0; i <= samples; i++)
        {
            var angle = -Mathf.Pi / 2 + Mathf.Tau * i / samples;
            points[i] = center + new Vector2(Mathf.Cos(angle) * a, Mathf.Sin(angle) * b);
            if (i > 0)
                lengths[i] = lengths[i - 1] + points[i].DistanceTo(points[i - 1]);
        }
        var result = new List<Vector2>();
        var j = 0;
        for (var k = 0; k < count; k++)
        {
            var target = lengths[samples] * k / count;
            while (j < samples && lengths[j + 1] < target)
                j++;
            result.Add(points[j]);
        }
        return result;
    }

    /// <summary>La couleur d'un lien, la même dans toutes les dispositions.</summary>
    private static Color LinkColor(PoliticalBoardView board, BoardLinkView link) => link.Kind switch
    {
        BoardLinkKind.LawGroup => link.Share >= 0.5 ? UiTheme.Rising : UiTheme.Danger,
        BoardLinkKind.LawPole or BoardLinkKind.GroupPole or BoardLinkKind.BudgetPole => UiTheme.PoleColor(Pole(board, link.To)),
        // Le travail des groupes, en bleu ; une loi qui vise des bâtiments, en clair ; la production pour un besoin, en vert des
        // besoins ; la caisse du propriétaire, à sa couleur (comme le mode de carte Propriétaire).
        BoardLinkKind.GroupBuilding => UiTheme.OtherCommune,
        BoardLinkKind.LawBuilding => UiTheme.Text,
        BoardLinkKind.BuildingNeed => UiTheme.ModeNeeds,
        BoardLinkKind.BuildingFund => UiTheme.OwnerColor(Demos.Domain.Politics.Ownership.Public, link.To == BoardNode.Treasury),
        _ => NeedColor(link.Share),
    };

    /// <summary>
    /// La flèche d'un lien tracé de sa source (premier point) à sa cible (dernier point) : à la cible, sauf pour un poste du
    /// budget (le pôle paie sa hausse : à la source) ; sans flèche pour la part d'un besoin et la caisse du propriétaire.
    /// </summary>
    private void DrawArrow(BoardLinkView link, Vector2[] points, Color color, float width)
    {
        switch (link.Kind)
        {
            case BoardLinkKind.BudgetPole:
                Arrowhead(points[1], points[0], color with { A = System.Math.Max(color.A, 0.6f) }, width);
                break;
            case BoardLinkKind.GroupNeed or BoardLinkKind.BuildingFund:
                break;
            default:
                Arrowhead(points[^2], points[^1], color with { A = System.Math.Max(color.A, 0.6f) }, width);
                break;
        }
    }

    /// <summary>
    /// Le nom d'une pastille en une ligne s'il tient dans <paramref name="width"/>, sinon en deux, coupé à l'espace qui
    /// équilibre le mieux les deux lignes (un nom de groupe comme « Professions intermédiaires libérales »).
    /// </summary>
    private static List<string> WrapLabel(Font font, string label, float width, int size)
    {
        float Width(string text) => font.GetStringSize(text, HorizontalAlignment.Left, -1, size).X;
        if (Width(label) <= width || !label.Contains(' '))
            return [label];
        var best = (First: label, Second: "", Longest: float.MaxValue);
        for (var i = label.IndexOf(' '); i >= 0; i = label.IndexOf(' ', i + 1))
        {
            var first = label[..i];
            var second = label[(i + 1)..];
            var longest = System.Math.Max(Width(first), Width(second));
            if (longest < best.Longest)
                best = (first, second, longest);
        }
        return [best.First, best.Second];
    }

    /// <summary>Le point du bord de <paramref name="rect"/> sur la droite qui va de son centre vers <paramref name="toward"/>.</summary>
    private static Vector2 EdgePoint(Rect2 rect, Vector2 toward)
    {
        var c = rect.GetCenter();
        var d = toward - c;
        if (d == Vector2.Zero)
            return c;
        var half = rect.Size / 2;
        var scale = System.Math.Min(d.X == 0 ? float.MaxValue : half.X / System.Math.Abs(d.X), d.Y == 0 ? float.MaxValue : half.Y / System.Math.Abs(d.Y));
        return c + d * scale;
    }

    /// <summary>Une courbe de Bézier quadratique, en 24 segments.</summary>
    private static Vector2[] Quadratic(Vector2 start, Vector2 control, Vector2 end)
    {
        var points = new Vector2[25];
        for (var i = 0; i <= 24; i++)
        {
            var t = i / 24f;
            var u = 1 - t;
            points[i] = u * u * start + 2 * u * t * control + t * t * end;
        }
        return points;
    }
}
