// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using System.Threading;
using Carbon.Abstractions.Social;
using Carbon.Abstractions.World.Snapshots;
using Carbon.AI.Threat;
using Carbon.Application.World.Actors;
using Carbon.Application.World.Combat;
using Carbon.Application.World.Entropy;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Loot;
using Carbon.Application.World.Parties;
using Carbon.Application.World.StatusEffects;
using System.Collections.Frozen;
using Carbon.Maps.Streaming;
using Carbon.Application.World.Players;
using Carbon.Application.World.Quests;
using Carbon.Application.World.Replication;
using Carbon.Application.World.Replication.Messages;
using Carbon.Combat.Statuses;
using Carbon.Combat.Statuses.Config;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities;
using Carbon.Creatures.Components;
using Carbon.Creatures.Definitions;
using Carbon.Creatures.Pets;
using Carbon.Items.Containers;
using Carbon.Items.Catalog.Tools;
using Carbon.Maps.Props;
using Carbon.Primitives.Random;
using Carbon.Progression.Rewards;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.Networking;
using Carbon.Simulation.World;
using Carbon.Maps.Hydrology;
using Carbon.Application.World.WorldBoss;

namespace Carbon.Application.World.Pets;

/// <summary>
/// Pets (ADR-104). A pet is its own entity on a layer nothing strikes, so players, monsters' attacks and area effects
/// never find it; what it takes and deals is settled here. Its bites are the owner's hits. Call under the world lock,
/// except <see cref="TryPetCommand"/>, which takes it.
/// </summary>
internal sealed class PetService
{
    private readonly Dictionary<ulong, PlayerState> _petOwners = new();
    private readonly Entity[] _petScratch = new Entity[32];
    private readonly Entity[] _petBiteTarget = new Entity[1];
    private readonly List<ulong> _petFetchScratch = new(8);
    private readonly PetRules? _petRules;
    private readonly Lock _gate;
    private readonly PlayerRegistry _players;
    private readonly WorldSimulation _simulation;
    private readonly ChunkWorld2D _chunkWorld;
    private readonly Dictionary<ulong, NpcActorProfile> _actorsByNetworkId;
    private readonly CombatService _combat;
    private readonly StatusEffectService _statusEffects;
    private readonly GroundLootService _groundLoot;
    private readonly GroundLootPickupService _lootPickup;
    private readonly PartyShare _partyShare;
    private readonly MonsterCatalog _creatureCatalog;
    private readonly FrozenDictionary<ushort, string> _monsterIdByArchetype;
    private readonly WorldTables _tables;
    private readonly NetworkIds _ids;
    private readonly GameplayEntropy _entropy;
    private readonly OutboundTickBuffer _outbound;
    private readonly TimeProvider _time;
    private readonly bool _isArenaWorld;
    private readonly float _tileSize;
    private readonly ushort _tickRate;
    private readonly uint _monsterLayer;
    private readonly float _entityRadius;
    private readonly IWorldClock _clock;
    private readonly ICharacterChanges _changes;
    private readonly IBagLocks _bags;
    private readonly WorldBossService _boss;
    private readonly IGuardedMonsters _guards;
    private readonly IPlayerVehicles _vehicles;
    private readonly IPlayerDeeds _deeds;

    public PetService(
        Lock gate,
        PlayerRegistry players,
        WorldSimulation simulation,
        ChunkWorld2D chunkWorld,
        Dictionary<ulong, NpcActorProfile> actorsByNetworkId,
        CombatService combat,
        StatusEffectService statusEffects,
        GroundLootService groundLoot,
        GroundLootPickupService lootPickup,
        PartyShare partyShare,
        MonsterCatalog creatureCatalog,
        FrozenDictionary<ushort, string> monsterIdByArchetype,
        PetRules? petRules,
        WorldTables tables,
        NetworkIds ids,
        GameplayEntropy entropy,
        OutboundTickBuffer outbound,
        TimeProvider time,
        bool isArenaWorld,
        float tileSize,
        ushort tickRate,
        uint monsterLayer,
        float entityRadius,
        IWorldClock clock,
        ICharacterChanges changes,
        IBagLocks bags,
        WorldBossService boss,
        IGuardedMonsters guards,
        IPlayerVehicles vehicles,
        IPlayerDeeds deeds)
    {
        _deeds = deeds;
        _gate = gate;
        _players = players;
        _simulation = simulation;
        _chunkWorld = chunkWorld;
        _actorsByNetworkId = actorsByNetworkId;
        _combat = combat;
        _statusEffects = statusEffects;
        _groundLoot = groundLoot;
        _lootPickup = lootPickup;
        _partyShare = partyShare;
        _creatureCatalog = creatureCatalog;
        _monsterIdByArchetype = monsterIdByArchetype;
        _petRules = petRules;
        _tables = tables;
        _ids = ids;
        _entropy = entropy;
        _outbound = outbound;
        _time = time;
        _isArenaWorld = isArenaWorld;
        _tileSize = tileSize;
        _tickRate = tickRate;
        _monsterLayer = monsterLayer;
        _entityRadius = entityRadius;
        _clock = clock;
        _changes = changes;
        _bags = bags;
        _boss = boss;
        _guards = guards;
        _vehicles = vehicles;
    }

