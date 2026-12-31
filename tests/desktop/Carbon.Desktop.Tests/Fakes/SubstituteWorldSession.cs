// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.Session;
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
internal sealed class SubstituteWorldSession : IWorldSession, global::Carbon.Desktop.Abstractions.World.Ports.IBuildingRequests
{
    private global::Carbon.Desktop.Abstractions.World.Ports.IHeroGrowth? _growth;

    /// <summary>Gets the substitute every member except the inventory copy forwards to.</summary>
    public IWorldSession Inner { get; } = QuietWorld.For<IWorldSession>();

    public SubstituteWorldSession() => this.Inner.Monsters.Returns(new global::Carbon.Desktop.Abstractions.Configuration.Synced.SyncedMonsterCatalog());

    /// <summary>Gets the festival exchanges asked for: the substitute serves no season.</summary>
    public global::System.Collections.Generic.List<(ulong Keeper, ushort Item, ushort Quantity)> SeasonExchanges { get; } = [];

    /// <summary>Gets or sets the season shown.</summary>
    public global::Carbon.Desktop.Abstractions.World.Activities.SeasonView Season { get; set; }

    global::Carbon.Desktop.Abstractions.World.Activities.ISeasonSession global::Carbon.Desktop.Abstractions.World.Ports.IWorldReadModel.Season => new RecordingSeason(this);

    /// <summary>Gets or sets the world the hero is in: the member has a default body, so the substitute cannot serve it.</summary>
    public string WorldId { get; set; } = "skyhaven";

    string global::Carbon.Desktop.Abstractions.World.Ports.IWorldTerrainView.WorldId => this.WorldId;

    /// <summary>Gets or sets the hunt shown, for the same reason.</summary>
    public global::Carbon.Desktop.Abstractions.World.Activities.TreasureView Treasure { get; set; }

    global::Carbon.Desktop.Abstractions.World.Activities.ITreasureSession global::Carbon.Desktop.Abstractions.World.Ports.IWorldTerrainView.Treasure => new RecordingHunt(this);

    /// <summary>Gets the digs asked for.</summary>
    public int Digs { get; private set; }

    /// <summary>Gets the hunts given up.</summary>
    public int GivenUp { get; private set; }

    global::Carbon.Desktop.Abstractions.World.Activities.IFishingSession global::Carbon.Desktop.Abstractions.World.Ports.IWorldTerrainView.Fishing => this.Inner.Fishing;

    global::Carbon.Desktop.Abstractions.World.Exploration.IFarmingSession global::Carbon.Desktop.Abstractions.World.Ports.IWorldTerrainView.Farming => this.Inner.Farming;

    global::Carbon.Desktop.Abstractions.World.Combat.IDefenceSession global::Carbon.Desktop.Abstractions.World.Ports.IWorldTerrainView.Defence => this.Inner.Defence;

    global::Carbon.Desktop.Abstractions.World.Exploration.ILightningSession global::Carbon.Desktop.Abstractions.World.Ports.IWorldTerrainView.Lightning => this.Inner.Lightning;

    global::Carbon.Desktop.Abstractions.World.Activities.Runs.IWorldBossSession global::Carbon.Desktop.Abstractions.World.Ports.IWorldTerrainView.WorldBoss => this.Inner.WorldBoss;

    global::Carbon.Desktop.Abstractions.World.Activities.Runs.IQuestSession global::Carbon.Desktop.Abstractions.World.Ports.IWorldReadModel.Quests => new RecordingQuests(this);

    global::Carbon.Desktop.Abstractions.World.Activities.IPetSession global::Carbon.Desktop.Abstractions.World.Ports.IWorldReadModel.Pets => this.Inner.Pets;

    global::Carbon.Desktop.Abstractions.World.Activities.ICodexSession global::Carbon.Desktop.Abstractions.World.Ports.IWorldReadModel.Codex => this.Inner.Codex;

