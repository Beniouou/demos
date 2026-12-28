using System.Collections.Generic;
using Godot;
using Orientation = Demos.Domain.Politics.Orientation;
using Ownership = Demos.Domain.Politics.Ownership;

namespace Demos.Game;

/// <summary>
/// Thème commun de l'interface du joueur : couleurs, tailles et styles des boutons, panneaux et onglets.
/// Tous les écrans le partagent, pour que chaque menu ait le même aspect.
/// </summary>
public static class UiTheme
{
    public static readonly Color Background = new("#14171c");
    public static readonly Color Surface = new("#1d2128");
    public static readonly Color Raised = new("#262b34");
    public static readonly Color Hover = new("#303744");
    public static readonly Color Border = new("#363d4a");
    public static readonly Color Text = new("#e6e8ec");
    public static readonly Color Muted = new("#9aa1ad");
    public static readonly Color Accent = new("#d9a441");
    public static readonly Color Danger = new("#e5484d");
    /// <summary>Une tendance qui monte (flèches de la barre du haut) ; une qui baisse prend <see cref="Danger"/>.</summary>
    public static readonly Color Rising = new("#46a758");

    // Les terres altérées sur la carte (28 décembre 2026) : usée en orange, très usée en rouge, en régénération un contour vert.
    public static readonly Color LandWorn = new("#e8730c");
    public static readonly Color LandVeryWorn = new("#d0222a");
    public static readonly Color LandRegenerating = new("#1f9d3d");

    /// <summary>
    /// La couleur d'une terre selon son état et les seuils des alertes : orange de plus en plus marqué jusqu'au premier seuil,
    /// orange franc, puis rouge au second ; transparente si elle est intacte.
    /// </summary>
    public static Color LandWearColor(double state, (double Worn, double VeryWorn) thresholds) =>
        state >= 1 ? Colors.Transparent
        : state <= thresholds.VeryWorn ? new Color(LandVeryWorn, 0.7f)
        : state <= thresholds.Worn ? new Color(LandWorn, 0.7f)
        : new Color(LandWorn, 0.15f + 0.3f * (float)((1 - state) / (1 - thresholds.Worn)));

    /// <summary>La flèche courte d'une tendance : petite, pour que la barre du haut tienne en 1600 px.</summary>
    public static Label TrendArrow()
    {
        var label = new Label { MouseFilter = Control.MouseFilterEnum.Ignore, VerticalAlignment = VerticalAlignment.Center };
        label.AddThemeFontSizeOverride("font_size", FontSize - 4);
        return label;
    }

    /// <summary>Le fond de la bande d'alertes et de la liste du suivi (16 décembre 2026).</summary>
    public static StyleBoxFlat StatusPanel()
    {
        var box = new StyleBoxFlat { BgColor = Surface, BorderColor = Border, ContentMarginLeft = 8, ContentMarginRight = 8,
            ContentMarginTop = 3, ContentMarginBottom = 3 };
        box.BorderWidthBottom = 1;
        return box;
    }

    /// <summary>La liste du suivi dépliée par-dessus la carte : fond presque opaque, bord fin, coins arrondis (16 décembre 2026).</summary>
    public static StyleBoxFlat TrackerOverlay()
    {
        var box = new StyleBoxFlat
        {
            BgColor = new Color(Surface, 0.92f),
            BorderColor = Border,
            ContentMarginLeft = 10, ContentMarginRight = 10, ContentMarginTop = 8, ContentMarginBottom = 8,
            ShadowColor = new Color(0, 0, 0, 0.35f),
            ShadowSize = 6,
        };
        box.SetBorderWidthAll(1);
        box.SetCornerRadiusAll(6);
        return box;
    }

