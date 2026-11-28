// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Combat.Statuses.Config;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities;
using Carbon.Contracts.Identity;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.Events;
using Carbon.Desktop.Abstractions.Identity;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Abstractions.StatusEffects;
using Carbon.Desktop.Abstractions.World.Combat;
using Carbon.Desktop.Abstractions.World.Construction;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Maps.Building;
using Carbon.Maps.Building.Placement;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Streaming;
using Carbon.Simulation.ECS;
using Carbon.Simulation.World;

namespace Carbon.Desktop.Abstractions.World;

/// <summary>
/// Strictly read-only world, actor vitals, inventory, action, and transient feedback query port (CQRS / ISP).
/// Renderers and HUD widgets depend only on this interface and cannot mutate network or gameplay state.
/// </summary>
public interface IWorldReadModel : IConnectionStatus, ICharacterProfile, INpcCapabilityLookup
{
    /// <summary>Gets the session's server-synced item and recipe tables (names, stats, stack sizes, recipes).</summary>
    SyncedItemCatalog Items { get; }

    /// <summary>Gets the session's server-synced food catalog (<c>food.json</c>).</summary>
    SyncedFoodCatalog Foods { get; }

    /// <summary>Gets the session's server-synced character progression config (<c>progression.json</c>).</summary>
    SyncedProgressionConfig Progression { get; }

    /// <summary>Gets the chunk world coordinator backing terrain, props, and structures.</summary>
    ChunkWorld2D ChunkWorld { get; }

    /// <summary>Gets the client-side fixed-tick simulation engine.</summary>
    WorldSimulation Simulation { get; }

    /// <summary>Gets the local player's ECS entity handle.</summary>
    Entity LocalPlayer { get; }

    /// <summary>Gets the build reach in tiles (<c>structures.json → placementReachTiles</c>), which the server enforces.</summary>
    float BuildReachTiles { get; }

    /// <summary>Gets the frame-interpolated local player world position (with prediction smoothing).</summary>
    Vector2 LocalPlayerInterpolatedPosition { get; }

    /// <summary>Gets the local player's current health.</summary>
    float LocalPlayerHealth { get; }

    /// <summary>Gets the local player's maximum health.</summary>
    float LocalPlayerMaxHealth { get; }

    /// <summary>Gets the local player's progression level (<c>1..99</c>).</summary>
    ushort LocalPlayerLevel { get; }

    /// <summary>Gets accumulated experience points toward the next level.</summary>
    uint LocalPlayerExperience { get; }

    /// <summary>Gets XP threshold required to reach the next level.</summary>
    uint LocalPlayerXpToNext { get; }

    /// <summary>Gets current mana points.</summary>
    float LocalPlayerMana { get; }

    /// <summary>Gets derived maximum mana points.</summary>
    float LocalPlayerMaxMana { get; }

    /// <summary>Gets current stamina points.</summary>
    float LocalPlayerStamina { get; }

    /// <summary>Gets derived maximum stamina points.</summary>
    float LocalPlayerMaxStamina { get; }

    /// <summary>Gets whether the local player is exhausted: no stamina actions and no sprint until the pool recovers (ADR-033).</summary>
    bool LocalPlayerStaminaExhausted { get; }

    /// <summary>Gets the stamina bar flash after a refused action, from 1 (just refused) down to 0.</summary>
    float LocalPlayerStaminaFlash { get; }

    /// <summary>Gets derived armor defense rating.</summary>
    float LocalPlayerDefense { get; }

    /// <summary>Gets the server-authoritative gold balance from the last <c>WalletSync</c>.</summary>
    long LocalPlayerGold { get; }

    /// <summary>Gets the server-authoritative diamond balance from the last <c>WalletSync</c>.</summary>
    long LocalPlayerDiamonds { get; }

    /// <summary>Gets the local player's food level (hunger meter).</summary>
    float LocalPlayerFood { get; }

    /// <summary>Gets the local player's food capacity.</summary>
    float LocalPlayerMaxFood { get; }

    /// <summary>Gets the hunger state: <c>0</c>=Fed, <c>1</c>=Hungry, <c>2</c>=UrgentlyHungry, <c>3</c>=Starving.</summary>
    byte LocalPlayerHungerState { get; }

    /// <summary>Gets malnutrition severity, <c>0..1</c>.</summary>
    float LocalPlayerMalnutrition { get; }

    /// <summary>Gets the local player's mood, <c>0..100</c>.</summary>
    float LocalPlayerMood { get; }

    /// <summary>Gets a value indicating whether the local player has food poisoning.</summary>
    bool LocalPlayerFoodPoisoned { get; }

    /// <summary>Gets the progress of the meal being eaten (<c>0..1</c>), or a negative value when not eating.</summary>
    float LocalPlayerEatProgress { get; }