    /// <summary>Gives a player entering the world the stable saved with their character.</summary>
    public static void AdmitLocked(PlayerState state, byte[]? stable)
    {
        state.Pets = PetRoster.Deserialize(stable);
        state.Companion.News.Restate(!state.Pets.IsEmpty);
    }

    /// <summary>Summons, dismisses, feeds or releases a pet. Synchronous form used by the tick and tests.</summary>
    /// <returns><see cref="OpStatus.Ok"/> once a <c>PetStatus</c> is queued; <see cref="OpStatus.Forbidden"/> when not in the world.</returns>
    public OpStatus TryPetCommand(ulong connectionId, PetAction action, byte slot, byte bagSlot)
    {
        lock (_gate)
        {
            if (!_players.TryGetByConnection(connectionId, out PlayerState? state) || state.IsDead)
            {
                return OpStatus.Forbidden;
            }

            PetRoster roster = state.Pets;
            PetResult result = PetResult.Refused;
            switch (action)
            {
                case PetAction.Summon when roster.TryChoose(slot):
                    result = PetResult.None;
                    break;
                case PetAction.Dismiss when roster.ActiveSlot != PetRoster.NoSlot:
                    _ = roster.TryChoose(PetRoster.NoSlot);
                    result = PetResult.None;
                    break;
                case PetAction.Release when roster.TryRelease(slot):
                    result = PetResult.Released;
                    break;
                case PetAction.Feed when slot < roster.Count:
                    result = this.FeedPetLocked(state, roster[slot], bagSlot);
                    break;
                case PetAction.Summon or PetAction.Dismiss or PetAction.Feed or PetAction.Release:
                default:
                    break;
            }

            if (result != PetResult.Refused)
            {
                _changes.MarkDirty(state, inventoryChanged: false);
            }

            state.Companion.News.Tell(result);
            return OpStatus.Ok;
        }
    }

    private PetResult FeedPetLocked(PlayerState state, PetRecord pet, byte bagSlot)
    {
        if (_bags.IsBagLocked(state.Session.ConnectionId) ||
            bagSlot >= state.Inventory.Capacity)
        {
            return PetResult.Refused;
        }

        ItemSlot food = state.Inventory.GetSlot(bagSlot);
        if (food.IsEmpty || !pet.IsHungry || _petRules is not { } rules || !rules.Eats(food.ItemId) ||
            !state.Inventory.TryConsumeOne(bagSlot, out ItemSlot left))
        {
            return PetResult.NotFood;
        }

        pet.Eat(rules);
        _outbound.Pending.SlotChanges.Add(new OutboundSlotChange(state.Session.ConnectionId, bagSlot, left));
        _changes.MarkDirty(state, inventoryChanged: true);
        return PetResult.Fed;
    }

    /// <summary>
    /// Offers the taming bait in hand to the nearest wild monster in reach (ADR-104 D1). A treat leaves the bag only when
    /// the chance is rolled.
    /// </summary>
    /// <returns>Whether <paramref name="itemId"/> is the taming bait.</returns>
    public bool TryUseTamingTreatLocked(PlayerState state, uint itemId)
    {
        if (_petRules is not { } rules || itemId != rules.Settings.TreatItem)
        {
            return false;
        }

        PetNews news = state.Companion.News;
        news.Stir();
        int bagSlot = state.Session.SelectedHotbarSlot;
        if (_isArenaWorld || state.Bout is not null || _bags.IsBagLocked(state.Session.ConnectionId))
        {
            news.Tell(PetResult.NotHere);
            return true;
        }

        if (state.Pets.Count >= PetRoster.Capacity)
        {
            news.Tell(PetResult.StableFull);
            return true;
        }

        Entity target = this.FindTameTargetLocked(state, rules, out bool tooHealthy, out bool notYours, out ushort species, out ulong targetId);
        if (!target.IsValid)
        {
            news.Tell(notYours ? PetResult.NotYours : tooHealthy ? PetResult.TooHealthy : PetResult.NoTarget);
            return true;
        }

        if (!state.Inventory.TryConsumeOne(bagSlot, out ItemSlot left))
        {
            news.Tell(PetResult.NoTarget);
            return true;
        }

        _outbound.Pending.SlotChanges.Add(new OutboundSlotChange(state.Session.ConnectionId, (byte)bagSlot, left));
        DeterministicRandom rng = _entropy.KeyAt(_clock.CurrentTick).CreateRandom(GameplayDomain.PetTaming, _clock.CurrentTick, state.Session.PlayerNetworkId);
        if (rng.NextFloat() < rules.TameChance(state.Pets.MissesOf(species)) && state.Pets.TryAdd(species))
        {
            // A tamed monster leaves no loot, no experience and no kill behind.
            _ = _actorsByNetworkId.Remove(targetId);
            _simulation.DespawnEntity(target);
            news.Tell(PetResult.Tamed);
            _deeds.RecordQuestDeed(state, PlayerDeed.Tame, 0U);
        }
        else
        {
            state.Pets.AddMiss(species);
            news.Tell(PetResult.Missed);
        }

        _changes.MarkDirty(state, inventoryChanged: true);
        return true;
    }