    global::Carbon.Desktop.Abstractions.World.Activities.Runs.IBountySession global::Carbon.Desktop.Abstractions.World.Ports.IWorldReadModel.Bounties => this.Inner.Bounties;

    global::Carbon.Desktop.Abstractions.World.Activities.IAchievementSession global::Carbon.Desktop.Abstractions.World.Ports.IWorldReadModel.Achievements => this.Inner.Achievements;

    global::Carbon.Desktop.Abstractions.World.Ports.IDeathSession global::Carbon.Desktop.Abstractions.World.Ports.IWorldCombatView.Death => this.Inner.Death;

    global::Carbon.Desktop.Abstractions.World.Economy.IForgeSession global::Carbon.Desktop.Abstractions.World.Ports.IWorldEconomyView.Forge => this.Inner.Forge;

    global::Carbon.Desktop.Abstractions.World.Economy.ILuckyWheelSession global::Carbon.Desktop.Abstractions.World.Ports.IWorldEconomyView.LuckyWheel => this.Inner.LuckyWheel;

    global::Carbon.Desktop.Abstractions.World.Activities.Runs.IRiftSession global::Carbon.Desktop.Abstractions.World.Ports.IWorldEconomyView.Rift => this.Inner.Rift;

    global::Carbon.Desktop.Abstractions.World.Activities.Runs.ITowerSession global::Carbon.Desktop.Abstractions.World.Ports.IWorldEconomyView.Tower => this.Inner.Tower;

    global::Carbon.Desktop.Abstractions.World.Exploration.ITravelSession global::Carbon.Desktop.Abstractions.World.Ports.IWorldEconomyView.Travel => this.Inner.Travel;

    public void HoldWorld(bool held) => this.Inner.HoldWorld(held);

    global::System.Threading.Tasks.Task global::Carbon.Desktop.Abstractions.World.Ports.IGameplayController.RequestPortalInteractAsync(string targetWorldId, int portalTileX, int portalTileY) =>
        this.Inner.RequestPortalInteractAsync(targetWorldId, portalTileX, portalTileY);

    string global::Carbon.Desktop.Abstractions.World.Ports.IWorldReadModel.GetGuildTag(string playerName) => this.Inner.GetGuildTag(playerName);

    /// <summary>Gets the NPC kinds a talk goal points at; a substitute cannot answer by a set.</summary>
    public global::System.Collections.Generic.HashSet<ushort> TalkGoals { get; } = [];

    global::Carbon.Configuration.Modding.Assets.ModAssetSyncProgress global::Carbon.Desktop.Abstractions.World.Ports.IWorldReadModel.ModAssetSyncProgress => this.Inner.ModAssetSyncProgress;

    /// <summary>Gets or sets what <c>Social</c> serves: a real session with no connection unless a test puts a substitute.</summary>
    public global::Carbon.Desktop.Abstractions.Social.ISocialSession Social { get; set; } =
        new global::Carbon.Desktop.Networking.Social.SocialSession(global::Carbon.Desktop.Tests.Fakes.Outbox.Offline, static () => { });

    /// <summary>Gets the batches asked for: a substitute cannot record a <c>Span</c> parameter.</summary>
    public global::System.Collections.Generic.List<((int X, int Y)[] Tiles, global::Carbon.Contracts.Maps.Building.StructureKind Type, global::Carbon.Contracts.Maps.Building.StructureRotation Rotation)> Batches { get; } = [];

    /// <summary>Gets the dying monsters served: a substitute cannot intercept a <c>Span</c> parameter.</summary>
    public global::System.Collections.Generic.List<global::Carbon.Desktop.Abstractions.World.Views.DyingMonsterView> Dying { get; } = [];

    int global::Carbon.Desktop.Abstractions.World.Ports.IWorldDyingMonsterView.CopyDyingMonstersTo(global::System.Span<global::Carbon.Desktop.Abstractions.World.Views.DyingMonsterView> destination)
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

    global::Carbon.Desktop.Abstractions.Session.PingReading global::Carbon.Desktop.Abstractions.Session.ILinkPing.Ping => this.Inner.Ping;

