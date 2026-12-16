using System.Collections.Generic;
using Godot;

namespace Demos.Game.Map;

/// <summary>
/// La fin d'un chantier sur la carte (décidé le 16 décembre 2026) : trois cercles dorés partent du bâtiment posé (ou de sa
/// commune, pour un bâtiment sans place sur la carte) pendant quelques secondes. Dessiné par la carte elle-même, par-dessus
/// les calques : seule cette animation est redessinée à chaque image.
/// </summary>
public partial class MapCanvas
{
    /// <summary>La durée d'une pulsation, en secondes réelles.</summary>
    private const double PulseSeconds = 3.6;
    private const int PulseRings = 3;

    private readonly List<(Vector2 World, double Start)> _pulses = [];

    /// <summary>Fait pulser un bâtiment (ou sa commune) sur la carte ; rien s'il n'a pas de place connue.</summary>
    public void Pulse(string structureId)
    {
        if (WorldPositionOf(structureId) is { } world)
        {
            _pulses.Add((world, Time.GetTicksMsec() / 1000.0));
            QueueRedraw();
        }
    }

    /// <summary>Centre la carte sur un bâtiment posé, ou sur sa commune.</summary>
    public void CenterOnStructure(string structureId)
    {
        if (WorldPositionOf(structureId) is { } world)
            CenterOnWorld(world);
    }

    /// <summary>La place d'un bâtiment posé sur la carte, sinon celle de sa commune (ou de la commune elle-même).</summary>
    private Vector2? WorldPositionOf(string structureId)
    {
        if (_data.View is not { } view)
            return null;
        if (view.BuildingPositions().TryGetValue(structureId, out var position))
            return new Vector2((float)position.X, (float)position.Y);
        var communeId = view.CommuneOf(structureId) ?? structureId;
        foreach (var commune in _data.Communes())
            if (commune.Id == communeId)
                return commune.WorldPos;
        return null;
    }

    public override void _Process(double delta)
    {
        if (_pulses.Count == 0)
            return;
        var now = Time.GetTicksMsec() / 1000.0;
        _pulses.RemoveAll(pulse => now - pulse.Start > PulseSeconds);
        QueueRedraw();
    }

    private void DrawPulses()
    {
        if (_pulses.Count == 0)
            return;
        var now = Time.GetTicksMsec() / 1000.0;
        var ringSeconds = PulseSeconds / PulseRings;
        foreach (var (world, start) in _pulses)
        {
            var center = _camera.ToScreen(world);
            for (var ring = 0; ring < PulseRings; ring++)
            {
                var t = (now - start - ring * ringSeconds * 0.5) / ringSeconds;
                if (t is < 0 or > 1)
                    continue;
                var radius = 10f + 34f * (float)t;
                var color = new Color(UiTheme.Accent, 1f - (float)t);
                DrawArc(center, radius, 0, Mathf.Tau, 48, color, 3f, antialiased: true);
            }
        }
    }
}
