// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.AI.Components;
using Carbon.AI.Steering;
using Carbon.Application.World.Core;
using Carbon.Application.World.Players;
using Carbon.Application.World.StatusEffects;
using Carbon.Combat.Attacks;
using Carbon.Combat.Statuses;
using Carbon.Contracts.Entities.Attacks;
using Carbon.Contracts.Entities.Presence;
using Carbon.Creatures;
using Carbon.Creatures.Definitions;
using Carbon.Creatures.Spawning;
using Carbon.Creatures.Spawning.Config;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Data.Registry;
using Carbon.Maps.Streaming;
using Carbon.Primitives.Random;
using Carbon.Simulation.Clock;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.Networking;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Monsters.Stalking;

/// <summary>
/// The one that follows (ADR-231): decides who gets it and when, sends it after them, and takes it away. How it walks is
/// <see cref="AiState.Stalk"/>'s, how it leaps the attack system's; this says when.
/// </summary>
internal sealed class StalkingStep
{
    // Keeps the rolls of this step apart from the spawner's, which draws from the same domain.
    private const ulong Stream = 0x524B4C4154530000UL;

    // A blow struck or taken this recently is a fight.
    private const float FightSeconds = 10f;

    // Never saw its target in this long: it found no way to them.
    private const float NeverSeenSeconds = 30f;

    // Gone after this long even if somebody still looks.
    private const float LeavingSeconds = 10f;

    private readonly WorldSimulation _simulation;
    private readonly PlayerRegistry _players;
    private readonly CreatureSystems _creatures;
    private readonly MonsterCatalog _catalog;
    private readonly StatusEffectService _statuses;
    private readonly DefinitionRegistry<uint, ItemArchetype> _items;
    private readonly IGameplayEntropy _entropy;
    private readonly IWorldClock _clock;
    private readonly ChunkWorld2D _world;
    private readonly StalkLighting _lighting;
    private readonly StalkGround _ground;
    private readonly StalkerConfig _config;
    private readonly float _tileSize;
    private readonly int _tickRate;
    private readonly ushort _monsterIndex;
    private readonly ushort _leapProfile;
    private readonly Dictionary<Guid, Hunt> _hunts = [];
    private readonly List<Hunt> _out = [];
    private readonly HashSet<Entity> _hunted = [];

    public StalkingStep(in StalkServices services, in StalkSetting setting)
    {
        (WorldSimulation simulation, PlayerRegistry players, CreatureSystems creatures, MonsterCatalog catalog, StatusEffectService statuses,
            DefinitionRegistry<uint, ItemArchetype> items) = services;
        (IGameplayEntropy entropy, IWorldClock clock, ChunkWorld2D world, StalkerConfig config, float tileSize, int tickRate) = setting;
        _simulation = simulation;
        _players = players;
        _creatures = creatures;
        _catalog = catalog;
        _statuses = statuses;
        _items = items;
        _entropy = entropy;
        _clock = clock;
        _world = world;
        _config = config;
        _tileSize = tileSize;
        _tickRate = tickRate;
        _lighting = new StalkLighting(world, tileSize, config.LavaLightTiles);
        _ground = new StalkGround(world, _lighting, tileSize);
        _monsterIndex = catalog.GetIndex(config.MonsterId);
        _leapProfile = LeapOf(catalog, _monsterIndex);
        creatures.Ai.StalkLight = _lighting;
    }

    /// <summary>Gets how many are followed right now.</summary>
    public int Following => _out.Count;

    /// <summary>Gets the creature that follows the character, or <see cref="Entity.Null"/>.</summary>
    public Entity StalkerOf(Guid characterId) => _hunts.TryGetValue(characterId, out Hunt? hunt) ? hunt.Stalker : Entity.Null;

    /// <summary>Gets the record of the character, or <see langword="null"/> before the step has met them.</summary>
    public Hunt? HuntOf(Guid characterId) => _hunts.GetValueOrDefault(characterId);

    /// <summary>Gets the places of a hunt in this world.</summary>
    public StalkGround Ground => _ground;