    void global::Carbon.Desktop.Abstractions.Session.ILinkPing.MeasurePing() => this.Inner.MeasurePing();

    global::System.Threading.Tasks.Task<global::System.Collections.Generic.IReadOnlyList<global::Carbon.Desktop.Abstractions.Identity.CharacterRosterEntry>> global::Carbon.Desktop.Abstractions.Identity.ICharacterRosterGateway.ListCharactersAsync(global::System.Threading.CancellationToken ct) => this.Inner.ListCharactersAsync(ct);

    global::System.Threading.Tasks.Task<global::Carbon.Desktop.Abstractions.Identity.CharacterCreationOutcome> global::Carbon.Desktop.Abstractions.Identity.ICharacterRosterGateway.CreateCharacterAsync(global::System.String characterName, global::Carbon.Contracts.Identity.Characters.CharacterLook look, global::System.Threading.CancellationToken ct) => this.Inner.CreateCharacterAsync(characterName, look, ct);

    global::System.Threading.Tasks.Task<(global::System.Boolean, global::System.String)> global::Carbon.Desktop.Abstractions.Identity.ICharacterRosterGateway.EnterWorldAsync(global::System.Guid characterId, global::Carbon.Contracts.Identity.Characters.CharacterLook? look, global::System.Threading.CancellationToken ct) => this.Inner.EnterWorldAsync(characterId, look, ct);

    global::System.Guid global::Carbon.Desktop.Abstractions.Identity.ICharacterProfile.ActiveCharacterId => this.Inner.ActiveCharacterId;

    global::System.String global::Carbon.Desktop.Abstractions.Identity.ICharacterProfile.ActiveCharacterName => this.Inner.ActiveCharacterName;

    global::Carbon.Contracts.Identity.Characters.CharacterLook global::Carbon.Desktop.Abstractions.Identity.ICharacterProfile.LocalPlayerLook => this.Inner.LocalPlayerLook;
    global::Carbon.Desktop.Abstractions.Configuration.Synced.SyncedRaceCatalog global::Carbon.Desktop.Abstractions.Identity.ICharacterProfile.Races => this.Inner.Races;

    global::Carbon.Desktop.Abstractions.Configuration.Synced.SyncedItemCatalog global::Carbon.Desktop.Abstractions.World.Ports.IWorldInventoryView.Items => this.Inner.Items;

    global::Carbon.Desktop.Abstractions.Configuration.Synced.SyncedFoodCatalog global::Carbon.Desktop.Abstractions.World.Ports.IWorldInventoryView.Foods => this.Inner.Foods;

    global::Carbon.Desktop.Abstractions.Configuration.Synced.SyncedProgressionConfig global::Carbon.Desktop.Abstractions.World.Ports.IWorldCombatView.Progression => this.Inner.Progression;

    global::Carbon.Desktop.Abstractions.Configuration.Synced.SyncedSkillCatalog global::Carbon.Desktop.Abstractions.World.Ports.IWorldCombatView.Skills => this.Inner.Skills;

    global::Carbon.Maps.Streaming.ChunkWorld2D global::Carbon.Desktop.Abstractions.World.Ports.IWorldTerrainView.ChunkWorld => this.Inner.ChunkWorld;

    global::Carbon.Simulation.World.WorldSimulation global::Carbon.Desktop.Abstractions.World.Ports.IWorldTerrainView.Simulation => this.Inner.Simulation;

    global::Carbon.Simulation.ECS.Entity global::Carbon.Desktop.Abstractions.World.Ports.IWorldCombatView.LocalPlayer => this.Inner.LocalPlayer;

    global::System.Single global::Carbon.Desktop.Abstractions.World.Ports.IWorldConstructionView.BuildReachTiles => this.Inner.BuildReachTiles;

    global::Carbon.Maps.Building.Structures.StructureCatalog? global::Carbon.Desktop.Abstractions.World.Ports.IWorldConstructionView.StructureDefinitions => this.Inner.StructureDefinitions;

