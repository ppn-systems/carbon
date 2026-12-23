// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.AI.Components;
using Carbon.Abstractions.World.Snapshots;
using Carbon.Application.World.Players;
using Carbon.Application.World.Replication.Messages;
using Carbon.Application.World.Weather;
using Carbon.Contracts.Common;
using Carbon.Contracts.Maps;
using Carbon.Contracts.Maps.S2C;
using Carbon.Maps.Weather;
using Carbon.Primitives.Random;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;

namespace Carbon.Application.World;

/// <summary>
/// Weather that changes by itself and matters (ADR-091): the Overworld picks a weather each period with the secret key,
/// rain shortens fishing waits, puts out burning and shortens how far monsters see, and storms add lightning. "Outdoors"
/// is a tile without a roof. A roof is looked up only when something is about to happen to an actor, never for every
/// player on every tick. Without weather rules nothing here changes anything.
/// </summary>
public sealed partial class AuthoritativeWorld
{
    private const int StrikeTargetCap = 64;

    private readonly List<PendingStrike> _pendingStrikes = new(16);
    private readonly Entity[] _strikeScratch = new Entity[StrikeTargetCap];
    private readonly WeatherRules? _weatherRules;
    private long _weatherPeriod = long.MinValue;
    private bool _stormRunning;

    private bool IsRainingLocked =>
        _weatherRules is not null && this.WorldKind == WorldKind.Overworld && _environment.Weather != WeatherKind.Clear;

    private bool IsUnderRoof(Vector2 position) => _chunkWorld.Buildings.IsRoofedAt(
        (int)MathF.Floor(position.X / this.TileSize),
        (int)MathF.Floor(position.Y / this.TileSize));

    internal float DetectionScaleAt(Vector2 position) =>
        this.IsRainingLocked && !this.IsUnderRoof(position) ? _weatherRules!.RainMonsterDetectionMultiplier : 1f;

    /// <summary>Test seam: the weather right now.</summary>
    internal WeatherKind CurrentWeather
    {
        get
        {
            lock (_gate)
            {
                return _environment.Weather;
            }
        }
    }

    /// <summary>Test seam: the status effects, to set an actor burning.</summary>
    internal StatusEffects.StatusEffectService StatusService => _statusEffects;

    // A new period replaces the weather, an admin's /weather included (ADR-091 D2); inside a period nothing is touched.
    private void StepWeatherLocked()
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
        WeatherKind weather = this.WorldKind == WorldKind.Overworld
            ? _weatherRules.Resolve(_entropy.WeatherKey, period)
            : WeatherKind.Clear;
        if (weather == _environment.Weather)
        {
            return;
        }

