// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Death;
using Carbon.Application.World.Deeds;
using Carbon.Application.World.Bouts;
using Carbon.Application.World.Actions;
using Carbon.Application.World.Codex;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Players;
using Carbon.Application.World.Quests;
using Carbon.Application.World.Replication;
using Carbon.Application.World.Replication.Messages;
using Carbon.Application.World.StatusEffects;
using Carbon.Combat.Events;
using Carbon.Combat.Statuses;
using Carbon.Contracts.Common;
using Carbon.Contracts.Items;
using Carbon.Contracts.Entities;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Maps.Building.Rooms;
using Carbon.Maps.Hydrology;
using Carbon.Maps.Streaming;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.World;
using Carbon.Survival.Components;
using Carbon.Survival.Events;
using Carbon.Survival.Systems;
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Threading;
using Carbon.Application.World.Combat;
using Carbon.Application.World.Fishing;

namespace Carbon.Application.World.Needs;

/// <summary>
/// Survival needs integration: feeds player activity into <see cref="NeedsSystem"/>, starts timed meals for
/// edible consumables, consumes the item when <see cref="EatActionSystem"/> completes the meal, applies the
/// needs' speed/regen effects, and routes starvation death through the normal respawn path.
/// </summary>
internal sealed class SurvivalService
{
    private const float FightingWindowSeconds = 6f;

    private readonly List<(ushort SlotIndex, ItemSlot Slot)> _spoiledSlotsScratch = new(8);
    private readonly Lock _gate;
    private readonly PlayerRegistry _players;
    private readonly WorldSimulation _simulation;
    private readonly ChunkWorld2D _chunkWorld;
    private readonly NeedsService _needs;
    private readonly WorldTables _tables;
    private readonly StatusEffectService _statusEffects;
    private readonly OutboundTickBuffer _outbound;
    private readonly CodexDiscoveries _codex;
    private readonly ConsumableEffects _consumables;
    private readonly RoomComfort _comfort;
    private readonly float _tileSize;
    private readonly ushort _tickRate;
    private readonly bool _isArenaWorld;
    private readonly IWorldClock _clock;
    private readonly ICharacterChanges _characters;
    private readonly PlayerDeeds _deeds;
    private readonly CombatService _hits;
    private readonly FishingLines _casts;
    private readonly PlayerVehicles _vehicles;
    private readonly HomeClaim _home;

    public SurvivalService(
        Lock gate,
        PlayerRegistry players,
        WorldSimulation simulation,
        ChunkWorld2D chunkWorld,
        NeedsService needs,
        WorldTables tables,
        StatusEffectService statusEffects,
        OutboundTickBuffer outbound,
        CodexDiscoveries codex,
        ConsumableEffects consumables,
        RoomComfort comfort,
        float tileSize,
        ushort tickRate,
        bool isArenaWorld,
        IWorldClock clock,
        ICharacterChanges characters,
        PlayerDeeds deeds,
        CombatService hits,
        FishingLines casts,
        PlayerVehicles vehicles,
        HomeClaim home)
    {
        _gate = gate;
        _players = players;
        _simulation = simulation;
        _chunkWorld = chunkWorld;
        _needs = needs;
        _tables = tables;
        _statusEffects = statusEffects;
        _outbound = outbound;
        _codex = codex;
        _consumables = consumables;
        _comfort = comfort;
        _tileSize = tileSize;
        _tickRate = tickRate;
        _isArenaWorld = isArenaWorld;
        _clock = clock;
        _characters = characters;
        _deeds = deeds;
        _hits = hits;
        _casts = casts;
        _vehicles = vehicles;
        _home = home;
    }

    /// <summary>Gets whether the player's body moved last tick (drives needs activity and stamina regen).</summary>
    public bool IsPlayerMovingLocked(PlayerState state) =>
        _simulation.Entities.HasVelocity(state.Entity) &&
        _simulation.Entities.GetVelocity(state.Entity).Linear.LengthSquared() > 1f;

    private bool IsUnableToRest(PlayerState state) =>
        state.SwimState >= SwimState.Swimming || _vehicles.IsAboard(state) || _vehicles.IsRiding(state);

