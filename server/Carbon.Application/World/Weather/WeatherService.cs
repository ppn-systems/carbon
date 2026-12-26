// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Treasure;
using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Abstractions.World.Snapshots;
using Carbon.AI.Components;
using Carbon.Application.World.Actors;
using Carbon.Application.World.Combat;
using Carbon.Application.World.Entropy;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Players;
using Carbon.Application.World.Replication;
using Carbon.Application.World.Replication.Messages;
using Carbon.Application.World.StatusEffects;
using Carbon.Contracts.Common;
using Carbon.Contracts.Maps;
using Carbon.Contracts.Maps.S2C;
using Carbon.Maps.Streaming;
using Carbon.Maps.Weather;
using Carbon.Primitives.Random;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.World;
using Carbon.Application.World.WorldBoss;

namespace Carbon.Application.World.Weather;

/// <summary>
/// Weather that changes by itself and matters (ADR-091): the Overworld picks a weather each period with the secret key,
/// rain shortens fishing waits, puts out burning and shortens how far monsters see, and storms add lightning. "Outdoors"
/// is a tile without a roof. A roof is looked up only when something is about to happen to an actor, never for every
/// player on every tick. Without weather rules nothing here changes anything. Call under the world lock.
/// </summary>
internal sealed class WeatherService : IRain
{
    private const int StrikeTargetCap = 64;

    private readonly List<PendingStrike> _pendingStrikes = new(16);
    private readonly Entity[] _strikeScratch = new Entity[StrikeTargetCap];
    private readonly List<ulong> _viewersScratch = new(64);
    private readonly WeatherRules? _weatherRules;
    private readonly PlayerRegistry _players;
    private readonly WorldSimulation _simulation;
    private readonly ChunkWorld2D _chunkWorld;
    private readonly WorldEnvironmentState _environment;
    private readonly StatusEffectService _statusEffects;
    private readonly CombatService _combat;
    private readonly Dictionary<ulong, NpcActorProfile> _actorsByNetworkId;
    private readonly GameplayEntropy _entropy;
    private readonly OutboundTickBuffer _outbound;
    private readonly TimeProvider _time;
    private readonly WorldKind _worldKind;
    private readonly float _tileSize;
    private readonly ushort _tickRate;
    private readonly uint _strikeLayers;
    private readonly IWorldClock _clock;
    private readonly AreaOfInterest _viewers;
    private readonly WorldBossService _boss;
    private readonly TreasureGuards _treasureGuards;
    private long _weatherPeriod = long.MinValue;
    private bool _stormRunning;

    public WeatherService(
        WeatherRules? weatherRules,
        PlayerRegistry players,
        WorldSimulation simulation,
        ChunkWorld2D chunkWorld,
        WorldEnvironmentState environment,
        StatusEffectService statusEffects,
        CombatService combat,
        Dictionary<ulong, NpcActorProfile> actorsByNetworkId,
        GameplayEntropy entropy,
        OutboundTickBuffer outbound,
        TimeProvider time,
        WorldKind worldKind,
        float tileSize,
        ushort tickRate,
        uint strikeLayers,
        IWorldClock clock,
        AreaOfInterest viewers,
        WorldBossService boss,
        TreasureGuards treasureGuards)
    {
        _treasureGuards = treasureGuards;
        _weatherRules = weatherRules;
        _players = players;
        _simulation = simulation;
        _chunkWorld = chunkWorld;
        _environment = environment;
        _statusEffects = statusEffects;
        _combat = combat;
        _actorsByNetworkId = actorsByNetworkId;
        _entropy = entropy;
        _outbound = outbound;
        _time = time;
        _worldKind = worldKind;
        _tileSize = tileSize;
        _tickRate = tickRate;
        _strikeLayers = strikeLayers;
        _clock = clock;
        _viewers = viewers;
        _boss = boss;
    }

    public bool IsRaining =>
        _weatherRules is not null && _worldKind == WorldKind.Overworld && _environment.Weather != WeatherKind.Clear;

    private bool IsUnderRoof(Vector2 position) => _chunkWorld.Buildings.Roofs.IsRoofedAt(
        (int)MathF.Floor(position.X / _tileSize),
        (int)MathF.Floor(position.Y / _tileSize));

    public float DetectionScaleAt(Vector2 position) =>
        this.IsRaining && !this.IsUnderRoof(position) ? _weatherRules!.RainMonsterDetectionMultiplier : 1f;

