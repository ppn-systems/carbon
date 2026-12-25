// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.AI.Threat;
using Carbon.Application.World.Combat;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Loot;
using Carbon.Application.World.StatusEffects;
using Carbon.Maps.Streaming;
using Carbon.Application.World.Players;
using Carbon.Combat.Statuses;
using Carbon.Combat.Statuses.Config;
using Carbon.Contracts.Entities;
using Carbon.Creatures.Components;
using Carbon.Creatures.Pets;
using Carbon.Items.Containers;
using Carbon.Items.Catalog.Tools;
using Carbon.Maps.Props;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.Networking;
using Carbon.Simulation.World;
using Carbon.Maps.Hydrology;
using Carbon.Application.World.WorldBoss;

namespace Carbon.Application.World.Pets;

/// <summary>
/// The pet in the world (ADR-104). A pet is its own entity on a layer nothing strikes, so players, monsters' attacks and
/// area effects never find it; what it takes and deals is settled here. Its bites are the owner's hits. Call under the
/// world lock.
/// </summary>
internal sealed class PetService
{
    private readonly Entity[] _petScratch = new Entity[32];
    private readonly Entity[] _petBiteTarget = new Entity[1];
    private readonly List<ulong> _petFetchScratch = new(8);
    private readonly PetRules? _petRules;
    private readonly PlayerRegistry _players;
    private readonly WorldSimulation _simulation;
    private readonly ChunkWorld2D _chunkWorld;
    private readonly CombatService _combat;
    private readonly StatusEffectService _statusEffects;
    private readonly GroundLootService _groundLoot;
    private readonly GroundLootPickupService _lootPickup;
    private readonly WorldTables _tables;
    private readonly NetworkIds _ids;
    private readonly TimeProvider _time;
    private readonly bool _isArenaWorld;
    private readonly float _tileSize;
    private readonly ushort _tickRate;
    private readonly uint _monsterLayer;
    private readonly float _entityRadius;
    private readonly IWorldClock _clock;
    private readonly ICharacterChanges _changes;
    private readonly WorldBossService _boss;
    private readonly IPlayerVehicles _vehicles;
    private readonly LivingMonsters _living;
    private readonly PetIdentities _identities;
    private readonly PetStatusReport _status;

    public PetService(
        PlayerRegistry players,
        WorldSimulation simulation,
        ChunkWorld2D chunkWorld,
        CombatService combat,
        StatusEffectService statusEffects,
        GroundLootService groundLoot,
        GroundLootPickupService lootPickup,
        PetRules? petRules,
        WorldTables tables,
        NetworkIds ids,
        TimeProvider time,
        bool isArenaWorld,
        float tileSize,
        ushort tickRate,
        uint monsterLayer,
        float entityRadius,
        IWorldClock clock,
        ICharacterChanges changes,
        WorldBossService boss,
        IPlayerVehicles vehicles,
        PetIdentities identities,
        PetStatusReport status,
        LivingMonsters living)
    {
        _living = living;
        _identities = identities;
        _status = status;
        _players = players;
        _simulation = simulation;
        _chunkWorld = chunkWorld;
        _combat = combat;
        _statusEffects = statusEffects;
        _groundLoot = groundLoot;
        _lootPickup = lootPickup;
        _petRules = petRules;
        _tables = tables;
        _ids = ids;
        _time = time;
        _isArenaWorld = isArenaWorld;
        _tileSize = tileSize;
        _tickRate = tickRate;
        _monsterLayer = monsterLayer;
        _entityRadius = entityRadius;
        _clock = clock;
        _changes = changes;
        _boss = boss;
        _vehicles = vehicles;
    }

    public bool IsPetHiddenLocked(PlayerState state) => this.OwnerOfLocked(state).HidesPet;

    private PetOwner OwnerOfLocked(PlayerState state) => new(
        state.IsDead,
        state.Bout is not null,
        _isArenaWorld,
        state.SwimState != SwimState.Walking,
        _vehicles.IsAboard(state),
        _vehicles.IsRiding(state));

    public void StepPetsLocked(float dt)
    {
        if (_petRules is not { } rules)
        {
            return;
        }

        foreach (KeyValuePair<ulong, PlayerState> kvp in _players)
        {
            PlayerState state = kvp.Value;
            if ((state.Pets.Count > 0 || state.Companion.News.IsDue || state.Companion.Body.IsOut) &&
                _simulation.Entities.IsAlive(state.Entity) && _simulation.Entities.HasTransform(state.Entity))
            {
                this.StepPetLocked(state, rules, dt);
            }
        }
    }

