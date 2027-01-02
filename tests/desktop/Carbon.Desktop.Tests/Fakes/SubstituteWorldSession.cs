// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.App.Abstractions.Session;
using Carbon.Items.Containers;
using Carbon.Progression.Characters;
using NSubstitute;

namespace Carbon.Desktop.Tests.Fakes;

/// <summary>
/// An <see cref="IWorldSession"/> that forwards every member to an NSubstitute substitute (<see cref="Inner"/>: configure
/// and assert on it as usual), except <c>CopyInventorySlots</c>: NSubstitute cannot intercept a <c>Span</c> parameter, so
/// that one serves <see cref="Inventory"/>. Lets whole-scene tests drive the world scene headless. A member added to the
/// session interfaces fails to compile here until it is forwarded too.
/// </summary>
internal sealed class SubstituteWorldSession : IWorldSession, global::Carbon.App.Abstractions.World.Ports.IBuildingRequests
{
    private global::Carbon.App.Abstractions.World.Ports.IHeroGrowth? _growth;

    /// <summary>Gets the substitute every member except the inventory copy forwards to.</summary>
    public IWorldSession Inner { get; } = QuietWorld.For<IWorldSession>();

    public SubstituteWorldSession() => this.Inner.Monsters.Returns(new global::Carbon.App.Abstractions.Configuration.Synced.SyncedMonsterCatalog());

    /// <summary>Gets the festival exchanges asked for: the substitute serves no season.</summary>
    public global::System.Collections.Generic.List<(ulong Keeper, ushort Item, ushort Quantity)> SeasonExchanges { get; } = [];

    /// <summary>Gets or sets the season shown.</summary>
    public global::Carbon.App.Abstractions.World.Activities.SeasonView Season { get; set; }

    global::Carbon.App.Abstractions.World.Activities.ISeasonSession global::Carbon.App.Abstractions.World.Ports.IWorldReadModel.Season => new RecordingSeason(this);

    /// <summary>Gets or sets the world the hero is in: the member has a default body, so the substitute cannot serve it.</summary>
    public string WorldId { get; set; } = "skyhaven";

    string global::Carbon.App.Abstractions.World.Ports.IWorldTerrainView.WorldId => this.WorldId;

    /// <summary>Gets or sets the hunt shown, for the same reason.</summary>
    public global::Carbon.App.Abstractions.World.Activities.TreasureView Treasure { get; set; }

    global::Carbon.App.Abstractions.World.Activities.ITreasureSession global::Carbon.App.Abstractions.World.Ports.IWorldTerrainView.Treasure => new RecordingHunt(this);

    /// <summary>Gets the digs asked for.</summary>
    public int Digs { get; private set; }

    /// <summary>Gets the hunts given up.</summary>
    public int GivenUp { get; private set; }

    public global::Carbon.App.Abstractions.World.Activities.IFishingSession Fishing => this.Inner.Fishing;

    public global::Carbon.App.Abstractions.World.Exploration.IFarmingSession Farming => this.Inner.Farming;

    public global::Carbon.App.Abstractions.World.Combat.IDefenceSession Defence => this.Inner.Defence;

    public global::Carbon.App.Abstractions.World.Exploration.ILightningSession Lightning => this.Inner.Lightning;

    public global::Carbon.App.Abstractions.World.Exploration.IChargeSession Charges => QuietFeatures.Instance;

    public global::Carbon.App.Abstractions.World.Activities.Runs.IWorldBossSession WorldBoss => this.Inner.WorldBoss;

    global::Carbon.App.Abstractions.World.Activities.Runs.IQuestSession global::Carbon.App.Abstractions.World.Ports.IWorldReadModel.Quests => new RecordingQuests(this);

    public global::Carbon.App.Abstractions.World.Activities.IPetSession Pets => this.Inner.Pets;

    global::Carbon.App.Abstractions.World.Activities.ICodexSession global::Carbon.App.Abstractions.World.Ports.IWorldReadModel.Codex => this.Inner.Codex;

    public global::Carbon.App.Abstractions.World.Activities.Runs.IBountySession Bounties => this.Inner.Bounties;

    global::Carbon.App.Abstractions.World.Activities.IAchievementSession global::Carbon.App.Abstractions.World.Ports.IWorldReadModel.Achievements => this.Inner.Achievements;

    public global::Carbon.App.Abstractions.World.Ports.IDeathSession Death => this.Inner.Death;

