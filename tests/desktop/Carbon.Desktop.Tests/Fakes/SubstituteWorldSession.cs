// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Progression.Characters;

namespace Carbon.Desktop.Tests.Fakes;

/// <summary>
/// An <see cref="IWorldSession"/> that forwards every member to an NSubstitute substitute (<see cref="Inner"/>: configure
/// and assert on it as usual), except <c>CopyInventorySlots</c>: NSubstitute cannot intercept a <c>Span</c> parameter, so
/// that one serves <see cref="Inventory"/>. Lets whole-scene tests drive the world scene headless. A member added to the
/// session interfaces fails to compile here until it is forwarded too.
/// </summary>
internal sealed class SubstituteWorldSession : IWorldSession
{
    /// <summary>Gets the substitute every member except the inventory copy forwards to.</summary>
    public IWorldSession Inner { get; } = QuietWorld.For<IWorldSession>();

    /// <summary>Gets the festival exchanges asked for: the substitute serves no season.</summary>
    public global::System.Collections.Generic.List<(ulong Keeper, ushort Item, ushort Quantity)> SeasonExchanges { get; } = [];

    /// <summary>Gets or sets the season shown.</summary>
    public global::Carbon.Desktop.Abstractions.World.Seasons.SeasonView Season { get; set; }

    global::Carbon.Desktop.Abstractions.World.Seasons.ISeasonSession global::Carbon.Desktop.Abstractions.World.IWorldReadModel.Season => new RecordingSeason(this);

    /// <summary>Gets or sets the world the hero is in: the member has a default body, so the substitute cannot serve it.</summary>
    public string WorldId { get; set; } = "skyhaven";

    string global::Carbon.Desktop.Abstractions.World.IWorldTerrainView.WorldId => this.WorldId;

    /// <summary>Gets or sets the hunt shown, for the same reason.</summary>
    public global::Carbon.Desktop.Abstractions.World.Treasure.TreasureView Treasure { get; set; }

    global::Carbon.Desktop.Abstractions.World.Treasure.ITreasureSession global::Carbon.Desktop.Abstractions.World.IWorldTerrainView.Treasure => new RecordingHunt(this);

    /// <summary>Gets the digs asked for.</summary>
    public int Digs { get; private set; }

    /// <summary>Gets the hunts given up.</summary>
    public int GivenUp { get; private set; }

    global::Carbon.Desktop.Abstractions.World.Fishing.IFishingSession global::Carbon.Desktop.Abstractions.World.IWorldTerrainView.Fishing => this.Inner.Fishing;

    global::Carbon.Desktop.Abstractions.World.Farming.IFarmingSession global::Carbon.Desktop.Abstractions.World.IWorldTerrainView.Farming => this.Inner.Farming;

    global::Carbon.Desktop.Abstractions.World.Defence.IDefenceSession global::Carbon.Desktop.Abstractions.World.IWorldTerrainView.Defence => this.Inner.Defence;

    global::Carbon.Desktop.Abstractions.World.Lightning.ILightningSession global::Carbon.Desktop.Abstractions.World.IWorldTerrainView.Lightning => this.Inner.Lightning;

    global::Carbon.Desktop.Abstractions.World.Bosses.IWorldBossSession global::Carbon.Desktop.Abstractions.World.IWorldTerrainView.WorldBoss => this.Inner.WorldBoss;

    global::Carbon.Desktop.Abstractions.World.Quests.IQuestSession global::Carbon.Desktop.Abstractions.World.IWorldReadModel.Quests => new RecordingQuests(this);

    global::Carbon.Desktop.Abstractions.World.Pets.IPetSession global::Carbon.Desktop.Abstractions.World.IWorldReadModel.Pets => this.Inner.Pets;

    global::Carbon.Desktop.Abstractions.World.Codex.ICodexSession global::Carbon.Desktop.Abstractions.World.IWorldReadModel.Codex => this.Inner.Codex;

    global::Carbon.Desktop.Abstractions.World.Bounties.IBountySession global::Carbon.Desktop.Abstractions.World.IWorldReadModel.Bounties => this.Inner.Bounties;

    global::Carbon.Desktop.Abstractions.World.Achievements.IAchievementSession global::Carbon.Desktop.Abstractions.World.IWorldReadModel.Achievements => this.Inner.Achievements;

    global::Carbon.Desktop.Abstractions.World.IDeathSession global::Carbon.Desktop.Abstractions.World.IWorldCombatView.Death => this.Inner.Death;

    global::Carbon.Desktop.Abstractions.World.Crafting.IForgeSession global::Carbon.Desktop.Abstractions.World.IWorldEconomyView.Forge => this.Inner.Forge;

    global::Carbon.Desktop.Abstractions.World.Crafting.ILuckyWheelSession global::Carbon.Desktop.Abstractions.World.IWorldEconomyView.LuckyWheel => this.Inner.LuckyWheel;

    global::Carbon.Desktop.Abstractions.World.Rifts.IRiftSession global::Carbon.Desktop.Abstractions.World.IWorldEconomyView.Rift => this.Inner.Rift;

    global::Carbon.Desktop.Abstractions.World.Towers.ITowerSession global::Carbon.Desktop.Abstractions.World.IWorldEconomyView.Tower => this.Inner.Tower;

    global::Carbon.Desktop.Abstractions.World.Travel.ITravelSession global::Carbon.Desktop.Abstractions.World.IWorldEconomyView.Travel => this.Inner.Travel;