    /// <summary>
    /// La pastille du lieu, à droite de l'en-tête du panneau (forme des menus, 22 décembre 2026) : « Toute la nation » ou le
    /// nom de la commune, la même sur toutes les pages qui dépendent d'un lieu.
    /// </summary>
    public static StyleBoxFlat PlacePill()
    {
        var box = new StyleBoxFlat
        {
            BgColor = Raised,
            BorderColor = new Color(Accent, 0.6f),
            ContentMarginLeft = 6, ContentMarginRight = 6, ContentMarginTop = 2, ContentMarginBottom = 2,
        };
        box.SetBorderWidthAll(1);
        box.SetCornerRadiusAll(20);
        return box;
    }

    /// <summary>Le fond d'un volet de la barre du haut : opaque, pour rester lisible sur la carte (26 décembre 2026).</summary>
    public static StyleBoxFlat BarPopup()
    {
        var box = TrackerOverlay();
        box.BgColor = Surface;
        return box;
    }

    /// <summary>La pastille d'un logo d'alerte : rouge sombre, bord rouge, coins arrondis (16 décembre 2026).</summary>
    public static StyleBoxFlat AlertBadge(bool hover)
    {
        var box = new StyleBoxFlat
        {
            BgColor = hover ? new Color("#7a2a2e") : new Color("#5a1f22"),
            BorderColor = Danger,
            ContentMarginLeft = 6, ContentMarginRight = 6, ContentMarginTop = 4, ContentMarginBottom = 4,
            CornerRadiusTopLeft = 8, CornerRadiusTopRight = 8, CornerRadiusBottomLeft = 8, CornerRadiusBottomRight = 8,
            ShadowColor = new Color(0, 0, 0, 0.5f), ShadowSize = 3,
        };
        box.SetBorderWidthAll(2);
        return box;
    }

    /// <summary>La couleur d'un mode de carte pour une part de 0 à 1 : du pâle au franc, dans la teinte du mode.</summary>
    public static Color ModeColor(Color hue, double share) =>
        new Color("#e9e4d6").Lerp(hue, (float)System.Math.Clamp(share, 0, 1));

    // Les teintes des modes de carte : rouge pour le chômage, vert pour les besoins, or pour la légitimité.
    public static readonly Color ModeUnemployment = new("#c0392b");
    public static readonly Color ModeNeeds = new("#2e8b57");
    public static readonly Color ModeLegitimacy = new("#b8860b");

    /// <summary>La couleur d'un bâtiment de la commune (public communal) : distincte de l'État (rouge), du privé et des SCOP.</summary>
    public static readonly Color CommuneOwned = new("#2f8f83");

    /// <summary>La couleur du propriétaire réel : État, commune, SCOP ou privé (mode de carte Propriétaire).</summary>
    public static Color OwnerColor(Ownership ownership, bool stateOwned) =>
        ownership == Ownership.Public && !stateOwned ? CommuneOwned : OwnershipColor(ownership);

    /// <summary>Montre une tendance sur sa flèche : verte si elle monte, rouge si elle baisse, discrète si stable ou inconnue.</summary>
    /// <param name="upIsBad">Vrai pour un chiffre qu'on veut voir baisser (le chômage, 22 décembre 2026) : ▲ rouge, ▼ vert.</param>
    public static void ShowTrend(Label arrow, TrendText.Direction? direction, bool upIsBad = false)
    {
        arrow.Text = direction is { } d ? TrendText.Arrow(d) : "";
        arrow.AddThemeColorOverride("font_color", direction switch
        {
            TrendText.Direction.Up => upIsBad ? Danger : Rising,
            TrendText.Direction.Down => upIsBad ? Rising : Danger,
            _ => Muted,
        });
    }

    // Couleurs des pôles idéologiques, reprises du schéma de fonctionnement.
    private static readonly Dictionary<string, Color> PoleColors = new()
    {
        ["EG"] = new("#e5484d"),
        ["SE"] = new("#4c8df6"),
        ["PO"] = new("#f76808"),
        ["EC"] = new("#30a46c"),
        ["CO"] = new("#9a6ce0"),
        ["LI"] = new("#f5c542"),
    };