    public global::Carbon.App.Abstractions.World.Economy.IForgeSession Forge => this.Inner.Forge;

    public global::Carbon.App.Abstractions.World.Economy.ILuckyWheelSession LuckyWheel => this.Inner.LuckyWheel;

    public global::Carbon.App.Abstractions.World.Activities.Runs.IRiftSession Rift => this.Inner.Rift;

    public global::Carbon.App.Abstractions.World.Activities.Runs.ITowerSession Tower => this.Inner.Tower;

    public global::Carbon.App.Abstractions.World.Exploration.ITravelSession Travel => this.Inner.Travel;

    public void HoldWorld(bool held) => this.Inner.HoldWorld(held);

    global::System.Threading.Tasks.Task global::Carbon.App.Abstractions.World.Ports.IPortalRequests.RequestPortalInteractAsync(string targetWorldId, int portalTileX, int portalTileY) =>
        this.Inner.RequestPortalInteractAsync(targetWorldId, portalTileX, portalTileY);

    string global::Carbon.App.Abstractions.World.Ports.IGuildTagLookup.GetGuildTag(string playerName) => this.Inner.GetGuildTag(playerName);

    /// <summary>Gets the NPC kinds a talk goal points at; a substitute cannot answer by a set.</summary>
    public global::System.Collections.Generic.HashSet<ushort> TalkGoals { get; } = [];

    global::Carbon.Configuration.Modding.Assets.ModAssetSyncProgress global::Carbon.App.Abstractions.World.Ports.IWorldReadModel.ModAssetSyncProgress => this.Inner.ModAssetSyncProgress;

    /// <summary>Gets or sets what <c>Social</c> serves: a real session with no connection unless a test puts a substitute.</summary>
    public global::Carbon.App.Abstractions.Social.ISocialSession Social { get; set; } =
        new global::Carbon.App.Networking.Social.SocialSession(global::Carbon.Desktop.Tests.Fakes.Outbox.Offline, static () => { });

    /// <summary>Gets the batches asked for: a substitute cannot record a <c>Span</c> parameter.</summary>
    public global::System.Collections.Generic.List<((int X, int Y)[] Tiles, global::Carbon.Contracts.Maps.Building.StructureKind Type, global::Carbon.Contracts.Maps.Building.StructureRotation Rotation)> Batches { get; } = [];

    /// <summary>Gets the dying monsters served: a substitute cannot intercept a <c>Span</c> parameter.</summary>
    public global::System.Collections.Generic.List<global::Carbon.App.Abstractions.World.Views.DyingMonsterView> Dying { get; } = [];

    int global::Carbon.App.Abstractions.World.Ports.IWorldDyingMonsterView.CopyDyingMonstersTo(global::System.Span<global::Carbon.App.Abstractions.World.Views.DyingMonsterView> destination)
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

    global::System.Threading.Tasks.Task<global::Carbon.App.Abstractions.Identity.ProfileStatusOutcome> global::Carbon.App.Abstractions.Identity.IAuthenticationGateway.CheckProfileStatusAsync(global::System.String host, global::System.UInt16 tcpPort, global::System.String profileName, global::System.Threading.CancellationToken ct) => this.Inner.CheckProfileStatusAsync(host, tcpPort, profileName, ct);

    global::System.Threading.Tasks.Task<global::Carbon.App.Abstractions.Identity.AuthenticationOutcome> global::Carbon.App.Abstractions.Identity.IAuthenticationGateway.LoginAsync(global::System.String host, global::System.UInt16 tcpPort, global::System.String username, global::System.String password, global::System.Threading.CancellationToken ct) => this.Inner.LoginAsync(host, tcpPort, username, password, ct);

    global::System.Threading.Tasks.Task<global::Carbon.App.Abstractions.Identity.AuthenticationOutcome> global::Carbon.App.Abstractions.Identity.IAuthenticationGateway.RegisterAsync(global::System.String host, global::System.UInt16 tcpPort, global::System.String username, global::System.String password, global::System.Threading.CancellationToken ct) => this.Inner.RegisterAsync(host, tcpPort, username, password, ct);

    global::System.Threading.Tasks.Task<global::Carbon.App.Abstractions.Identity.AuthenticationOutcome> global::Carbon.App.Abstractions.Identity.IAuthenticationGateway.LoginWithTokenAsync(global::System.String host, global::System.UInt16 tcpPort, global::Nalix.Abstractions.Primitives.Bytes32 token, global::System.Threading.CancellationToken ct) => this.Inner.LoginWithTokenAsync(host, tcpPort, token, ct);