    public void PrepareNeedsForTickLocked(PlayerState state, bool isSprinting)
    {
        if (!_simulation.Entities.HasComponent<NeedsComponent>(state.Entity))
        {
            return;
        }

        bool isMoving = this.IsPlayerMovingLocked(state);
        bool isFighting = state.IsInCombat(_clock.CurrentTick, _tickRate, FightingWindowSeconds);

        // A sleeper whose bed was destroyed or deconstructed wakes up, as does anyone who took to water, boat or mount.
        if ((state.RestMode != RestMode.None && this.IsUnableToRest(state)) ||
            (state.RestMode is RestMode.Sleeping or RestMode.SleepingComfortable &&
            !_needs.IsIntactBed(state.RestBedTileX, state.RestBedTileY)))
        {
            this.WakeLocked(state);
        }

        // Swimming and diving (ADR-032) tire and hunger like the swimming activity of needs.json.
        _needs.SetActivity(state.Entity, state.RestMode, isFighting, isSprinting, isMoving, isSwimming: state.SwimState >= SwimState.Swimming);
        _statusEffects.MirrorPoisonIntoNeeds(state.Entity);
        _comfort.ApplyRoomComfortLocked(state);

        // Cancel the meal if the food left its reserved slot (dropped, moved, traded) so nothing is eaten for free.
        if (state.EatingSlot >= 0 && EatActionSystem.IsEating(_simulation, state.Entity))
        {
            ItemSlot reserved = state.Inventory.GetSlot(state.EatingSlot);
            if (reserved.IsEmpty || reserved.ItemId != state.EatingItemId)
            {
                _ = EatActionSystem.CancelEat(_simulation, state.Entity);
            }
        }
    }

    /// <summary>
    /// Starts a meal when the active slot holds a food from <c>food.json</c>. The item code is resolved from the
    /// built-in catalog first, then from the data-driven economy catalog (<c>items.json</c>).
    /// </summary>
    public bool TryBeginEatingActiveSlotLocked(PlayerState state, in ItemSlot activeSlot)
    {
        if (activeSlot.IsEmpty || activeSlot.Quantity <= 0)
        {
            return false;
        }

        if (!_needs.TryGetFoodCode(activeSlot.ItemId, out string code))
        {
            return false;
        }

        OpStatus status = _needs.BeginEat(state.Entity, code);
        if (status == OpStatus.Ok)
        {
            state.EatingSlot = state.Session.SelectedHotbarSlot;
            state.EatingItemId = activeSlot.ItemId;
            state.IsStatsDirty = true;
        }

        // Edible items are always handled here (Conflict = already eating or too full) and never fall back to an
        // instant potion use.
        return true;
    }

    /// <summary>
    /// Ages perishable food in every online player's inventory (ADR-016). Stacks that are first seen are stamped with
    /// the food's spoil time; spoiled stacks turn into their <c>spoilsInto</c> item. Only stamps and spoils are sent to
    /// the client (it counts down locally between them), so the steady state sends no packets.
    /// </summary>
    public void AdvanceFoodSpoilageLocked(float elapsedSeconds)
    {
        foreach (KeyValuePair<ulong, PlayerState> kvp in _players)
        {
            PlayerState state = kvp.Value;
            _spoiledSlotsScratch.Clear();
            _needs.AdvanceSpoilage(state.Inventory, elapsedSeconds, _spoiledSlotsScratch);
            for (int i = 0; i < _spoiledSlotsScratch.Count; i++)
            {
                (ushort slotIndex, ItemSlot slot) = _spoiledSlotsScratch[i];
                _outbound.Pending.SlotChanges.Add(new OutboundSlotChange(state.Session.ConnectionId, slotIndex, slot));
            }

            if (_spoiledSlotsScratch.Count > 0)
            {
                _characters.MarkDirty(state, inventoryChanged: true);
            }
        }
    }

