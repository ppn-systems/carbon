// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Application.World.Boats;
using Carbon.Application.World.Bouts;
using Carbon.Application.World.Codex;
using Carbon.Application.World.Combat;
using Carbon.Application.World.Construction;
using Carbon.Application.World.Defence;
using Carbon.Application.World.FastTravel;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Mounts;
using Carbon.Application.World.Needs;
using Carbon.Application.World.Persistence;
using Carbon.Application.World.Pets;
using Carbon.Application.World.Players;
using Carbon.Application.World.Progression;
using Carbon.Application.World.Replication;
using Carbon.Application.World.Treasure;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Progression.Characters;
using Carbon.Progression.Skills;
using Carbon.Simulation.ECS;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Actions;

/// <summary>
/// The <see cref="IPlayerActionContext"/> of one world: passes each effect of an action to the feature that owns it.
/// Invoked inside the locked simulation tick.
/// </summary>
internal sealed class PlayerActionContext(
    ICharacterChanges changes,
    CharacterPersistenceService persistence,
    SurvivalService survival,
    PlayerProtection protection,
    BoatService boats,
    MountService mounts,
    WorldTables tables,
    BuildingService building,
    FastTravelService fastTravel,
    BaseDefenceService baseDefence,
    CharacterProgressionService progression,
    WorldSimulation simulation,
    PlayerUpdateReplicator updates,
    CombatService combat,
    PetTaming petTaming,
    TreasureService treasure,
    CodexDiscoveries codex,
    BoutService bouts,
    SkillStatusService skillStatuses) : IPlayerActionContext
{
    public void MarkDirty(PlayerState state, bool inventoryChanged) => changes.MarkDirty(state, inventoryChanged);

    public void MarkExchanged(PlayerState state) => persistence.MarkExchanged(state.SourceCharacter.Id);

    public void Wake(PlayerState state) => survival.WakeLocked(state);

    public void EndProtection(PlayerState state) => protection.EndLocked(state);

    public bool IsAboard(PlayerState state) => boats.IsAboardLocked(state);

    public bool IsRiding(PlayerState state) => mounts.IsRidingLocked(state);

    public float FireworkCooldownSeconds => tables.Economy?.Festivals?.FireworkCooldownSeconds ?? 3f;

    public bool TryBeginEating(PlayerState state, in ItemSlot activeSlot) => survival.TryBeginEatingActiveSlotLocked(state, in activeSlot);

    public bool UsePlaceable(PlayerState state, Vector2 attackerPos, ItemSlot activeSlot, ItemArchetype archetype) =>
        building.PlaceFromHand(state, attackerPos, activeSlot, archetype);

    public bool TryRequestHomeRecall(PlayerState state) => fastTravel.QueueHomeRecallLocked(state);

    public bool TryStartDefence(PlayerState state) => baseDefence.TryStartDefenceLocked(state);

    public bool TryResetAttributesFromConsumable(PlayerState state)
    {
        if (progression.TryResetAttributes(state, out _) != Carbon.Contracts.Common.OpStatus.Ok)
        {
            return false;
        }

        if (simulation.Entities.HasTransform(state.Entity))
        {
            Vector2 pos = simulation.Entities.GetTransform(state.Entity).Position;
            updates.StageEquipment(state, pos);
            combat.QueueSkillCast(pos, Vector2.UnitX, state.Session.PlayerNetworkId, (byte)SkillCatalog.VitalSurgeId);
        }

        return true;
    }

    public bool TryUseTamingTreat(PlayerState state, uint itemId) => petTaming.TryUseTreatLocked(state, itemId);

    public bool TryUseTreasureMap(PlayerState state, uint itemId) => treasure.TryUseTreasureMapLocked(state, itemId);

    public bool IsTreasureMapOutOfPlace(uint itemId) => treasure.IsMapOutOfPlace(itemId);

    public void RecordItemDiscovered(PlayerState state, uint itemId) => codex.RecordItemDiscoveredLocked(state, itemId);

    public bool StrikeOpponent(PlayerState state, PlayerState opponent, Vector2 origin, Vector2 aimDir, float damage, bool isCritical, float knockbackSpeed, bool weaponStrike, DamageKind kind) =>
        bouts.StrikeOpponentLocked(state, opponent, origin, aimDir, damage, isCritical, knockbackSpeed, weaponStrike, kind);

    public void ApplySkillSelfStatus(PlayerState state, SkillDefinition skill, in SkillSpec spec) =>
        skillStatuses.ApplySelf(state, skill, in spec);

    public void ApplySkillProcToMonsters(PlayerState state, SkillDefinition skill, in SkillSpec spec, ReadOnlySpan<Entity> targets) =>
        skillStatuses.ApplyToMonsters(state, skill, in spec, targets);
}