    /// <summary>
    /// La couleur d'un rang social, la même sur toutes les pages (décidé le 22 décembre 2026) : ouvriers turquoise,
    /// professions intermédiaires rose, cadres ivoire. Aucune n'est la teinte d'un pôle.
    /// </summary>
    public static Color RankColor(Demos.Domain.Population.Rank rank) => rank switch
    {
        Demos.Domain.Population.Rank.Workers => WorkersRank,
        Demos.Domain.Population.Rank.Intermediate => IntermediateRank,
        _ => ExecutivesRank,
    };

    private static readonly Color WorkersRank = new("#45d0e0");
    private static readonly Color IntermediateRank = new("#f28cc8");
    private static readonly Color ExecutivesRank = new("#f2ead6");

    // Couleurs des courbes et des barres d'un graphique (une par commune, une par besoin…), distinctes sur le fond sombre.
    private static readonly Color[] SeriesColors =
    [
        new("#d9a441"), new("#4c8df6"), new("#30a46c"), new("#e5484d"), new("#9a6ce0"), new("#3dd6b5"),
        new("#f08a4b"), new("#c4c9d2"),
    ];

    /// <summary>La couleur de la série n° <paramref name="index"/> d'un graphique ; au-delà de huit, les couleurs reviennent.</summary>
    public static Color SeriesColor(int index) => SeriesColors[index % SeriesColors.Length];

    /// <summary>Le bleu des groupes et de leurs liens dans le Schéma de la nation.</summary>
    public static readonly Color OtherCommune = new("#4c8df6");

    // Dans les schémas de production, la couleur ne dit que le propriétaire (22 décembre 2026) : le lieu se lit à la forme du
    // cadre, gris clair, et les matières manquantes à un triangle « ! ». Avant, le cadre bleu (autre commune) se confondait
    // avec le bleu du privé, et le cadre orange (matières manquantes) avec le jaune des SCOP.

    /// <summary>
    /// Le cadre d'un bout de flux hors de la commune : pointillés dans une autre commune de la même préfecture, trait
    /// plein dans une autre préfecture ; rien dans la même commune.
    /// </summary>
    public static void DrawRelationFrame(CanvasItem canvas, Rect2 rect, Demos.Application.PlaceRelation relation, float alpha = 1)
    {
        var color = RelationFrame with { A = alpha };
        if (relation == Demos.Application.PlaceRelation.OtherPrefecture)
        {
            canvas.DrawRect(rect, color, filled: false, width: 2);
        }
        else if (relation == Demos.Application.PlaceRelation.OtherCommune)
        {
            var (topRight, bottomLeft) = (new Vector2(rect.End.X, rect.Position.Y), new Vector2(rect.Position.X, rect.End.Y));
            foreach (var (from, to) in new[] { (rect.Position, topRight), (topRight, rect.End), (rect.End, bottomLeft), (bottomLeft, rect.Position) })
                canvas.DrawDashedLine(from, to, color, 2, 5);
        }
    }

    private static readonly Color RelationFrame = new("#c4c9d2");

    /// <summary>Le triangle « ! » d'un bâtiment dont les matières ont manqué, centré sur un point.</summary>
    public static void DrawShortageMark(CanvasItem canvas, Vector2 center, float alpha = 1)
    {
        canvas.DrawColoredPolygon([center + new Vector2(0, -11), center + new Vector2(12, 9), center + new Vector2(-12, 9)], Background with { A = alpha });
        canvas.DrawColoredPolygon([center + new Vector2(0, -8), center + new Vector2(9, 7), center + new Vector2(-9, 7)], Accent with { A = alpha });
        canvas.DrawRect(new Rect2(center + new Vector2(-1, -3), new Vector2(2, 5)), Background with { A = alpha });
        canvas.DrawRect(new Rect2(center + new Vector2(-1, 3.5f), new Vector2(2, 2)), Background with { A = alpha });
    }