    global::System.Threading.Tasks.Task<global::Carbon.App.Abstractions.Identity.RememberTokenGrant?> global::Carbon.App.Abstractions.Identity.IAuthenticationGateway.RequestRememberTokenAsync(global::System.Threading.CancellationToken ct) => this.Inner.RequestRememberTokenAsync(ct);

    global::System.Threading.Tasks.Task<global::Carbon.App.Abstractions.Identity.PasswordChangeOutcome> global::Carbon.App.Abstractions.Identity.IAuthenticationGateway.ChangePasswordAsync(global::System.String currentPassword, global::System.String newPassword, global::System.String? rememberedUsername, global::System.Threading.CancellationToken ct) => this.Inner.ChangePasswordAsync(currentPassword, newPassword, rememberedUsername, ct);

    global::System.Threading.Tasks.Task global::Carbon.App.Abstractions.Identity.IAuthenticationGateway.RevokeRememberTokenAsync(global::System.String host, global::System.UInt16 tcpPort, global::Nalix.Abstractions.Primitives.Bytes32 token, global::System.Threading.CancellationToken ct) => this.Inner.RevokeRememberTokenAsync(host, tcpPort, token, ct);

    global::System.Threading.Tasks.Task global::Carbon.App.Abstractions.Identity.IAuthenticationGateway.LogoutAsync(global::System.Threading.CancellationToken ct) => this.Inner.LogoutAsync(ct);

    global::System.Threading.Tasks.Task global::Carbon.App.Abstractions.Identity.IAuthenticationGateway.InitializeAsync(global::System.Threading.CancellationToken ct) => this.Inner.InitializeAsync(ct);

    global::System.Boolean global::Carbon.App.Abstractions.Connection.IConnectionStatus.IsConnected => this.Inner.IsConnected;

    global::Carbon.App.Abstractions.Connection.SessionLinkState global::Carbon.App.Abstractions.Connection.IConnectionStatus.LinkState => this.Inner.LinkState;

    global::Carbon.App.Abstractions.Session.PingReading global::Carbon.App.Abstractions.Session.ILinkPing.Ping => this.Inner.Ping;

    void global::Carbon.App.Abstractions.Session.ILinkPing.MeasurePing() => this.Inner.MeasurePing();

    global::System.Threading.Tasks.Task<global::System.Collections.Generic.IReadOnlyList<global::Carbon.App.Abstractions.Identity.CharacterRosterEntry>> global::Carbon.App.Abstractions.Identity.ICharacterRosterGateway.ListCharactersAsync(global::System.Threading.CancellationToken ct) => this.Inner.ListCharactersAsync(ct);

    global::System.Threading.Tasks.Task<global::Carbon.App.Abstractions.Identity.CharacterCreationOutcome> global::Carbon.App.Abstractions.Identity.ICharacterRosterGateway.CreateCharacterAsync(global::System.String characterName, global::Carbon.Contracts.Identity.Characters.CharacterLook look, global::System.Threading.CancellationToken ct) => this.Inner.CreateCharacterAsync(characterName, look, ct);

    global::System.Threading.Tasks.Task<(global::System.Boolean, global::System.String)> global::Carbon.App.Abstractions.Identity.ICharacterRosterGateway.EnterWorldAsync(global::System.Guid characterId, global::Carbon.Contracts.Identity.Characters.CharacterLook? look, global::System.Threading.CancellationToken ct) => this.Inner.EnterWorldAsync(characterId, look, ct);

    global::System.Guid global::Carbon.App.Abstractions.Identity.ICharacterProfile.ActiveCharacterId => this.Inner.ActiveCharacterId;

    global::System.String global::Carbon.App.Abstractions.Identity.ICharacterProfile.ActiveCharacterName => this.Inner.ActiveCharacterName;

    global::Carbon.Contracts.Identity.Characters.CharacterLook global::Carbon.App.Abstractions.Identity.ICharacterProfile.LocalPlayerLook => this.Inner.LocalPlayerLook;
    global::Carbon.App.Abstractions.Configuration.Synced.SyncedRaceCatalog global::Carbon.App.Abstractions.Identity.ICharacterProfile.Races => this.Inner.Races;

    global::Carbon.App.Abstractions.Catalogs.SyncedItemCatalog global::Carbon.App.Abstractions.World.Ports.IWorldInventoryView.Items => this.Inner.Items;

