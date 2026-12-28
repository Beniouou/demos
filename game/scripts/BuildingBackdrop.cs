using System.Collections.Generic;
using Godot;

namespace Demos.Game;

/// <summary>
/// Le dessin d'un bâtiment en arrière-plan de sa fiche (Économie → Unités de production, 28 décembre 2026) : toute la largeur, calé en
/// bas (sous les informations les plus denses), coupé s'il dépasse. Il ne défile pas avec la fiche et laisse passer la souris. Les dessins sont dans
/// <c>assets/batiments/</c>, nommés d'après le type du bâtiment ; sans dessin, le fond reste uni.
/// </summary>
public partial class BuildingBackdrop : Control
{
    private static readonly Dictionary<string, Texture2D?> Drawings = [];
    private Texture2D? _drawing;

    public BuildingBackdrop()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        ClipContents = true;
        Material = UiTheme.DrawingMaterial();
        // Le dessin est réduit : sans niveaux de détail, ses traits fins seraient crénelés.
        TextureFilter = TextureFilterEnum.LinearWithMipmaps;
        Resized += QueueRedraw;
    }

    /// <summary>Montre le dessin de ce type de bâtiment (null, ou un type sans dessin : rien).</summary>
    public void SetBuildingType(string? typeId)
    {
        var drawing = typeId is null ? null : Load($"res://assets/batiments/{typeId}.webp");
        if (drawing == _drawing)
            return;
        _drawing = drawing;
        QueueRedraw();
    }

    public override void _Draw()
    {
        if (_drawing is null)
            return;
        // Un dessin en hauteur (l'Athanor) garde la hauteur des autres, en 4:3, et se centre : sinon il couvrirait toute la fiche.
        var scale = Mathf.Min(Size.X / _drawing.GetWidth(), Size.X * 0.75f / _drawing.GetHeight());
        var size = _drawing.GetSize() * scale;
        DrawTextureRect(_drawing, new Rect2((Size.X - size.X) / 2, Size.Y - size.Y, size.X, size.Y), false);
    }

    /// <summary>Le dessin de ce chemin, gardé en mémoire, ou null s'il n'existe pas.</summary>
    public static Texture2D? Load(string path)
    {
        if (Drawings.TryGetValue(path, out var known))
            return known;

        // L'image importée par Godot si elle l'est (jeu exporté), sinon le fichier lui-même, comme pour les logos.
        Texture2D? drawing = null;
        if (ResourceLoader.Exists(path))
            drawing = GD.Load<Texture2D>(path);
        else if (FileAccess.FileExists(path) && Image.LoadFromFile(ProjectSettings.GlobalizePath(path)) is { } image && !image.IsEmpty())
        {
            image.GenerateMipmaps();
            drawing = ImageTexture.CreateFromImage(image);
        }
        return Drawings[path] = drawing;
    }
}
