// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Maps;
using Carbon.Desktop.Rendering.Cells;

namespace Carbon.Desktop.Rendering.World.Flight;

/// <summary>
/// The film between two worlds (ADR-050), drawn over the new one: a balloon in whole cells, the player in its basket, land
/// that rises or sinks away, and clouds that close the beginning and open the end.
/// </summary>
internal sealed class AirshipFlight : IDisposable
{
    private readonly FlightScene _scene = new();
    private readonly FlightPassenger _passenger = new();
    private FlightStage? _stage;

    /// <summary>Draws the frame with <paramref name="remainingSeconds"/> left; no batch may be open.</summary>
    public void Render(in FlightRequest request, float remainingSeconds, bool ascending)
    {
        FlightSettings settings = request.Settings;
        FlightMoment moment = FlightTimeline.At(remainingSeconds, ascending, in settings);
        FlightView view = new(
            CellGrid.For(request.Window.Width, request.Window.Height),
            FlightPalette.For(request.Hour, request.Night, request.Rain),
            request.World.AuthoritativeMoonPhase ?? MoonPhase.FullMoon);
        _passenger.Read(request.World, request.Art);

        FlightStage stage = _stage ??= new FlightStage(request.Device, _passenger);
        stage.BeginFrame(in view, request.Window.Width, request.Window.Height);
        _scene.Compose(stage, in view, in moment, ascending, in settings, request.Time);
        stage.EndFrame();
        FlightCaption.Draw(in request, ascending, moment.CaptionShown, moment.CaptionRise);
    }

    /// <summary>Frees the still pictures; the flight is over.</summary>
    public void Release() => _stage?.ReleasePictures();

    public void Dispose()
    {
        _stage?.Dispose();
        _stage = null;
    }
}