        _environment.SetWeather(weather);
        WorldEnvironmentSnapshot snapshot = _environment.Snapshot(_currentTick);
        foreach (KeyValuePair<ulong, PlayerState> pair in _players)
        {
            _outbound.Pending.EnvironmentSyncs.Add((pair.Key, snapshot));
        }
    }

    // ADR-091 D3: rain puts out burning on anyone under the open sky, players and monsters alike.
    private void ExtinguishInRainLocked()
    {
        if (!this.IsRainingLocked)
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
    private void StepLightningLocked()
    {
        for (int i = _pendingStrikes.Count - 1; i >= 0; i--)
        {
            if (_currentTick >= _pendingStrikes[i].StrikeTick)
            {
                Vector2 position = _pendingStrikes[i].Position;
                _pendingStrikes.RemoveAt(i);
                this.LandStrikeLocked(position);
            }
        }

        bool storm = this.IsRainingLocked && _environment.Weather == WeatherKind.Thunder;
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
            if (_currentTick < state.NextStrikeTick)
            {
                continue;
            }

            DeterministicRandom random = _entropy.KeyAt(_currentTick).CreateRandom(GameplayDomain.Weather, _currentTick, state.Session.PlayerNetworkId, 3UL);
            bool due = state.NextStrikeTick != 0UL;

            // Uniform in half to one and a half times the mean.
            float seconds = _weatherRules!.LightningMeanSeconds * (0.5f + random.NextFloat());
            state.NextStrikeTick = _currentTick + (ulong)MathF.Ceiling(seconds * this.TickRate);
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
        float distance = MathF.Sqrt(random.NextFloat()) * _weatherRules!.LightningSpreadTiles * this.TileSize;
        Vector2 position = player + new Vector2(MathF.Cos(angle) * distance, MathF.Sin(angle) * distance);
        int tileX = (int)MathF.Floor(position.X / this.TileSize);
        int tileY = (int)MathF.Floor(position.Y / this.TileSize);

        // Never into a village, nor so close that the ring reaches into one.
        if (_chunkWorld.Buildings.IsRoofedAt(tileX, tileY) ||
            (_chunkWorld.Generator.Landmarks?.IsNearAny(tileX, tileY, (int)MathF.Ceiling(LightningWarning.RadiusTiles)) ?? false))
        {
            return;
        }

        ulong strikeTick = _currentTick + (ulong)MathF.Ceiling(LightningWarning.WarningSeconds * this.TickRate);
        _pendingStrikes.Add(new PendingStrike(position, strikeTick));
        this.CollectNearbyConnectionsAroundWorldLocked(position, _aoiRecipientsScratch);
        for (int i = 0; i < _aoiRecipientsScratch.Count; i++)
        {
            _outbound.Pending.LightningWarnings.Add(new OutboundLightningWarning(_aoiRecipientsScratch[i], position.X, position.Y, strikeTick));
        }
    }

    // ADR-091 D4: a share of maximum health to players and monsters in the ring and under the open sky. A player is left
    // with 1 HP at least, a monster that dies pays nothing, and structures are not touched.
    private void LandStrikeLocked(Vector2 position)
    {
        if (_weatherRules is null)
        {
            return;
        }

        float radius = LightningWarning.RadiusTiles * this.TileSize;
        _simulation.OverlapCircle(position, radius, _strikeScratch, out int count, PlayerLayer | MonsterLayer);
        for (int i = 0; i < count; i++)
        {
            Entity target = _strikeScratch[i];
            if (target == _bossEntity || !_simulation.Entities.IsAlive(target) || !_simulation.Entities.HasTransform(target) ||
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
                this.StrikePlayerLocked(state, at, hp, damage);
            }
            else if (hp.Current > 0f && _simulation.TryGetNetworkIdentity(target, out NetworkIdentity monster))
            {
                float left = MathF.Max(0f, hp.Current - damage);
                _simulation.Entities.SetHealth(target, new HealthComponent(left, hp.Max));
                _simulation.MarkDirty(target, Carbon.Simulation.Networking.EntityDirtyMask.Health);
                this.QueueCombatHitLocked(at, 0UL, monster.NetworkId, hp.Current - left, left, false, left <= 0f);
                if (left <= 0f)
                {
                    _ = _actorsByNetworkId.Remove(monster.NetworkId);
                    _simulation.DespawnEntity(target);
                }
            }
        }
    }

    private void StrikePlayerLocked(PlayerState state, Vector2 at, HealthComponent hp, float damage)
    {
        // ADR-084: nothing but the opponent affects a fighter, the sky included.
        if (state.Bout is not null || state.IsDead || state.IsGodMode || state.IsCreative || hp.Current <= 1f || damage <= 0f)
        {
            return;
        }

        float left = MathF.Max(1f, hp.Current - damage);
        _simulation.Entities.SetHealth(state.Entity, new HealthComponent(left, hp.Max));
        _simulation.MarkDirty(state.Entity, Carbon.Simulation.Networking.EntityDirtyMask.Health);
        state.LastCombatDamageTick = _currentTick;
        state.IsStatsDirty = true;
        state.IsPersistenceDirty = true;
        if (this.IsAboardLocked(state))
        {
            this.WearBoatLocked(state, _chunkWorld.WaterRules.BoatWearPerHit);
        }

        this.UnsaddleOnHitLocked(state);
        this.WakeLocked(state);
        this.InterruptMealOnDamageLocked(state);
        this.QueueCombatHitLocked(at, 0UL, state.Session.PlayerNetworkId, hp.Current - left, left, false, false);
    }
}