    global::System.Threading.Tasks.Task global::Carbon.Desktop.Abstractions.World.IGameplayController.RequestPortalInteractAsync(string targetWorldId, int portalTileX, int portalTileY) =>
        this.Inner.RequestPortalInteractAsync(targetWorldId, portalTileX, portalTileY);

    bool global::Carbon.Desktop.Abstractions.World.IGameplayController.TryEquipSkillSlot(byte slotIndex, ushort skillId) => this.Inner.TryEquipSkillSlot(slotIndex, skillId);

    bool global::Carbon.Desktop.Abstractions.World.IGameplayController.TrySkillTraining(ulong npcNetworkId, ushort skillId, global::Carbon.Contracts.Entities.SkillTrainingOp operation) =>
        this.Inner.TrySkillTraining(npcNetworkId, skillId, operation);

    string global::Carbon.Desktop.Abstractions.World.IWorldReadModel.GetGuildTag(string playerName) => this.Inner.GetGuildTag(playerName);

    /// <summary>Gets the NPC kinds a talk goal points at; a substitute cannot answer by a set.</summary>
    public global::System.Collections.Generic.HashSet<ushort> TalkGoals { get; } = [];

    global::Carbon.Configuration.Modding.Assets.ModAssetSyncProgress global::Carbon.Desktop.Abstractions.World.IWorldReadModel.ModAssetSyncProgress => this.Inner.ModAssetSyncProgress;

    /// <summary>Gets or sets what <c>Social</c> serves: a real session with no connection unless a test puts a substitute.</summary>
    public global::Carbon.Desktop.Abstractions.Social.ISocialSession Social { get; set; } =
        new global::Carbon.Desktop.Networking.Social.SocialSession(global::Carbon.Desktop.Tests.Fakes.Outbox.Offline, static () => { });

    /// <summary>Gets the batches asked for: a substitute cannot record a <c>Span</c> parameter.</summary>
    public global::System.Collections.Generic.List<((int X, int Y)[] Tiles, global::Carbon.Maps.Building.Structures.StructureKind Type, global::Carbon.Maps.Building.Structures.StructureRotation Rotation)> Batches { get; } = [];

    /// <summary>Gets the dying monsters served: a substitute cannot intercept a <c>Span</c> parameter.</summary>
    public global::System.Collections.Generic.List<global::Carbon.Desktop.Abstractions.World.DyingMonsterView> Dying { get; } = [];

    int global::Carbon.Desktop.Abstractions.World.IWorldDyingMonsterView.CopyDyingMonstersTo(global::System.Span<global::Carbon.Desktop.Abstractions.World.DyingMonsterView> destination)
    {
        for (int i = 0; i < this.Dying.Count; i++)
        {
            destination[i] = this.Dying[i];
        }

        return this.Dying.Count;
    }

    /// <summary>Gets the inventory slots <c>CopyInventorySlots</c> serves.</summary>
    public ItemSlot[] Inventory { get; } = new ItemSlot[PlayerInventoryLayout.TotalCapacity];

    /// <summary>Gets the equipped skill slots <c>CopyEquippedSkillSlots</c> serves.</summary>
    public ushort[] EquippedSkills { get; } = new ushort[CharacterProgressionState.MaxEquippedSkillSlots];

    global::System.Threading.Tasks.Task<global::Carbon.Desktop.Abstractions.Identity.ProfileStatusOutcome> global::Carbon.Desktop.Abstractions.Identity.IAuthenticationGateway.CheckProfileStatusAsync(global::System.String host, global::System.UInt16 tcpPort, global::System.String profileName, global::System.Threading.CancellationToken ct) => this.Inner.CheckProfileStatusAsync(host, tcpPort, profileName, ct);

    global::System.Threading.Tasks.Task<global::Carbon.Desktop.Abstractions.Identity.AuthenticationOutcome> global::Carbon.Desktop.Abstractions.Identity.IAuthenticationGateway.LoginAsync(global::System.String host, global::System.UInt16 tcpPort, global::System.String username, global::System.String password, global::System.Threading.CancellationToken ct) => this.Inner.LoginAsync(host, tcpPort, username, password, ct);

    global::System.Threading.Tasks.Task<global::Carbon.Desktop.Abstractions.Identity.AuthenticationOutcome> global::Carbon.Desktop.Abstractions.Identity.IAuthenticationGateway.RegisterAsync(global::System.String host, global::System.UInt16 tcpPort, global::System.String username, global::System.String password, global::System.Threading.CancellationToken ct) => this.Inner.RegisterAsync(host, tcpPort, username, password, ct);

    global::System.Threading.Tasks.Task<global::Carbon.Desktop.Abstractions.Identity.AuthenticationOutcome> global::Carbon.Desktop.Abstractions.Identity.IAuthenticationGateway.LoginWithTokenAsync(global::System.String host, global::System.UInt16 tcpPort, global::Nalix.Abstractions.Primitives.Bytes32 token, global::System.Threading.CancellationToken ct) => this.Inner.LoginWithTokenAsync(host, tcpPort, token, ct);

    global::System.Threading.Tasks.Task<global::Carbon.Desktop.Abstractions.Identity.RememberTokenGrant?> global::Carbon.Desktop.Abstractions.Identity.IAuthenticationGateway.RequestRememberTokenAsync(global::System.Threading.CancellationToken ct) => this.Inner.RequestRememberTokenAsync(ct);

