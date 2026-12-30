// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Maps.Hydrology;

namespace Carbon.ScreenshotTool.Drivers;

/// <summary>
/// Screenshot driver for the boats (<c>CARBON_CAPTURE_VOYAGE</c>): <c>rest:x,y</c> sails that way and lies still (a third number says for how many frames),
/// <c>turn</c> sails east and then north, <c>board</c> walks from the land into the water. It steers with the ordinary
/// movement input and holds the capture until the moment is reached.
/// </summary>
/// <param name="setup">What the drivers are built from.</param>
internal sealed class VoyageCaptureDriver(CaptureSetup setup) : CaptureDriver
{
    private const int FirstFrame = 30;
    private const int SailFrames = 70;
    private const int SettleFrames = 40;
    private const int TurnFrames = 90;
    private const int GiveUpFrame = 1500;

    private readonly string _plan = setup.Words.Voyage ?? string.Empty;
    private readonly IWorldSession _session = setup.Session;
    private int _frame;
    private int _since = -1;
    private bool _ready;
    private Vector2 _water;
    private bool _found;
    private (Vector2 Heading, int Frames)? _rest;

    /// <summary>Gets what the driver was asked to do and has not, or <see langword="null"/>.</summary>
    public override string? Failure => _plan.Length > 0 && !_ready ? $"the voyage '{_plan}'" : null;

    public override void Update(int frame) => _frame = frame;

    /// <summary>Gets whether a capture should wait for the voyage.</summary>
    public override bool IsCaptureWaiting(in CaptureFrame view) => _plan.Length > 0 && !_ready && view.Frame < GiveUpFrame;

    /// <summary>The move direction of this frame, or <paramref name="move"/> without a plan.</summary>
    public override Vector2 Steer(Vector2 move, IReadOnlyList<RemoteEntityView> remotes, Vector2 player)
    {
        if (_plan.Length == 0 || !_session.IsReady || _frame < FirstFrame)
        {
            return _plan.Length == 0 ? move : Vector2.Zero;
        }

        _since = _since < 0 ? _frame : _since;
        int age = _frame - _since;
        if (_plan.StartsWith("rest:", StringComparison.Ordinal))
        {
            (Vector2 heading, int sail) = _rest ??= Rest(_plan["rest:".Length..].Split(','));
            _ready |= age >= sail + SettleFrames;
            return age < sail ? heading : Vector2.Zero;
        }

        if (_plan == "turn")
        {
            _ready |= age >= TurnFrames - 4; // the frames around the turn are the picture
            return age < TurnFrames ? Vector2.UnitX : -Vector2.UnitY;
        }

        return this.Board();
    }

    private Vector2 Board()
    {
        Vector2 player = _session.LocalPlayerInterpolatedPosition;
        _ready |= _session.ChunkWorld.Physics.FloatsHull(player);
        if (!_found)
        {
            _found = ShoreSearch.TryFind(_session.ChunkWorld, player, static (world, at) => world.Water.GetWaterTierAt(at) >= WaterDepthTier.Shallow, out _water);
        }

        return !_ready && _found && Vector2.DistanceSquared(_water, player) > 4f ? Vector2.Normalize(_water - player) : Vector2.Zero;
    }

    private static (Vector2 Heading, int Frames) Rest(string[] parts) => (
        Vector2.Normalize(new Vector2(
            float.Parse(parts[0], CultureInfo.InvariantCulture),
            float.Parse(parts[1], CultureInfo.InvariantCulture))),
        parts.Length > 2 ? int.Parse(parts[2], CultureInfo.InvariantCulture) : SailFrames);
}
