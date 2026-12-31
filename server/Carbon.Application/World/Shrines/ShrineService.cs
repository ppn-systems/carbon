// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Abstractions.World;
using Carbon.Application.World.Acts;
using Carbon.Application.World.Core.Combat;
using Carbon.Application.World.Core.Time;
using Carbon.Application.World.Duels;
using Carbon.Application.World.Players;
using Carbon.Application.World.Players.Activities;
using Carbon.Contracts.Common;
using Carbon.Contracts.Maps.Shrines;
using Carbon.Contracts.Maps.Travel;
using Carbon.Maps.Building;
using Carbon.Maps.Props;

namespace Carbon.Application.World.Shrines;

/// <summary>
/// Prayers at <see cref="MapPropKind.AncientShrine"/> props (ADR-126): the server reads the prop from its own terrain,
/// times the prayer on the tick and gives one blessing by biome. Everything runs under the world lock.
/// </summary>
internal sealed class ShrineService
{
    private readonly PlayerRegistry _players;
    private readonly TileReach _reach;
    private readonly StillnessCheck _stillness;
    private readonly ShrineRules _rules;
    private readonly ShrineNews _news;
    private readonly ShrineBlessing _blessing;
    private readonly WorldTicks _ticks;

    /// <summary>The UTC day the last step ran on.</summary>
    private int _day;

    public ShrineService(
        PlayerRegistry players,
        TileReach reach,
        StillnessCheck stillness,
        ShrineRules rules,
        ShrineNews news,
        ShrineBlessing blessing,
        WorldTicks ticks)
    {
        _players = players;
        _reach = reach;
        _stillness = stillness;
        _rules = rules;
        _news = news;
        _blessing = blessing;
        _ticks = ticks;
        _day = rules.Today;
    }

    /// <summary>Starts a prayer at the shrine on the tile. A refused request changes nothing.</summary>
    public OpStatus TryPrayLocked(ulong connectionId, int tileX, int tileY)
    {
        ThingReach reach = InteractionReach.Of(MapPropKind.AncientShrine, _reach.PlacementReachTiles);
        if (!_reach.TryResolveAliveHand(connectionId, tileX, tileY, reach, out PlayerState? state, out WorldMutationOutcome failure))
        {
            return failure.Status;
        }

        // No praying in a duel, from the countdown on: its end puts the effects back, and the blessing would be lost.
        if (state.Bout is DuelFighter || _stillness.IsRiding(state) || !_stillness.TryBegin(state, out Quiet quiet))
        {
            return OpStatus.Forbidden;
        }

        OpStatus status = _rules.Check(state, tileX, tileY);
        if (status != OpStatus.Ok)
        {
            return status;
        }

        ulong duration = (ulong)MathF.Ceiling(_rules.PrayerSeconds * _ticks.Rate);
        state.Prayer = new ShrinePrayer(tileX, tileY, _ticks.Now + duration, quiet);
        _news.QueueStatusLocked(state, ShrinePhase.Praying);
        return OpStatus.Ok;
    }

    /// <summary>Breaks disturbed prayers and blesses finished ones. Runs once per tick, after anything that heals.</summary>
    public void StepLocked()
    {
        this.TurnDayLocked();

        foreach (KeyValuePair<ulong, PlayerState> pair in _players)
        {
            PlayerState state = pair.Value;
            if (state.Prayer is not { } prayer)
            {
                continue;
            }

            Quiet quiet = prayer.Quiet;
            if (_stillness.Disturbance(state, ref quiet) != JourneyStop.None)
            {
                state.Prayer = null;
                _news.QueueStatusLocked(state, ShrinePhase.Interrupted);
            }
            else if (_ticks.Now >= prayer.EndTick)
            {
                state.Prayer = null;
                _blessing.BlessLocked(state, in prayer);
            }
            else
            {
                state.Prayer = prayer with { Quiet = quiet };
            }
        }
    }

    // The client asks no clock: on the first step of a new day, a list of another day is replaced by the empty one.
    private void TurnDayLocked()
    {
        int today = _rules.Today;
        if (today == _day)
        {
            return;
        }

        _day = today;
        foreach (KeyValuePair<ulong, PlayerState> pair in _players)
        {
            if (pair.Value.Shrines.Day != today)
            {
                _news.SendSnapshotLocked(pair.Value);
            }
        }
    }
}
