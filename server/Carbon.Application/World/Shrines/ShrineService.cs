// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.World;
using Carbon.Application.World.Construction;
using Carbon.Application.World.Duels;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Players;
using Carbon.Application.World.Replication;
using Carbon.Application.World.Replication.Messages;
using Carbon.Application.World.StatusEffects;
using Carbon.Combat.Statuses;
using Carbon.Combat.Statuses.Config;
using Carbon.Contracts.Common;
using Carbon.Contracts.Maps;
using Carbon.Maps.Building;
using Carbon.Maps.Props;
using Carbon.Maps.Streaming;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Shrines;

/// <summary>
/// Prayers at <see cref="MapPropKind.AncientShrine"/> props (ADR-126): the server reads the prop from its own terrain,
/// times the prayer on the tick and gives one blessing by biome. Everything runs under the world lock.
/// </summary>
internal sealed class ShrineService
{
    /// <summary>How far (world units) a player may drift before the prayer breaks.</summary>
    private const float DriftTolerance = 4f;
    private const long SecondsPerDay = 86_400L;

    private readonly PlayerRegistry _players;
    private readonly WorldSimulation _simulation;
    private readonly ChunkWorld2D _chunkWorld;
    private readonly TileReach _reach;
    private readonly StatusEffectService _statusEffects;
    private readonly OutboundTickBuffer _outbound;
    private readonly IWorldClock _clock;
    private readonly ICharacterChanges _changes;
    private readonly TimeProvider _time;
    private readonly Func<PlayerState, bool> _isRiding;
    private readonly ushort _tickRate;

    /// <summary>The UTC day the last step ran on.</summary>
    private int _day;

    public ShrineService(
        PlayerRegistry players,
        WorldSimulation simulation,
        ChunkWorld2D chunkWorld,
        TileReach reach,
        StatusEffectService statusEffects,
        OutboundTickBuffer outbound,
        IWorldClock clock,
        ICharacterChanges changes,
        TimeProvider time,
        Func<PlayerState, bool> isRiding,
        ushort tickRate)
    {
        _players = players;
        _simulation = simulation;
        _chunkWorld = chunkWorld;
        _reach = reach;
        _statusEffects = statusEffects;
        _outbound = outbound;
        _clock = clock;
        _changes = changes;
        _time = time;
        _isRiding = isRiding;
        _tickRate = tickRate;
        _day = this.Today;
    }

    /// <summary>Gets the UTC day number now.</summary>
    public int Today => (int)(_time.GetUtcNow().ToUnixTimeSeconds() / SecondsPerDay);