    // A new period replaces the weather, an admin's /weather included (ADR-091 D2); inside a period nothing is touched.
    public void StepWeatherLocked()
    {
        if (_weatherRules is null)
        {
            return;
        }

        long period = _time.GetUtcNow().ToUnixTimeSeconds() / _weatherRules.PeriodSeconds;
        if (period == _weatherPeriod)
        {
            return;
        }

        _weatherPeriod = period;
        WeatherKind weather = _worldKind == WorldKind.Overworld
            ? _weatherRules.Resolve(_entropy.WeatherKey, period)
            : WeatherKind.Clear;
        bool rains = weather != WeatherKind.Clear;
        if (weather == _environment.Weather && rains == _environment.ScheduleRains)
        {
            return;
        }

        _environment.ScheduleRains = rains;
        _environment.SetWeather(weather);
        WorldEnvironmentSnapshot snapshot = _environment.Snapshot(_clock.CurrentTick);
        foreach (KeyValuePair<ulong, PlayerState> pair in _players)
        {
            _outbound.Pending.EnvironmentSyncs.Add((pair.Key, snapshot));
        }
    }

    // ADR-091 D3: rain puts out burning on anyone under the open sky, players and monsters alike.
    public void ExtinguishInRainLocked()
    {
        if (!this.IsRaining)
        {
            return;
        }

        foreach (KeyValuePair<ulong, PlayerState> pair in _players)
        {
            this.ExtinguishUnderOpenSkyLocked(pair.Value.Entity);
        }

        ReadOnlySpan<int> monsters = _simulation.Entities.GetPool<AiBrainComponent>().EntitySlots;
        for (int i = 0; i < monsters.Length; i++)
        {
            this.ExtinguishUnderOpenSkyLocked(_simulation.Entities.GetEntity(monsters[i]));
        }
    }

    private void ExtinguishUnderOpenSkyLocked(Entity entity)
    {
        if (_statusEffects.TryGetBuffer(entity, out Carbon.Combat.Statuses.StatusEffectBuffer buffer) &&
            buffer.HasExtinguishedByWater &&
            _simulation.Entities.HasTransform(entity) &&
            !this.IsUnderRoof(_simulation.Entities.GetTransform(entity).Position))
        {
            _ = _statusEffects.ExtinguishInWater(entity, Carbon.Maps.Hydrology.WaterDepthTier.Shallow);
        }
    }

    // Lands the strikes that are due, then, in a storm, warns of the next ones.
    public void StepLightningLocked(MonsterBlowReactions blows)
    {
        for (int i = _pendingStrikes.Count - 1; i >= 0; i--)
        {
            if (_clock.CurrentTick >= _pendingStrikes[i].StrikeTick)
            {
                Vector2 position = _pendingStrikes[i].Position;
                _pendingStrikes.RemoveAt(i);
                this.LandStrikeLocked(position, blows);
            }
        }

        bool storm = this.IsRaining && _environment.Weather == WeatherKind.Thunder;
        if (!storm)
        {
            if (_stormRunning)
            {
                _stormRunning = false;
                foreach (KeyValuePair<ulong, PlayerState> pair in _players)
                {
                    pair.Value.NextStrikeTick = 0UL;
                }
            }

            return;
        }

        _stormRunning = true;
        foreach (KeyValuePair<ulong, PlayerState> pair in _players)
        {
            PlayerState state = pair.Value;
            if (_clock.CurrentTick < state.NextStrikeTick)
            {
                continue;
            }

            DeterministicRandom random = _entropy.KeyAt(_clock.CurrentTick).CreateRandom(GameplayDomain.Weather, _clock.CurrentTick, state.Session.PlayerNetworkId, 3UL);
            bool due = state.NextStrikeTick != 0UL;

            // Uniform in half to one and a half times the mean.
            float seconds = _weatherRules!.LightningMeanSeconds * (0.5f + random.NextFloat());
            state.NextStrikeTick = _clock.CurrentTick + (ulong)MathF.Ceiling(seconds * _tickRate);
            if (due)
            {
                this.WarnStrikeNearLocked(state, ref random);
            }
        }
    }