    private void StepPetLocked(PlayerState state, PetRules rules, float dt)
    {
        PetCompanion companion = state.Companion;
        PetRecord? pet = state.Pets.Active;
        PetPresence presence = PetPresence.None;
        if (pet is not null)
        {
            if (pet.IsKnockedOut && pet.TryRecover(_time.GetUtcNow().ToUnixTimeMilliseconds()))
            {
                companion.News.Tell(PetResult.Recovered);
                _changes.MarkDirty(state, inventoryChanged: false);
            }

            presence = pet.PresenceWith(this.OwnerOfLocked(state));
        }

        companion.News.Become(presence);
        if (companion.Body.IsOut && (presence != PetPresence.Following || !companion.Body.Shows(pet)))
        {
            this.DespawnPetLocked(companion);
        }

        if (presence == PetPresence.Following)
        {
            if (!companion.Body.IsOut)
            {
                this.SpawnPetLocked(state, rules, pet!);
            }

            this.DrivePetLocked(state, rules, pet!, dt);
        }

        if (companion.News.IsDue)
        {
            _status.QueueLocked(state, rules);
        }
    }

    private void SpawnPetLocked(PlayerState state, PetRules rules, PetRecord pet)
    {
        PetCompanion companion = state.Companion;
        Vector2 position = _simulation.Entities.GetTransform(state.Entity).Position + PetHabits.Heel;
        ulong networkId = _ids.Next();
        _identities.Add(networkId, state);
        Entity entity = _simulation.SpawnNetworkEntity(networkId, position, _entityRadius);
        _simulation.Entities.SetCollider(entity, new Collider2D(ColliderKind.Circle, _entityRadius, default, false, WorldLayers.Pet, 0U));
        _simulation.Entities.SetVelocity(entity, new Velocity2D(Vector2.Zero));
        float max = rules.MaxHealth(pet.Level);
        _simulation.Entities.SetHealth(entity, new HealthComponent(max * pet.Health, max));
        companion.Body.Embody(pet, entity, networkId);
        companion.Aim.Disengage();
        companion.News.Stir();
    }

    private void DespawnPetLocked(PetCompanion companion)
    {
        this.EndDistractionLocked(companion, Entity.Null);
        _identities.Remove(companion.Body.NetworkId);
        _simulation.DespawnEntity(companion.Body.Entity);
        companion.Body.Leave();
        companion.Aim.Disengage();
        companion.News.DropHint();
        companion.News.Stir();
    }

    // The monster the owner is fighting, else the one fighting the owner; only inside the owner's own reach and sight.
    private Entity PickPetTargetLocked(PetAim aim, PetRules rules, Vector2 ownerPos)
    {
        Entity struck = aim.StruckAt(_clock.CurrentTick);
        if (this.IsInPetReach(struck, rules, ownerPos))
        {
            return struck;
        }

        Entity attacker = aim.AttackerAt(_clock.CurrentTick);
        return this.IsInPetReach(attacker, rules, ownerPos) ? attacker : Entity.Null;
    }

    private bool IsInPetReach(Entity monster, PetRules rules, Vector2 ownerPos)
    {
        if (!_living.Includes(monster))
        {
            return false;
        }

        float reach = rules.Settings.EngageTiles * _tileSize;
        Vector2 position = _simulation.Entities.GetTransform(monster).Position;
        return Vector2.DistanceSquared(ownerPos, position) <= reach * reach && _combat.HasLineOfSight(ownerPos, position);
    }

    private void DrivePetLocked(PlayerState state, PetRules rules, PetRecord pet, float dt)
    {
        PetCompanion companion = state.Companion;
        Entity self = companion.Body.Entity;
        Vector2 ownerPos = _simulation.Entities.GetTransform(state.Entity).Position;
        Vector2 petPos = _simulation.Entities.GetTransform(self).Position;

        this.StarvePetLocked(state, rules, pet, dt);
        Entity target = !pet.IsStarving ? this.PickPetTargetLocked(companion.Aim, rules, ownerPos) : Entity.Null;
        companion.Aim.Engage(target, _clock.CurrentTick + (ulong)(rules.Settings.BiteSeconds * _tickRate));

        Vector2 goal = target.IsValid ? _simulation.Entities.GetTransform(target).Position : ownerPos + PetHabits.Heel;
        Vector2 to = goal - petPos;
        float distance = to.Length();
        Vector2 velocity = Vector2.Zero;
        if (Vector2.DistanceSquared(ownerPos, petPos) > PetHabits.TeleportPixels * PetHabits.TeleportPixels)
        {
            _simulation.EnqueueCommand(SimulationCommand.Teleport(self, ownerPos));
        }
        else if (distance > (target.IsValid ? PetHabits.BiteReachPixels - PetHabits.BiteClosingPixels : PetHabits.HeelSlackPixels))
        {
            velocity = to / distance * MathF.Min(PetHabits.MaxSpeed, distance * PetHabits.SpeedPerPixel);
        }

        ref Velocity2D current = ref _simulation.Entities.GetVelocity(self);
        if (current.Linear != velocity)
        {
            current.Linear = velocity;
            _simulation.MarkDirty(self, EntityDirtyMask.Velocity);
        }

        if (target.IsValid && distance <= PetHabits.BiteReachPixels)
        {
            this.FightPetLocked(state, rules, pet, target, ownerPos);
        }
        else if (!target.IsValid && (_clock.CurrentTick % _tickRate) == 0UL && pet.TryHealOneSecond())
        {
            this.ShowPetHealthLocked(state, rules, pet);
        }

        if (!companion.Body.IsOut)
        {
            return;
        }

        if (companion.Hold.IsOver(_clock.CurrentTick))
        {
            this.EndDistractionLocked(companion, state.Entity);
        }

        this.StepPetTraitLocked(state, rules, pet, ownerPos);
    }