    global::System.Threading.Tasks.Task<global::Carbon.Desktop.Abstractions.Identity.PasswordChangeOutcome> global::Carbon.Desktop.Abstractions.Identity.IAuthenticationGateway.ChangePasswordAsync(global::System.String currentPassword, global::System.String newPassword, global::System.String? rememberedUsername, global::System.Threading.CancellationToken ct) => this.Inner.ChangePasswordAsync(currentPassword, newPassword, rememberedUsername, ct);

    global::System.Threading.Tasks.Task global::Carbon.Desktop.Abstractions.Identity.IAuthenticationGateway.RevokeRememberTokenAsync(global::System.String host, global::System.UInt16 tcpPort, global::Nalix.Abstractions.Primitives.Bytes32 token, global::System.Threading.CancellationToken ct) => this.Inner.RevokeRememberTokenAsync(host, tcpPort, token, ct);

    global::System.Threading.Tasks.Task global::Carbon.Desktop.Abstractions.Identity.IAuthenticationGateway.LogoutAsync(global::System.Threading.CancellationToken ct) => this.Inner.LogoutAsync(ct);

    global::System.Threading.Tasks.Task global::Carbon.Desktop.Abstractions.Identity.IAuthenticationGateway.InitializeAsync(global::System.Threading.CancellationToken ct) => this.Inner.InitializeAsync(ct);

    global::System.Boolean global::Carbon.Desktop.Abstractions.Session.IConnectionStatus.IsConnected => this.Inner.IsConnected;

    global::Carbon.Desktop.Abstractions.Session.SessionLinkState global::Carbon.Desktop.Abstractions.Session.IConnectionStatus.LinkState => this.Inner.LinkState;

    global::System.Threading.Tasks.Task<global::System.Collections.Generic.IReadOnlyList<global::Carbon.Desktop.Abstractions.Identity.CharacterRosterEntry>> global::Carbon.Desktop.Abstractions.Identity.ICharacterRosterGateway.ListCharactersAsync(global::System.Threading.CancellationToken ct) => this.Inner.ListCharactersAsync(ct);

    global::System.Threading.Tasks.Task<global::Carbon.Desktop.Abstractions.Identity.CharacterCreationOutcome> global::Carbon.Desktop.Abstractions.Identity.ICharacterRosterGateway.CreateCharacterAsync(global::System.String characterName, global::Carbon.Contracts.Identity.CharacterLook look, global::System.Threading.CancellationToken ct) => this.Inner.CreateCharacterAsync(characterName, look, ct);

    global::System.Threading.Tasks.Task<(global::System.Boolean, global::System.String)> global::Carbon.Desktop.Abstractions.Identity.ICharacterRosterGateway.EnterWorldAsync(global::System.Guid characterId, global::Carbon.Contracts.Identity.CharacterLook? look, global::System.Threading.CancellationToken ct) => this.Inner.EnterWorldAsync(characterId, look, ct);

    global::System.Guid global::Carbon.Desktop.Abstractions.Identity.ICharacterProfile.ActiveCharacterId => this.Inner.ActiveCharacterId;

    global::System.String global::Carbon.Desktop.Abstractions.Identity.ICharacterProfile.ActiveCharacterName => this.Inner.ActiveCharacterName;

    global::Carbon.Contracts.Identity.CharacterLook global::Carbon.Desktop.Abstractions.Identity.ICharacterProfile.LocalPlayerLook => this.Inner.LocalPlayerLook;
    global::Carbon.Desktop.Abstractions.Configuration.Synced.SyncedRaceCatalog global::Carbon.Desktop.Abstractions.Identity.ICharacterProfile.Races => this.Inner.Races;

    global::Carbon.Desktop.Abstractions.Configuration.Synced.SyncedItemCatalog global::Carbon.Desktop.Abstractions.World.IWorldInventoryView.Items => this.Inner.Items;

    global::Carbon.Desktop.Abstractions.Configuration.Synced.SyncedFoodCatalog global::Carbon.Desktop.Abstractions.World.IWorldInventoryView.Foods => this.Inner.Foods;

    global::Carbon.Desktop.Abstractions.Configuration.Synced.SyncedProgressionConfig global::Carbon.Desktop.Abstractions.World.IWorldCombatView.Progression => this.Inner.Progression;

    global::Carbon.Desktop.Abstractions.Configuration.Synced.SyncedSkillCatalog global::Carbon.Desktop.Abstractions.World.IWorldCombatView.Skills => this.Inner.Skills;

    global::Carbon.Maps.Streaming.ChunkWorld2D global::Carbon.Desktop.Abstractions.World.IWorldTerrainView.ChunkWorld => this.Inner.ChunkWorld;

    global::Carbon.Simulation.World.WorldSimulation global::Carbon.Desktop.Abstractions.World.IWorldTerrainView.Simulation => this.Inner.Simulation;

    global::Carbon.Simulation.ECS.Entity global::Carbon.Desktop.Abstractions.World.IWorldCombatView.LocalPlayer => this.Inner.LocalPlayer;

    global::System.Single global::Carbon.Desktop.Abstractions.World.IWorldConstructionView.BuildReachTiles => this.Inner.BuildReachTiles;

    global::Carbon.Maps.Building.Structures.StructureCatalog? global::Carbon.Desktop.Abstractions.World.IWorldConstructionView.StructureDefinitions => this.Inner.StructureDefinitions;