    public void ProcessSurvivalEventsLocked(PlayerDeathService death, BoutService bouts)
    {
        ReadOnlySpan<MealCompletedEvent> meals = _simulation.Events.Read<MealCompletedEvent>();
        for (int i = 0; i < meals.Length; i++)
        {
            if (_players.TryGetByEntity(_simulation, meals[i].Entity, out PlayerState? state))
            {
                this.ConsumeEatenItemLocked(state);

                // ADR-029 D6: food poisoning is the poisoned status effect.
                if (meals[i].Poisoned)
                {
                    _ = _statusEffects.Apply(state.Entity, StatusEffectKeys.Poisoned, StatusSource.Food, durationSeconds: _needs.Config.PoisonDurationSeconds);
                }
            }
        }

        ReadOnlySpan<MealInterruptedEvent> interrupts = _simulation.Events.Read<MealInterruptedEvent>();
        for (int i = 0; i < interrupts.Length; i++)
        {
            if (_players.TryGetByEntity(_simulation, interrupts[i].Entity, out PlayerState? state))
            {
                state.EatingSlot = -1;
                state.IsStatsDirty = true;
            }
        }

        ReadOnlySpan<NeedStateChangedEvent> changes = _simulation.Events.Read<NeedStateChangedEvent>();
        for (int i = 0; i < changes.Length; i++)
        {
            if (_players.TryGetByEntity(_simulation, changes[i].Entity, out PlayerState? state))
            {
                state.IsStatsDirty = true;
                _characters.MarkDirty(state, inventoryChanged: false);
            }
        }

        // NeedsSystem publishes starvation pulses as self-inflicted DamageEvent / EntityKilledEvent.
        ReadOnlySpan<DamageEvent> damage = _simulation.Events.Read<DamageEvent>();
        for (int i = 0; i < damage.Length; i++)
        {
            ref readonly DamageEvent hit = ref damage[i];
            if (hit.Attacker == hit.Target && _players.TryGetByEntity(_simulation, hit.Target, out PlayerState? state))
            {
                state.IsStatsDirty = true;
                _characters.MarkDirty(state, inventoryChanged: false);
            }
        }

        ReadOnlySpan<EntityKilledEvent> kills = _simulation.Events.Read<EntityKilledEvent>();
        for (int i = 0; i < kills.Length; i++)
        {
            ref readonly EntityKilledEvent kill = ref kills[i];
            if (kill.Killer == kill.Victim &&
                _players.TryGetByEntity(_simulation, kill.Victim, out PlayerState? state) &&
                _simulation.Entities.HasTransform(state.Entity))
            {
                // ADR-084 D4: in a duel nobody dies; the fighter loses it. A duel that just restored them leaves them alive.
                if (state.Bout is not null)
                {
                    bouts.DefeatFighterLocked(state, byEnemy: false);
                    continue;
                }

                if (_simulation.Entities.GetHealth(state.Entity).Current > 0f)
                {
                    continue;
                }

                // Starvation (health is already 0) enters the same dead state as a monster kill (ADR-031).
                Vector2 deathPos = _simulation.Entities.GetTransform(state.Entity).Position;
                death.KillPlayerLocked(state, 0UL, deathPos, DeathCause.Starvation);
                _hits.QueueCombatHit(deathPos, state.Session.PlayerNetworkId, state.Session.PlayerNetworkId, 0f, 0f, false, true);
            }
        }

        _simulation.Events.Clear<MealCompletedEvent>();
        _simulation.Events.Clear<MealInterruptedEvent>();
        _simulation.Events.Clear<NeedStateChangedEvent>();
        _simulation.Events.Clear<DamageEvent>();
        _simulation.Events.Clear<EntityKilledEvent>();
    }

    private void ConsumeEatenItemLocked(PlayerState state)
    {
        int slotIndex = state.EatingSlot;
        state.EatingSlot = -1;
        state.IsStatsDirty = true;
        if (slotIndex < 0)
        {
            return;
        }

        ItemSlot slot = state.Inventory.GetSlot(slotIndex);
        if (slot.IsEmpty || slot.ItemId != state.EatingItemId)
        {
            return;
        }

        if (_tables.ItemRules.Items.TryGet(slot.ItemId, out ItemArchetype? def))
        {
            _codex.RecordItemDiscoveredLocked(state, slot.ItemId);
            float restoreScale = 1f;
            if (_simulation.Entities.HasTransform(state.Entity))
            {
                Vector2 pos = _simulation.Entities.GetTransform(state.Entity).Position;
                int tx = (int)MathF.Floor(pos.X / _tileSize);
                int ty = (int)MathF.Floor(pos.Y / _tileSize);
                if (RoomRoleClassifier.Classify(_chunkWorld.Buildings, tx, ty).Role == RoomRole.Kitchen)
                {
                    restoreScale = 1.15f;
                }
            }

            _ = _consumables.Apply(state, def, restoreScale);
        }

        _ = state.Inventory.TryConsumeOne(slotIndex, out ItemSlot updated);
        _outbound.Pending.SlotChanges.Add(new OutboundSlotChange(state.Session.ConnectionId, (ushort)slotIndex, updated));
        _characters.MarkDirty(state, inventoryChanged: true);
    }