    global::Carbon.App.Abstractions.Catalogs.SyncedFoodCatalog global::Carbon.App.Abstractions.World.Ports.IWorldInventoryView.Foods => this.Inner.Foods;

    global::Carbon.App.Abstractions.Configuration.Synced.SyncedProgressionConfig global::Carbon.App.Abstractions.World.Ports.IWorldCombatView.Progression => this.Inner.Progression;

    global::Carbon.App.Abstractions.Configuration.Synced.SyncedSkillCatalog global::Carbon.App.Abstractions.World.Ports.IWorldCombatView.Skills => this.Inner.Skills;

    global::Carbon.Maps.Streaming.ChunkWorld2D global::Carbon.App.Abstractions.World.Ports.IWorldTerrainView.ChunkWorld => this.Inner.ChunkWorld;

    global::Carbon.Simulation.World.WorldSimulation global::Carbon.App.Abstractions.World.Ports.IWorldTerrainView.Simulation => this.Inner.Simulation;

    global::Carbon.Simulation.ECS.Entity global::Carbon.App.Abstractions.World.Ports.IWorldCombatView.LocalPlayer => this.Inner.LocalPlayer;

    global::System.Single global::Carbon.App.Abstractions.World.Ports.IWorldConstructionView.BuildReachTiles => this.Inner.BuildReachTiles;

    global::Carbon.Maps.Building.Structures.StructureCatalog? global::Carbon.App.Abstractions.World.Ports.IWorldConstructionView.StructureDefinitions => this.Inner.StructureDefinitions;

    global::System.Numerics.Vector2 global::Carbon.App.Abstractions.World.Ports.IWorldTerrainView.LocalPlayerInterpolatedPosition => this.Inner.LocalPlayerInterpolatedPosition;

    global::System.Single global::Carbon.App.Abstractions.World.Ports.IWorldCombatView.LocalPlayerHealth => this.Inner.LocalPlayerHealth;

    global::System.Single global::Carbon.App.Abstractions.World.Ports.IWorldCombatView.LocalPlayerMaxHealth => this.Inner.LocalPlayerMaxHealth;

    global::System.UInt64 global::Carbon.App.Abstractions.World.Ports.IWorldCombatView.LocalPlayerPower => this.Inner.LocalPlayerPower;

    global::System.UInt64 global::Carbon.App.Abstractions.World.Ports.IWorldCombatView.LocalPlayerPotential => this.Inner.LocalPlayerPotential;

    global::System.Single global::Carbon.App.Abstractions.World.Ports.IWorldCombatView.LocalPlayerMana => this.Inner.LocalPlayerMana;

    global::System.Single global::Carbon.App.Abstractions.World.Ports.IWorldCombatView.LocalPlayerMaxMana => this.Inner.LocalPlayerMaxMana;

    global::System.Single global::Carbon.App.Abstractions.World.Ports.IWorldCombatView.LocalPlayerStamina => this.Inner.LocalPlayerStamina;

    global::System.Single global::Carbon.App.Abstractions.World.Ports.IWorldCombatView.LocalPlayerMaxStamina => this.Inner.LocalPlayerMaxStamina;

    global::System.Boolean global::Carbon.App.Abstractions.World.Ports.IWorldCombatView.LocalPlayerStaminaExhausted => this.Inner.LocalPlayerStaminaExhausted;

    global::System.Single global::Carbon.App.Abstractions.World.Ports.IWorldCombatView.LocalPlayerStaminaFlash => this.Inner.LocalPlayerStaminaFlash;

    global::System.Int64 global::Carbon.App.Abstractions.World.Ports.IWorldEconomyView.LocalPlayerGold => this.Inner.LocalPlayerGold;

    global::System.Int64 global::Carbon.App.Abstractions.World.Ports.IWorldEconomyView.LocalPlayerDiamonds => this.Inner.LocalPlayerDiamonds;

    global::Carbon.Contracts.Common.Characters.CharacterTraits global::Carbon.App.Abstractions.World.Ports.IWorldCombatView.LocalCharacterTraits => this.Inner.LocalCharacterTraits;

    global::System.Byte global::Carbon.App.Abstractions.World.Ports.IWorldInventoryView.SelectedHotbarSlot => this.Inner.SelectedHotbarSlot;

    global::System.Collections.Generic.IReadOnlyList<global::Carbon.App.Abstractions.World.Views.RemoteEntityView> global::Carbon.App.Abstractions.World.Ports.IWorldTerrainView.RemoteEntities => this.Inner.RemoteEntities;