    /// <summary>Gets the local player's rest level (ADR-018).</summary>
    float LocalPlayerRest { get; }

    /// <summary>Gets the local player's rest capacity.</summary>
    float LocalPlayerMaxRest { get; }

    /// <summary>Gets the rest state: <c>0</c>=Rested, <c>1</c>=Tired, <c>2</c>=VeryTired, <c>3</c>=Exhausted.</summary>
    byte LocalPlayerRestState { get; }

    /// <summary>Gets how the local player is resting.</summary>
    Contracts.Entities.RestMode LocalPlayerRestMode { get; }

    /// <summary>Gets remaining cooldown in seconds for active skill <paramref name="skillId"/>.</summary>
    float GetSkillCooldown(ushort skillId);

    /// <summary>Gets the character's persisted archetype class.</summary>
    HeroArchetypeClass LocalPlayerClass { get; }

    /// <summary>Gets persisted character progression traits bitmask.</summary>
    CharacterTraits LocalCharacterTraits { get; }

    /// <summary>Gets the unlocked skill bitmask.</summary>
    CharacterSkillMask LocalUnlockedSkillMask { get; }

    /// <summary>Gets unspent character attribute points earned from leveling.</summary>
    ushort LocalUnspentStatPoints { get; }

    /// <summary>Gets unspent skill mastery points earned from leveling.</summary>
    ushort LocalUnspentSkillPoints { get; }

    /// <summary>Gets allocated attribute points for <paramref name="attribute"/>.</summary>
    ushort GetAttributePoints(PrimaryAttributeId attribute);

    /// <summary>Gets learned mastery rank (<c>0</c>=locked, <c>1..MaxRank</c>=learned) for <paramref name="skillId"/>.</summary>
    byte GetSkillRank(ushort skillId);

    /// <summary>Gets the active zero-based hotbar slot index (<c>0..8</c>).</summary>
    byte SelectedHotbarSlot { get; }

    /// <summary>Gets the local player's active inventory container.</summary>
    InventoryContainer Inventory { get; }

    /// <summary>Gets the normalized direction vector of the most recent swing/attack.</summary>
    Vector2 LastAttackDirection { get; }

    /// <summary>Gets remaining visual swing arc timer in seconds (&gt; 0 while swinging).</summary>
    float AttackSwingTimer { get; }

    /// <summary>Gets the normalized facing direction of the local player.</summary>
    Vector2 LocalFacingDirection { get; }

    /// <summary>Gets remaining white hit-flash seconds when the local player takes damage.</summary>
    float LocalHitFlashTimer { get; }

    /// <summary>Gets the semantic visual action state for vector rig animation and VFX selection.</summary>
    ActionState CurrentAction { get; }

    /// <summary>Gets the remote players, monsters, and NPCs currently visible in the Area of Interest.</summary>
    IReadOnlyList<RemoteEntityView> RemoteEntities { get; }

    /// <summary>Gets a value indicating whether the world and local avatar are initialized.</summary>
    bool IsReady { get; }

    /// <summary>Gets the active world seed.</summary>
    ulong WorldSeed { get; }

    /// <summary>
    /// Gets the authoritative synchronized in-game time-of-day hour (<c>0..24</c>), or <see langword="null"/> when running offline.
    /// </summary>
    float? AuthoritativeTimeHour => null;

    /// <summary>
    /// Gets the local player's death while they are dead and waiting to respawn (ADR-031), or <see langword="null"/>
    /// while alive.
    /// </summary>
    DeathView? LocalDeath => null;

    /// <summary>Gets the local player in the water (ADR-032): swim state, depth and oxygen. Dry land when offline.</summary>
    WaterView LocalWater => default;

    /// <summary>Gets whether a respawn request was sent and the server has not answered it yet.</summary>
    bool IsRespawnPending => false;

    /// <summary>
    /// Gets whether the authoritative world time is in the night window (monsters empowered), or <see langword="null"/>
    /// when running offline.
    /// </summary>
    bool? AuthoritativeIsNight => null;

    /// <inheritdoc/>
    NpcCapabilities INpcCapabilityLookup.GetNpcCapabilities(ushort archetypeId) => NpcCapabilities.None;

    /// <summary>Gets the network ID of the currently tab/click-locked hostile target (<c>0</c> if none).</summary>
    ulong LockedTargetNetworkId { get; }

    /// <summary>Gets remaining seconds for the forge outcome feedback pulse (&gt; 0 after upgrade attempt).</summary>
    float ForgeFeedbackTimer { get; }

    /// <summary>Gets whether the most recent forge enhancement attempt succeeded.</summary>
    bool LastForgeSucceeded { get; }