    private void StarvePetLocked(PlayerState state, PetRules rules, PetRecord pet, float dt)
    {
        if (pet.Starve(dt, rules))
        {
            state.Companion.News.Stir();
            _changes.MarkDirty(state, inventoryChanged: false);
        }
    }

    private void FightPetLocked(PlayerState state, PetRules rules, PetRecord pet, Entity target, Vector2 ownerPos)
    {
        PetCompanion companion = state.Companion;
        if (companion.Aim.CanBeHurt(_clock.CurrentTick) && !_boss.IsEventBoss(target) &&
            _simulation.Entities.TryGetComponent(target, out MonsterComponent monster))
        {
            companion.Aim.Hurt(_clock.CurrentTick + (ulong)(rules.Settings.BiteSeconds * _tickRate));
            pet.TakeHit(monster.Damage, rules);
            this.ShowPetHealthLocked(state, rules, pet);
            if (pet.TryKnockOut(_time.GetUtcNow().ToUnixTimeMilliseconds(), rules))
            {
                companion.News.Tell(PetResult.KnockedOut);
                companion.News.Become(PetPresence.KnockedOut);
                this.DespawnPetLocked(companion);
                return;
            }
        }

        if (!companion.Aim.CanBite(_clock.CurrentTick))
        {
            return;
        }

        ItemSlot held = state.Session.SelectedHotbarSlot < state.Inventory.Capacity
            ? state.Inventory.GetSlot(state.Session.SelectedHotbarSlot)
            : ItemSlot.Empty;
        float strike = ToolUsagePolicy.EvaluateCombatStrike(_tables.ItemRules, in held, state.Stats.DamageBonus).Damage * state.Stats.AttackMultiplier;
        _petBiteTarget[0] = target;
        companion.Aim.BeginBite(_clock.CurrentTick + (ulong)(rules.Settings.BiteSeconds * _tickRate));
        _ = _combat.ApplyMonsterHits(
            state, ownerPos, Vector2.Zero, _petBiteTarget, rules.BiteDamage(strike, pet.Level), isCritical: false, knockbackSpeed: 0f,
            strikerNetworkId: companion.Body.NetworkId);
        companion.Aim.EndBite();

        if (rules.TryGetTrait(pet.Species, out PetTrait trait) && trait == PetTrait.Slow && _living.Includes(target) && !_boss.IsEventBoss(target) &&
            _statusEffects.Catalog.TryGetByKey("slowed", out StatusEffectDefinition slow))
        {
            _ = _statusEffects.Attach(target);
            _ = _statusEffects.Apply(target, slow, state.Entity, StatusSource.Skill, 0);
        }
    }

    private void ShowPetHealthLocked(PlayerState state, PetRules rules, PetRecord pet)
    {
        float max = rules.MaxHealth(pet.Level);
        _simulation.Entities.SetHealth(state.Companion.Body.Entity, new HealthComponent(max * pet.Health, max));
        _simulation.MarkDirty(state.Companion.Body.Entity, EntityDirtyMask.Health);
        state.Companion.News.Stir();
        _changes.MarkDirty(state, inventoryChanged: false);
    }

    // A moment only, then the monster goes back to the owner: a pet is never a shield.
    private void EndDistractionLocked(PetCompanion companion, Entity owner)
    {
        Entity monster = companion.Hold.Release();
        if (!monster.IsValid || !_simulation.Entities.IsAlive(monster))
        {
            return;
        }

        EnemyLoss.TurnAway(_simulation.Entities, monster, companion.Body.Entity, owner);
    }