    // What one blow records for taming, without the blow (tests).
    internal void NoteTameDamage(PlayerState attacker, ulong monsterNetworkId, float damage)
    {
        if (_actorsByNetworkId.TryGetValue(monsterNetworkId, out NpcActorProfile meta))
        {
            _ = this.NoteTameDamageLocked(attacker, monsterNetworkId, meta, damage);
        }
    }

    // Only a tameable beast keeps count; a hit that found it unhurt starts a new fight.
    public NpcActorProfile NoteTameDamageLocked(PlayerState attacker, ulong monsterNetworkId, NpcActorProfile meta, float damage)
    {
        if (damage <= 0f || meta.Rank >= MonsterRank.Elite || _petRules is not { } rules || !rules.TryGetTrait(meta.ArchetypeId, out _) ||
            !_simulation.TryGetEntityByNetworkId(monsterNetworkId, out Entity monster) || !_simulation.Entities.HasHealth(monster))
        {
            return meta;
        }

        TameClaim claim = meta.Tame;
        HealthComponent hp = _simulation.Entities.GetHealth(monster);
        claim.Record(attacker.Session.CharacterId, damage, fresh: hp.Current + damage >= hp.Max);
        meta = meta with { Tame = claim };
        _actorsByNetworkId[monsterNetworkId] = meta;
        return meta;
    }

    private Entity FindTameTargetLocked(
        PlayerState state,
        PetRules rules,
        out bool tooHealthy,
        out bool notYours,
        out ushort species,
        out ulong networkId)
    {
        tooHealthy = false;
        notYours = false;
        species = 0;
        networkId = 0UL;
        Vector2 origin = _simulation.Entities.GetTransform(state.Entity).Position;
        _simulation.OverlapCircle(origin, rules.Settings.TameReachTiles * _tileSize, _petScratch, out int count, _monsterLayer);
        Span<PartyMemberRef> party = stackalloc PartyMemberRef[PartyRewardSplit.MaxMembers];
        party = party[..(_partyShare.Roster?.CopyMembers(state.Session.CharacterId, party) ?? 0)];
        Entity best = Entity.Null;
        float bestSq = float.MaxValue;
        for (int i = 0; i < count; i++)
        {
            Entity candidate = _petScratch[i];
            if (!this.IsLivingMonster(candidate) ||
                !_simulation.TryGetNetworkIdentity(candidate, out NetworkIdentity identity) ||
                !_actorsByNetworkId.TryGetValue(identity.NetworkId, out NpcActorProfile meta) ||
                meta.Rank >= MonsterRank.Elite || meta.IsBattleMonster || _guards.IsTreasureGuardLocked(identity.NetworkId) ||
                !rules.TryGetTrait(meta.ArchetypeId, out _) ||
                (_simulation.Entities.GetComponent<MonsterComponent>(candidate).Traits & MonsterTraits.Summoned) != 0)
            {
                continue;
            }

            Vector2 position = _simulation.Entities.GetTransform(candidate).Position;
            if (!_combat.HasLineOfSight(origin, position))
            {
                continue;
            }

            HealthComponent hp = _simulation.Entities.GetHealth(candidate);
            if (hp.Current >= hp.Max * rules.Settings.TameHealthFraction)
            {
                tooHealthy = true;
                continue;
            }

            if (!meta.Tame.Allows(state.Session.CharacterId, party))
            {
                notYours = true;
                continue;
            }

            float distanceSq = Vector2.DistanceSquared(origin, position);
            if (distanceSq < bestSq)
            {
                (best, bestSq, species, networkId) = (candidate, distanceSq, meta.ArchetypeId, identity.NetworkId);
            }
        }

        return best;
    }

    private bool IsLivingMonster(Entity entity) =>
        entity.IsValid && _simulation.Entities.IsAlive(entity) && _simulation.Entities.HasTransform(entity) &&
        _simulation.Entities.HasComponent<MonsterComponent>(entity) && _simulation.Entities.HasHealth(entity) &&
        !_simulation.Entities.GetHealth(entity).IsDead;