    global::System.Numerics.Vector2 global::Carbon.Desktop.Abstractions.World.IWorldTerrainView.LocalPlayerInterpolatedPosition => this.Inner.LocalPlayerInterpolatedPosition;

    global::System.Single global::Carbon.Desktop.Abstractions.World.IWorldCombatView.LocalPlayerHealth => this.Inner.LocalPlayerHealth;

    global::System.Single global::Carbon.Desktop.Abstractions.World.IWorldCombatView.LocalPlayerMaxHealth => this.Inner.LocalPlayerMaxHealth;

    global::System.UInt64 global::Carbon.Desktop.Abstractions.World.IWorldCombatView.LocalPlayerPower => this.Inner.LocalPlayerPower;

    global::System.UInt64 global::Carbon.Desktop.Abstractions.World.IWorldCombatView.LocalPlayerPotential => this.Inner.LocalPlayerPotential;

    global::System.Single global::Carbon.Desktop.Abstractions.World.IWorldCombatView.LocalPlayerMana => this.Inner.LocalPlayerMana;

    global::System.Single global::Carbon.Desktop.Abstractions.World.IWorldCombatView.LocalPlayerMaxMana => this.Inner.LocalPlayerMaxMana;

    global::System.Single global::Carbon.Desktop.Abstractions.World.IWorldCombatView.LocalPlayerStamina => this.Inner.LocalPlayerStamina;

    global::System.Single global::Carbon.Desktop.Abstractions.World.IWorldCombatView.LocalPlayerMaxStamina => this.Inner.LocalPlayerMaxStamina;

    global::System.Boolean global::Carbon.Desktop.Abstractions.World.IWorldCombatView.LocalPlayerStaminaExhausted => this.Inner.LocalPlayerStaminaExhausted;

    global::System.Single global::Carbon.Desktop.Abstractions.World.IWorldCombatView.LocalPlayerStaminaFlash => this.Inner.LocalPlayerStaminaFlash;

    global::System.Int64 global::Carbon.Desktop.Abstractions.World.IWorldEconomyView.LocalPlayerGold => this.Inner.LocalPlayerGold;

    global::System.Int64 global::Carbon.Desktop.Abstractions.World.IWorldEconomyView.LocalPlayerDiamonds => this.Inner.LocalPlayerDiamonds;

    global::System.Single global::Carbon.Desktop.Abstractions.World.IWorldCombatView.LocalPlayerFood => this.Inner.LocalPlayerFood;

    global::System.Single global::Carbon.Desktop.Abstractions.World.IWorldCombatView.LocalPlayerMaxFood => this.Inner.LocalPlayerMaxFood;

    global::System.Byte global::Carbon.Desktop.Abstractions.World.IWorldCombatView.LocalPlayerHungerState => this.Inner.LocalPlayerHungerState;

    global::System.Boolean global::Carbon.Desktop.Abstractions.World.IWorldCombatView.LocalPlayerFoodPoisoned => this.Inner.LocalPlayerFoodPoisoned;

    global::System.Single global::Carbon.Desktop.Abstractions.World.IWorldCombatView.LocalPlayerEatProgress => this.Inner.LocalPlayerEatProgress;

    global::System.Single global::Carbon.Desktop.Abstractions.World.IWorldCombatView.LocalPlayerRest => this.Inner.LocalPlayerRest;

    global::System.Single global::Carbon.Desktop.Abstractions.World.IWorldCombatView.LocalPlayerMaxRest => this.Inner.LocalPlayerMaxRest;

    global::System.Byte global::Carbon.Desktop.Abstractions.World.IWorldCombatView.LocalPlayerRestState => this.Inner.LocalPlayerRestState;

    global::Carbon.Contracts.Entities.RestMode global::Carbon.Desktop.Abstractions.World.IWorldCombatView.LocalPlayerRestMode => this.Inner.LocalPlayerRestMode;

    global::Carbon.Contracts.Identity.HeroArchetypeClass global::Carbon.Desktop.Abstractions.World.IWorldCombatView.LocalPlayerClass => this.Inner.LocalPlayerClass;

    global::Carbon.Contracts.Common.CharacterTraits global::Carbon.Desktop.Abstractions.World.IWorldCombatView.LocalCharacterTraits => this.Inner.LocalCharacterTraits;

    global::Carbon.Contracts.Entities.CharacterSkillMask global::Carbon.Desktop.Abstractions.World.IWorldCombatView.LocalUnlockedSkillMask => this.Inner.LocalUnlockedSkillMask;

    global::System.Byte global::Carbon.Desktop.Abstractions.World.IWorldInventoryView.SelectedHotbarSlot => this.Inner.SelectedHotbarSlot;

    global::Carbon.Items.Containers.InventoryContainer global::Carbon.Desktop.Abstractions.World.IWorldInventoryView.Inventory => this.Inner.Inventory;

    global::System.Numerics.Vector2 global::Carbon.Desktop.Abstractions.World.IWorldCombatView.LastAttackDirection => this.Inner.LastAttackDirection;

    global::System.Single global::Carbon.Desktop.Abstractions.World.IWorldCombatView.AttackSwingTimer => this.Inner.AttackSwingTimer;

    global::System.Numerics.Vector2 global::Carbon.Desktop.Abstractions.World.IWorldTerrainView.LocalFacingDirection => this.Inner.LocalFacingDirection;