    /// <summary>Starts a prayer at the shrine on the tile. A refused request changes nothing.</summary>
    public OpStatus TryPrayLocked(ulong connectionId, int tileX, int tileY)
    {
        ThingReach reach = InteractionReach.Of(MapPropKind.AncientShrine, _reach.PlacementReachTiles);
        if (!_reach.TryResolveAlivePlayer(connectionId, tileX, tileY, reach, out PlayerState? state, out WorldMutationOutcome failure))
        {
            return failure.Status;
        }

        // No praying in a duel, from the countdown on: its end puts the effects back, and the blessing would be lost.
        if (state.Bout is DuelFighter || _isRiding(state) || !_simulation.Entities.HasHealth(state.Entity))
        {
            return OpStatus.Forbidden;
        }

        OpStatus status = this.CheckShrine(state, tileX, tileY);
        if (status != OpStatus.Ok)
        {
            return status;
        }

        ulong duration = (ulong)MathF.Ceiling(_statusEffects.Catalog.ShrinePrayerSeconds * _tickRate);
        state.Prayer = new ShrinePrayer(
            tileX,
            tileY,
            _clock.CurrentTick + duration,
            _simulation.Entities.GetTransform(state.Entity).Position,
            _simulation.Entities.GetHealth(state.Entity).Current);
        this.QueueStatusLocked(state, ShrinePhase.Praying, 0);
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

            if (this.IsBroken(state, in prayer))
            {
                state.Prayer = null;
                this.QueueStatusLocked(state, ShrinePhase.Interrupted, 0);
            }
            else if (_clock.CurrentTick >= prayer.EndTick)
            {
                state.Prayer = null;
                this.BlessLocked(state, in prayer);
            }
            else
            {
                // A heal must not hide a later, smaller hit: the next step compares with the health of this one.
                state.Prayer = prayer with { Health = _simulation.Entities.GetHealth(state.Entity).Current };
            }
        }
    }

    /// <summary>Tells a player which shrines they used today.</summary>
    public void SendSnapshotLocked(PlayerState state) => this.QueueStatusLocked(state, ShrinePhase.Snapshot, 0);

    // The client asks no clock: on the first step of a new day, a list of another day is replaced by the empty one.
    private void TurnDayLocked()
    {
        int today = this.Today;
        if (today == _day)
        {
            return;
        }

        _day = today;
        foreach (KeyValuePair<ulong, PlayerState> pair in _players)
        {
            if (pair.Value.Shrines.Day != today)
            {
                this.SendSnapshotLocked(pair.Value);
            }
        }
    }

    private bool IsBroken(PlayerState state, in ShrinePrayer prayer) =>
        state.IsDead ||
        state.Bout is DuelFighter || // an accepted duel ends the prayer; the shrine stays unused
        !_simulation.Entities.HasTransform(state.Entity) ||
        !_simulation.Entities.HasHealth(state.Entity) ||
        _simulation.Entities.GetHealth(state.Entity).Current < prayer.Health ||
        Vector2.DistanceSquared(_simulation.Entities.GetTransform(state.Entity).Position, prayer.Origin) > DriftTolerance * DriftTolerance;

    private OpStatus CheckShrine(PlayerState state, int tileX, int tileY)
    {
        if (!_chunkWorld.Props.TryGetPropAt(tileX, tileY, out MapProp prop) || prop.Type != MapPropKind.AncientShrine)
        {
            return OpStatus.NotFound;
        }

        if (state.Shrines.Day != this.Today)
        {
            return OpStatus.Ok;
        }

        string tiles = state.Shrines.Tiles ?? string.Empty;
        if (string.Concat(";", tiles, ";").Contains(string.Concat(";", Encode(tileX, tileY), ";"), StringComparison.Ordinal))
        {
            return OpStatus.Conflict;
        }

        int used = tiles.Length == 0 ? 0 : tiles.AsSpan().Count(';') + 1;
        return used >= _statusEffects.Catalog.ShrineDailyLimit ? OpStatus.RateLimited : OpStatus.Ok;
    }

    private void BlessLocked(PlayerState state, in ShrinePrayer prayer)
    {
        // The day may have turned, or the shrine been built over, during the prayer.
        if (this.CheckShrine(state, prayer.TileX, prayer.TileY) != OpStatus.Ok)
        {
            this.QueueStatusLocked(state, ShrinePhase.Interrupted, 0);
            return;
        }

        string key = ShrineBlessings.ForBiome(_chunkWorld.Chunks.LoadTile(prayer.TileX, prayer.TileY).Biome);
        if (!_statusEffects.Catalog.TryGetByKey(key, out StatusEffectDefinition blessing))
        {
            this.QueueStatusLocked(state, ShrinePhase.Interrupted, 0);
            return;
        }

        foreach (string other in ShrineBlessings.All)
        {
            _ = _statusEffects.RemoveByKey(state.Entity, other);
        }

        _ = _statusEffects.Apply(state.Entity, key, StatusSource.None);
        int today = this.Today;
        string tile = Encode(prayer.TileX, prayer.TileY);
        state.Shrines = state.Shrines.Day == today && !string.IsNullOrEmpty(state.Shrines.Tiles)
            ? new CharacterShrines(today, string.Concat(state.Shrines.Tiles, ";", tile))
            : new CharacterShrines(today, tile);
        _changes.MarkDirty(state, inventoryChanged: false);
        this.QueueStatusLocked(state, ShrinePhase.Blessed, blessing.Id);
    }

    private void QueueStatusLocked(PlayerState state, ShrinePhase phase, ushort blessingId)
    {
        int today = this.Today;
        string[] tiles = state.Shrines.Day == today && !string.IsNullOrEmpty(state.Shrines.Tiles) ? state.Shrines.Tiles.Split(';') : [];
        int[] xs = new int[tiles.Length];
        int[] ys = new int[tiles.Length];
        for (int i = 0; i < tiles.Length; i++)
        {
            int comma = tiles[i].IndexOf(',', StringComparison.Ordinal);
            xs[i] = int.Parse(tiles[i].AsSpan(0, comma), CultureInfo.InvariantCulture);
            ys[i] = int.Parse(tiles[i].AsSpan(comma + 1), CultureInfo.InvariantCulture);
        }

        _outbound.Pending.ShrineStatuses.Add(new OutboundShrineStatus(state.Session.ConnectionId, phase, blessingId, xs, ys));
    }

    private static string Encode(int tileX, int tileY) => string.Create(CultureInfo.InvariantCulture, $"{tileX},{tileY}");
}