    /// <summary>Gets the light that stands in this world.</summary>
    public StalkLighting Lighting => _lighting;

    public void StepLocked()
    {
        ulong tick = _clock.CurrentTick;
        bool isNewSecond = tick % (ulong)_tickRate == 0UL;
        if (isNewSecond)
        {
            this.NoteHunted();
        }

        foreach (KeyValuePair<ulong, PlayerState> kvp in _players)
        {
            PlayerState state = kvp.Value;
            Guid id = state.SourceCharacter.Id;
            if (!_hunts.TryGetValue(id, out Hunt? hunt))
            {
                if (!isNewSecond)
                {
                    continue;
                }

                hunt = new Hunt();
                _hunts.Add(id, hunt);
            }

            hunt.Player = state;
            hunt.SeenTick = tick;
            if (isNewSecond && hunt.Stalker == Entity.Null)
            {
                this.Consider(hunt, state, tick);
            }
        }

        float dt = 1f / _tickRate;
        for (int i = _out.Count - 1; i >= 0; i--)
        {
            if (!this.Drive(_out[i], tick, dt, isNewSecond))
            {
                _out.RemoveAt(i);
            }
        }
    }

    /// <summary>Sends one after the player now, if there is a place for it to be born.</summary>
    public void TrySend(Hunt hunt, PlayerState state, ulong tick)
    {
        DeterministicRandom random = Roll(_entropy, state.Entity, tick);
        Vector2 target = _simulation.Entities.GetTransform(state.Entity).Position;
        if (!_ground.TryPick(target, _config, ref random, out Vector2 position) || this.IsNearAnybody(position))
        {
            return; // tried again the next second
        }

        MonsterDefinition definition = _catalog.GetDefinition(_monsterIndex);
        float distance = Vector2.Distance(position, _world.SpawnWorldPosition);
        MonsterBirth birth = new(
            _monsterIndex, position, _creatures.Spawner.Scaling.Compute(distance, isNight: false, definition), WorldLayers.Monster, WorldLayers.Player)
        {
            Rank = MonsterRank.Normal,
        };
        Entity stalker = MonsterFactory.Spawn(_simulation, _catalog, in birth);
        AiBrainComponent brain = _simulation.Entities.GetComponent<AiBrainComponent>(stalker);
        _simulation.Entities.SetComponent(stalker, brain with { State = AiState.Stalk });
        _simulation.Entities.SetComponent(stalker, new StalkComponent(state.Entity, this.KeepDistance(state)));

        hunt.Stalker = stalker;
        hunt.Phase = HuntPhase.Following;
        hunt.FarSeconds = 0f;
        hunt.Age = 0f;
        hunt.PhaseSeconds = 0f;
        hunt.HasSeen = false;
        hunt.HasSunkLight = false;
        hunt.HasFled = false;
        hunt.FollowSeconds = random.NextFloat(_config.FollowMinSeconds, _config.FollowMaxSeconds);
        _out.Add(hunt);
    }

    private static ushort LeapOf(MonsterCatalog catalog, ushort monsterIndex)
    {
        catalog.GetAttackProfileRange(monsterIndex, out ushort first, out int count);
        for (int i = 0; i < count; i++)
        {
            ushort profileId = (ushort)(first + i);
            if (catalog.TryGetAttackProfileDefinition(profileId, out AttackProfileDefinition? profile) && profile!.Kind == AttackKind.Leap)
            {
                return profileId;
            }
        }

        throw new InvalidOperationException("The one that follows has no leap among its attacks.");
    }

    // Whom a monster is after now; the one that follows is after nobody until it is struck.
    private void NoteHunted()
    {
        _hunted.Clear();
        ComponentPool<AiBrainComponent> brains = _simulation.Entities.GetPool<AiBrainComponent>();
        Span<AiBrainComponent> all = brains.AsSpan();
        for (int i = 0; i < all.Length; i++)
        {
            if (all[i].State is AiState.Chase or AiState.Attack && all[i].TargetEntity.IsValid)
            {
                _ = _hunted.Add(all[i].TargetEntity);
            }
        }
    }

