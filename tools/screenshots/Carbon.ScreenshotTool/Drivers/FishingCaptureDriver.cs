// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Contracts.Adventures.Fishing;
using Carbon.Contracts.Adventures.Fishing.S2C;
using Carbon.Desktop.Networking.Player;
using Carbon.Contracts.Entities.Presence;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Input;
using Carbon.Desktop.Abstractions.World.Fishing;
using Carbon.Desktop.Rendering.World.Fishing;
using Carbon.Maps.Streaming;
using Carbon.Simulation.Fishing;

namespace Carbon.ScreenshotTool.Drivers;

/// <summary>
/// Screenshot driver for the rod and the line
/// (<c>CARBON_CAPTURE_FISHING=cast|wait|nibble|bite|fight|fightdown|fightnear|fightloss|lift|catch|empty|gotaway,shore|shallow</c>):
/// walks to the water's edge, casts east with the REAL request the primary action sends and holds the capture until the
/// cast's story is at the moment the shot shows. A contest is played by holding the primary action down as a player
/// would: <c>fight</c> is its start, <c>fightdown</c> a moment the fish swims down, <c>fightnear</c> the gauge nearly full, <c>fightloss</c> a hand that never holds with
/// the gauge nearly empty. A <c>see_*</c> moment casts nothing: it stands at the water and waits for somebody else's cast
/// (<see cref="FishingSighting"/>). With <c>,again</c> the client is the one seen: it fishes from the water's edge, over
/// and over, until it is stopped. <c>catch,shore,small</c>, <c>giant</c> or <c>record</c> says that catch of the real one, so the
/// plate of a size that chance seldom gives can be looked at.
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
    private const int LookAhead = 4;

    // How far inland of the one who is watched a watcher stands, the angler and the float both ahead of them.
    private const float InlandTiles = 3f;

    // Time after a cast is over before the next: long enough for the watcher to see a catch held up, and otherwise no more
    // than a lost line needs to fall, so that one who arrives late finds a line out. By the clock: the two clients draw at
    // rates of their own.
    private const long RestAfterCatchMilliseconds = 4000;
    private const long RestMilliseconds = 1200;

    // Frames after a bite before the one who is watched reels it in.
    private const int ReelAfterFrames = 8;

    // Every fish shot sets CARBON_CAPTURE_FRAMES, under which the world's animation clock steps 1/15 s a frame.
    private const float CaptureRate = 15f;

    private readonly string _plan = setup.Words.Fishing ?? string.Empty;
    private readonly string _stage = (setup.Words.Fishing ?? string.Empty).Split(',')[0];
    private readonly IWorldSession _session = setup.Session;
    private readonly bool _again = (setup.Words.Fishing ?? string.Empty).EndsWith(",again", StringComparison.Ordinal);
    private long _busy;
    private int _bit = -1;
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
    private bool _holding;
    private int _peak;
    private bool _said;

    public override DesktopInputFrame PinInput(in DesktopInputFrame input) => _holding ? input with { AttackDown = true } : input;

    public override string? Failure => _plan.Length > 0 && !_ready && !_again ? $"the fishing shot '{_plan}'" : null;

    public override bool IsCaptureWaiting(in CaptureFrame view) => _plan.Length > 0 && !_ready && view.Frame < GiveUpFrame;

    public override void Update(int frame)
    {
        _frame = frame;
        _holding = this.Holds();
        if (_plan.Length == 0 || frame < FirstFrame || !_session.IsReady || !_arrived || _ready)
        {
            return;
        }

        if (_stage.StartsWith("see_", StringComparison.Ordinal))
        {
            _ready = FishingSighting.Shows(_session.RemoteEntities, _stage);
            return;
        }

        FishingPhase phase = _session.Fishing.View.Phase;
        _still = Vector2.DistanceSquared(_last, _session.LocalPlayerInterpolatedPosition) < 0.01f ? _still + 1 : 0;
        _last = _session.LocalPlayerInterpolatedPosition;
        // Something that walks into the angler calls the cast off: cast again once they stand still.
        // Called off, lost or never taken up by the server: find a stand again, away from whoever did it, and cast anew.
        bool lost = _stage is "empty" or "gotaway" && phase == FishingPhase.Missed;
        if (_again)
        {
            this.Keep(phase, frame);
            return;
        }

        bool beaten = _stage == "catch" && phase is FishingPhase.Lost or FishingPhase.Missed;
        if (_cast >= 0 && !lost && (_reeled < 0 || beaten) && frame > _cast + SettleFrames && phase is not (FishingPhase.Waiting or FishingPhase.Bite or FishingPhase.Fighting))
        {
            _cast = -1;
            (_found, _arrived, _reeled) = (false, false, -1);
            Console.WriteLine($"[Fishing] the cast ended as {phase}: casting again");
        }

        if (_cast < 0 && _still < SettleFrames)
        {
            return;
        }

        if (_cast < 0)
        {
            _session.Bag.SelectHotbarSlot(0);
            this.Press();
            _cast = frame;
            return;
        }

        this.SayAsAsked(phase);
        CastBeat beat = this.Beat();
        bool reels = _stage switch
        {
            "lift" or "catch" or "fight" or "fightdown" or "fightnear" or "fightloss" => phase == FishingPhase.Bite && beat.Age >= CastStory.TautSeconds,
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
            "fight" => this.Fight() is { IsRunning: true, IsCovering: true, Current.Step: >= 40 },
            "fightdown" => this.Fight() is { IsRunning: true, Current.Step: >= 40 } down && this.FallenFrom(down.Current.Mark),
            "fightnear" => this.Fight() is { IsRunning: true } near && near.Gauge >= 0.82f * FishFightRule.Full,
            "fightloss" => this.Fight() is { IsRunning: true } losing && losing.Gauge <= 0.16f * FishFightRule.Full,
            "lift" => beat.Moment == CastMoment.Lift && beat.Progress >= 0.6f,
            "catch" => beat.Moment == CastMoment.Hold && beat.Age >= 0.4f,
            "empty" => beat.Moment == CastMoment.Empty && beat.Progress >= 0.3f,
            "gotaway" => beat.Moment == CastMoment.Snap && beat.Progress >= 0.12f,
            _ => throw new InvalidOperationException($"Unknown fishing shot '{_plan}'"),
        };
    }

    // The catch the shot asks for, said in place of the real one the moment it lands.
    private void SayAsAsked(FishingPhase phase)
    {
        if (_said || _stage != "catch" || phase != FishingPhase.Caught || _session.Fishing is not FishingSession fishing)
        {
            return;
        }

        (uint Item, uint Grams, FishSize Size, bool Perfect, bool Record)? asked = _plan.Split(',') is [_, _, var word]
            ? word switch
            {
                "small" => (534U, 320U, FishSize.Small, false, false),
                "giant" => (540U, 38_400U, FishSize.Giant, false, false),
                "record" => (536U, 2_700U, FishSize.Large, true, true),
                _ => null,
            }
            : null;
        if (asked is not { } shot)
        {
            return;
        }

        _said = true;
        FishingView view = fishing.View;
        using FishingChangedEvent said = new()
        {
            Phase = FishingPhase.Caught,
            TileX = view.TileX,
            TileY = view.TileY,
            ItemId = (ushort)shot.Item,
            IsPerfect = shot.Perfect,
            WeightGrams = shot.Grams,
            Size = shot.Size,
            IsRecord = shot.Record,
        };
        fishing.OnStatus(said);
    }

    private FishFightView Fight() => _session.Fishing.Fight;

    // Well below the highest it has been, and so turned about.
    private bool FallenFrom(int mark)
    {
        _peak = Math.Max(_peak, mark);
        return _peak - mark >= FishFightRule.Track / 30;
    }

    // Held while the fish is above where the zone is heading, which wins nearly every fish there is.
    private bool Holds()
    {
        FishFightView fight = this.Fight();
        // A shot of the fish swimming down lets the contest run long: the hand rests while the gauge is well up.
        bool rests = _stage == "fightdown" && fight.Gauge >= 0.4f * FishFightRule.Full;
        if (fight.Setup is not { } setup || _stage == "fightloss" || rests)
        {
            return false;
        }

        FishFightState now = fight.Current;
        return now.Mark > now.Zone + (setup.ZoneSize / 2) + (now.Speed * LookAhead);
    }

    // The one who is watched: casts, strikes a bite when its shot is of a catch or a contest, and casts again once it is over.
    private void Keep(FishingPhase phase, int frame)
    {
        if (phase is FishingPhase.Waiting or FishingPhase.Bite or FishingPhase.Fighting)
        {
            _busy = Environment.TickCount64;
            _bit = phase == FishingPhase.Bite ? (_bit < 0 ? frame : _bit) : -1;
            if (_stage is "catch" or "fight" && _bit >= 0 && frame == _bit + ReelAfterFrames)
            {
                this.Press();
            }

            return;
        }

        _bit = -1;
        if (_still >= SettleFrames && (_cast < 0 || Environment.TickCount64 > _busy + (_stage == "catch" ? RestAfterCatchMilliseconds : RestMilliseconds)))
        {
            _session.Bag.SelectHotbarSlot(0);
            this.Press();
            _cast = frame;
            _busy = Environment.TickCount64;
        }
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
        bool shallow = _plan.Contains(",shallow", StringComparison.Ordinal);
        Func<ChunkWorld2D, Vector2, bool> shore = shallow ? ShoreSearch.IsShallowFacingEast : ShoreSearch.IsShoreFacingEast;
        _found = ShoreSearch.TryFind(_session.ChunkWorld, player, (world, at) => shore(world, at) && !_tried.Contains(at) && this.IsQuiet(at), out _stand)
            || ShoreSearch.TryFind(_session.ChunkWorld, player, (world, at) => shore(world, at) && !_tried.Contains(at), out _stand);
        if (_found && _stage.StartsWith("see_", StringComparison.Ordinal))
        {
            // Both clients search from where they entered, so the one who is watched stands where this search ends.
            float tile = _session.ChunkWorld.TileSize;
            _stand += new Vector2(-tile * InlandTiles, tile);
        }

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

    private void Press() => _ = _session.TryTriggerPrimaryAction(this.Water());

    // The moment the world shows, read the way the renderer reads it.
    private CastBeat Beat()
    {
        FishingView view = _session.Fishing.View;
        CastReport report = _log.Note(in view, _session.LocalPlayerInterpolatedPosition, _frame / CaptureRate);
        return CastStory.Of(report.Before, report.Now, report.Age, NibbleSchedule.SeedOf(report.TileX, report.TileY), still: false);
    }

    private Vector2 Water() => _stand + new Vector2(_session.ChunkWorld.TileSize * ReachTiles, 0f);
}
