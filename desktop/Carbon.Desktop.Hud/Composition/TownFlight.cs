// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Common.Worlds;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Rendering.World.Flight;

namespace Carbon.Desktop.Hud.Composition;

/// <summary>
/// The flight to and from town: when a change of world starts one, how much of it is left, and whether it still covers
/// the world. With the HUD hidden there is none, so a hidden HUD never holds the input.
/// </summary>
internal sealed class TownFlight : IDisposable
{
    // A frame that builds a world takes long; the film must not jump over what it was to show meanwhile.
    private const float LongestStep = 1f / 15f;

    private readonly AirshipFlight _film = new();
    private string? _lastWorldId;
    private WorldKind _lastWorldKind;

    /// <summary>Gets the seconds left of the flight; 0 when none runs.</summary>
    public float Remaining { get; private set; }

    public bool Ascending { get; private set; }

    /// <summary>Gets whether no frame of the flight shows the world yet: its closing clouds have not begun to sweep.</summary>
    public bool CoversWorld => this.Remaining > FlightTimeline.Duration - FlightTimeline.SweepStart;

    /// <summary>Notices a change of world, once a frame. One seen while the HUD is hidden passes without a film.</summary>
    /// <param name="terrain">The land the hero is in.</param>
    /// <param name="shown">Whether the HUD is drawn; hiding it ends a running flight.</param>
    public void Watch(IWorldTerrainView terrain, bool shown)
    {
        if (!terrain.IsReady)
        {
            return;
        }

        if (_lastWorldId is not null &&
            !string.Equals(_lastWorldId, terrain.WorldId, StringComparison.Ordinal) &&
            (_lastWorldKind == WorldKind.TownHub || terrain.WorldKind == WorldKind.TownHub) &&
            !ArenaWorlds.Contains(_lastWorldId) && !ArenaWorlds.Contains(terrain.WorldId))
        {
            this.Remaining = FlightTimeline.Duration;
            this.Ascending = terrain.WorldKind == WorldKind.TownHub;
        }

        _lastWorldId = terrain.WorldId;
        _lastWorldKind = terrain.WorldKind;
        if (!shown && this.Remaining > 0f)
        {
            this.End();
        }
    }

    /// <summary>Draws this frame of a running flight, then moves it on; no batch may be open.</summary>
    public void Draw(in FlightRequest request, float frameDt)
    {
        _film.Render(in request, this.Remaining, this.Ascending);
        this.Step(frameDt);
    }

    /// <summary>Moves the flight on.</summary>
    public void Step(float frameDt)
    {
        this.Remaining = Math.Max(0f, this.Remaining - MathF.Min(frameDt, LongestStep));
        if (this.Remaining <= 0f)
        {
            this.End();
        }
    }

    public void Dispose() => _film.Dispose();

    private void End()
    {
        this.Remaining = 0f;
        _film.Release();
    }
}