    private void StepPetTraitLocked(PlayerState state, PetRules rules, PetRecord pet, Vector2 ownerPos)
    {
        PetCompanion companion = state.Companion;
        if (!rules.TryGetTrait(pet.Species, out PetTrait trait))
        {
            return;
        }

        bool second = (_clock.CurrentTick % _tickRate) == 0UL;
        switch (trait)
        {
            case PetTrait.Fetch when second && state.Bout is null:
                _groundLoot.CollectOwnedWithin(state.Session.CharacterId, ownerPos, PetHabits.FetchTiles * _tileSize, _petFetchScratch);
                for (int i = 0; i < _petFetchScratch.Count; i++)
                {
                    float reach = (PetHabits.FetchTiles * _tileSize) + _entityRadius;
                    _ = _lootPickup.TryPickup(state, _petFetchScratch[i], reach * reach);
                }

                break;
            case PetTrait.Warn when second:
                this.SetPetHintLocked(companion, this.FindNearestMonsterLocked(ownerPos, PetHabits.WarnTiles * _tileSize));
                break;
            case PetTrait.Prospect when (_clock.CurrentTick % (_tickRate * PetHabits.ProspectSeconds)) == 0UL:
                this.SetPetHintLocked(companion, this.FindNearestOreLocked(ownerPos));
                break;
            case PetTrait.Distract when companion.Aim.Engaged.IsValid && companion.Hold.IsReady(_clock.CurrentTick) &&
                _living.Includes(companion.Aim.Engaged) && !_boss.IsEventBoss(companion.Aim.Engaged):
                ulong until = _clock.CurrentTick + (_tickRate * PetHabits.DistractionSeconds);
                companion.Hold.Take(companion.Aim.Engaged, until, _clock.CurrentTick + (_tickRate * PetHabits.DistractionCooldownSeconds));
                _simulation.Entities.GetAttachmentStore<ThreatTable>()
                    .GetOrAdd(companion.Aim.Engaged, static () => new ThreatTable())
                    .Taunt(companion.Body.Entity, until);
                break;
            case PetTrait.None or PetTrait.Fetch or PetTrait.Warn or PetTrait.Glow or PetTrait.Slow or PetTrait.Distract or PetTrait.Prospect:
            default:
                break;
        }
    }

    private void SetPetHintLocked(PetCompanion companion, Vector2? hint)
    {
        // A hint that only drifted within a tile is the same hint.
        bool same = hint is { } next && companion.News.Hint is { } last
            ? Vector2.DistanceSquared(next, last) <= _tileSize * _tileSize
            : hint is null && companion.News.Hint is null;
        if (!same)
        {
            companion.News.Point(hint);
        }
    }

    private Vector2? FindNearestMonsterLocked(Vector2 from, float radius)
    {
        _simulation.OverlapCircle(from, radius, _petScratch, out int count, _monsterLayer);
        Vector2? best = null;
        float bestSq = float.MaxValue;
        for (int i = 0; i < count; i++)
        {
            if (!_living.Includes(_petScratch[i]))
            {
                continue;
            }

            Vector2 position = _simulation.Entities.GetTransform(_petScratch[i]).Position;
            float distanceSq = Vector2.DistanceSquared(from, position);
            if (distanceSq < bestSq)
            {
                (best, bestSq) = (position, distanceSq);
            }
        }

        return best;
    }

    private static bool IsOre(MapPropKind prop) => prop is >= MapPropKind.CopperVein and <= MapPropKind.CrystalCluster;

    private Vector2? FindNearestOreLocked(Vector2 from)
    {
        int centerX = (int)MathF.Floor(from.X / _tileSize);
        int centerY = (int)MathF.Floor(from.Y / _tileSize);
        Vector2? best = null;
        int bestSq = int.MaxValue;
        for (int dy = -PetHabits.ProspectTiles; dy <= PetHabits.ProspectTiles; dy++)
        {
            for (int dx = -PetHabits.ProspectTiles; dx <= PetHabits.ProspectTiles; dx++)
            {
                int distanceSq = (dx * dx) + (dy * dy);
                if (distanceSq < bestSq && _chunkWorld.TryPeekPropAt(centerX + dx, centerY + dy, out MapProp prop) && IsOre(prop.Type))
                {
                    bestSq = distanceSq;
                    best = new Vector2((centerX + dx + 0.5f) * _tileSize, (centerY + dy + 0.5f) * _tileSize);
                }
            }
        }

        return best;
    }

    public void RemovePetLocked(PlayerState state)
    {
        if (state.Companion.Body.IsOut)
        {
            this.DespawnPetLocked(state.Companion);
        }
    }
}