    private bool IsFighting(PlayerState state, ulong tick) =>
        _hunted.Contains(state.Entity) ||
        (state.LastCombatDamageTick != 0UL && tick - state.LastCombatDamageTick < (ulong)(FightSeconds * _tickRate));

    private bool IsPresent(PlayerState state) =>
        !state.IsDead && !state.IsSpectator && !state.IsLingering && _simulation.Entities.IsAlive(state.Entity);

    private bool HasCompany(PlayerState state)
    {
        Vector2 position = _simulation.Entities.GetTransform(state.Entity).Position;
        float reach = _config.CompanyTiles * _tileSize;
        foreach (KeyValuePair<ulong, PlayerState> kvp in _players)
        {
            PlayerState other = kvp.Value;
            if (!ReferenceEquals(other, state) && this.IsPresent(other) &&
                Vector2.DistanceSquared(_simulation.Entities.GetTransform(other.Entity).Position, position) <= reach * reach)
            {
                return true;
            }
        }

        return false;
    }

    private static DeterministicRandom Roll(IGameplayEntropy entropy, Entity player, ulong tick) =>
        entropy.KeyAt(tick).CreateRandom(GameplayDomain.Spawn, Stream | (uint)player.Id, tick);

    private void Consider(Hunt hunt, PlayerState state, ulong tick)
    {
        bool eligible = tick >= hunt.PausedUntilTick && this.IsPresent(state) && !state.IsGodMode && !state.IsCreative &&
            !this.IsFighting(state, tick) && !this.HasCompany(state) &&
            !_ground.IsNearAscent(_simulation.Entities.GetTransform(state.Entity).Position, _config.FarTiles);
        hunt.FarSeconds = eligible ? hunt.FarSeconds + 1f : 0f;
        if (hunt.FarSeconds >= _config.FarSeconds)
        {
            this.TrySend(hunt, state, tick);
        }
    }

    // Born where nobody is near enough to see it come.
    private bool IsNearAnybody(Vector2 position)
    {
        float reach = (_config.BornTiles - 2) * _tileSize;
        foreach (KeyValuePair<ulong, PlayerState> kvp in _players)
        {
            if (this.IsPresent(kvp.Value) &&
                Vector2.DistanceSquared(_simulation.Entities.GetTransform(kvp.Value.Entity).Position, position) < reach * reach)
            {
                return true;
            }
        }

        return false;
    }

    // Just outside the light the player carries; without one, as near as it dares.
    private float KeepDistance(PlayerState state)
    {
        InventoryContainer inventory = state.Inventory;
        int selected = state.Session.SelectedHotbarSlot;
        ItemLightSpec light = CarriedLight.Of(
            _items,
            selected < inventory.Capacity ? inventory.GetSlot(selected).ItemId : 0u,
            inventory.GetSlot(PlayerInventoryLayout.Accessory1Slot).ItemId,
            inventory.GetSlot(PlayerInventoryLayout.Accessory2Slot).ItemId);
        return light.Radius > 0f
            ? light.Radius + (_config.EdgeMarginTiles * _tileSize)
            : _config.DarkKeepTiles * _tileSize;
    }