    global::System.Single global::Carbon.Desktop.Abstractions.World.IWorldCombatView.LocalHitFlashTimer => this.Inner.LocalHitFlashTimer;

    global::Carbon.Desktop.Abstractions.World.Combat.ActionState global::Carbon.Desktop.Abstractions.World.IWorldCombatView.CurrentAction => this.Inner.CurrentAction;

    global::System.Collections.Generic.IReadOnlyList<global::Carbon.Desktop.Abstractions.World.RemoteEntityView> global::Carbon.Desktop.Abstractions.World.IWorldTerrainView.RemoteEntities => this.Inner.RemoteEntities;

    global::System.Boolean global::Carbon.Desktop.Abstractions.World.IWorldTerrainView.IsReady => this.Inner.IsReady;

    global::System.UInt64 global::Carbon.Desktop.Abstractions.World.IWorldTerrainView.WorldSeed => this.Inner.WorldSeed;

    global::System.Single? global::Carbon.Desktop.Abstractions.World.IWorldTerrainView.AuthoritativeTimeHour => this.Inner.AuthoritativeTimeHour;

    global::Carbon.Desktop.Abstractions.World.WaterView global::Carbon.Desktop.Abstractions.World.IWorldTerrainView.LocalWater => this.Inner.LocalWater;

    global::System.Boolean? global::Carbon.Desktop.Abstractions.World.IWorldTerrainView.AuthoritativeIsNight => this.Inner.AuthoritativeIsNight;

    global::System.UInt64 global::Carbon.Desktop.Abstractions.World.IWorldCombatView.LockedTargetNetworkId => this.Inner.LockedTargetNetworkId;

    global::System.Collections.Generic.IReadOnlyList<global::Carbon.Desktop.Abstractions.StatusEffects.LocalStatusEffect> global::Carbon.Desktop.Abstractions.World.IWorldCombatView.LocalStatusEffects => this.Inner.LocalStatusEffects;

    global::Carbon.Combat.Statuses.Config.StatusEffectCatalog global::Carbon.Desktop.Abstractions.World.IWorldCombatView.StatusEffectDefinitions => this.Inner.StatusEffectDefinitions;

    global::System.Single global::Carbon.Desktop.Abstractions.World.IWorldCombatView.LocalDamageVignetteTimer => this.Inner.LocalDamageVignetteTimer;

    global::System.Single global::Carbon.Desktop.Abstractions.World.IWorldCombatView.GetSkillCooldown(global::System.UInt16 skillId) => this.Inner.GetSkillCooldown(skillId);

    global::System.UInt32 global::Carbon.Desktop.Abstractions.World.IWorldCombatView.GetAttributePoints(global::Carbon.Contracts.Entities.PrimaryAttributeId attribute) => this.Inner.GetAttributePoints(attribute);

    global::System.Byte global::Carbon.Desktop.Abstractions.World.IWorldCombatView.GetSkillRank(global::System.UInt16 skillId) => this.Inner.GetSkillRank(skillId);

    global::System.UInt16 global::Carbon.Desktop.Abstractions.World.IWorldCombatView.LocalPlayerRaceId => this.Inner.LocalPlayerRaceId;

    void global::Carbon.Desktop.Abstractions.World.IWorldCombatView.CopyEquippedSkillSlots(global::System.Span<global::System.UInt16> destination) =>
        this.EquippedSkills.AsSpan(0, global::System.Math.Min(this.EquippedSkills.Length, destination.Length)).CopyTo(destination);

    void global::Carbon.Desktop.Abstractions.World.ICombatEventFeed.DrainVfxEvents(global::System.Collections.Generic.List<global::Carbon.Desktop.Abstractions.Events.WorldVfxEvent> destination) => this.Inner.DrainVfxEvents(destination);

    global::System.String? global::Carbon.Desktop.Abstractions.World.IWorldCombatView.ResolveMonsterNameKey(global::System.UInt16 archetypeId) => this.Inner.ResolveMonsterNameKey(archetypeId);

    void global::Carbon.Desktop.Abstractions.World.IWorldInventoryView.CopyInventorySlots(global::System.Span<global::Carbon.Items.Containers.ItemSlot> destination) =>
        this.Inventory.AsSpan(0, global::System.Math.Min(this.Inventory.Length, destination.Length)).CopyTo(destination);

    global::System.Boolean global::Carbon.Desktop.Abstractions.World.IWorldEconomyView.IsNearForgeStation(global::System.Single maxDistance) => this.Inner.IsNearForgeStation(maxDistance);

    global::System.Int32 global::Carbon.Desktop.Abstractions.World.IWorldEconomyView.GetRepairStationTier(global::Carbon.Contracts.Common.RepairVenue venue) => this.Inner.GetRepairStationTier(venue);

    void global::Carbon.Desktop.Abstractions.World.ICombatEventFeed.DrainCombatEvents(global::System.Collections.Generic.List<global::Carbon.Desktop.Abstractions.Events.CombatFeedbackEvent> destination) => this.Inner.DrainCombatEvents(destination);

    void global::Carbon.Desktop.Abstractions.World.ICombatEventFeed.DrainPropImpactEvents(global::System.Collections.Generic.List<global::Carbon.Desktop.Abstractions.Events.PropImpactEvent> destination) => this.Inner.DrainPropImpactEvents(destination);