    /// <summary>Une entrée de légende : un petit dessin, puis son nom.</summary>
    public static HBoxContainer LegendMark(Vector2 size, System.Action<Control> draw, string name)
    {
        var item = new HBoxContainer();
        item.AddThemeConstantOverride("separation", 6);
        var mark = new Control { CustomMinimumSize = size, SizeFlagsVertical = Control.SizeFlags.ShrinkCenter, MouseFilter = Control.MouseFilterEnum.Ignore };
        mark.Draw += () => draw(mark);
        item.AddChild(mark);
        item.AddChild(Caption(name));
        return item;
    }

    /// <summary>
    /// La légende des cadres : autre commune, autre préfecture. Elle passe à la ligne quand la place manque (le panneau a
    /// une largeur fixe depuis le 22 décembre 2026).
    /// </summary>
    public static HFlowContainer RelationLegend()
    {
        var legend = new HFlowContainer();
        legend.AddThemeConstantOverride("h_separation", 14);
        foreach (var (relation, name) in new[]
                 {
                     (Demos.Application.PlaceRelation.OtherCommune, "cadre en pointillés : autre commune"),
                     (Demos.Application.PlaceRelation.OtherPrefecture, "cadre plein : autre préfecture"),
                 })
            legend.AddChild(LegendMark(new Vector2(26, 14), mark => DrawRelationFrame(mark, new Rect2(1, 1, 24, 12), relation), name));
        return legend;
    }

    public const int FontSize = 15;
    public const int TitleSize = 19;

    public static Color PoleColor(Orientation pole) => PoleColors.GetValueOrDefault(pole.Code, Muted);

    // Couleurs du propriétaire d'un bâtiment : rouge pour l'État, jaune pour une SCOP, bleu pour le privé, dans des
    // teintes plus sombres que celles des pôles (EG, LI, SE) pour ne pas les confondre.
    private static readonly Color StateOwned = new("#a33a2c");
    private static readonly Color CooperativeOwned = new("#c09a2a");
    private static readonly Color PrivatelyOwned = new("#3a5fa8");

    public static Color OwnershipColor(Ownership ownership) => ownership switch
    {
        Ownership.Public => StateOwned,
        Ownership.Cooperative => CooperativeOwned,
        _ => PrivatelyOwned,
    };

    /// <summary>La légende des propriétaires : « ■ État  ■ SCOP  ■ Privé ».</summary>
    public static HBoxContainer OwnershipLegend()
    {
        var legend = new HBoxContainer();
        legend.AddThemeConstantOverride("separation", 6);
        foreach (var (ownership, name) in new[] { (Ownership.Public, "État"), (Ownership.Cooperative, "SCOP"), (Ownership.Private, "Privé") })
        {
            legend.AddChild(new TextureRect { Texture = Square(OwnershipColor(ownership), 12, 12), StretchMode = TextureRect.StretchModeEnum.KeepCentered });
            legend.AddChild(Caption(name));
            legend.AddChild(new Control { CustomMinimumSize = new Vector2(8, 0) });
        }
        return legend;
    }

    private static readonly Dictionary<(Color, int, int), Texture2D> Squares = [];

    /// <summary>Un rectangle plein d'une couleur, à mettre en icône (menus déroulants, schémas) ; gardé en mémoire.</summary>
    public static Texture2D Square(Color color, int width, int height)
    {
        var key = (color, width, height);
        if (Squares.TryGetValue(key, out var texture))
            return texture;

        var image = Image.CreateEmpty(width, height, false, Image.Format.Rgba8);
        image.Fill(color);
        return Squares[key] = ImageTexture.CreateFromImage(image);
    }