    public void InterruptMealOnDamageLocked(PlayerState victim)
    {
        _ = EatActionSystem.CancelEat(_simulation, victim.Entity, MealInterruptReason.Damaged);
        _casts.EndLocked(victim, FishingPhase.Cancelled);
        this.WakeLocked(victim);
    }

    /// <summary>
    /// Starts resting (sleeping in a bed within reach, otherwise sitting) or stands the player up (ADR-018). Runs
    /// synchronously; packet handlers queue it so it executes inside the tick.
    /// </summary>
    /// <param name="connectionId">Requesting connection.</param>
    /// <param name="rest"><see langword="true"/> to rest, <see langword="false"/> to stand up.</param>
    /// <returns><see cref="OpStatus.Ok"/>, or <see cref="OpStatus.Forbidden"/> when not in the world or dead.</returns>
    public OpStatus TrySetResting(ulong connectionId, bool rest)
    {
        lock (_gate)
        {
            if (!_players.TryGetByConnection(connectionId, out PlayerState? state) ||
                !_simulation.Entities.HasTransform(state.Entity) ||
                (_simulation.Entities.HasHealth(state.Entity) && _simulation.Entities.GetHealth(state.Entity).IsDead))
            {
                return OpStatus.Forbidden;
            }

            // ADR-095 D3: resting does not refill a climber between floors. Nobody rests swimming, sailing or riding.
            if (rest && (_isArenaWorld || this.IsUnableToRest(state)))
            {
                return OpStatus.Forbidden;
            }

            if (!rest)
            {
                this.WakeLocked(state);
                return OpStatus.Ok;
            }

            Vector2 pos = _simulation.Entities.GetTransform(state.Entity).Position;
            if (_needs.TryFindBed(pos, out int bedX, out int bedY))
            {
                state.RestMode = _needs.IsRoofed(bedX, bedY) ? RestMode.SleepingComfortable : RestMode.Sleeping;
                state.RestBedTileX = bedX;
                state.RestBedTileY = bedY;
                _home.ClaimLocked(state, bedX, bedY);
                _deeds.RecordQuestDeed(state, PlayerDeed.Sleep, 0U);
            }
            else
            {
                state.RestMode = RestMode.Sitting;
            }

            // A swing clicked before sitting down does not stand the player up again.
            state.HasPendingAttack = false;
            state.HeldAttackSlot = -1;

            if (_simulation.Entities.HasVelocity(state.Entity))
            {
                _simulation.Entities.SetVelocity(state.Entity, new Velocity2D(0f, 0f, 5f));
            }

            state.IsStatsDirty = true;
            return OpStatus.Ok;
        }
    }

    /// <summary>Stands a resting player up (no-op when awake).</summary>
    public void WakeLocked(PlayerState state)
    {
        if (state.RestMode == RestMode.None)
        {
            return;
        }

        if (state.RestMode is RestMode.Sleeping or RestMode.SleepingComfortable)
        {
            _ = _statusEffects.TryGrantRested(state.Entity);
        }

        state.RestMode = RestMode.None;
        state.IsStatsDirty = true;
    }

    public void ResetNeedsAfterDeathLocked(PlayerState state)
    {
        _ = EatActionSystem.CancelEat(_simulation, state.Entity, MealInterruptReason.Died);
        state.EatingSlot = -1;
        this.WakeLocked(state);
        _needs.ResetAfterDeath(state.Entity);
    }
}
