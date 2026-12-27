using System.Collections.Generic;

namespace Demos.Game;

/// <summary>
/// La légitimité dans la barre du haut quand la place manque (corrigé le 27 décembre 2026) : la même écriture que partout, une
/// décimale, tant que la barre tient ; puis sans décimale ; puis en milliers. Sans Godot (testé dans Demos.Tests).
/// </summary>
public static class LegitimacyFit
{
    /// <summary>Les écritures, de la plus précise à la plus courte.</summary>
    public const int Levels = 3;

    /// <summary>« 1 234,5 », puis « 1 235 », puis « 1,2 k ».</summary>
    public static string Text(double value, int level)
    {
        var size = System.Math.Abs(value);
        var (text, zero) = level switch
        {
            0 => ($"{size:N1}", size < 0.05),
            1 => ($"{size:N0}", size < 0.5),
            _ when size < 999.5 => ($"{size:N0}", size < 0.5),
            _ when size < 9_950 => ($"{size / 1000:0.#} k", false),
            _ => ($"{size / 1000:N0} k", false),
        };
        return zero ? "0" : value < 0 ? $"−{text}" : text;
    }

    /// <summary>La première écriture dont la largeur tient dans la place ; la plus courte si aucune ne tient.</summary>
    public static int Choose(IReadOnlyList<float> widths, float room)
    {
        for (var level = 0; level < widths.Count - 1; level++)
            if (widths[level] <= room)
                return level;
        return widths.Count - 1;
    }
}
