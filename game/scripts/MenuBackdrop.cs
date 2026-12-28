using Godot;

namespace Demos.Game;

/// <summary>
/// Le dessin d'un domaine du menu en arrière-plan de ses pages (28 décembre 2026 : le plan de machine d'Économie, la place animée de Société, la charte de Politique, les deux pages de Savoir).
/// La feuille est montrée entière, à droite : sur toute la hauteur de la page, ou en bas si elle est en largeur. Elle ne défile pas et laisse passer la souris.
/// </summary>
public partial class MenuBackdrop : Control
{
    private Texture2D? _drawing;

    public MenuBackdrop()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        ClipContents = true;
        Material = UiTheme.MenuDrawingMaterial();
        // La feuille est réduite de moitié ou plus : sans niveaux de détail, ses traits fins scintilleraient.
        TextureFilter = TextureFilterEnum.LinearWithMipmaps;
        Resized += QueueRedraw;
    }

    /// <summary>Montre ce dessin (null : rien), avec cette force de traits (0 à 1).</summary>
    public void SetDrawing(string? path, float strength)
    {
        var drawing = path is null ? null : BuildingBackdrop.Load(path);
        if (drawing == _drawing)
            return;
        _drawing = drawing;
        ((ShaderMaterial)Material).SetShaderParameter("opacity", strength);
        QueueRedraw();
    }

    public override void _Draw()
    {
        if (_drawing is null)
            return;
        var scale = Mathf.Min(Size.X / _drawing.GetWidth(), Size.Y / _drawing.GetHeight());
        var size = _drawing.GetSize() * scale;
        DrawTextureRect(_drawing, new Rect2(Size.X - size.X, Size.Y - size.Y, size.X, size.Y), false);
    }
}
