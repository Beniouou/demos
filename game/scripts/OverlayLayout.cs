namespace Demos.Game;

/// <summary>Un rectangle à l'écran, en pixels (sans Godot, pour que les tests puissent lire <see cref="OverlayLayout"/>).</summary>
public readonly record struct Box(float X, float Y, float Width, float Height)
{
    public float Right => X + Width;
    public float Bottom => Y + Height;

    /// <summary>Vrai si les deux rectangles se recouvrent (se toucher par un bord ne compte pas).</summary>
    public bool Overlaps(Box other) =>
        Width > 0 && Height > 0 && other.Width > 0 && other.Height > 0
        && X < other.Right && other.X < Right && Y < other.Bottom && other.Y < Bottom;

    /// <summary>Vrai si ce rectangle tient entièrement dans l'autre.</summary>
    public bool Inside(Box other) => X >= other.X && Y >= other.Y && Right <= other.Right && Bottom <= other.Bottom;
}

/// <summary>
/// La place de ce qui est posé par-dessus la carte (17 décembre 2026) : barre des modes en haut à gauche, coin du suivi en
/// haut à droite (onglets Alertes et Suivi, contenu dessous), notifications en bas à droite.
/// Calcul seul, sans Godot : <see cref="Hud"/> et <see cref="TrackerPanel"/> l'appliquent, et
/// les tests vérifient que rien ne se recouvre.
/// </summary>
public static class OverlayLayout
{
    /// <summary>Marge entre la carte et ce qui est posé dessus, et entre deux éléments posés.</summary>
    public const float Margin = 8;

    /// <summary>Écart entre deux éléments posés l'un sous l'autre ou côte à côte.</summary>
    public const float Gap = 6;

    /// <summary>
    /// Le haut du coin du suivi : à côté de la barre des modes s'il y a la place, sinon sous elle (carte étroite, menu
    /// ouvert).
    /// </summary>
    public static float CornerTop(Box map, Box modeBar, float cornerWidth)
    {
        var cornerLeft = map.Right - Margin - cornerWidth;
        return modeBar.Right + Margin <= cornerLeft ? map.Y + Margin : modeBar.Bottom + Gap;
    }

    /// <summary>En dessous de cette largeur, le bandeau de la pose passe sous le suivi au lieu de tenir à sa gauche.</summary>
    public const float BannerMinWidth = 320;

    /// <summary>
    /// La place du bandeau de la pose (« Cliquez pour poser », « Impossible ici », 28 décembre 2026) : sous la barre des modes,
    /// à gauche du suivi (coin et liste dépliée) s'il descend aussi bas, ou sous lui si la carte est trop étroite. Sa
    /// hauteur dépend de son texte : celle rendue est nulle.
    /// </summary>
    public static Box Banner(Box map, Box modeBar, Box tracker)
    {
        var (left, top, right) = (map.X + Margin, modeBar.Bottom + Gap, map.Right - Margin);
        if (tracker.Width <= 0 || tracker.Bottom <= top)
            return new Box(left, top, right - left, 0);
        var beside = tracker.X - Margin - left;
        return beside >= BannerMinWidth
            ? new Box(left, top, beside, 0)
            : new Box(left, tracker.Bottom + Gap, right - left, 0);
    }

    /// <summary>La largeur de la liste du suivi : celle de la ligne du coin (logos et bouton), jamais moins que la liste seule.</summary>
    public static float ListWidth(float listWidth, float cornerRowWidth) => System.Math.Max(listWidth, cornerRowWidth);

    /// <summary>
    /// Le bas permis pour la liste du suivi : la marge du bas de la carte, ou le haut des notifications quand il y en a
    /// (elles sont dans le même coin, la liste s'arrête au-dessus et se fait défiler).
    /// </summary>
    public static float ListBottom(Box map, Box? notifications)
    {
        var bottom = map.Bottom - Margin;
        if (notifications is { Height: > 0 } stack && stack.Y - Gap < bottom)
            bottom = stack.Y - Gap;
        return bottom;
    }

    /// <summary>La hauteur montrée de la liste : celle de ses lignes, sans passer le bas permis.</summary>
    public static float ListHeight(float listTop, float naturalHeight, float bottom) =>
        System.Math.Max(0, System.Math.Min(naturalHeight, bottom - listTop));

}