    private void WarnStrikeNearLocked(PlayerState state, ref DeterministicRandom random)
    {
        if (state.IsDead || state.IsCreative || state.Bout is not null || !_simulation.Entities.HasTransform(state.Entity))
        {
            return;
        }

        Vector2 player = _simulation.Entities.GetTransform(state.Entity).Position;
        if (this.IsUnderRoof(player))
        {
            return;
        }

        float angle = random.NextFloat() * MathF.Tau;
        float distance = MathF.Sqrt(random.NextFloat()) * _weatherRules!.LightningSpreadTiles * _tileSize;
        Vector2 position = player + new Vector2(MathF.Cos(angle) * distance, MathF.Sin(angle) * distance);
        int tileX = (int)MathF.Floor(position.X / _tileSize);
        int tileY = (int)MathF.Floor(position.Y / _tileSize);

        // Never into a village, nor so close that the ring reaches into one.
        if (_chunkWorld.Buildings.Roofs.IsRoofedAt(tileX, tileY) ||
            (_chunkWorld.Generator.Landmarks?.IsNearAny(tileX, tileY, (int)MathF.Ceiling(LightningWarning.RadiusTiles)) ?? false))
        {
            return;
        }

        ulong strikeTick = _clock.CurrentTick + (ulong)MathF.Ceiling(LightningWarning.WarningSeconds * _tickRate);
        _pendingStrikes.Add(new PendingStrike(position, strikeTick));
        _viewers.CollectViewers(position, _viewersScratch);
        for (int i = 0; i < _viewersScratch.Count; i++)
        {
            _outbound.Pending.LightningWarnings.Add(new OutboundLightningWarning(_viewersScratch[i], position.X, position.Y, strikeTick));
        }
    }

    // ADR-091 D4: a share of maximum health to players and monsters in the ring and under the open sky. A player is left
    // with 1 HP at least, and so is a treasure guard, whose hunt would take its death for a fight that was left. Another
    // monster that dies pays nothing, and structures are not touched.
    private void LandStrikeLocked(Vector2 position, MonsterBlowReactions blows)
    {
        if (_weatherRules is null)
        {
            return;
        }

        float radius = LightningWarning.RadiusTiles * _tileSize;
        _simulation.Overlaps.Circle(position, radius, _strikeScratch, out int count, _strikeLayers);
        for (int i = 0; i < count; i++)
        {
            Entity target = _strikeScratch[i];
            if (_boss.IsEventBoss(target) || !_simulation.Entities.IsAlive(target) || !_simulation.Entities.HasTransform(target) ||
                !_simulation.Entities.HasHealth(target))
            {
                continue;
            }

            Vector2 at = _simulation.Entities.GetTransform(target).Position;
            if (Vector2.DistanceSquared(at, position) > radius * radius || this.IsUnderRoof(at))
            {
                continue;
            }

            HealthComponent hp = _simulation.Entities.GetHealth(target);
            float damage = hp.Max * _weatherRules.LightningDamageFraction;
            if (_players.TryGetByEntity(_simulation, target, out PlayerState? state))
            {
                this.StrikePlayerLocked(state, at, hp, damage, blows);
            }
            else if (hp.Current > 0f && _simulation.TryGetNetworkIdentity(target, out NetworkIdentity monster))
            {
                float floor = _treasureGuards.IsGuardLocked(target) ? MathF.Min(1f, hp.Current) : 0f;
                float left = MathF.Max(floor, hp.Current - damage);
                _simulation.Entities.SetHealth(target, new HealthComponent(left, hp.Max));
                _simulation.MarkDirty(target, Carbon.Simulation.Networking.EntityDirtyMask.Health);
                _combat.QueueCombatHit(at, 0UL, monster.NetworkId, hp.Current - left, left, false, left <= 0f);
                if (left <= 0f)
                {
                    _ = _actorsByNetworkId.Remove(monster.NetworkId);
                    _simulation.DespawnEntity(target);
                }
            }
        }
    }

    private void StrikePlayerLocked(PlayerState state, Vector2 at, HealthComponent hp, float damage, MonsterBlowReactions blows)
    {
        // ADR-084: nothing but the opponent affects a fighter, the sky included.
        if (state.Bout is not null || state.IsDead || state.IsGodMode || state.IsCreative || state.IsProtected(_clock.CurrentTick) || hp.Current <= 1f || damage <= 0f)
        {
            return;
        }

        float left = MathF.Max(1f, hp.Current - damage);
        _simulation.Entities.SetHealth(state.Entity, new HealthComponent(left, hp.Max));
        _simulation.MarkDirty(state.Entity, Carbon.Simulation.Networking.EntityDirtyMask.Health);
        state.LastCombatDamageTick = _clock.CurrentTick;
        state.IsStatsDirty = true;
        state.IsPersistenceDirty = true;
        blows.OnHit(state);
        _combat.QueueCombatHit(at, 0UL, state.Session.PlayerNetworkId, hp.Current - left, left, false, false);
    }
}