    global::System.Boolean global::Carbon.App.Abstractions.World.Ports.IWorldTerrainView.IsReady => this.Inner.IsReady;

    global::System.UInt64 global::Carbon.App.Abstractions.World.Ports.IWorldTerrainView.WorldSeed => this.Inner.WorldSeed;

    global::Carbon.App.Abstractions.World.Ports.ISkyView global::Carbon.App.Abstractions.World.Ports.IWorldTerrainView.Sky => this.Inner.Sky;

    global::Carbon.App.Abstractions.World.Ports.INeedsView global::Carbon.App.Abstractions.World.Ports.IWorldCombatView.Needs => this.Inner.Needs;

    global::Carbon.App.Abstractions.World.Ports.ISkillWaitsView global::Carbon.App.Abstractions.World.Ports.IWorldCombatView.Waits => this.Inner.Waits;

    global::Carbon.App.Abstractions.World.Views.WaterView global::Carbon.App.Abstractions.World.Ports.IWorldTerrainView.LocalWater => this.Inner.LocalWater;

    global::System.UInt64 global::Carbon.App.Abstractions.World.Ports.IWorldCombatView.LockedTargetNetworkId => this.Inner.LockedTargetNetworkId;

    global::System.Collections.Generic.IReadOnlyList<global::Carbon.App.Abstractions.StatusEffects.LocalStatusEffect> global::Carbon.App.Abstractions.World.Ports.IWorldCombatView.LocalStatusEffects => this.Inner.LocalStatusEffects;

    global::Carbon.Combat.Statuses.Config.StatusEffectCatalog global::Carbon.App.Abstractions.World.Ports.IWorldCombatView.StatusEffectDefinitions => this.Inner.StatusEffectDefinitions;

    global::System.String? global::Carbon.App.Abstractions.World.Ports.IWorldCombatView.ResolveMonsterNameKey(global::System.UInt16 archetypeId) => this.Inner.ResolveMonsterNameKey(archetypeId);

    void global::Carbon.App.Abstractions.World.Ports.IWorldInventoryView.CopyInventorySlots(global::System.Span<global::Carbon.Items.Containers.ItemSlot> destination) =>
        this.Inventory.AsSpan(0, global::System.Math.Min(this.Inventory.Length, destination.Length)).CopyTo(destination);

    global::System.Boolean global::Carbon.App.Abstractions.World.Ports.IWorldEconomyView.IsNearForgeStation(global::System.Single maxDistance) => this.Inner.IsNearForgeStation(maxDistance);

    global::System.Int32 global::Carbon.App.Abstractions.World.Ports.IWorldEconomyView.GetRepairStationTier(global::Carbon.Contracts.Items.Forge.RepairVenue venue) => this.Inner.GetRepairStationTier(venue);

    void global::Carbon.App.Abstractions.World.Ports.IWorldConstructionView.CopyConstructionMarkers(global::System.Collections.Generic.List<global::Carbon.App.Abstractions.World.Construction.ConstructionMarker> destination) => this.Inner.CopyConstructionMarkers(destination);

    global::Carbon.Maps.Building.Placement.BuildOutcomeCode global::Carbon.App.Abstractions.World.Ports.IWorldConstructionView.PreviewPlacement(global::System.Int32 tileX, global::System.Int32 tileY, global::Carbon.Contracts.Maps.Building.StructureKind type, global::Carbon.Contracts.Maps.Building.StructureRotation rotation, out global::System.Int32 width, out global::System.Int32 height) => this.Inner.PreviewPlacement(tileX, tileY, type, rotation, out width, out height);

    global::Carbon.Progression.Actors.NpcCapabilities global::Carbon.App.Abstractions.World.Ports.INpcCapabilityLookup.GetNpcCapabilities(global::System.UInt16 archetypeId) => this.Inner.GetNpcCapabilities(archetypeId);

    global::Carbon.App.Abstractions.World.Economy.IRepairSession global::Carbon.App.Abstractions.World.Ports.IGameplayController.Repair => this.Inner.Repair;

    global::Carbon.App.Abstractions.World.Ports.IBagRequests global::Carbon.App.Abstractions.World.Ports.IGameplayController.Bag => this.Inner.Bag;

