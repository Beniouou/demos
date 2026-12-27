using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace Demos.Game;

/// <summary>
/// Essai « --verifier-barre » (26 décembre 2026, avec une fenêtre) : clique pour de vrai sur chaque case de la barre du haut et
/// écrit en « ERROR » ce qui ne répond pas comme prévu.
/// </summary>
public partial class TopBar
{
    public async void CheckClicksLater()
    {
        await ToSignal(GetTree().CreateTimer(1), SceneTreeTimer.SignalName.Timeout);
        if (DisplayServer.GetName() == "headless" || _view is null || _menu is null || _place is null)
        {
            GD.Print("Barre du haut : pas de fenêtre (--headless), rien à vérifier.");
            return;
        }
        if (GetViewport().GetEmbeddedSubwindows().Any(w => w.Visible && w.Exclusive))
        {
            GD.Print("Barre du haut : une fenêtre à fermer d'abord bloque les clics, rien à vérifier.");
            return;
        }
        var problems = new List<string>();
        void Expect(bool ok, string what)
        {
            if (!ok)
                problems.Add(what);
        }
        var needed = GetCombinedMinimumSize().X;
        GD.Print($"Barre du haut : {needed:N0} px demandés sur {GetViewportRect().Size.X:N0}, nom du lieu {_placeName.Size.X:N0} px.");
        Expect(needed <= GetViewportRect().Size.X, $"elle déborde : {needed:N0} px sur {GetViewportRect().Size.X:N0}");
        string? Shown() => _place.CommuneId(_view.CommuneNames());
        var first = _view.CommuneNames()[0].Id;

        Expect(Shown() is null, "la partie ne s'ouvre pas sur la nation");
        await Click(_money);
        Expect(_menu.ShownPage == "Budget", $"le trésor ouvre « {_menu.ShownPage} »");
        await Click(_residents);
        Expect(_menu.ShownPage == "Évolution", $"les habitants de la nation ouvrent « {_menu.ShownPage} »");
        await Click(_indicatorFigure);
        Expect(_menu.ShownPage == "Comparatif des communes", $"l'indicateur ouvre « {_menu.ShownPage} »");
        Expect(Shown() is null, "ouvrir une page de la nation a changé le lieu");

        await Click(_next);
        Expect(Shown() == first, "▶ ne passe pas à la première commune");
        await Click(_residents);
        Expect(_menu.ShownPage == "Habitants", $"les habitants de la commune ouvrent « {_menu.ShownPage} »");
        await Click(_nation);
        Expect(Shown() is null, "le bouton de la nation ne montre pas la nation");
        await Click(_nation);
        Expect(Shown() == first, "le bouton de la nation ne revient pas à la commune");
        await Click(_previous);
        Expect(Shown() is null, "◀ ne revient pas à la nation");

        await Click(_placeName);
        Expect(_places!.Visible, "le nom du lieu n'ouvre pas la liste");
        await _places.PickForTest(1);
        Expect(!_places.Visible && Shown() == first, "choisir une commune dans la liste ne la montre pas");

        await Click(_indicatorFigure, onName: true);
        Expect(_indicators!.Visible, "le nom de l'indicateur n'ouvre pas la liste");
        await _indicators.PickForTest((int)BarIndicator.Storage);
        Expect(_indicator == BarIndicator.Storage, "choisir un indicateur ne le change pas");

        await Click(_resourcesButton);
        Expect(_resources!.Visible, "« Ressources » n'ouvre pas le volet");
        _resources.Hide();

        foreach (var problem in problems)
            GD.PrintErr($"ERROR: barre du haut : {problem}");
        if (problems.Count == 0)
            GD.Print("Barre du haut : chaque clic répond comme prévu.");
    }

    /// <summary>Un clic au milieu d'une case ; sur le chiffre (en bas) ou sur le nom (en haut) pour un chiffre à nom au choix.</summary>
    private async Task Click(Control target, bool onName = false)
    {
        var rect = target.GetGlobalRect();
        var at = target is BarFigure
            ? rect.Position + new Vector2(20, rect.Size.Y * (onName ? 0.25f : 0.75f))
            : rect.GetCenter();
        await ClickAt(GetViewport(), at);
    }

    public static async Task ClickAt(Viewport viewport, Vector2 at)
    {
        var tree = viewport.GetTree();
        viewport.PushInput(new InputEventMouseMotion { Position = at, GlobalPosition = at });
        foreach (var pressed in new[] { true, false })
            viewport.PushInput(new InputEventMouseButton
            {
                Position = at, GlobalPosition = at, ButtonIndex = MouseButton.Left, Pressed = pressed,
                ButtonMask = pressed ? MouseButtonMask.Left : 0,
            });
        for (var frame = 0; frame < 3; frame++)
            await viewport.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
    }
}
