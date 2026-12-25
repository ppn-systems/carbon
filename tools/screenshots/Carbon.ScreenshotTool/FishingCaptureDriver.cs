// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Contracts.Entities;
using Carbon.Contracts.Items;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Abstractions.World;
using Carbon.Maps.Streaming;

namespace Carbon.ScreenshotTool;

/// <summary>
/// Screenshot driver for the rod and the line (<c>CARBON_CAPTURE_FISHING=cast|wait|bite|catch,shore|shallow</c>): walks to
/// the water's edge, casts east with the REAL request the primary action sends and holds the capture until the server has
/// said what the shot shows.
/// </summary>
/// <param name="session">World session.</param>
/// <param name="plan">The plan; empty or <see langword="null"/> when the scenario does not fish.</param>
internal sealed class FishingCaptureDriver(IWorldSession session, string? plan)
{
    private const int FirstFrame = 30;
    private const int WaitFrames = 30;
    private const int BiteFrames = 3;
    private const int GiveUpFrame = 20000;
    private const float ReachTiles = 3f;

    // A monster this near walks up, hits the angler and calls every cast off.
    private const float SafeTiles = 10f;

    // A step on the way there would call the cast off: the player has to have stood still this long.
    private const int SettleFrames = 45;
    private const int WalkFrames = 600;

    private readonly string _plan = plan ?? string.Empty;
    private readonly string _stage = (plan ?? string.Empty).Split(',')[0];
    private int _frame;
    private readonly List<Vector2> _tried = [];
    private Vector2 _stand;
    private int _sought;
    private bool _found;
    private bool _arrived;
    private Vector2 _last;
    private int _still;
    private int _cast = -1;
    private int _bit = -1;
    private int _reeled = -1;
    private bool _ready;

    public string? Failure => _plan.Length > 0 && !_ready ? $"the fishing shot '{_plan}'" : null;

    public bool IsCaptureWaiting(int frame) => _plan.Length > 0 && !_ready && frame < GiveUpFrame;

    public void Update(int frame)
    {
        _frame = frame;
        if (_plan.Length == 0 || frame < FirstFrame || !session.IsReady || !_arrived || _ready)
        {
            return;
        }

        FishingPhase phase = session.Fishing.View.Phase;
        _still = Vector2.DistanceSquared(_last, session.LocalPlayerInterpolatedPosition) < 0.01f ? _still + 1 : 0;
        _last = session.LocalPlayerInterpolatedPosition;
        // Something that walks into the angler calls the cast off: cast again once they stand still.
        // Called off, lost or never taken up by the server: find a stand again, away from whoever did it, and cast anew.
        if (_cast >= 0 && _reeled < 0 && frame > _cast + SettleFrames && phase is not (FishingPhase.Waiting or FishingPhase.Bite))
        {
            (_cast, _bit) = (-1, -1);
            (_found, _arrived) = (false, false);
            Console.WriteLine($"[Fishing] the cast ended as {phase}: casting again");
        }

        if (_cast < 0 && _still < SettleFrames)
        {
            return;
        }

        if (_cast < 0)
        {
            session.SelectHotbarSlot(0);
            _ = session.TryTriggerPrimaryAction(this.Water(), out _);
            _cast = frame;
            return;
        }

        bool waiting = phase == FishingPhase.Waiting;
        switch (_stage)
        {
            case "cast":
                _ready = waiting;
                break;
            case "wait":
                _ready = waiting && frame >= _cast + WaitFrames;
                break;
            case "bite":
                _bit = _bit < 0 && phase == FishingPhase.Bite ? frame : _bit;
                _ready = _bit >= 0 && frame >= _bit + BiteFrames;
                break;
            default:
                if (_reeled < 0 && phase == FishingPhase.Bite)
                {
                    _ = session.TryTriggerPrimaryAction(this.Water(), out _);
                    _reeled = frame;
                }

                _ready = _reeled >= 0 && phase != FishingPhase.Bite && !waiting;
                break;
        }
    }

    public Vector2 Steer(Vector2 move)
    {
        if (_plan.Length == 0 || !session.IsReady || _frame < FirstFrame)
        {
            return _plan.Length == 0 ? move : Vector2.Zero;
        }

        Vector2 player = session.LocalPlayerInterpolatedPosition;
        if (!_found)
        {
            bool shallow = _plan.EndsWith(",shallow", StringComparison.Ordinal);
            Func<ChunkWorld2D, Vector2, bool> shore = shallow ? ShoreSearch.IsShallowFacingEast : ShoreSearch.IsShoreFacingEast;
            _found = ShoreSearch.TryFind(session.ChunkWorld, player, (world, at) => shore(world, at) && !_tried.Contains(at) && this.IsQuiet(at), out _stand)
                || ShoreSearch.TryFind(session.ChunkWorld, player, (world, at) => shore(world, at) && !_tried.Contains(at), out _stand);
            _sought = _frame;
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

    private bool IsQuiet(Vector2 at)
    {
        float safe = session.ChunkWorld.TileSize * SafeTiles;
        IReadOnlyList<RemoteEntityView> remotes = session.RemoteEntities;
        for (int i = 0; i < remotes.Count; i++)
        {
            if (remotes[i].Kind == EntityKind.Monster && Vector2.DistanceSquared(remotes[i].Position, at) < safe * safe)
            {
                return false;
            }
        }

        return true;
    }

    private Vector2 Water() => _stand + new Vector2(session.ChunkWorld.TileSize * ReachTiles, 0f);
}