    /// <summary>Gets the server-rolled outcome of the most recent forge attempt (ADR-024).</summary>
    EnhancementOutcome LastForgeOutcome => EnhancementOutcome.None;

    /// <summary>Gets the item level after the most recent forge attempt (<c>0</c> when destroyed).</summary>
    byte LastForgeNewLevel => 0;

    /// <summary>Gets a counter that increases with every forge result, so the UI can start one outcome effect per result.</summary>
    uint ForgeResultSerial => 0U;

    /// <summary>
    /// Gets the local player's active status effects (ADR-029), counted down locally between server syncs. Empty when
    /// the player has none or the session has no status effects.
    /// </summary>
    IReadOnlyList<LocalStatusEffect> LocalStatusEffects => [];

    /// <summary>Gets the status effect definitions synced from the server config (ADR-029); empty before the sync.</summary>
    StatusEffectCatalog StatusEffectDefinitions => StatusEffectCatalog.Empty;

    /// <summary>Gets the localization key of a monster archetype's name, or <see langword="null"/> when unknown.</summary>
    /// <param name="archetypeId">Monster archetype id.</param>
    /// <returns>The key, or <see langword="null"/>.</returns>
    string? ResolveMonsterNameKey(ushort archetypeId) => null;

    /// <summary>Gets the seconds left on the red damage vignette (&gt; 0 just after the local player took damage).</summary>
    float LocalDamageVignetteTimer => 0f;

    /// <summary>Copies the player's inventory slots into <paramref name="destination"/> under session synchronization.</summary>
    void CopyInventorySlots(Span<ItemSlot> destination);

    /// <summary>
    /// Returns <see langword="true"/> when a Blacksmith NPC is within <paramref name="maxDistance"/> or an intact
    /// <c>ForgeAnvil</c> within <see cref="StationReach.StructureTiles"/> tiles, the server's reach (audit DUP-3).
    /// </summary>
    /// <param name="maxDistance">NPC reach in world units; the server uses <see cref="StationReach.NpcPx"/>.</param>
    bool IsNearForgeStation(float maxDistance = StationReach.NpcPx);

    /// <summary>
    /// Returns the tier (<c>repair.json → stations</c>) of the <paramref name="venue"/> in reach, as the server measures
    /// it (ADR-028): a blacksmith NPC, or a forge anvil, else a workbench, within the synced reach. <c>0</c> when
    /// none. For display only; the server re-checks.
    /// </summary>
    int GetRepairStationTier(RepairVenue venue) => 0;

    /// <summary>Drains newly buffered floating combat/loot events into <paramref name="destination"/>.</summary>
    void DrainCombatEvents(List<CombatFeedbackEvent> destination);

    /// <summary>Drains newly buffered prop impact/fracture events into <paramref name="destination"/>.</summary>
    void DrainPropImpactEvents(List<PropImpactEvent> destination);

    /// <summary>
    /// Drains confirmed damaging hits since the last call into <paramref name="destination"/>, for the impact
    /// presentation (hit-stop, shake, target flash). Hits the local player deals leave the target flash to that
    /// presentation, which shows it when the swing makes contact.
    /// </summary>
    void DrainStrikeImpactEvents(List<StrikeImpactEvent> destination)
    {
    }

    /// <summary>Drains the local player's items that broke since the last call (ADR-035) into <paramref name="destination"/>.</summary>
    void DrainItemBreakEvents(List<ItemBreakEvent> destination)
    {
    }

    /// <summary>Drains chunk coordinates invalidated by incoming network prop/structure/delta updates.</summary>
    void DrainDirtyChunks(List<(int ChunkX, int ChunkY)> destination);

    /// <summary>Drains recent loot, craft, or warning toast notifications for the HUD feed.</summary>
    void DrainHudNotifications(List<string> destination);

    /// <summary>
    /// Copies the construction sites and deconstructions currently known to the client (render-only snapshot).
    /// </summary>
    /// <param name="destination">Cleared and filled with the markers.</param>
    void CopyConstructionMarkers(List<ConstructionMarker> destination);

    /// <summary>
    /// Previews a blueprint placement with the same rules the server applies (<see cref="BuildingService.ValidatePlacement"/>)
    /// against the client's copy of the world. The server re-validates every request.
    /// </summary>
    /// <param name="tileX">Anchor world tile X.</param>
    /// <param name="tileY">Anchor world tile Y.</param>
    /// <param name="type">Structure type.</param>
    /// <param name="rotation">Placement rotation.</param>
    /// <param name="width">Rotated footprint width.</param>
    /// <param name="height">Rotated footprint height.</param>
    /// <returns><see cref="BuildResultCode.Ok"/> or the first rule the placement breaks.</returns>
    BuildResultCode PreviewPlacement(int tileX, int tileY, StructureType type, StructureRotation rotation, out int width, out int height);
}