    global::System.Numerics.Vector2 global::Carbon.Desktop.Abstractions.World.Ports.IWorldTerrainView.LocalPlayerInterpolatedPosition => this.Inner.LocalPlayerInterpolatedPosition;

    global::System.Single global::Carbon.Desktop.Abstractions.World.Ports.IWorldCombatView.LocalPlayerHealth => this.Inner.LocalPlayerHealth;

    global::System.Single global::Carbon.Desktop.Abstractions.World.Ports.IWorldCombatView.LocalPlayerMaxHealth => this.Inner.LocalPlayerMaxHealth;

    global::System.UInt64 global::Carbon.Desktop.Abstractions.World.Ports.IWorldCombatView.LocalPlayerPower => this.Inner.LocalPlayerPower;

    global::System.UInt64 global::Carbon.Desktop.Abstractions.World.Ports.IWorldCombatView.LocalPlayerPotential => this.Inner.LocalPlayerPotential;

    global::System.Single global::Carbon.Desktop.Abstractions.World.Ports.IWorldCombatView.LocalPlayerMana => this.Inner.LocalPlayerMana;

    global::System.Single global::Carbon.Desktop.Abstractions.World.Ports.IWorldCombatView.LocalPlayerMaxMana => this.Inner.LocalPlayerMaxMana;

    global::System.Single global::Carbon.Desktop.Abstractions.World.Ports.IWorldCombatView.LocalPlayerStamina => this.Inner.LocalPlayerStamina;

    global::System.Single global::Carbon.Desktop.Abstractions.World.Ports.IWorldCombatView.LocalPlayerMaxStamina => this.Inner.LocalPlayerMaxStamina;

    global::System.Boolean global::Carbon.Desktop.Abstractions.World.Ports.IWorldCombatView.LocalPlayerStaminaExhausted => this.Inner.LocalPlayerStaminaExhausted;

    global::System.Single global::Carbon.Desktop.Abstractions.World.Ports.IWorldCombatView.LocalPlayerStaminaFlash => this.Inner.LocalPlayerStaminaFlash;

    global::System.Int64 global::Carbon.Desktop.Abstractions.World.Ports.IWorldEconomyView.LocalPlayerGold => this.Inner.LocalPlayerGold;

    global::System.Int64 global::Carbon.Desktop.Abstractions.World.Ports.IWorldEconomyView.LocalPlayerDiamonds => this.Inner.LocalPlayerDiamonds;

    global::Carbon.Contracts.Common.Characters.CharacterTraits global::Carbon.Desktop.Abstractions.World.Ports.IWorldCombatView.LocalCharacterTraits => this.Inner.LocalCharacterTraits;

    global::System.Byte global::Carbon.Desktop.Abstractions.World.Ports.IWorldInventoryView.SelectedHotbarSlot => this.Inner.SelectedHotbarSlot;

    global::Carbon.Items.Containers.InventoryContainer global::Carbon.Desktop.Abstractions.World.Ports.IWorldInventoryView.Inventory => this.Inner.Inventory;

    global::System.Collections.Generic.IReadOnlyList<global::Carbon.Desktop.Abstractions.World.Views.RemoteEntityView> global::Carbon.Desktop.Abstractions.World.Ports.IWorldTerrainView.RemoteEntities => this.Inner.RemoteEntities;

    global::System.Boolean global::Carbon.Desktop.Abstractions.World.Ports.IWorldTerrainView.IsReady => this.Inner.IsReady;

    global::System.UInt64 global::Carbon.Desktop.Abstractions.World.Ports.IWorldTerrainView.WorldSeed => this.Inner.WorldSeed;

    global::Carbon.Desktop.Abstractions.World.Ports.ISkyView global::Carbon.Desktop.Abstractions.World.Ports.IWorldTerrainView.Sky => this.Inner.Sky;