    // One tick of one hunt; false when it is over.
    private bool Drive(Hunt hunt, ulong tick, float dt, bool isNewSecond)
    {
        Entity stalker = hunt.Stalker;
        PlayerState state = hunt.Player!;
        if (!_simulation.Entities.IsAlive(stalker))
        {
            this.End(hunt, state.Entity, tick);
            return false;
        }

        if (hunt.SeenTick != tick || !this.IsPresent(state))
        {
            this.TakeAway(hunt, tick);
            return false;
        }

        hunt.Age += dt;
        hunt.PhaseSeconds += dt;
        AiBrainComponent brain = _simulation.Entities.GetComponent<AiBrainComponent>(stalker);
        StalkComponent stalk = _simulation.Entities.GetComponent<StalkComponent>(stalker);
        Vector2 position = _simulation.Entities.GetTransform(stalker).Position;
        Vector2 target = _simulation.Entities.GetTransform(state.Entity).Position;

        if (hunt.Phase == HuntPhase.Leaving)
        {
            if (hunt.PhaseSeconds < LeavingSeconds && this.IsNearAnybody(position))
            {
                return true;
            }

            this.TakeAway(hunt, tick);
            return false;
        }

        if (brain.State != AiState.Stalk)
        {
            this.DriveFight(hunt, stalker, in brain);
            return true;
        }

        if (isNewSecond && (this.HasCompany(state) || _ground.IsNearAscent(target, _config.FarTiles / 2)))
        {
            this.Leave(hunt, stalker);
            return true;
        }

        float keep = this.KeepDistance(state);
        if (hunt.Phase == HuntPhase.Sinking || hunt.Phase == HuntPhase.Leaping)
        {
            keep = _config.SinkKeepTiles * _tileSize;
        }

        _simulation.Entities.SetComponent(stalker, stalk with { Target = state.Entity, KeepDistance = keep });

        switch (hunt.Phase)
        {
            case HuntPhase.Leaping:
                this.DriveLeap(hunt, state, stalker, position, target);
                break;
            case HuntPhase.Sinking:
                this.DriveSinking(hunt, state, stalker, position, target, tick, dt);
                break;
            case HuntPhase.Following:
            case HuntPhase.Fighting:
            case HuntPhase.Leaving:
            default:
                // A fight or a flight is handled above: one that reaches here follows again.
                this.DriveFollowing(hunt, state, stalker, in stalk, Vector2.Distance(position, target), keep, tick);
                break;
        }

        return true;
    }

    private void DriveFollowing(
        Hunt hunt, PlayerState state, Entity stalker, in StalkComponent stalk, float distance, float keep, ulong tick)
    {
        if (!hunt.HasSeen)
        {
            hunt.HasSeen = hunt.Age > 1f && stalk.UnseenSeconds <= 0f;
            if (!hunt.HasSeen && hunt.Age > NeverSeenSeconds)
            {
                this.Leave(hunt, stalker);
            }

            return;
        }

        if (stalk.UnseenSeconds >= _config.GiveUpSeconds)
        {
            this.Leave(hunt, stalker);
            return;
        }

        // Only the time it truly is at their heels counts.
        if (distance <= keep + (8f * _tileSize))
        {
            hunt.FollowSeconds -= 1f / _tickRate;
        }

        if (hunt.FollowSeconds > 0f || this.IsFighting(state, tick))
        {
            return;
        }

        DeterministicRandom random = Roll(_entropy, state.Entity, tick);
        if (!hunt.HasSunkLight && random.NextBool(_config.LeaveShare))
        {
            this.Leave(hunt, stalker);
            return;
        }

        hunt.HasSunkLight = true;
        hunt.Phase = HuntPhase.Sinking;
        hunt.PhaseSeconds = 0f;
        _ = _statuses.Apply(state.Entity, _config.SinkingEffect, StatusSource.None, durationSeconds: _config.SinkSeconds);
    }

    private void DriveSinking(
        Hunt hunt, PlayerState state, Entity stalker, Vector2 position, Vector2 target, ulong tick, float dt)
    {
        float reach = _config.LeapTiles * _tileSize;
        if (Vector2.DistanceSquared(position, target) <= reach * reach &&
            !_lighting.IsLit(position) && !_lighting.IsLit(target) && !this.IsFighting(state, tick) &&
            AiSight.HasLineOfSight(_simulation, position, target))
        {
            float damage = _simulation.Entities.GetHealth(state.Entity).Max * _config.LeapHealthShare;
            AttackOrder order = new(_leapProfile, state.Entity, damage, WorldLayers.Player, Accuracy: 0f);
            if (_creatures.Attacks.TryBeginAttack(_simulation, stalker, in order, new FixedTickArgs(tick, dt, tick * dt)))
            {
                hunt.Phase = HuntPhase.Leaping;
                hunt.PhaseSeconds = 0f;
                hunt.HealthAtSign = _simulation.Entities.GetHealth(stalker).Current;
                return;
            }
        }

        if (hunt.PhaseSeconds >= _config.SinkSeconds)
        {
            this.Withdraw(hunt, state, tick);
        }
    }

