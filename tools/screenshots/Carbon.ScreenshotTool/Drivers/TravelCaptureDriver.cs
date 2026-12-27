// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
using System.Numerics;
using Carbon.Contracts.Maps.Building;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Maps.Building.Structures;

namespace Carbon.ScreenshotTool.Drivers;

/// <summary>
/// Screenshot driver for the airship (<c>CARBON_CAPTURE_TRAVEL=&lt;worldId&gt;</c>): boards the balloon next to the player
/// with the REAL request the interact key sends, then holds the capture until the flight to that world is under way. A
/// scenario that takes it sets <c>CARBON_CAPTURE_FRAMES</c>, so the flight runs at a fixed step. A film strip of the whole
/// flight sets <c>CARBON_CAPTURE_FLIGHT_FRAME=0</c> and as many frames as the flight lasts.
/// </summary>
/// <param name="setup">What the drivers are built from.</param>
/// <param name="dressing">The armour is put on before the flight is taken.</param>
internal sealed class TravelCaptureDriver(CaptureSetup setup, EquipArmorDriver dressing) : CaptureDriver
{
    private const int FirstFrame = 60;
    private const int BalloonReachTiles = 3;

    /// <summary>Frames after arrival: about the middle of the climb or descent at the captured step.</summary>
    private const int MiddleFrame = 14;
    private const int GiveUpFrame = 900;

    private readonly string _destination = setup.Words.Travel ?? string.Empty;
    private readonly IWorldSession _session = setup.Session;
    private bool _boarded;
    private readonly int _flightFrame = int.TryParse(setup.Words.FlightFrame, NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsed) ? parsed : MiddleFrame;
    private int _arrivedFrame = -1;

    /// <summary>Gets whether a capture should wait for the flight (up to a safety frame).</summary>
    public override bool IsCaptureWaiting(in CaptureFrame view) =>
        _destination.Length > 0 && view.Frame < GiveUpFrame && (_arrivedFrame < 0 || view.Frame < _arrivedFrame + _flightFrame);

    /// <summary>Gets what the driver was asked to do and has not, or <see langword="null"/>.</summary>
    public override string? Failure => _destination.Length > 0 && _arrivedFrame < 0 ? $"the flight to '{_destination}'" : null;

    /// <summary>Advances the driver one frame.</summary>
    public override void Update(int frame)
    {
        if (_destination.Length == 0 || _arrivedFrame >= 0 || frame < FirstFrame || dressing.IsDressing(frame) || !_session.IsReady)
        {
            return;
        }

        if (string.Equals(_session.WorldId, _destination, StringComparison.OrdinalIgnoreCase))
        {
            _arrivedFrame = frame;
            Console.WriteLine($"[Travel] arrived in {_destination}");
        }
        else if (!_boarded && this.TryFindBalloon(out int x, out int y))
        {
            _boarded = true;
            _ = _session.RequestPortalInteractAsync(_destination, x, y);
        }
    }

    private bool TryFindBalloon(out int tileX, out int tileY)
    {
        Vector2 player = _session.LocalPlayerInterpolatedPosition / _session.ChunkWorld.TileSize;
        for (int y = (int)MathF.Floor(player.Y) - BalloonReachTiles; y <= (int)MathF.Floor(player.Y) + BalloonReachTiles; y++)
        {
            for (int x = (int)MathF.Floor(player.X) - BalloonReachTiles; x <= (int)MathF.Floor(player.X) + BalloonReachTiles; x++)
            {
                if (_session.ChunkWorld.Buildings.TryGetStructure(x, y, out StructureTile tile) &&
                    !tile.IsDestroyed && tile.Type == StructureKind.AirshipBalloon)
                {
                    (tileX, tileY) = (x, y);
                    return true;
                }
            }
        }

        (tileX, tileY) = (0, 0);
        return false;
    }
}