    void global::Carbon.Desktop.Abstractions.World.ICombatEventFeed.DrainStrikeImpactEvents(global::System.Collections.Generic.List<global::Carbon.Desktop.Abstractions.Events.StrikeImpactEvent> destination) => this.Inner.DrainStrikeImpactEvents(destination);

    void global::Carbon.Desktop.Abstractions.World.ICombatEventFeed.DrainItemBreakEvents(global::System.Collections.Generic.List<global::Carbon.Desktop.Abstractions.Events.ItemBreakEvent> destination) => this.Inner.DrainItemBreakEvents(destination);

    void global::Carbon.Desktop.Abstractions.World.IWorldTerrainView.DrainChangedChunks(global::System.Collections.Generic.List<(global::System.Int32, global::System.Int32)> maps, global::System.Collections.Generic.List<(global::System.Int32, global::System.Int32)> meshes, global::System.Collections.Generic.List<(global::System.Int32, global::System.Int32)> tiles) => this.Inner.DrainChangedChunks(maps, meshes, tiles);

    void global::Carbon.Desktop.Abstractions.World.IWorldTerrainView.DrainDirtyChunks(global::System.Collections.Generic.List<(global::System.Int32, global::System.Int32)> destination) => this.Inner.DrainDirtyChunks(destination);

    void global::Carbon.Desktop.Abstractions.World.IWorldEconomyView.DrainHudNotifications(global::System.Collections.Generic.List<global::Carbon.Desktop.Abstractions.Hud.HudNotice> destination) => this.Inner.DrainHudNotifications(destination);

    void global::Carbon.Desktop.Abstractions.World.IWorldConstructionView.CopyConstructionMarkers(global::System.Collections.Generic.List<global::Carbon.Desktop.Abstractions.World.Construction.ConstructionMarker> destination) => this.Inner.CopyConstructionMarkers(destination);

    global::Carbon.Maps.Building.Placement.BuildOutcomeCode global::Carbon.Desktop.Abstractions.World.IWorldConstructionView.PreviewPlacement(global::System.Int32 tileX, global::System.Int32 tileY, global::Carbon.Maps.Building.Structures.StructureKind type, global::Carbon.Maps.Building.Structures.StructureRotation rotation, out global::System.Int32 width, out global::System.Int32 height) => this.Inner.PreviewPlacement(tileX, tileY, type, rotation, out width, out height);

    global::Carbon.Progression.Actors.NpcCapabilities global::Carbon.Desktop.Abstractions.World.INpcCapabilityLookup.GetNpcCapabilities(global::System.UInt16 archetypeId) => this.Inner.GetNpcCapabilities(archetypeId);

    global::Carbon.Desktop.Abstractions.World.Repair.IRepairSession global::Carbon.Desktop.Abstractions.World.IGameplayController.Repair => this.Inner.Repair;

    global::Carbon.Desktop.Abstractions.World.Smelting.IFurnaceSession global::Carbon.Desktop.Abstractions.World.IGameplayController.Smelting => this.Inner.Smelting;
    global::Carbon.Desktop.Abstractions.Auction.IAuctionSession global::Carbon.Desktop.Abstractions.World.IGameplayController.Auction => this.Inner.Auction;
    global::Carbon.Desktop.Abstractions.Mail.IMailSession global::Carbon.Desktop.Abstractions.World.IGameplayController.Mail => this.Inner.Mail;
    global::Carbon.Desktop.Abstractions.World.Storage.IChestSession global::Carbon.Desktop.Abstractions.World.IGameplayController.Storage => this.Inner.Storage;
    global::Carbon.Desktop.Abstractions.Configuration.Synced.SyncedMonsterCatalog global::Carbon.Desktop.Abstractions.World.IWorldCombatView.Monsters => this.Inner.Monsters;
    global::Carbon.Desktop.Abstractions.World.Duels.IDuelSession global::Carbon.Desktop.Abstractions.World.IGameplayController.Duels => this.Inner.Duels;
    global::Carbon.Desktop.Abstractions.World.GuildWars.IGuildWarSession global::Carbon.Desktop.Abstractions.World.IGameplayController.GuildWars => this.Inner.GuildWars;

    global::Carbon.Desktop.Abstractions.World.Parties.IPartySession global::Carbon.Desktop.Abstractions.World.IGameplayController.Parties => this.Inner.Parties;

    // Default interface members, forwarded so a test can set them.

    global::Carbon.Desktop.Abstractions.World.PlayerTrade.IPlayerTradeSession global::Carbon.Desktop.Abstractions.World.IGameplayController.PlayerTrade => this.Inner.PlayerTrade;

    global::Carbon.Desktop.Abstractions.Chat.IChatSession global::Carbon.Desktop.Abstractions.World.IGameplayController.Chat => this.Inner.Chat;

    // A real, disconnected social session: a substitute would return a null snapshot (sealed record).
    global::Carbon.Desktop.Abstractions.Social.ISocialSession global::Carbon.Desktop.Abstractions.World.IGameplayController.Social => this.Social;

    global::Carbon.Desktop.Abstractions.World.Trading.ITraderSession global::Carbon.Desktop.Abstractions.World.IGameplayController.Trading => this.Inner.Trading;

    void global::Carbon.Desktop.Abstractions.World.IGameplayController.Update(global::System.Double dt, global::System.Numerics.Vector2 moveDir, global::System.Boolean sprint, global::System.Boolean jump) => this.Inner.Update(dt, moveDir, sprint, jump);

