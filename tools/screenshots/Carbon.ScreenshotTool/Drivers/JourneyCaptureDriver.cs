// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
using System.Numerics;
using Carbon.Contracts.Common;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Maps.Building.Structures;

namespace Carbon.ScreenshotTool.Drivers;

/// <summary>
/// Prepares a journey before a capture (<c>CARBON_CAPTURE_JOURNEY=&lt;how&gt;[:frames]</c>), so the runes, the pose and the cast
/// bar are on screen: ordinary requests, so the server decides. <c>recall</c> reads the scroll held in the first hotbar
/// slot, <c>balloon</c> boards the balloon next to the player; <c>:frames</c> is how long after it began the shot is taken.
/// </summary>
internal sealed class JourneyCaptureDriver : CaptureDriver
{
    private const int FirstFrame = 60;
    private const int Retry = 60;
    private const int GiveUpFrame = 900;
    private const int BalloonReachTiles = 3;

    private readonly IWorldSession _session;
    private readonly string _how;
    private readonly int _delay;
    private int _began = -1;

    public JourneyCaptureDriver(IWorldSession session, string? requested)
    {
        _session = session;
        string[] parts = (requested ?? string.Empty).Split(':');
        _how = parts[0] is "" or "recall" or "balloon"
            ? parts[0]
            : throw new ArgumentException($"unknown journey '{parts[0]}'", nameof(requested));
        _delay = parts.Length > 1 ? int.Parse(parts[1], CultureInfo.InvariantCulture) : 30;
    }

    /// <summary>Gets what was asked for and not begun, or <see langword="null"/>.</summary>
    public override string? Failure => _how.Length > 0 && _began < 0 ? $"the journey by {_how} did not begin" : null;

    /// <summary>Gets whether the capture should still wait for the preparation.</summary>
    public override bool IsCaptureWaiting(in CaptureFrame view) =>
        _how.Length > 0 && view.Frame < GiveUpFrame && (_began < 0 || view.Frame < _began + _delay);

    /// <summary>Once per frame: asks until the server says it began.</summary>
    public override void Update(int frame)
    {
        if (_how.Length == 0 || _began >= 0 || frame < FirstFrame || !_session.IsReady)
        {
            return;
        }

        if (_session.Travel.Journey.Preparing)
        {
            _began = frame;
            Console.WriteLine($"[Subject] the journey by {_how} began at frame {frame}");
        }
        else if ((frame - FirstFrame) % Retry == 0)
        {
            this.Ask();
        }
    }

    private void Ask()
    {
        Vector2 player = _session.LocalPlayerInterpolatedPosition;
        if (_how == "recall")
        {
            _session.Bag.SelectHotbarSlot(0);
            _ = _session.TryTriggerPrimaryAction(player + new Vector2(64f, 0f), out _);
            return;
        }

        string other = _session.WorldKind == WorldKind.TownHub ? "overworld" : "skyhaven";
        Vector2 at = player / _session.ChunkWorld.TileSize;
        for (int y = (int)MathF.Floor(at.Y) - BalloonReachTiles; y <= (int)MathF.Floor(at.Y) + BalloonReachTiles; y++)
        {
            for (int x = (int)MathF.Floor(at.X) - BalloonReachTiles; x <= (int)MathF.Floor(at.X) + BalloonReachTiles; x++)
            {
                if (_session.ChunkWorld.Buildings.TryGetStructure(x, y, out StructureTile tile) &&
                    !tile.IsDestroyed && tile.Type == StructureKind.AirshipBalloon)
                {
                    _ = _session.RequestPortalInteractAsync(other, x, y);
                    return;
                }
            }
        }
    }
}
