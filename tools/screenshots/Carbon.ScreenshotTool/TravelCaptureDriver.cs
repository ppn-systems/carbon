// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
using System.Numerics;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Maps.Building.Structures;

namespace Carbon.ScreenshotTool;

/// <summary>
/// Screenshot driver for the airship (<c>CARBON_CAPTURE_TRAVEL=&lt;worldId&gt;</c>): boards the balloon next to the player
/// with the REAL request the interact key sends, then holds the capture until the flight to that world is under way. A
/// scenario that takes it sets <c>CARBON_CAPTURE_FRAMES</c>, so the flight runs at a fixed step. A film strip of the whole
/// flight sets <c>CARBON_CAPTURE_FLIGHT_FRAME=0</c> and as many frames as the flight lasts.
/// </summary>
/// <param name="session">World session.</param>
/// <param name="destination">The world to fly to; empty or <see langword="null"/> when the scenario does not travel.</param>
/// <param name="flightFrame">Frames after arrival the first capture waits; <see langword="null"/> for the middle.</param>
internal sealed class TravelCaptureDriver(IWorldSession session, string? destination, string? flightFrame)
{
    private const int FirstFrame = 60;
    private const int BalloonReachTiles = 3;

    /// <summary>Frames after arrival: about the middle of the climb or descent at the captured step.</summary>
    private const int MiddleFrame = 14;
    private const int GiveUpFrame = 900;

    private readonly string _destination = destination ?? string.Empty;
    private bool _boarded;
    private readonly int _flightFrame = int.TryParse(flightFrame, NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsed) ? parsed : MiddleFrame;
    private int _arrivedFrame = -1;

    /// <summary>Gets whether a capture should wait for the flight (up to a safety frame).</summary>
    /// <param name="frame">Rendered frame count.</param>
    /// <returns><see langword="true"/> until the flight is under way.</returns>
    public bool IsCaptureWaiting(int frame) =>
        _destination.Length > 0 && frame < GiveUpFrame && (_arrivedFrame < 0 || frame < _arrivedFrame + _flightFrame);

    /// <summary>Gets what the driver was asked to do and has not, or <see langword="null"/>.</summary>
    public string? Failure => _destination.Length > 0 && _arrivedFrame < 0 ? $"the flight to '{_destination}'" : null;

    /// <summary>Advances the driver one frame.</summary>
    /// <param name="frame">Rendered frame count.</param>
    public void Update(int frame)
    {
        if (_destination.Length == 0 || _arrivedFrame >= 0 || frame < FirstFrame || !session.IsReady)
        {
            return;
        }

        if (string.Equals(session.WorldId, _destination, StringComparison.OrdinalIgnoreCase))
        {
            _arrivedFrame = frame;
            Console.WriteLine($"[Travel] arrived in {_destination}");
        }
        else if (!_boarded && this.TryFindBalloon(out int x, out int y))
        {
            _boarded = true;
            _ = session.RequestPortalInteractAsync(_destination, x, y);
        }
    }

    private bool TryFindBalloon(out int tileX, out int tileY)
    {
        Vector2 player = session.LocalPlayerInterpolatedPosition / session.ChunkWorld.TileSize;
        for (int y = (int)MathF.Floor(player.Y) - BalloonReachTiles; y <= (int)MathF.Floor(player.Y) + BalloonReachTiles; y++)
        {
            for (int x = (int)MathF.Floor(player.X) - BalloonReachTiles; x <= (int)MathF.Floor(player.X) + BalloonReachTiles; x++)
            {
                if (session.ChunkWorld.Buildings.TryGetStructure(x, y, out StructureTile tile) &&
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