    void global::Carbon.Desktop.Abstractions.World.IGameplayController.SelectHotbarSlot(global::System.Byte slotIndex) => this.Inner.SelectHotbarSlot(slotIndex);

    global::System.Boolean global::Carbon.Desktop.Abstractions.World.IGameplayController.TryTriggerPrimaryAction(global::System.Numerics.Vector2 aimWorldPosition, out (global::System.Int32, global::System.Int32) invalidatedChunk) => this.Inner.TryTriggerPrimaryAction(aimWorldPosition, out invalidatedChunk);

    global::System.Boolean global::Carbon.Desktop.Abstractions.World.IGameplayController.TryCraftRecipe(global::System.UInt16 recipeId, global::System.UInt16 quantity) => this.Inner.TryCraftRecipe(recipeId, quantity);

    global::System.Boolean global::Carbon.Desktop.Abstractions.World.IGameplayController.TryHarvestNearbyProp(out (global::System.Int32, global::System.Int32) modifiedChunk) => this.Inner.TryHarvestNearbyProp(out modifiedChunk);

    global::System.Boolean global::Carbon.Desktop.Abstractions.World.IGameplayController.TryPlaceStructure(global::System.Int32 tileX, global::System.Int32 tileY, global::Carbon.Maps.Building.Structures.StructureKind structureType, global::Carbon.Maps.Building.Structures.StructureRotation rotation) => this.Inner.TryPlaceStructure(tileX, tileY, structureType, rotation);

    global::System.Boolean global::Carbon.Desktop.Abstractions.World.IGameplayController.TryPlaceStructureBatch(global::System.ReadOnlySpan<(global::System.Int32 X, global::System.Int32 Y)> tiles, global::Carbon.Maps.Building.Structures.StructureKind structureType, global::Carbon.Maps.Building.Structures.StructureRotation rotation)
    {
        this.Batches.Add((tiles.ToArray(), structureType, rotation));
        return true;
    }

    global::System.Boolean global::Carbon.Desktop.Abstractions.World.IGameplayController.TryToggleDoor(global::System.Int32 tileX, global::System.Int32 tileY) => this.Inner.TryToggleDoor(tileX, tileY);

    global::System.Boolean global::Carbon.Desktop.Abstractions.World.IGameplayController.TryDemolishStructure(global::System.Numerics.Vector2 aimWorldPosition, out (global::System.Int32, global::System.Int32) modifiedChunk) => this.Inner.TryDemolishStructure(aimWorldPosition, out modifiedChunk);

    global::System.Boolean global::Carbon.Desktop.Abstractions.World.IGameplayController.TryRepairStructure(global::System.Int32 tileX, global::System.Int32 tileY) => this.Inner.TryRepairStructure(tileX, tileY);

    global::System.Boolean global::Carbon.Desktop.Abstractions.World.IGameplayController.TryUninstallStructure(global::System.Int32 tileX, global::System.Int32 tileY) => this.Inner.TryUninstallStructure(tileX, tileY);

    global::System.Boolean global::Carbon.Desktop.Abstractions.World.IGameplayController.TryToggleNoRoof(global::System.Int32 tileX, global::System.Int32 tileY, global::System.Boolean noRoof) => this.Inner.TryToggleNoRoof(tileX, tileY, noRoof);

    global::System.Boolean global::Carbon.Desktop.Abstractions.World.IGameplayController.TryUpdateBuildPermission(global::System.String targetCharacterName, global::System.Boolean allow) => this.Inner.TryUpdateBuildPermission(targetCharacterName, allow);

    global::System.Boolean global::Carbon.Desktop.Abstractions.World.IGameplayController.TryCastSkill(global::System.UInt16 skillId, global::System.Numerics.Vector2 aimWorldPosition) => this.Inner.TryCastSkill(skillId, aimWorldPosition);

    global::System.Boolean global::Carbon.Desktop.Abstractions.World.IGameplayController.TryMoveInventorySlot(global::System.UInt16 fromSlot, global::System.UInt16 toSlot) => this.Inner.TryMoveInventorySlot(fromSlot, toSlot);

    global::System.Boolean global::Carbon.Desktop.Abstractions.World.IGameplayController.TryQuickMoveInventorySlot(global::System.UInt16 slotIndex) => this.Inner.TryQuickMoveInventorySlot(slotIndex);

    global::System.Boolean global::Carbon.Desktop.Abstractions.World.IGameplayController.TryDropInventoryItem(global::System.UInt16 slotIndex, global::System.Int32 quantity) => this.Inner.TryDropInventoryItem(slotIndex, quantity);

    global::System.Boolean global::Carbon.Desktop.Abstractions.World.IGameplayController.TrySplitInventorySlot(global::System.UInt16 fromSlot, global::System.Int32 quantity) => this.Inner.TrySplitInventorySlot(fromSlot, quantity);

    global::System.Boolean global::Carbon.Desktop.Abstractions.World.IGameplayController.TrySortInventory() => this.Inner.TrySortInventory();

    global::System.Boolean global::Carbon.Desktop.Abstractions.World.IGameplayController.TryDestroyInventoryItem(global::System.UInt16 slotIndex, global::System.Int32 quantity) => this.Inner.TryDestroyInventoryItem(slotIndex, quantity);