    public static Theme Create()
    {
        var theme = new Theme { DefaultFontSize = FontSize };

        theme.SetStylebox("panel", "PanelContainer", Box(Surface, border: true));
        theme.SetStylebox("panel", "Panel", Box(Surface, border: true));
        theme.SetColor("font_color", "Label", Text);

        theme.SetStylebox("normal", "Button", Box(Raised));
        theme.SetStylebox("hover", "Button", Box(Hover));
        theme.SetStylebox("pressed", "Button", Box(Accent.Darkened(0.55f), accentBorder: true));
        theme.SetStylebox("hover_pressed", "Button", Box(Accent.Darkened(0.45f), accentBorder: true));
        theme.SetStylebox("disabled", "Button", Box(Surface));
        theme.SetStylebox("focus", "Button", new StyleBoxEmpty());
        theme.SetColor("font_color", "Button", Text);
        theme.SetColor("font_hover_color", "Button", Text);
        theme.SetColor("font_pressed_color", "Button", Accent);
        theme.SetColor("font_hover_pressed_color", "Button", Accent);
        theme.SetColor("font_disabled_color", "Button", Muted.Darkened(0.3f));

        theme.SetStylebox("panel", "TabContainer", Box(Surface));
        theme.SetStylebox("tab_selected", "TabContainer", Tab(Surface, Accent));
        theme.SetStylebox("tab_unselected", "TabContainer", Tab(Background, Background));
        theme.SetStylebox("tab_hovered", "TabContainer", Tab(Raised, Raised));
        theme.SetStylebox("tab_focus", "TabContainer", new StyleBoxEmpty());
        theme.SetColor("font_selected_color", "TabContainer", Text);
        theme.SetColor("font_unselected_color", "TabContainer", Muted);
        theme.SetColor("font_hovered_color", "TabContainer", Text);

        theme.SetStylebox("separator", "HSeparator", Line(vertical: false));
        theme.SetStylebox("separator", "VSeparator", Line(vertical: true));
        theme.SetColor("font_color", "TooltipLabel", Text);
        theme.SetStylebox("panel", "TooltipPanel", Box(Raised, border: true));

        return theme;
    }

    /// <summary>Un texte secondaire (légende, intitulé) : plus discret que le texte courant.</summary>
    public static Label Caption(string text)
    {
        var label = new Label { Text = text };
        label.AddThemeColorOverride("font_color", Muted);
        return label;
    }

    /// <summary>Largeur maximale d'une bulle d'aide, en pixels : au-delà, le texte va à la ligne.</summary>
    public const int TooltipWidth = 420;

    /// <summary>
    /// Le contenu d'une bulle d'aide qui va à la ligne (Godot la place dans son panneau de bulle). Un texte court garde
    /// sa largeur ; un long texte est coupé à <see cref="TooltipWidth"/>.
    /// </summary>
    public static Control? Tooltip(string text)
    {
        if (string.IsNullOrEmpty(text))
            return null;

        var label = new Label { Text = text };
        label.AddThemeColorOverride("font_color", Text);
        label.AddThemeFontSizeOverride("font_size", FontSize - 1);
        var width = label.GetThemeDefaultFont().GetStringSize(text, fontSize: FontSize - 1).X;
        if (width > TooltipWidth)
        {
            label.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            label.CustomMinimumSize = new Vector2(TooltipWidth, 0);
        }
        return label;
    }

    /// <summary>
    /// Le dessin d'un bâtiment derrière sa fiche (28 décembre 2026) : traits clairs sur le fond du panneau, en fondu vers le haut. Force
    /// des traits et fin du fondu : proposition.
    /// </summary>
    public static ShaderMaterial DrawingMaterial() => DrawingMaterial(0.35f, 0.45f);

    /// <summary>
    /// Le dessin d'un domaine derrière ses pages (28 décembre 2026) : plus discret que celui d'un bâtiment, car le texte passe partout
    /// dessus, et sans fondu (proposition).
    /// </summary>
    public static ShaderMaterial MenuDrawingMaterial() => DrawingMaterial(DrawingStrength, 0.001f);