    global::Carbon.Desktop.Abstractions.World.Ports.INeedsView global::Carbon.Desktop.Abstractions.World.Ports.IWorldCombatView.Needs => this.Inner.Needs;

    global::Carbon.Desktop.Abstractions.World.Ports.ISkillWaitsView global::Carbon.Desktop.Abstractions.World.Ports.IWorldCombatView.Waits => this.Inner.Waits;

    global::Carbon.Desktop.Abstractions.World.Views.WaterView global::Carbon.Desktop.Abstractions.World.Ports.IWorldTerrainView.LocalWater => this.Inner.LocalWater;

    global::System.UInt64 global::Carbon.Desktop.Abstractions.World.Ports.IWorldCombatView.LockedTargetNetworkId => this.Inner.LockedTargetNetworkId;

    global::System.Collections.Generic.IReadOnlyList<global::Carbon.Desktop.Abstractions.StatusEffects.LocalStatusEffect> global::Carbon.Desktop.Abstractions.World.Ports.IWorldCombatView.LocalStatusEffects => this.Inner.LocalStatusEffects;

    global::Carbon.Combat.Statuses.Config.StatusEffectCatalog global::Carbon.Desktop.Abstractions.World.Ports.IWorldCombatView.StatusEffectDefinitions => this.Inner.StatusEffectDefinitions;

    global::System.String? global::Carbon.Desktop.Abstractions.World.Ports.IWorldCombatView.ResolveMonsterNameKey(global::System.UInt16 archetypeId) => this.Inner.ResolveMonsterNameKey(archetypeId);

    void global::Carbon.Desktop.Abstractions.World.Ports.IWorldInventoryView.CopyInventorySlots(global::System.Span<global::Carbon.Items.Containers.ItemSlot> destination) =>
        this.Inventory.AsSpan(0, global::System.Math.Min(this.Inventory.Length, destination.Length)).CopyTo(destination);

    global::System.Boolean global::Carbon.Desktop.Abstractions.World.Ports.IWorldEconomyView.IsNearForgeStation(global::System.Single maxDistance) => this.Inner.IsNearForgeStation(maxDistance);

    global::System.Int32 global::Carbon.Desktop.Abstractions.World.Ports.IWorldEconomyView.GetRepairStationTier(global::Carbon.Contracts.Items.Forge.RepairVenue venue) => this.Inner.GetRepairStationTier(venue);

    void global::Carbon.Desktop.Abstractions.World.Ports.IWorldConstructionView.CopyConstructionMarkers(global::System.Collections.Generic.List<global::Carbon.Desktop.Abstractions.World.Construction.ConstructionMarker> destination) => this.Inner.CopyConstructionMarkers(destination);

    global::Carbon.Maps.Building.Placement.BuildOutcomeCode global::Carbon.Desktop.Abstractions.World.Ports.IWorldConstructionView.PreviewPlacement(global::System.Int32 tileX, global::System.Int32 tileY, global::Carbon.Contracts.Maps.Building.StructureKind type, global::Carbon.Contracts.Maps.Building.StructureRotation rotation, out global::System.Int32 width, out global::System.Int32 height) => this.Inner.PreviewPlacement(tileX, tileY, type, rotation, out width, out height);

    global::Carbon.Progression.Actors.NpcCapabilities global::Carbon.Desktop.Abstractions.World.Ports.INpcCapabilityLookup.GetNpcCapabilities(global::System.UInt16 archetypeId) => this.Inner.GetNpcCapabilities(archetypeId);

    global::Carbon.Desktop.Abstractions.World.Economy.IRepairSession global::Carbon.Desktop.Abstractions.World.Ports.IGameplayController.Repair => this.Inner.Repair;

    global::Carbon.Desktop.Abstractions.World.Ports.IBagRequests global::Carbon.Desktop.Abstractions.World.Ports.IGameplayController.Bag => this.Inner.Bag;

