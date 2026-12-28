using Demos.Game;

namespace Demos.Tests.Game;

/// <summary>
/// Ce qui est posé sur la carte ne se recouvre pas (17 décembre 2026). Les chiffres sont ceux relevés dans le jeu en
/// 1600 × 900 : carte de 1 405 × 854 px menu fermé, 386 px menu Communes ouvert ; deux notifications en bas à droite ;
/// cinq logos d'alerte et le bouton « Suivi » (310 px) ; quinze lignes au suivi.
/// </summary>
public class OverlayLayoutTests
{
    private static readonly Box Screen = new(0, 0, 1600, 900);
    private static readonly Box WideMap = new(0, 0, 1405, 854);
    private static readonly Box NarrowMap = new(0, 0, 386, 854);
    private const float CornerRow = 310;
    private const float LongList = 900;

    /// <summary>Les notifications en bas à droite de l'écran, dans les coordonnées de la carte.</summary>
    private static Box Notifications(Box map) => new(map.Right - 12 - 360, 612, 360, 230);

    private static Box List(Box map, Box? notifications, float top = 98)
    {
        var width = OverlayLayout.ListWidth(250, CornerRow);
        var height = OverlayLayout.ListHeight(top, LongList, OverlayLayout.ListBottom(map, notifications));
        return new Box(map.Right - OverlayLayout.Margin - width, top, width, height);
    }

    [Fact]
    public void La_liste_du_suivi_s_arrete_au_dessus_des_notifications()
    {
        var notifications = Notifications(WideMap);
        var list = List(WideMap, notifications);

        Assert.False(list.Overlaps(notifications));
        Assert.True(list.Height > 400, "la liste garde la place libre au-dessus des notifications");
    }

    [Fact]
    public void Sans_notification_la_liste_descend_jusqu_au_bas_de_la_carte()
    {
        var list = List(WideMap, null);

        Assert.Equal(WideMap.Bottom - OverlayLayout.Margin, list.Bottom);
        Assert.True(list.Inside(WideMap));
    }

    [Fact]
    public void La_liste_a_la_largeur_de_la_ligne_des_logos_et_du_bouton()
    {
        Assert.Equal(CornerRow, OverlayLayout.ListWidth(250, CornerRow));
        Assert.Equal(250, OverlayLayout.ListWidth(250, 70));
    }

    [Fact]
    public void Sur_une_carte_etroite_le_coin_descend_sous_la_barre_des_modes()
    {
        var modeBar = new Box(8, 8, 370, 68);

        var top = OverlayLayout.CornerTop(NarrowMap, modeBar, CornerRow);
        var corner = new Box(NarrowMap.Right - OverlayLayout.Margin - CornerRow, top, CornerRow, 34);

        Assert.False(corner.Overlaps(modeBar));
        Assert.True(corner.Inside(NarrowMap));
    }

    [Fact]
    public void Sur_une_carte_large_le_coin_reste_en_haut_a_cote_de_la_barre_des_modes()
    {
        var modeBar = new Box(8, 8, 416, 36);

        Assert.Equal(OverlayLayout.Margin, OverlayLayout.CornerTop(WideMap, modeBar, CornerRow));
    }

    [Fact]
    public void Le_bandeau_de_la_pose_passe_sous_la_barre_et_a_cote_du_suivi()
    {
        var map = new Box(0, 0, 1310, 848);
        var bar = new Box(8, 8, 640, 42);
        // Suivi replié, plus haut que le bandeau : toute la largeur.
        var free = OverlayLayout.Banner(map, bar, new Box(1060, 8, 242, 40));
        Assert.Equal((8f, 56f, 1294f), (free.X, free.Y, free.Width));
        // Liste dépliée : à sa gauche.
        var beside = OverlayLayout.Banner(map, bar, new Box(1052, 8, 250, 270));
        Assert.Equal(56, beside.Y);
        Assert.True(beside.Right <= 1052 - OverlayLayout.Margin);
        // Carte étroite : sous le suivi.
        var narrow = OverlayLayout.Banner(new Box(0, 0, 400, 848), new Box(8, 8, 384, 110), new Box(142, 124, 250, 200));
        Assert.Equal((8f, 330f, 384f), (narrow.X, narrow.Y, narrow.Width));
    }
}