    global::Carbon.App.Abstractions.World.Ports.IBuildingRequests global::Carbon.App.Abstractions.World.Ports.IGameplayController.Building => this;
    global::Carbon.App.Abstractions.World.Economy.IFurnaceSession global::Carbon.App.Abstractions.World.Ports.IGameplayController.Smelting => this.Inner.Smelting;
    global::Carbon.App.Abstractions.Auction.IAuctionSession global::Carbon.App.Abstractions.World.Ports.IGameplayController.Auction => this.Inner.Auction;
    global::Carbon.App.Abstractions.Mail.IMailSession global::Carbon.App.Abstractions.World.Ports.IGameplayController.Mail => this.Inner.Mail;
    global::Carbon.App.Abstractions.World.Economy.IChestSession global::Carbon.App.Abstractions.World.Ports.IGameplayController.Storage => this.Inner.Storage;
    global::Carbon.App.Abstractions.Configuration.Synced.SyncedMonsterCatalog global::Carbon.App.Abstractions.World.Ports.IWorldCombatView.Monsters => this.Inner.Monsters;
    global::Carbon.App.Abstractions.World.Social.IDuelSession global::Carbon.App.Abstractions.World.Ports.IGameplayController.Duels => this.Inner.Duels;
    global::Carbon.App.Abstractions.World.Social.IGuildWarSession global::Carbon.App.Abstractions.World.Ports.IGameplayController.GuildWars => this.Inner.GuildWars;

    global::Carbon.App.Abstractions.World.Social.IPartySession global::Carbon.App.Abstractions.World.Ports.IGameplayController.Parties => this.Inner.Parties;

    // Default interface members, forwarded so a test can set them.

    global::Carbon.App.Abstractions.World.Economy.IPlayerTradeSession global::Carbon.App.Abstractions.World.Ports.IGameplayController.PlayerTrade => this.Inner.PlayerTrade;

    global::Carbon.App.Abstractions.Chat.IChatSession global::Carbon.App.Abstractions.World.Ports.IGameplayController.Chat => this.Inner.Chat;

    // A real, disconnected social session: a substitute would return a null snapshot (sealed record).
    global::Carbon.App.Abstractions.Social.ISocialSession global::Carbon.App.Abstractions.World.Ports.IGameplayController.Social => this.Social;

    global::Carbon.App.Abstractions.World.Economy.Trading.ITraderSession global::Carbon.App.Abstractions.World.Ports.IGameplayController.Trading => this.Inner.Trading;

    void global::Carbon.App.Abstractions.World.Ports.IGameplayController.Update(global::System.Double dt, global::System.Numerics.Vector2 moveDir, global::System.Boolean sprint, global::System.Boolean jump) => this.Inner.Update(dt, moveDir, sprint, jump);

    global::System.Boolean global::Carbon.App.Abstractions.World.Ports.IHeroRequests.TryTriggerPrimaryAction(global::System.Numerics.Vector2 aimWorldPosition) => this.Inner.TryTriggerPrimaryAction(aimWorldPosition);

    global::System.Boolean global::Carbon.App.Abstractions.World.Ports.IHeroRequests.TryHarvestNearbyProp() => this.Inner.TryHarvestNearbyProp();

    global::System.Boolean global::Carbon.App.Abstractions.World.Ports.IBuildingRequests.TryPlaceStructure(global::System.Int32 tileX, global::System.Int32 tileY, global::Carbon.Contracts.Maps.Building.StructureKind structureType, global::Carbon.Contracts.Maps.Building.StructureRotation rotation) => this.Inner.Building.TryPlaceStructure(tileX, tileY, structureType, rotation);

    global::System.Boolean global::Carbon.App.Abstractions.World.Ports.IBuildingRequests.TryPlaceStructureBatch(global::System.ReadOnlySpan<(global::System.Int32 X, global::System.Int32 Y)> tiles, global::Carbon.Contracts.Maps.Building.StructureKind structureType, global::Carbon.Contracts.Maps.Building.StructureRotation rotation)
    {
        this.Batches.Add((tiles.ToArray(), structureType, rotation));
        return true;
    }

    global::System.Boolean global::Carbon.App.Abstractions.World.Ports.IBuildingRequests.TryToggleDoor(global::System.Int32 tileX, global::System.Int32 tileY) => this.Inner.Building.TryToggleDoor(tileX, tileY);

    global::System.Boolean global::Carbon.App.Abstractions.World.Ports.IBuildingRequests.TryDemolishStructure(global::System.Numerics.Vector2 aimWorldPosition) => this.Inner.Building.TryDemolishStructure(aimWorldPosition);