    global::Carbon.Desktop.Abstractions.World.Ports.IBuildingRequests global::Carbon.Desktop.Abstractions.World.Ports.IGameplayController.Building => this;
    global::Carbon.Desktop.Abstractions.World.Economy.IFurnaceSession global::Carbon.Desktop.Abstractions.World.Ports.IGameplayController.Smelting => this.Inner.Smelting;
    global::Carbon.Desktop.Abstractions.Auction.IAuctionSession global::Carbon.Desktop.Abstractions.World.Ports.IGameplayController.Auction => this.Inner.Auction;
    global::Carbon.Desktop.Abstractions.Mail.IMailSession global::Carbon.Desktop.Abstractions.World.Ports.IGameplayController.Mail => this.Inner.Mail;
    global::Carbon.Desktop.Abstractions.World.Economy.IChestSession global::Carbon.Desktop.Abstractions.World.Ports.IGameplayController.Storage => this.Inner.Storage;
    global::Carbon.Desktop.Abstractions.Configuration.Synced.SyncedMonsterCatalog global::Carbon.Desktop.Abstractions.World.Ports.IWorldCombatView.Monsters => this.Inner.Monsters;
    global::Carbon.Desktop.Abstractions.World.Social.IDuelSession global::Carbon.Desktop.Abstractions.World.Ports.IGameplayController.Duels => this.Inner.Duels;
    global::Carbon.Desktop.Abstractions.World.Social.IGuildWarSession global::Carbon.Desktop.Abstractions.World.Ports.IGameplayController.GuildWars => this.Inner.GuildWars;

    global::Carbon.Desktop.Abstractions.World.Social.IPartySession global::Carbon.Desktop.Abstractions.World.Ports.IGameplayController.Parties => this.Inner.Parties;

    // Default interface members, forwarded so a test can set them.

    global::Carbon.Desktop.Abstractions.World.Economy.IPlayerTradeSession global::Carbon.Desktop.Abstractions.World.Ports.IGameplayController.PlayerTrade => this.Inner.PlayerTrade;

    global::Carbon.Desktop.Abstractions.Chat.IChatSession global::Carbon.Desktop.Abstractions.World.Ports.IGameplayController.Chat => this.Inner.Chat;

    // A real, disconnected social session: a substitute would return a null snapshot (sealed record).
    global::Carbon.Desktop.Abstractions.Social.ISocialSession global::Carbon.Desktop.Abstractions.World.Ports.IGameplayController.Social => this.Social;

    global::Carbon.Desktop.Abstractions.World.Economy.Trading.ITraderSession global::Carbon.Desktop.Abstractions.World.Ports.IGameplayController.Trading => this.Inner.Trading;

    void global::Carbon.Desktop.Abstractions.World.Ports.IGameplayController.Update(global::System.Double dt, global::System.Numerics.Vector2 moveDir, global::System.Boolean sprint, global::System.Boolean jump) => this.Inner.Update(dt, moveDir, sprint, jump);

    global::System.Boolean global::Carbon.Desktop.Abstractions.World.Ports.IGameplayController.TryTriggerPrimaryAction(global::System.Numerics.Vector2 aimWorldPosition) => this.Inner.TryTriggerPrimaryAction(aimWorldPosition);

    global::System.Boolean global::Carbon.Desktop.Abstractions.World.Ports.IGameplayController.TryHarvestNearbyProp() => this.Inner.TryHarvestNearbyProp();

    global::System.Boolean global::Carbon.Desktop.Abstractions.World.Ports.IBuildingRequests.TryPlaceStructure(global::System.Int32 tileX, global::System.Int32 tileY, global::Carbon.Contracts.Maps.Building.StructureKind structureType, global::Carbon.Contracts.Maps.Building.StructureRotation rotation) => this.Inner.Building.TryPlaceStructure(tileX, tileY, structureType, rotation);

