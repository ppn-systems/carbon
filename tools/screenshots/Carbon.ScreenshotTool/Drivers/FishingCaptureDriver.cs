// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Contracts.Entities;
using Carbon.Contracts.Items;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Rendering.World.Fishing;
using Carbon.Maps.Streaming;

namespace Carbon.ScreenshotTool.Drivers;

/// <summary>
/// Screenshot driver for the rod and the line
/// (<c>CARBON_CAPTURE_FISHING=cast|wait|nibble|bite|lift|catch|empty|gotaway,shore|shallow</c>): walks to the water's edge,
/// casts east with the REAL request the primary action sends and holds the capture until the cast's story is at the moment
/// the shot shows.
/// </summary>
/// <param name="setup">What the drivers are built from.</param>
internal sealed class FishingCaptureDriver(CaptureSetup setup) : CaptureDriver
{
    private const int FirstFrame = 30;
    private const int GiveUpFrame = 20000;
    private const float ReachTiles = 3f;

    // A monster this near walks up, hits the angler and calls every cast off.
    private const float SafeTiles = 10f;

    // A step on the way there would call the cast off: the player has to have stood still this long.
    private const int SettleFrames = 45;
    private const int WalkFrames = 600;
    private const float EmptyAfter = 1.2f;

    // Every fish shot sets CARBON_CAPTURE_FRAMES, under which the world's animation clock steps 1/15 s a frame.
    private const float CaptureRate = 15f;

    private readonly string _plan = setup.Words.Fishing ?? string.Empty;
    private readonly string _stage = (setup.Words.Fishing ?? string.Empty).Split(',')[0];
    private readonly IWorldSession _session = setup.Session;
    private int _frame;
    private readonly List<Vector2> _tried = [];
    private Vector2 _stand;
    private int _sought;
    private bool _found;
    private bool _arrived;
    private Vector2 _last;
    private int _still;
    private int _cast = -1;
    private readonly CastLog _log = new();
    private int _reeled = -1;
    private bool _ready;

    public override string? Failure => _plan.Length > 0 && !_ready ? $"the fishing shot '{_plan}'" : null;

    public override bool IsCaptureWaiting(in CaptureFrame view) => _plan.Length > 0 && !_ready && view.Frame < GiveUpFrame;

    public override void Update(int frame)
    {
        _frame = frame;
        if (_plan.Length == 0 || frame < FirstFrame || !_session.IsReady || !_arrived || _ready)
        {
            return;
        }

        FishingPhase phase = _session.Fishing.View.Phase;
        _still = Vector2.DistanceSquared(_last, _session.LocalPlayerInterpolatedPosition) < 0.01f ? _still + 1 : 0;
        _last = _session.LocalPlayerInterpolatedPosition;
        // Something that walks into the angler calls the cast off: cast again once they stand still.
        // Called off, lost or never taken up by the server: find a stand again, away from whoever did it, and cast anew.
        bool lost = _stage is "empty" or "gotaway" && phase == FishingPhase.Missed;
        if (_cast >= 0 && !lost && _reeled < 0 && frame > _cast + SettleFrames && phase is not (FishingPhase.Waiting or FishingPhase.Bite))
        {
            _cast = -1;
            (_found, _arrived) = (false, false);
            Console.WriteLine($"[Fishing] the cast ended as {phase}: casting again");
        }

        if (_cast < 0 && _still < SettleFrames)
        {
            return;
        }

        if (_cast < 0)
        {
            _session.SelectHotbarSlot(0);
            this.Press();
            _cast = frame;
            return;
        }

        CastBeat beat = this.Beat();
        bool reels = _stage switch
        {
            "lift" or "catch" => phase == FishingPhase.Bite && beat.Age >= CastStory.TautSeconds,
            "empty" => beat.Moment == CastMoment.Wait && beat.Age >= EmptyAfter,
            _ => false,
        };
        if (_reeled < 0 && reels)
        {
            this.Press();
            _reeled = frame;
        }

        _ready = _stage switch
        {
            "cast" => beat.Moment == CastMoment.Throw && beat.Progress >= 0.6f,
            "wait" => beat.Moment == CastMoment.Wait && beat.Age >= 1.2f,
            "nibble" => beat.Moment == CastMoment.Nibble && beat.Progress >= 0.05f,
            "bite" => beat.Moment == CastMoment.Bite && beat.Age >= 0.22f,
            "lift" => beat.Moment == CastMoment.Lift && beat.Progress >= 0.6f,
            "catch" => beat.Moment == CastMoment.Hold && beat.Age >= 0.4f,
            "empty" => beat.Moment == CastMoment.Empty && beat.Progress >= 0.3f,
            "gotaway" => beat.Moment == CastMoment.Snap && beat.Progress >= 0.12f,
            _ => throw new InvalidOperationException($"Unknown fishing shot '{_plan}'"),
        };
    }

    public override Vector2 Steer(Vector2 move, IReadOnlyList<RemoteEntityView> remotes, Vector2 player)
    {
        if (_plan.Length == 0 || !_session.IsReady || _frame < FirstFrame)
        {
            return _plan.Length == 0 ? move : Vector2.Zero;
        }

        if (!_found)
        {
            this.Seek(player);
        }

        _arrived |= _found && Vector2.DistanceSquared(_stand, player) < 36f;
        // The way there is a straight line: a stand it does not reach is left for another.
        if (_found && !_arrived && _frame > _sought + WalkFrames)
        {
            _tried.Add(_stand);
            _found = false;
        }
        return _found && !_arrived ? Vector2.Normalize(_stand - player) : Vector2.Zero;
    }

    // A method of its own: its search captures, and a capture is allocated on every call of the method that holds it,
    // which Steer is, every frame of every scenario.
    private void Seek(Vector2 player)
    {
        bool shallow = _plan.EndsWith(",shallow", StringComparison.Ordinal);
        Func<ChunkWorld2D, Vector2, bool> shore = shallow ? ShoreSearch.IsShallowFacingEast : ShoreSearch.IsShoreFacingEast;
        _found = ShoreSearch.TryFind(_session.ChunkWorld, player, (world, at) => shore(world, at) && !_tried.Contains(at) && this.IsQuiet(at), out _stand)
            || ShoreSearch.TryFind(_session.ChunkWorld, player, (world, at) => shore(world, at) && !_tried.Contains(at), out _stand);
        _sought = _frame;
    }

    private bool IsQuiet(Vector2 at)
    {
        float safe = _session.ChunkWorld.TileSize * SafeTiles;
        IReadOnlyList<RemoteEntityView> remotes = _session.RemoteEntities;
        for (int i = 0; i < remotes.Count; i++)
        {
            if (remotes[i].Kind == EntityKind.Monster && Vector2.DistanceSquared(remotes[i].Position, at) < safe * safe)
            {
                return false;
            }
        }

        return true;
    }

    private void Press() => _ = _session.TryTriggerPrimaryAction(this.Water(), out _);

    // The moment the world shows, read the way the renderer reads it.
    private CastBeat Beat()
    {
        FishingView view = _session.Fishing.View;
        CastReport report = _log.Note(in view, _session.LocalPlayerInterpolatedPosition, _frame / CaptureRate);
        return CastStory.Of(report.Before, report.Now, report.Age, NibbleSchedule.SeedOf(report.TileX, report.TileY), still: false);
    }

    private Vector2 Water() => _stand + new Vector2(_session.ChunkWorld.TileSize * ReachTiles, 0f);
}
