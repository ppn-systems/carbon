// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.App.Abstractions.Session;
using Carbon.App.Abstractions.World.Ports;

namespace Carbon.Desktop.Tests.Fakes;

/// <summary>
/// A session whose read model is <c>shown</c> and whose other members are those of a quiet substitute, for a HUD that
/// takes its ports when it is built. It forwards each read without an allocation, so a frame can still be counted. A
/// member added to the session interfaces fails to compile here until it is forwarded too.
/// </summary>
internal sealed class ShownWorldSession(IWorldReadModel shown) : IWorldSession
{
    /// <summary>A session that answers its reads from <paramref name="shown"/>; it holds nothing to dispose.</summary>
    internal static IWorldSession Over(IWorldReadModel shown) => new ShownWorldSession(shown);

    private readonly IWorldReadModel _shown = shown;
    private readonly IWorldSession _rest = QuietWorld.Session();

    global::Carbon.Configuration.Catalog.ConfigCatalog? global::Carbon.App.Abstractions.Configuration.IGameConfigSource.GameConfig => _rest.GameConfig;
    global::Carbon.Configuration.Modding.Assets.SyncedServerModAssets global::Carbon.App.Abstractions.Configuration.IServerModAssetSource.ServerModAssets => _rest.ServerModAssets;
    event global::System.Action<global::Carbon.Configuration.Modding.Assets.SyncedServerModAssets>? global::Carbon.App.Abstractions.Configuration.IServerModAssetSource.ServerModAssetsChanged
    {
        add => _rest.ServerModAssetsChanged += value;
        remove => _rest.ServerModAssetsChanged -= value;
    }
    global::System.Boolean global::Carbon.App.Abstractions.Connection.IConnectionStatus.IsConnected => _shown.IsConnected;
    global::Carbon.App.Abstractions.Connection.SessionLinkState global::Carbon.App.Abstractions.Connection.IConnectionStatus.LinkState => _shown.LinkState;
    global::System.Threading.Tasks.Task<global::Carbon.App.Abstractions.Identity.ProfileStatusOutcome> global::Carbon.App.Abstractions.Identity.IAuthenticationGateway.CheckProfileStatusAsync(global::System.String host, global::System.UInt16 tcpPort, global::System.String profileName, global::System.Threading.CancellationToken ct) => _rest.CheckProfileStatusAsync(host, tcpPort, profileName, ct);
    global::System.Threading.Tasks.Task<global::Carbon.App.Abstractions.Identity.AuthenticationOutcome> global::Carbon.App.Abstractions.Identity.IAuthenticationGateway.LoginAsync(global::System.String host, global::System.UInt16 tcpPort, global::System.String username, global::System.String password, global::System.Threading.CancellationToken ct) => _rest.LoginAsync(host, tcpPort, username, password, ct);
    global::System.Threading.Tasks.Task<global::Carbon.App.Abstractions.Identity.AuthenticationOutcome> global::Carbon.App.Abstractions.Identity.IAuthenticationGateway.RegisterAsync(global::System.String host, global::System.UInt16 tcpPort, global::System.String username, global::System.String password, global::System.Threading.CancellationToken ct) => _rest.RegisterAsync(host, tcpPort, username, password, ct);
    global::System.Threading.Tasks.Task<global::Carbon.App.Abstractions.Identity.AuthenticationOutcome> global::Carbon.App.Abstractions.Identity.IAuthenticationGateway.LoginWithTokenAsync(global::System.String host, global::System.UInt16 tcpPort, global::Nalix.Abstractions.Primitives.Bytes32 token, global::System.Threading.CancellationToken ct) => _rest.LoginWithTokenAsync(host, tcpPort, token, ct);
    global::System.Threading.Tasks.Task<global::Carbon.App.Abstractions.Identity.RememberTokenGrant?> global::Carbon.App.Abstractions.Identity.IAuthenticationGateway.RequestRememberTokenAsync(global::System.Threading.CancellationToken ct) => _rest.RequestRememberTokenAsync(ct);
    global::System.Threading.Tasks.Task<global::Carbon.App.Abstractions.Identity.PasswordChangeOutcome> global::Carbon.App.Abstractions.Identity.IAuthenticationGateway.ChangePasswordAsync(global::System.String currentPassword, global::System.String newPassword, global::System.String? rememberedUsername, global::System.Threading.CancellationToken ct) => _rest.ChangePasswordAsync(currentPassword, newPassword, rememberedUsername, ct);
    global::System.Threading.Tasks.Task global::Carbon.App.Abstractions.Identity.IAuthenticationGateway.RevokeRememberTokenAsync(global::System.String host, global::System.UInt16 tcpPort, global::Nalix.Abstractions.Primitives.Bytes32 token, global::System.Threading.CancellationToken ct) => _rest.RevokeRememberTokenAsync(host, tcpPort, token, ct);
    global::System.Threading.Tasks.Task global::Carbon.App.Abstractions.Identity.IAuthenticationGateway.LogoutAsync(global::System.Threading.CancellationToken ct) => _rest.LogoutAsync(ct);
    global::System.Threading.Tasks.Task global::Carbon.App.Abstractions.Identity.IAuthenticationGateway.InitializeAsync(global::System.Threading.CancellationToken ct) => _rest.InitializeAsync(ct);
    global::System.String global::Carbon.App.Abstractions.Identity.ICharacterProfile.ActiveCharacterName => _shown.ActiveCharacterName;
    global::System.Guid global::Carbon.App.Abstractions.Identity.ICharacterProfile.ActiveCharacterId => _shown.ActiveCharacterId;
    global::Carbon.Contracts.Identity.Characters.CharacterLook global::Carbon.App.Abstractions.Identity.ICharacterProfile.LocalPlayerLook => _shown.LocalPlayerLook;
    global::Carbon.App.Abstractions.Configuration.Synced.SyncedRaceCatalog global::Carbon.App.Abstractions.Identity.ICharacterProfile.Races => _shown.Races;
    global::System.Threading.Tasks.Task<global::System.Collections.Generic.IReadOnlyList<global::Carbon.App.Abstractions.Identity.CharacterRosterEntry>> global::Carbon.App.Abstractions.Identity.ICharacterRosterGateway.ListCharactersAsync(global::System.Threading.CancellationToken ct) => _rest.ListCharactersAsync(ct);
    global::System.Threading.Tasks.Task<global::Carbon.App.Abstractions.Identity.CharacterCreationOutcome> global::Carbon.App.Abstractions.Identity.ICharacterRosterGateway.CreateCharacterAsync(global::System.String characterName, global::Carbon.Contracts.Identity.Characters.CharacterLook look, global::System.Threading.CancellationToken ct) => _rest.CreateCharacterAsync(characterName, look, ct);
    global::System.Threading.Tasks.Task<(global::System.Boolean, global::System.String)> global::Carbon.App.Abstractions.Identity.ICharacterRosterGateway.EnterWorldAsync(global::System.Guid characterId, global::Carbon.Contracts.Identity.Characters.CharacterLook? look, global::System.Threading.CancellationToken ct) => _rest.EnterWorldAsync(characterId, look, ct);
    global::Carbon.App.Abstractions.Session.PingReading global::Carbon.App.Abstractions.Session.ILinkPing.Ping => _rest.Ping;
    void global::Carbon.App.Abstractions.Session.ILinkPing.MeasurePing() => _rest.MeasurePing();
    void global::Carbon.App.Abstractions.Session.IWorldSession.HoldWorld(global::System.Boolean held) => _rest.HoldWorld(held);
    void global::Carbon.App.Abstractions.Session.IWorldSession.SetStillFigures(global::System.Boolean still) => _rest.SetStillFigures(still);
    global::Carbon.App.Abstractions.World.Ports.IBagRequests global::Carbon.App.Abstractions.World.Ports.IGameplayController.Bag => _rest.Bag;
    global::Carbon.App.Abstractions.World.Ports.IBuildingRequests global::Carbon.App.Abstractions.World.Ports.IGameplayController.Building => _rest.Building;
    global::Carbon.App.Abstractions.World.Economy.IRepairSession global::Carbon.App.Abstractions.World.Ports.IGameplayController.Repair => _rest.Repair;
    global::Carbon.App.Abstractions.World.Economy.IFurnaceSession global::Carbon.App.Abstractions.World.Ports.IGameplayController.Smelting => _rest.Smelting;
    global::Carbon.App.Abstractions.Auction.IAuctionSession global::Carbon.App.Abstractions.World.Ports.IGameplayController.Auction => _rest.Auction;
    global::Carbon.App.Abstractions.Mail.IMailSession global::Carbon.App.Abstractions.World.Ports.IGameplayController.Mail => _rest.Mail;
    global::Carbon.App.Abstractions.World.Economy.IChestSession global::Carbon.App.Abstractions.World.Ports.IGameplayController.Storage => _rest.Storage;
    global::Carbon.App.Abstractions.World.Economy.IPlayerTradeSession global::Carbon.App.Abstractions.World.Ports.IGameplayController.PlayerTrade => _rest.PlayerTrade;
    global::Carbon.App.Abstractions.World.Social.IDuelSession global::Carbon.App.Abstractions.World.Ports.IGameplayController.Duels => _rest.Duels;
    global::Carbon.App.Abstractions.World.Social.IGuildWarSession global::Carbon.App.Abstractions.World.Ports.IGameplayController.GuildWars => _rest.GuildWars;
    global::Carbon.App.Abstractions.World.Social.IPartySession global::Carbon.App.Abstractions.World.Ports.IGameplayController.Parties => _rest.Parties;
    global::Carbon.App.Abstractions.Chat.IChatSession global::Carbon.App.Abstractions.World.Ports.IGameplayController.Chat => _rest.Chat;
    global::Carbon.App.Abstractions.Social.ISocialSession global::Carbon.App.Abstractions.World.Ports.IGameplayController.Social => _rest.Social;
    global::Carbon.App.Abstractions.World.Economy.Trading.ITraderSession global::Carbon.App.Abstractions.World.Ports.IGameplayController.Trading => _rest.Trading;
    void global::Carbon.App.Abstractions.World.Ports.IGameplayController.Update(global::System.Double dt, global::System.Numerics.Vector2 moveDir, global::System.Boolean sprint, global::System.Boolean jump) => _rest.Update(dt, moveDir, sprint, jump);
    global::System.Boolean global::Carbon.App.Abstractions.World.Ports.IHeroRequests.TryTriggerPrimaryAction(global::System.Numerics.Vector2 aimWorldPosition) => _rest.TryTriggerPrimaryAction(aimWorldPosition);
    global::System.Boolean global::Carbon.App.Abstractions.World.Ports.IHeroRequests.TryHarvestNearbyProp() => _rest.TryHarvestNearbyProp();
    global::System.Boolean global::Carbon.App.Abstractions.World.Ports.IHeroRequests.TryCastSkill(global::System.UInt16 skillId, global::System.Numerics.Vector2 aimWorldPosition) => _rest.TryCastSkill(skillId, aimWorldPosition);
    global::System.Boolean global::Carbon.App.Abstractions.World.Ports.IHeroRequests.TrySetCreativeFlight(global::System.Boolean isFlying) => _rest.TrySetCreativeFlight(isFlying);
    global::System.Boolean global::Carbon.App.Abstractions.World.Ports.IHeroRequests.TryPickupLoot(global::System.UInt64 lootNetworkId) => _rest.TryPickupLoot(lootNetworkId);
    void global::Carbon.App.Abstractions.World.Ports.IHeroRequests.SetLockedTarget(global::System.UInt64 networkId) => _rest.SetLockedTarget(networkId);
    global::System.Boolean global::Carbon.App.Abstractions.World.Ports.IHeroRequests.CycleNearestHostileTarget(global::System.Single maxRange) => _rest.CycleNearestHostileTarget(maxRange);
    global::Carbon.Progression.Actors.NpcCapabilities global::Carbon.App.Abstractions.World.Ports.INpcCapabilityLookup.GetNpcCapabilities(global::System.UInt16 archetypeId) => _shown.GetNpcCapabilities(archetypeId);
    global::System.Threading.Tasks.Task global::Carbon.App.Abstractions.World.Ports.IPortalRequests.RequestPortalInteractAsync(global::System.String targetWorldId, global::System.Int32 portalTileX, global::System.Int32 portalTileY) => _rest.RequestPortalInteractAsync(targetWorldId, portalTileX, portalTileY);
    global::Carbon.App.Abstractions.Configuration.Synced.SyncedProgressionConfig global::Carbon.App.Abstractions.World.Ports.IWorldCombatView.Progression => _shown.Progression;
    global::Carbon.App.Abstractions.Configuration.Synced.SyncedSkillCatalog global::Carbon.App.Abstractions.World.Ports.IWorldCombatView.Skills => _shown.Skills;
    global::Carbon.App.Abstractions.Configuration.Synced.SyncedMonsterCatalog global::Carbon.App.Abstractions.World.Ports.IWorldCombatView.Monsters => _shown.Monsters;
    global::Carbon.Simulation.ECS.Entity global::Carbon.App.Abstractions.World.Ports.IWorldCombatView.LocalPlayer => _shown.LocalPlayer;
    global::System.Single global::Carbon.App.Abstractions.World.Ports.IWorldCombatView.LocalPlayerHealth => _shown.LocalPlayerHealth;
    global::System.Single global::Carbon.App.Abstractions.World.Ports.IWorldCombatView.LocalPlayerMaxHealth => _shown.LocalPlayerMaxHealth;
    global::System.UInt64 global::Carbon.App.Abstractions.World.Ports.IWorldCombatView.LocalPlayerPower => _shown.LocalPlayerPower;
    global::System.UInt64 global::Carbon.App.Abstractions.World.Ports.IWorldCombatView.LocalPlayerPotential => _shown.LocalPlayerPotential;
    global::System.Single global::Carbon.App.Abstractions.World.Ports.IWorldCombatView.LocalPlayerMana => _shown.LocalPlayerMana;
    global::System.Single global::Carbon.App.Abstractions.World.Ports.IWorldCombatView.LocalPlayerMaxMana => _shown.LocalPlayerMaxMana;
    global::System.Single global::Carbon.App.Abstractions.World.Ports.IWorldCombatView.LocalPlayerStamina => _shown.LocalPlayerStamina;
    global::System.Single global::Carbon.App.Abstractions.World.Ports.IWorldCombatView.LocalPlayerMaxStamina => _shown.LocalPlayerMaxStamina;
    global::System.Boolean global::Carbon.App.Abstractions.World.Ports.IWorldCombatView.LocalPlayerStaminaExhausted => _shown.LocalPlayerStaminaExhausted;
    global::System.Single global::Carbon.App.Abstractions.World.Ports.IWorldCombatView.LocalPlayerStaminaFlash => _shown.LocalPlayerStaminaFlash;
    global::Carbon.App.Abstractions.World.Ports.INeedsView global::Carbon.App.Abstractions.World.Ports.IWorldCombatView.Needs => _shown.Needs;
    global::System.Byte global::Carbon.App.Abstractions.World.Ports.IWorldCombatView.LocalPlayerCosinessLevel => _shown.LocalPlayerCosinessLevel;
    global::Carbon.App.Abstractions.World.Ports.ISkillWaitsView global::Carbon.App.Abstractions.World.Ports.IWorldCombatView.Waits => _shown.Waits;
    global::Carbon.Contracts.Common.Characters.CharacterTraits global::Carbon.App.Abstractions.World.Ports.IWorldCombatView.LocalCharacterTraits => _shown.LocalCharacterTraits;
    global::System.Boolean global::Carbon.App.Abstractions.World.Ports.IWorldCombatView.IsLocalPlayerCreative => _shown.IsLocalPlayerCreative;
    global::System.Boolean global::Carbon.App.Abstractions.World.Ports.IWorldCombatView.IsLocalPlayerFlying => _shown.IsLocalPlayerFlying;
    global::System.UInt64 global::Carbon.App.Abstractions.World.Ports.IWorldCombatView.LockedTargetNetworkId => _shown.LockedTargetNetworkId;
    global::System.Collections.Generic.IReadOnlyList<global::Carbon.App.Abstractions.StatusEffects.LocalStatusEffect> global::Carbon.App.Abstractions.World.Ports.IWorldCombatView.LocalStatusEffects => _shown.LocalStatusEffects;
    global::Carbon.Combat.Statuses.Config.StatusEffectCatalog global::Carbon.App.Abstractions.World.Ports.IWorldCombatView.StatusEffectDefinitions => _shown.StatusEffectDefinitions;
    global::System.Collections.Generic.IReadOnlyList<global::System.String> global::Carbon.App.Abstractions.World.Ports.IWorldCombatView.MonsterIds => _shown.MonsterIds;
    global::Carbon.App.Abstractions.World.Ports.IHeroGrowth global::Carbon.App.Abstractions.World.Ports.IWorldCombatView.Growth => _shown.Growth;
    global::Carbon.App.Abstractions.World.Ports.IHeroPose global::Carbon.App.Abstractions.World.Ports.IWorldCombatView.Pose => _shown.Pose;
    global::Carbon.App.Abstractions.World.Ports.IDeathSession global::Carbon.App.Abstractions.World.Ports.IWorldCombatView.Death => _shown.Death;
    global::System.String? global::Carbon.App.Abstractions.World.Ports.IWorldCombatView.ResolveMonsterNameKey(global::System.UInt16 archetypeId) => _shown.ResolveMonsterNameKey(archetypeId);
    global::System.Single global::Carbon.App.Abstractions.World.Ports.IWorldConstructionView.BuildReachTiles => _shown.BuildReachTiles;
    global::Carbon.Maps.Building.Structures.StructureCatalog? global::Carbon.App.Abstractions.World.Ports.IWorldConstructionView.StructureDefinitions => _shown.StructureDefinitions;
    void global::Carbon.App.Abstractions.World.Ports.IWorldConstructionView.CopyConstructionMarkers(global::System.Collections.Generic.List<global::Carbon.App.Abstractions.World.Construction.ConstructionMarker> destination) => _shown.CopyConstructionMarkers(destination);
    global::Carbon.Maps.Building.Placement.BuildOutcomeCode global::Carbon.App.Abstractions.World.Ports.IWorldConstructionView.PreviewPlacement(global::System.Int32 tileX, global::System.Int32 tileY, global::Carbon.Contracts.Maps.Building.StructureKind type, global::Carbon.Contracts.Maps.Building.StructureRotation rotation, out global::System.Int32 width, out global::System.Int32 height) => _shown.PreviewPlacement(tileX, tileY, type, rotation, out width, out height);
    global::System.Int32 global::Carbon.App.Abstractions.World.Ports.IWorldDyingMonsterView.CopyDyingMonstersTo(global::System.Span<global::Carbon.App.Abstractions.World.Views.DyingMonsterView> destination) => _shown.CopyDyingMonstersTo(destination);
    global::System.Int64 global::Carbon.App.Abstractions.World.Ports.IWorldEconomyView.LocalPlayerGold => _shown.LocalPlayerGold;
    global::System.Int64 global::Carbon.App.Abstractions.World.Ports.IWorldEconomyView.LocalPlayerDiamonds => _shown.LocalPlayerDiamonds;
    global::Carbon.App.Abstractions.World.Economy.IForgeSession global::Carbon.App.Abstractions.World.Ports.IWorldEconomyView.Forge => _shown.Forge;
    global::Carbon.App.Abstractions.World.Economy.ILuckyWheelSession global::Carbon.App.Abstractions.World.Ports.IWorldEconomyView.LuckyWheel => _shown.LuckyWheel;
    global::Carbon.App.Abstractions.World.Activities.Runs.IRiftSession global::Carbon.App.Abstractions.World.Ports.IWorldEconomyView.Rift => _shown.Rift;
    global::Carbon.App.Abstractions.World.Activities.Runs.ITowerSession global::Carbon.App.Abstractions.World.Ports.IWorldEconomyView.Tower => _shown.Tower;
    global::Carbon.App.Abstractions.World.Exploration.ITravelSession global::Carbon.App.Abstractions.World.Ports.IWorldEconomyView.Travel => _shown.Travel;
    global::System.Boolean global::Carbon.App.Abstractions.World.Ports.IWorldEconomyView.IsNearForgeStation(global::System.Single maxDistance) => _shown.IsNearForgeStation(maxDistance);
    global::System.Int32 global::Carbon.App.Abstractions.World.Ports.IWorldEconomyView.GetRepairStationTier(global::Carbon.Contracts.Items.Forge.RepairVenue venue) => _shown.GetRepairStationTier(venue);
    global::Carbon.App.Abstractions.Catalogs.SyncedItemCatalog global::Carbon.App.Abstractions.World.Ports.IWorldInventoryView.Items => _shown.Items;
    global::Carbon.App.Abstractions.Catalogs.SyncedFoodCatalog global::Carbon.App.Abstractions.World.Ports.IWorldInventoryView.Foods => _shown.Foods;
    global::System.Byte global::Carbon.App.Abstractions.World.Ports.IWorldInventoryView.SelectedHotbarSlot => _shown.SelectedHotbarSlot;
    global::System.Int32 global::Carbon.App.Abstractions.World.Ports.IWorldInventoryView.StorageRevision => _shown.StorageRevision;
    global::System.Boolean global::Carbon.App.Abstractions.World.Ports.IWorldInventoryView.IsInventoryLoaded => _shown.IsInventoryLoaded;
    global::System.Int32 global::Carbon.App.Abstractions.World.Ports.IWorldInventoryView.CountInStorage(global::System.UInt32 itemId) => _shown.CountInStorage(itemId);
    void global::Carbon.App.Abstractions.World.Ports.IWorldInventoryView.CopyInventorySlots(global::System.Span<global::Carbon.Items.Containers.ItemSlot> destination) => _shown.CopyInventorySlots(destination);
    global::Carbon.Items.Containers.ItemSlot global::Carbon.App.Abstractions.World.Ports.IWorldInventoryView.GetInventorySlot(global::System.Int32 slotIndex) => _shown.GetInventorySlot(slotIndex);
    global::Carbon.Configuration.Modding.Assets.ModAssetSyncProgress global::Carbon.App.Abstractions.World.Ports.IWorldReadModel.ModAssetSyncProgress => _shown.ModAssetSyncProgress;
    global::Carbon.App.Abstractions.World.Activities.ISeasonSession global::Carbon.App.Abstractions.World.Ports.IWorldReadModel.Season => _shown.Season;
    global::Carbon.App.Abstractions.World.Activities.Runs.IQuestSession global::Carbon.App.Abstractions.World.Ports.IWorldReadModel.Quests => _shown.Quests;
    global::Carbon.App.Abstractions.World.Ports.ICombatEventFeed global::Carbon.App.Abstractions.World.Ports.IWorldReadModel.Events => _shown.Events;
    global::Carbon.App.Abstractions.World.Activities.IPetSession global::Carbon.App.Abstractions.World.Ports.IWorldReadModel.Pets => _shown.Pets;
    global::Carbon.App.Abstractions.World.Activities.ICodexSession global::Carbon.App.Abstractions.World.Ports.IWorldReadModel.Codex => _shown.Codex;
    global::Carbon.App.Abstractions.World.Activities.Runs.IBountySession global::Carbon.App.Abstractions.World.Ports.IWorldReadModel.Bounties => _shown.Bounties;
    global::Carbon.App.Abstractions.World.Activities.IAchievementSession global::Carbon.App.Abstractions.World.Ports.IWorldReadModel.Achievements => _shown.Achievements;
    global::System.String global::Carbon.App.Abstractions.World.Ports.IGuildTagLookup.GetGuildTag(global::System.String playerName) => _shown.GetGuildTag(playerName);
    global::Carbon.Maps.Streaming.ChunkWorld2D global::Carbon.App.Abstractions.World.Ports.IWorldTerrainView.ChunkWorld => _shown.ChunkWorld;
    global::Carbon.Simulation.World.WorldSimulation global::Carbon.App.Abstractions.World.Ports.IWorldTerrainView.Simulation => _shown.Simulation;
    global::System.Numerics.Vector2 global::Carbon.App.Abstractions.World.Ports.IWorldTerrainView.LocalPlayerInterpolatedPosition => _shown.LocalPlayerInterpolatedPosition;
    global::System.Single global::Carbon.App.Abstractions.World.Ports.IWorldTerrainView.LocalPlayerJumpHeight => _shown.LocalPlayerJumpHeight;
    global::System.Collections.Generic.IReadOnlyList<global::Carbon.App.Abstractions.World.Views.RemoteEntityView> global::Carbon.App.Abstractions.World.Ports.IWorldTerrainView.RemoteEntities => _shown.RemoteEntities;
    global::System.Boolean global::Carbon.App.Abstractions.World.Ports.IWorldTerrainView.IsReady => _shown.IsReady;
    global::System.UInt64 global::Carbon.App.Abstractions.World.Ports.IWorldTerrainView.WorldSeed => _shown.WorldSeed;
    global::System.String global::Carbon.App.Abstractions.World.Ports.IWorldTerrainView.WorldId => _shown.WorldId;
    global::System.Collections.Generic.IReadOnlyList<global::System.String> global::Carbon.App.Abstractions.World.Ports.IWorldTerrainView.KnownWorldIds => _shown.KnownWorldIds;
    global::Carbon.Contracts.Common.Worlds.WorldKind global::Carbon.App.Abstractions.World.Ports.IWorldTerrainView.WorldKind => _shown.WorldKind;
    global::Carbon.App.Abstractions.World.Views.WaterView global::Carbon.App.Abstractions.World.Ports.IWorldTerrainView.LocalWater => _shown.LocalWater;
    global::Carbon.App.Abstractions.World.Ports.ISkyView global::Carbon.App.Abstractions.World.Ports.IWorldTerrainView.Sky => _shown.Sky;
    global::Carbon.App.Abstractions.World.Ports.IChunkChanges global::Carbon.App.Abstractions.World.Ports.IWorldTerrainView.ChunkChanges => _shown.ChunkChanges;
    global::Carbon.App.Abstractions.World.Activities.IFishingSession global::Carbon.App.Abstractions.World.Ports.IWorldTerrainView.Fishing => _shown.Fishing;
    global::Carbon.App.Abstractions.World.Exploration.IFarmingSession global::Carbon.App.Abstractions.World.Ports.IWorldTerrainView.Farming => _shown.Farming;
    global::Carbon.App.Abstractions.World.Activities.ITreasureSession global::Carbon.App.Abstractions.World.Ports.IWorldTerrainView.Treasure => _shown.Treasure;
    global::Carbon.App.Abstractions.World.Combat.IDefenceSession global::Carbon.App.Abstractions.World.Ports.IWorldTerrainView.Defence => _shown.Defence;
    global::Carbon.App.Abstractions.World.Exploration.ILightningSession global::Carbon.App.Abstractions.World.Ports.IWorldTerrainView.Lightning => _shown.Lightning;

    global::Carbon.App.Abstractions.World.Exploration.IChargeSession global::Carbon.App.Abstractions.World.Ports.IWorldTerrainView.Charges => _shown.Charges;
    global::Carbon.App.Abstractions.World.Activities.Runs.IWorldBossSession global::Carbon.App.Abstractions.World.Ports.IWorldTerrainView.WorldBoss => _shown.WorldBoss;
    global::Carbon.Maps.Streaming.ChunkWorld2D? global::Carbon.App.Abstractions.World.Ports.IWorldTerrainView.TryGetChunkWorld() => _shown.TryGetChunkWorld();
    global::System.Byte global::Carbon.App.Abstractions.World.Ports.IWorldTerrainView.GetZoneTier(global::System.Int32 tileX, global::System.Int32 tileY) => _shown.GetZoneTier(tileX, tileY);
    global::System.Threading.Tasks.ValueTask global::System.IAsyncDisposable.DisposeAsync() => _rest.DisposeAsync();
}