    global::System.Boolean global::Carbon.Desktop.Abstractions.World.Ports.IBuildingRequests.TryPlaceStructureBatch(global::System.ReadOnlySpan<(global::System.Int32 X, global::System.Int32 Y)> tiles, global::Carbon.Contracts.Maps.Building.StructureKind structureType, global::Carbon.Contracts.Maps.Building.StructureRotation rotation)
    {
        this.Batches.Add((tiles.ToArray(), structureType, rotation));
        return true;
    }

    global::System.Boolean global::Carbon.Desktop.Abstractions.World.Ports.IBuildingRequests.TryToggleDoor(global::System.Int32 tileX, global::System.Int32 tileY) => this.Inner.Building.TryToggleDoor(tileX, tileY);

    global::System.Boolean global::Carbon.Desktop.Abstractions.World.Ports.IBuildingRequests.TryDemolishStructure(global::System.Numerics.Vector2 aimWorldPosition) => this.Inner.Building.TryDemolishStructure(aimWorldPosition);

    global::System.Boolean global::Carbon.Desktop.Abstractions.World.Ports.IBuildingRequests.TryRepairStructure(global::System.Int32 tileX, global::System.Int32 tileY) => this.Inner.Building.TryRepairStructure(tileX, tileY);

    global::System.Boolean global::Carbon.Desktop.Abstractions.World.Ports.IBuildingRequests.TryUninstallStructure(global::System.Int32 tileX, global::System.Int32 tileY) => this.Inner.Building.TryUninstallStructure(tileX, tileY);

    global::System.Boolean global::Carbon.Desktop.Abstractions.World.Ports.IBuildingRequests.TryToggleNoRoof(global::System.Int32 tileX, global::System.Int32 tileY, global::System.Boolean noRoof) => this.Inner.Building.TryToggleNoRoof(tileX, tileY, noRoof);

    global::System.Boolean global::Carbon.Desktop.Abstractions.World.Ports.IBuildingRequests.TryUpdateBuildPermission(global::System.String targetCharacterName, global::System.Boolean allow) => this.Inner.Building.TryUpdateBuildPermission(targetCharacterName, allow);

    global::System.Boolean global::Carbon.Desktop.Abstractions.World.Ports.IGameplayController.TryCastSkill(global::System.UInt16 skillId, global::System.Numerics.Vector2 aimWorldPosition) => this.Inner.TryCastSkill(skillId, aimWorldPosition);

    global::System.Boolean global::Carbon.Desktop.Abstractions.World.Ports.IGameplayController.TryPickupLoot(global::System.UInt64 lootNetworkId) => this.Inner.TryPickupLoot(lootNetworkId);

    void global::Carbon.Desktop.Abstractions.World.Ports.IGameplayController.SetLockedTarget(global::System.UInt64 networkId) => this.Inner.SetLockedTarget(networkId);

    global::System.Boolean global::Carbon.Desktop.Abstractions.World.Ports.IGameplayController.CycleNearestHostileTarget(global::System.Single maxRange) => this.Inner.CycleNearestHostileTarget(maxRange);

    global::System.Boolean global::Carbon.Desktop.Abstractions.World.Ports.IWorldCombatView.IsLocalPlayerCreative => this.Inner.IsLocalPlayerCreative;

    global::System.Boolean global::Carbon.Desktop.Abstractions.World.Ports.IWorldCombatView.IsLocalPlayerFlying => this.Inner.IsLocalPlayerFlying;

    global::System.Boolean global::Carbon.Desktop.Abstractions.World.Ports.IGameplayController.TrySetCreativeFlight(global::System.Boolean isFlying) => this.Inner.TrySetCreativeFlight(isFlying);

    global::Carbon.Configuration.Catalog.ConfigCatalog? global::Carbon.Desktop.Abstractions.Configuration.IGameConfigSource.GameConfig => this.Inner.GameConfig;

    global::Carbon.Configuration.Modding.Assets.SyncedServerModAssets global::Carbon.Desktop.Abstractions.Configuration.IServerModAssetSource.ServerModAssets => this.Inner.ServerModAssets;