    /// <summary>La force des traits d'un dessin de domaine, et celle d'un texte écrit, plus faible pour ne pas se mêler au texte des pages (propositions).</summary>
    public const float DrawingStrength = 0.2f;
    public const float WritingStrength = 0.1f;

    private static ShaderMaterial DrawingMaterial(float opacity, float fadeEnd)
    {
        var material = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/interface/dessin.gdshader") };
        material.SetShaderParameter("ink", Text);
        material.SetShaderParameter("opacity", opacity);
        material.SetShaderParameter("fade_end", fadeEnd);
        return material;
    }

    /// <summary>Une marge égale sur les quatre côtés.</summary>
    public static MarginContainer Margin(int size)
    {
        var margin = new MarginContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        foreach (var side in new[] { "left", "right", "top", "bottom" })
            margin.AddThemeConstantOverride($"margin_{side}", size);
        return margin;
    }

    // Trois niveaux de titre (forme des menus, 22 décembre 2026) : le titre de la page, seulement dans l'en-tête du panneau
    // (TitleSize) ; une partie de la page, en petites majuscules discrètes, sans souligné (SectionSize, Muted) ; le nom d'un
    // élément (une loi, un bâtiment, un groupe), en gras (ElementSize). Le souligné en pointillés ne marque que les mots qui
    // ont une bulle. Les fiches en BBCode suivent les mêmes réglages (<see cref="SheetText"/>).
    public const int SectionSize = FontSize - 2;
    public const int ElementSize = FontSize + 1;

    /// <summary>Un titre de partie dans une page : en petites majuscules discrètes, comme sur une fiche.</summary>
    public static Label Section(string text)
    {
        var label = Caption(text.ToUpperInvariant());
        label.AddThemeFontSizeOverride("font_size", SectionSize);
        return label;
    }

    /// <summary>Le nom d'un élément (un bâtiment, une loi, un produit) en tête de sa fiche : en gras.</summary>
    public static Label ElementName(string text)
    {
        var label = new Label { Text = text };
        label.AddThemeFontOverride("font", BoldFont);
        label.AddThemeFontSizeOverride("font_size", ElementSize);
        return label;
    }

    private static FontVariation? _boldFont;

    /// <summary>La police du texte, en gras (la police du thème, épaissie).</summary>
    public static Font BoldFont => _boldFont ??= new FontVariation { BaseFont = ThemeDB.FallbackFont, VariationEmbolden = 0.7f };

    public static Label Title(string text)
    {
        var label = new Label { Text = text };
        label.AddThemeFontSizeOverride("font_size", TitleSize);
        return label;
    }

    private static StyleBoxFlat Box(Color color, bool border = false, bool accentBorder = false)
    {
        var box = new StyleBoxFlat
        {
            BgColor = color,
            ContentMarginLeft = 10,
            ContentMarginRight = 10,
            ContentMarginTop = 6,
            ContentMarginBottom = 6,
        };
        box.SetCornerRadiusAll(4);
        if (border || accentBorder)
        {
            box.SetBorderWidthAll(1);
            box.BorderColor = accentBorder ? Accent : Border;
        }
        return box;
    }

    // Onglet : un trait coloré en bas marque l'onglet choisi.
    private static StyleBoxFlat Tab(Color color, Color underline)
    {
        var box = new StyleBoxFlat
        {
            BgColor = color,
            BorderColor = underline,
            BorderWidthBottom = 2,
            ContentMarginLeft = 12,
            ContentMarginRight = 12,
            ContentMarginTop = 8,
            ContentMarginBottom = 8,
        };
        box.CornerRadiusTopLeft = box.CornerRadiusTopRight = 4;
        return box;
    }

    private static StyleBoxLine Line(bool vertical) =>
        new() { Color = Border, Thickness = 1, Vertical = vertical };
}