    global::System.Boolean global::Carbon.Desktop.Abstractions.World.IGameplayController.TryPickupLoot(global::System.UInt64 lootNetworkId) => this.Inner.TryPickupLoot(lootNetworkId);

    void global::Carbon.Desktop.Abstractions.World.IGameplayController.SetLockedTarget(global::System.UInt64 networkId) => this.Inner.SetLockedTarget(networkId);

    global::System.Boolean global::Carbon.Desktop.Abstractions.World.IGameplayController.CycleNearestHostileTarget(global::System.Single maxRange) => this.Inner.CycleNearestHostileTarget(maxRange);

    global::System.Boolean global::Carbon.Desktop.Abstractions.World.IGameplayController.TryAllocateCharacterPoint(global::Carbon.Contracts.Entities.PointAllocationKind kind, global::System.UInt16 targetId, global::System.UInt16 amount) => this.Inner.TryAllocateCharacterPoint(kind, targetId, amount);

    global::System.Boolean global::Carbon.Desktop.Abstractions.World.IGameplayController.TryRespecAttributes() => this.Inner.TryRespecAttributes();

    global::System.Boolean global::Carbon.Desktop.Abstractions.World.IGameplayController.TryToggleRest() => this.Inner.TryToggleRest();

    global::System.Boolean global::Carbon.Desktop.Abstractions.World.IWorldCombatView.IsLocalPlayerCreative => this.Inner.IsLocalPlayerCreative;

    global::System.Boolean global::Carbon.Desktop.Abstractions.World.IWorldCombatView.IsLocalPlayerCreativeFlying => this.Inner.IsLocalPlayerCreativeFlying;

    global::System.Boolean global::Carbon.Desktop.Abstractions.World.IWorldInventoryView.IsCreativeBuildMode => this.Inner.IsCreativeBuildMode;

    global::System.Boolean global::Carbon.Desktop.Abstractions.World.IGameplayController.TryCreativeSpawnItem(global::System.UInt16 itemId, global::System.UInt16 quantity, global::System.UInt16 targetSlot, global::Carbon.Contracts.Items.CreativeInventoryOp operation) => this.Inner.TryCreativeSpawnItem(itemId, quantity, targetSlot, operation);

    global::System.Boolean global::Carbon.Desktop.Abstractions.World.IGameplayController.TrySetCreativeFlight(global::System.Boolean isFlying) => this.Inner.TrySetCreativeFlight(isFlying);

    global::Carbon.Configuration.Catalog.ConfigCatalog? global::Carbon.Desktop.Abstractions.Configuration.IGameConfigSource.GameConfig => this.Inner.GameConfig;

    global::Carbon.Configuration.Modding.Assets.SyncedServerModAssets global::Carbon.Desktop.Abstractions.Configuration.IServerModAssetSource.ServerModAssets => this.Inner.ServerModAssets;

    event global::System.Action<global::Carbon.Configuration.Modding.Assets.SyncedServerModAssets>? global::Carbon.Desktop.Abstractions.Configuration.IServerModAssetSource.ServerModAssetsChanged
    {
        add => this.Inner.ServerModAssetsChanged += value;
        remove => this.Inner.ServerModAssetsChanged -= value;
    }

    global::System.Threading.Tasks.ValueTask global::System.IAsyncDisposable.DisposeAsync() => this.Inner.DisposeAsync();

    private sealed class RecordingHunt(SubstituteWorldSession owner) : global::Carbon.Desktop.Abstractions.World.Treasure.ITreasureSession
    {
        public global::Carbon.Desktop.Abstractions.World.Treasure.TreasureView View => owner.Treasure;

        public bool TryDig() => ++owner.Digs > 0;

        public bool TryGiveUp() => ++owner.GivenUp > 0;
    }

    private sealed class RecordingSeason(SubstituteWorldSession owner) : global::Carbon.Desktop.Abstractions.World.Seasons.ISeasonSession
    {
        public global::Carbon.Desktop.Abstractions.World.Seasons.SeasonView View => owner.Season;

        public global::Carbon.Economy.Seasons.FestivalCatalog Festivals => global::Carbon.Economy.Seasons.FestivalCatalog.Embedded;

        public int CopyFireworks(global::System.Span<global::Carbon.Desktop.Abstractions.World.Seasons.FireworkView> destination) => 0;

        public bool TryExchange(ulong keeperNetworkId, ushort itemId, ushort quantity)
        {
            owner.SeasonExchanges.Add((keeperNetworkId, itemId, quantity));
            return true;
        }
    }

    private sealed class RecordingQuests(SubstituteWorldSession owner) : global::Carbon.Desktop.Abstractions.World.Quests.IQuestSession
    {
        public global::Carbon.Desktop.Abstractions.World.Quests.QuestView View => owner.Inner.Quests.View;

        public global::Carbon.Progression.Quests.QuestCatalog Catalog => owner.Inner.Quests.Catalog;

        public bool IsGoalNpc(ushort archetypeId) => owner.TalkGoals.Contains(archetypeId) || owner.Inner.Quests.IsGoalNpc(archetypeId);

        public bool TryGetMarker(out global::Carbon.Desktop.Abstractions.World.Quests.QuestMarker marker) => owner.Inner.Quests.TryGetMarker(out marker);

        public bool TrySend(global::Carbon.Contracts.Items.QuestAction action, ulong npcNetworkId, bool tracked) =>
            owner.Inner.Quests.TrySend(action, npcNetworkId, tracked);
    }
}