    // The sign is foiled by a blow at it and by a light that stands; a step aside is the attack's own: a leap does not turn.
    private void DriveLeap(Hunt hunt, PlayerState state, Entity stalker, Vector2 position, Vector2 target)
    {
        if (!_simulation.Entities.TryGetComponent(stalker, out AttackStateComponent attack) || !attack.IsBusy)
        {
            this.Withdraw(hunt, state, _clock.CurrentTick);
            return;
        }

        if (attack.Phase == AttackPhase.Windup &&
            (_simulation.Entities.GetHealth(stalker).Current < hunt.HealthAtSign || _lighting.IsLit(position) || _lighting.IsLit(target)))
        {
            _ = _creatures.Attacks.Cancel(_simulation, stalker);
            this.Withdraw(hunt, state, _clock.CurrentTick);
        }
    }

    // Back beyond the light for a while before it tries again.
    private void Withdraw(Hunt hunt, PlayerState state, ulong tick)
    {
        DeterministicRandom random = Roll(_entropy, state.Entity, tick);
        hunt.Phase = HuntPhase.Following;
        hunt.PhaseSeconds = 0f;
        hunt.FollowSeconds = random.NextFloat(_config.FollowMinSeconds, _config.FollowMaxSeconds);
    }

    // Struck, it fights as any creature does, and flees when little is left of it (ADR-231 D6).
    private void DriveFight(Hunt hunt, Entity stalker, in AiBrainComponent brain)
    {
        if (hunt.Phase != HuntPhase.Fighting)
        {
            if (hunt.Phase == HuntPhase.Leaping)
            {
                _ = _creatures.Attacks.Cancel(_simulation, stalker);
            }

            hunt.Phase = HuntPhase.Fighting;
            hunt.PhaseSeconds = 0f;

            // It is seen now: the next picture of it says so.
            _simulation.MarkDirty(stalker, EntityDirtyMask.Custom);
        }

        HealthComponent health = _simulation.Entities.GetHealth(stalker);
        if (health.Current <= health.Max * _config.FleeHealthShare)
        {
            hunt.HasFled = true;
            this.Leave(hunt, stalker);
        }
        else if (brain.State is AiState.Idle or AiState.Patrol or AiState.ReturnHome)
        {
            this.Leave(hunt, stalker);
        }
    }

    private void Leave(Hunt hunt, Entity stalker)
    {
        _ = _creatures.Attacks.Cancel(_simulation, stalker);
        AiBrainComponent brain = _simulation.Entities.GetComponent<AiBrainComponent>(stalker);
        _simulation.Entities.SetComponent(stalker, brain with { State = AiState.Stalk, TargetEntity = Entity.Null });
        StalkComponent stalk = _simulation.Entities.GetComponent<StalkComponent>(stalker);
        _simulation.Entities.SetComponent(stalker, stalk with { IsLeaving = true });
        _simulation.MarkDirty(stalker, EntityDirtyMask.Custom);
        hunt.Phase = HuntPhase.Leaving;
        hunt.PhaseSeconds = 0f;
    }

    private void TakeAway(Hunt hunt, ulong tick)
    {
        Entity stalker = hunt.Stalker;
        this.End(hunt, hunt.Player!.Entity, tick);
        _simulation.DespawnEntity(stalker);
    }

    // The long pause nobody can guess (ADR-231 D2), longer after it fled.
    private void End(Hunt hunt, Entity player, ulong tick)
    {
        DeterministicRandom random = Roll(_entropy, player, tick);
        float minutes = hunt.HasFled ? _config.FledPauseMinutes : random.NextFloat(_config.PauseMinMinutes, _config.PauseMaxMinutes);
        hunt.Stalker = Entity.Null;
        hunt.Phase = HuntPhase.Following;
        hunt.FarSeconds = 0f;
        hunt.PausedUntilTick = tick + (ulong)(minutes * 60f * _tickRate);
    }
}