    event global::System.Action<global::Carbon.Configuration.Modding.Assets.SyncedServerModAssets>? global::Carbon.Desktop.Abstractions.Configuration.IServerModAssetSource.ServerModAssetsChanged
    {
        add => this.Inner.ServerModAssetsChanged += value;
        remove => this.Inner.ServerModAssetsChanged -= value;
    }

    global::System.Threading.Tasks.ValueTask global::System.IAsyncDisposable.DisposeAsync() => this.Inner.DisposeAsync();

    private sealed class RecordingHunt(SubstituteWorldSession owner) : global::Carbon.Desktop.Abstractions.World.Activities.ITreasureSession
    {
        public global::Carbon.Desktop.Abstractions.World.Activities.TreasureView View => owner.Treasure;

        public bool TryDig() => ++owner.Digs > 0;

        public bool TryGiveUp() => ++owner.GivenUp > 0;
    }

    private sealed class RecordingSeason(SubstituteWorldSession owner) : global::Carbon.Desktop.Abstractions.World.Activities.ISeasonSession
    {
        public global::Carbon.Desktop.Abstractions.World.Activities.SeasonView View => owner.Season;

        public global::Carbon.Economy.Seasons.FestivalCatalog Festivals => global::Carbon.Economy.Seasons.FestivalCatalog.Embedded;

        public int CopyFireworks(global::System.Span<global::Carbon.Desktop.Abstractions.World.Activities.FireworkView> destination) => 0;

        public bool TryExchange(ulong keeperNetworkId, ushort itemId, ushort quantity)
        {
            owner.SeasonExchanges.Add((keeperNetworkId, itemId, quantity));
            return true;
        }
    }

    private sealed class RecordingQuests(SubstituteWorldSession owner) : global::Carbon.Desktop.Abstractions.World.Activities.Runs.IQuestSession
    {
        public global::Carbon.Desktop.Abstractions.World.Activities.Runs.QuestView View => owner.Inner.Quests.View;

        public global::Carbon.Progression.Quests.QuestCatalog Catalog => owner.Inner.Quests.Catalog;

        public bool IsGoalNpc(ushort archetypeId) => owner.TalkGoals.Contains(archetypeId) || owner.Inner.Quests.IsGoalNpc(archetypeId);

        public bool TryGetMarker(out global::Carbon.Desktop.Abstractions.World.Activities.Runs.QuestMarker marker) => owner.Inner.Quests.TryGetMarker(out marker);

        public bool TryAccept() => owner.Inner.Quests.TryAccept();

        public bool TryTurnIn(ulong npcNetworkId) => owner.Inner.Quests.TryTurnIn(npcNetworkId);

        public bool TryTrack(bool tracked) => owner.Inner.Quests.TryTrack(tracked);

        public bool TrySkip() => owner.Inner.Quests.TrySkip();
    }

    global::Carbon.Desktop.Abstractions.World.Ports.IHeroGrowth global::Carbon.Desktop.Abstractions.World.Ports.IWorldCombatView.Growth => _growth ??= new Growth(this);

    global::Carbon.Desktop.Abstractions.World.Ports.IHeroPose global::Carbon.Desktop.Abstractions.World.Ports.IWorldCombatView.Pose => this.Inner.Pose;

    global::Carbon.Desktop.Abstractions.World.Ports.ICombatEventFeed global::Carbon.Desktop.Abstractions.World.Ports.IWorldReadModel.Events => this.Inner.Events;

    global::Carbon.Desktop.Abstractions.World.Ports.IChunkChanges global::Carbon.Desktop.Abstractions.World.Ports.IWorldTerrainView.ChunkChanges => this.Inner.ChunkChanges;

    // The equipped slots are served from here: a substitute cannot intercept a Span parameter.
    private sealed class Growth(SubstituteWorldSession owner) : global::Carbon.Desktop.Abstractions.World.Ports.IHeroGrowth
    {
        private global::Carbon.Desktop.Abstractions.World.Ports.IHeroGrowth Inner => owner.Inner.Growth;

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