    global::System.Boolean global::Carbon.App.Abstractions.World.Ports.IBuildingRequests.TryRepairStructure(global::System.Int32 tileX, global::System.Int32 tileY) => this.Inner.Building.TryRepairStructure(tileX, tileY);

    global::System.Boolean global::Carbon.App.Abstractions.World.Ports.IBuildingRequests.TryUninstallStructure(global::System.Int32 tileX, global::System.Int32 tileY) => this.Inner.Building.TryUninstallStructure(tileX, tileY);

    global::System.Boolean global::Carbon.App.Abstractions.World.Ports.IBuildingRequests.TryToggleNoRoof(global::System.Int32 tileX, global::System.Int32 tileY, global::System.Boolean noRoof) => this.Inner.Building.TryToggleNoRoof(tileX, tileY, noRoof);

    global::System.Boolean global::Carbon.App.Abstractions.World.Ports.IBuildingRequests.TryUpdateBuildPermission(global::System.String targetCharacterName, global::System.Boolean allow) => this.Inner.Building.TryUpdateBuildPermission(targetCharacterName, allow);

    global::System.Boolean global::Carbon.App.Abstractions.World.Ports.IHeroRequests.TryCastSkill(global::System.UInt16 skillId, global::System.Numerics.Vector2 aimWorldPosition) => this.Inner.TryCastSkill(skillId, aimWorldPosition);

    global::System.Boolean global::Carbon.App.Abstractions.World.Ports.IHeroRequests.TryPickupLoot(global::System.UInt64 lootNetworkId) => this.Inner.TryPickupLoot(lootNetworkId);

    void global::Carbon.App.Abstractions.World.Ports.IHeroRequests.SetLockedTarget(global::System.UInt64 networkId) => this.Inner.SetLockedTarget(networkId);

    global::System.Boolean global::Carbon.App.Abstractions.World.Ports.IHeroRequests.CycleNearestHostileTarget(global::System.Single maxRange) => this.Inner.CycleNearestHostileTarget(maxRange);

    global::System.Boolean global::Carbon.App.Abstractions.World.Ports.IWorldCombatView.IsLocalPlayerCreative => this.Inner.IsLocalPlayerCreative;

    global::System.Boolean global::Carbon.App.Abstractions.World.Ports.IWorldCombatView.IsLocalPlayerFlying => this.Inner.IsLocalPlayerFlying;

    global::System.Boolean global::Carbon.App.Abstractions.World.Ports.IHeroRequests.TrySetCreativeFlight(global::System.Boolean isFlying) => this.Inner.TrySetCreativeFlight(isFlying);

    global::Carbon.Configuration.Catalog.ConfigCatalog? global::Carbon.App.Abstractions.Configuration.IGameConfigSource.GameConfig => this.Inner.GameConfig;

    global::Carbon.Configuration.Modding.Assets.SyncedServerModAssets global::Carbon.App.Abstractions.Configuration.IServerModAssetSource.ServerModAssets => this.Inner.ServerModAssets;

    event global::System.Action<global::Carbon.Configuration.Modding.Assets.SyncedServerModAssets>? global::Carbon.App.Abstractions.Configuration.IServerModAssetSource.ServerModAssetsChanged
    {
        add => this.Inner.ServerModAssetsChanged += value;
        remove => this.Inner.ServerModAssetsChanged -= value;
    }

    global::System.Threading.Tasks.ValueTask global::System.IAsyncDisposable.DisposeAsync() => this.Inner.DisposeAsync();

    private sealed class RecordingHunt(SubstituteWorldSession owner) : global::Carbon.App.Abstractions.World.Activities.ITreasureSession
    {
        public global::Carbon.App.Abstractions.World.Activities.TreasureView View => owner.Treasure;

        public bool TryDig() => ++owner.Digs > 0;

        public bool TryGiveUp() => ++owner.GivenUp > 0;
    }

    private sealed class RecordingSeason(SubstituteWorldSession owner) : global::Carbon.App.Abstractions.World.Activities.ISeasonSession
    {
        public global::Carbon.App.Abstractions.World.Activities.SeasonView View => owner.Season;

        public global::Carbon.Economy.Seasons.FestivalCatalog Festivals => global::Carbon.Economy.Seasons.FestivalCatalog.Embedded;

        public int CopyFireworks(global::System.Span<global::Carbon.App.Abstractions.World.Activities.FireworkView> destination) => 0;

        public bool TryExchange(ulong keeperNetworkId, ushort itemId, ushort quantity)
        {
            owner.SeasonExchanges.Add((keeperNetworkId, itemId, quantity));
            return true;
        }
    }