    // The owner hit this monster; the pet's own bite does not renew it.
    public void NotePetOwnerTargetLocked(PlayerState owner, ulong monsterNetworkId)
    {
        if (!owner.Companion.Aim.IsBiting && _simulation.TryGetEntityByNetworkId(monsterNetworkId, out Entity monster))
        {
            owner.Companion.Aim.NoteStruck(monster, _clock.CurrentTick + (_tickRate * PetHabits.TargetMemorySeconds));
        }
    }

    public void NotePetOwnerAttackerLocked(PlayerState owner, Entity attacker) =>
        owner.Companion.Aim.NoteAttacker(attacker, _clock.CurrentTick + (_tickRate * PetHabits.TargetMemorySeconds));

    // A kill credited to the owner, by either of them, teaches the following pet; the owner's share is untouched.
    public void GrowPetLocked(PlayerState owner, int monsterLevel)
    {
        PetNews news = owner.Companion.News;
        if (_petRules is not { } rules || owner.Pets.Active is not { IsStarving: false } pet || news.Presence != PetPresence.Following)
        {
            return;
        }

        if (pet.Grow((uint)Math.Max(0, rules.Settings.KillExperience + monsterLevel), rules) > 0)
        {
            news.Tell(PetResult.LevelUp);
        }

        news.Stir();
        _changes.MarkDirty(owner, inventoryChanged: false);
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
            this.QueuePetStatusLocked(state, rules);
        }
    }

    private void SpawnPetLocked(PlayerState state, PetRules rules, PetRecord pet)
    {
        PetCompanion companion = state.Companion;
        Vector2 position = _simulation.Entities.GetTransform(state.Entity).Position + PetHabits.Heel;
        ulong networkId = _ids.Next();
        _petOwners[networkId] = state;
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
        _ = _petOwners.Remove(companion.Body.NetworkId);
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
        if (!this.IsLivingMonster(monster))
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

        if (rules.TryGetTrait(pet.Species, out PetTrait trait) && trait == PetTrait.Slow && this.IsLivingMonster(target) && !_boss.IsEventBoss(target) &&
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
                this.IsLivingMonster(companion.Aim.Engaged) && !_boss.IsEventBoss(companion.Aim.Engaged):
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
            if (!this.IsLivingMonster(_petScratch[i]))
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

    private void QueuePetStatusLocked(PlayerState state, PetRules rules)
    {
        PetCompanion companion = state.Companion;
        PetRoster roster = state.Pets;
        PetSlotList slots = default;
        long now = _time.GetUtcNow().ToUnixTimeMilliseconds();
        for (int i = 0; i < roster.Count; i++)
        {
            PetRecord pet = roster[i];
            _ = rules.TryGetTrait(pet.Species, out PetTrait trait);
            slots[i] = new PetSlotSnapshot(
                pet.Species,
                trait,
                pet.Level,
                pet.Experience,
                rules.ExperienceToNext(pet.Level),
                (byte)MathF.Ceiling(pet.Fullness),
                (byte)MathF.Ceiling(pet.Health * 100f),
                (uint)Math.Max(0L, pet.KnockedOutUntilMs - now));
        }

        _outbound.Pending.PetStatuses.Add(new OutboundPetStatus(
            state.Session.ConnectionId,
            new PetStatusSnapshot(
                companion.News.Result,
                companion.News.Presence,
                unchecked((byte)roster.ActiveSlot),
                companion.Body.NetworkId,
                companion.News.Hint.HasValue,
                companion.News.Hint?.X ?? 0f,
                companion.News.Hint?.Y ?? 0f,
                roster.Count,
                slots)));
        companion.News.Sent();
    }

    public void RemovePetLocked(PlayerState state)
    {
        if (state.Companion.Body.IsOut)
        {
            this.DespawnPetLocked(state.Companion);
        }
    }

    public bool TryResolvePetIdentity(ulong networkId, out SpawnIdentity identity)
    {
        if (!_petOwners.TryGetValue(networkId, out PlayerState? owner) || owner.Companion.Body.Record is not { } pet ||
            !_monsterIdByArchetype.TryGetValue(pet.Species, out string? monsterId) ||
            !_creatureCatalog.TryGetIndex(monsterId, out ushort index))
        {
            identity = default;
            return false;
        }

        MonsterDefinition def = _creatureCatalog.GetDefinition(index);
        PetTrait trait = PetTrait.None;
        _ = _petRules?.TryGetTrait(pet.Species, out trait);

        // A pet has no gear: the weapon upgrade byte carries its trait, so everyone sees a glowing one glow.
        identity = SpawnIdentity.Unknown with
        {
            Kind = EntityKind.Pet,
            Name = def.DisplayName,
            Archetype = pet.Species,
            Level = pet.Level,
            WeaponUpgrade = (byte)trait,
        };
        return true;
    }
}
