using Godot;

namespace Demos.Game;

/// <summary>
/// Le texte d'une fiche (RichTextLabel en BBCode) dont les bulles d'aide (balise [hint]) vont à la ligne : la bulle
/// de Godot tiendrait sur une seule ligne, aussi large que l'écran. Un mot lié au glossaire (<see cref="GlossaryText.Link"/>,
/// 17 décembre 2026) ouvre au clic Aide → Glossaire sur ce mot.
/// </summary>
public partial class HintText : RichTextLabel
{
    /// <summary>Un clic sur un mot lié au glossaire : l'identifiant du mot (écouté par <see cref="Hud"/>).</summary>
    public static event System.Action<string>? GlossaryRequested;

    public HintText()
    {
        // Le souligné en pointillés des bulles marque seul un mot à bulle (forme des menus, 22 décembre 2026) : un lien vers le
        // glossaire porte déjà sa bulle, il n'a pas en plus un trait plein.
        MetaUnderlined = false;
        MetaClicked += meta =>
        {
            if (GlossaryText.IdOfLink(meta.AsString()) is { } id)
                GlossaryRequested?.Invoke(id);
        };
    }

    public override Control? _MakeCustomTooltip(string forText) => UiTheme.Tooltip(forText);
}