    private sealed class RecordingQuests(SubstituteWorldSession owner) : global::Carbon.App.Abstractions.World.Activities.Runs.IQuestSession
    {
        public global::Carbon.App.Abstractions.World.Activities.Runs.QuestView View => owner.Inner.Quests.View;

        public global::Carbon.Progression.Quests.QuestCatalog Catalog => owner.Inner.Quests.Catalog;

        public bool IsGoalNpc(ushort archetypeId) => owner.TalkGoals.Contains(archetypeId) || owner.Inner.Quests.IsGoalNpc(archetypeId);

        public bool TryGetMarker(out global::Carbon.App.Abstractions.World.Activities.Runs.QuestMarker marker) => owner.Inner.Quests.TryGetMarker(out marker);

        public bool TryAccept() => owner.Inner.Quests.TryAccept();

        public bool TryTurnIn(ulong npcNetworkId, byte answer) => owner.Inner.Quests.TryTurnIn(npcNetworkId, answer);

        public bool TryTrack(bool tracked) => owner.Inner.Quests.TryTrack(tracked);

        public bool TrySkip() => owner.Inner.Quests.TrySkip();
    }

    global::Carbon.App.Abstractions.World.Ports.IHeroGrowth global::Carbon.App.Abstractions.World.Ports.IWorldCombatView.Growth => _growth ??= new Growth(this);

    global::Carbon.App.Abstractions.World.Ports.IHeroPose global::Carbon.App.Abstractions.World.Ports.IWorldCombatView.Pose => this.Inner.Pose;

    global::Carbon.App.Abstractions.World.Ports.ICombatEventFeed global::Carbon.App.Abstractions.World.Ports.IWorldReadModel.Events => this.Inner.Events;

    global::Carbon.App.Abstractions.World.Ports.IChunkChanges global::Carbon.App.Abstractions.World.Ports.IWorldTerrainView.ChunkChanges => this.Inner.ChunkChanges;

    // The equipped slots are served from here: a substitute cannot intercept a Span parameter.
    private sealed class Growth(SubstituteWorldSession owner) : global::Carbon.App.Abstractions.World.Ports.IHeroGrowth
    {
        private global::Carbon.App.Abstractions.World.Ports.IHeroGrowth Inner => owner.Inner.Growth;

        public global::Carbon.Contracts.Common.Characters.HeroArchetypeClass HeroClass => this.Inner.HeroClass;

        public ushort RaceId => this.Inner.RaceId;

        public global::Carbon.Contracts.Entities.Skills.CharacterSkillMask UnlockedSkillMask => this.Inner.UnlockedSkillMask;

        public ushort TrainingSkillId => this.Inner.TrainingSkillId;

        public byte TrainingTargetRank => this.Inner.TrainingTargetRank;

        public long TrainingFinishUtcMs => this.Inner.TrainingFinishUtcMs;

        public uint GetAttributePoints(global::Carbon.Contracts.Entities.Growth.PrimaryAttributeId attribute) => this.Inner.GetAttributePoints(attribute);

        public byte GetSkillRank(ushort skillId) => this.Inner.GetSkillRank(skillId);

        public void CopyEquippedSkillSlots(global::System.Span<ushort> destination) =>
            owner.EquippedSkills.AsSpan(0, global::System.Math.Min(owner.EquippedSkills.Length, destination.Length)).CopyTo(destination);

        public bool TryAllocateCharacterPoint(global::Carbon.Contracts.Entities.Growth.PointAllocationKind kind, ushort targetId, ushort amount = 1) =>
            this.Inner.TryAllocateCharacterPoint(kind, targetId, amount);

        public bool TryRespecAttributes() => this.Inner.TryRespecAttributes();

        public bool TryStartSkillTraining(ulong npcNetworkId, ushort skillId) => this.Inner.TryStartSkillTraining(npcNetworkId, skillId);

        public bool TrySkipSkillTraining(ulong npcNetworkId) => this.Inner.TrySkipSkillTraining(npcNetworkId);

        public bool TryCancelSkillTraining(ulong npcNetworkId) => this.Inner.TryCancelSkillTraining(npcNetworkId);

        public bool TryEquipSkillSlot(byte slotIndex, ushort skillId) => this.Inner.TryEquipSkillSlot(slotIndex, skillId);

        public bool TryToggleRest() => this.Inner.TryToggleRest();
    }
}
