// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.App.Abstractions.Catalogs;
using Carbon.App.Abstractions.Configuration.Synced;
using Carbon.App.Abstractions.Connection;
using Carbon.App.Abstractions.Events;
using Carbon.App.Abstractions.Hud;
using Carbon.App.Abstractions.Session;
using Carbon.App.Abstractions.World.Combat;
using Carbon.App.Abstractions.World.Construction;
using Carbon.App.Abstractions.World.Ports;
using Carbon.App.Abstractions.World.Views;
using Carbon.Configuration.Catalog;
using Carbon.Contracts.Common.Characters;
using Carbon.Contracts.Common.Worlds;
using Carbon.Contracts.Entities.Growth;
using Carbon.Contracts.Entities.Presence;
using Carbon.Contracts.Entities.Skills;
using Carbon.Contracts.Entities.Vitals;
using Carbon.Contracts.Identity.Characters;
using Carbon.Contracts.Maps.Building;
using Carbon.Contracts.Maps.Environment;
using Carbon.Items.Containers;
using Carbon.Maps.Building;
using Carbon.Maps.Building.Placement;
using Carbon.Maps.Generators;
using Carbon.Maps.Streaming;
using Carbon.Simulation.ECS;
using Carbon.Simulation.World;

namespace Carbon.Desktop.Tests.Fakes;

/// <summary>
/// A read model that holds still: figures of each kind around a house and a campfire on a rainy night. It is a plain
/// class, so that reading it allocates nothing and a whole frame drawn from it can be counted.
/// </summary>
internal sealed class StillWorld : IWorldReadModel, Carbon.App.Abstractions.Session.ILinkPing, Carbon.App.Abstractions.World.Ports.ISkyView,
    Carbon.App.Abstractions.World.Ports.IHeroGrowth, Carbon.App.Abstractions.World.Ports.IHeroPose,
    Carbon.App.Abstractions.World.Ports.ICombatEventFeed, Carbon.App.Abstractions.World.Ports.IChunkChanges,
    Carbon.App.Abstractions.World.Ports.INeedsView, Carbon.App.Abstractions.World.Ports.ISkillWaitsView, Carbon.App.Abstractions.World.Activities.IFishingSession, global::Carbon.App.Abstractions.World.Activities.Runs.IRiftSession,
    Carbon.App.Abstractions.World.Ports.IDeathSession
{
    public global::Carbon.App.Abstractions.World.Ports.IHeroSleep Sleep => QuietFeatures.Instance;

    private const float Tile = 32f;

    private readonly ItemSlot[] _slots = new ItemSlot[PlayerInventoryLayout.TotalCapacity];
    private readonly List<RemoteEntityView> _entities = [];
    private CombatFeedbackEvent? _hit;

    private readonly int _heroTileX;
    private readonly int _heroTileY;

    public StillWorld(int heroTileX = 12, int heroTileY = 12)
    {
        _heroTileX = heroTileX;
        _heroTileY = heroTileY;
        this.Races = new SyncedRaceCatalog();
        this.Items = new SyncedItemCatalog();
        this.Foods = new SyncedFoodCatalog();
        this.Progression = new SyncedProgressionConfig();
        this.Skills = new SyncedSkillCatalog();
        this.Monsters = new SyncedMonsterCatalog();
        ConfigCatalog config = ShippedConfig.Catalog(
            "items", "recipes", "enhancement", "repair", "food", "progression", "monsters", "skills", "races");
        Require(this.Items.Apply(config), "items");
        Require(this.Foods.Apply(config), "food");
        Require(this.Progression.Apply(config), "progression");
        Require(this.Monsters.Apply(config), "monsters");
        Require(this.Skills.Apply(config), "skills");
        Require(this.Races.Apply(config), "races");

        this.ChunkWorld = new ChunkWorld2D(new ProceduralWorldGenerator(1337UL), Tile);
        this.LocalPlayerInterpolatedPosition = new Vector2(_heroTileX * Tile, _heroTileY * Tile);
        this.ChunkWorld.UpdateAroundPosition(this.LocalPlayerInterpolatedPosition, chunkRadius: 3, evictionRadius: 5);
        this.BuildHouse();
        this.Simulation = new WorldSimulation(tickRate: 30, Tile);
        this.Inventory = new InventoryContainer(PlayerInventoryLayout.TotalCapacity);
        this.FillBag();
        this.Populate();
    }

    public int SlotCount => _slots.Length;

    public bool IsConnected => true;
    public SessionLinkState LinkState => SessionLinkState.Online;

    public PingReading Ping { get; set; }

    public void MeasurePing()
    {
    }
    public string ActiveCharacterName => "Hero";
    public Guid ActiveCharacterId { get; } = new("11111111-2222-3333-4444-555555555555");
    // A look of a shipped race, as every character has one: resolving its rig is part of a frame.
    public RiftView RiftState { get; set; }

    public CharacterLook LocalPlayerLook => new(1, 0, [1, 1]);
    public SyncedRaceCatalog Races { get; }

    public ChunkWorld2D ChunkWorld { get; }
    public WorldSimulation Simulation { get; }
    public Vector2 LocalPlayerInterpolatedPosition { get; set; }
    public Vector2 Facing { get; set; } = Vector2.UnitX;
    public float LocalPlayerJumpHeight { get; set; }
    public IReadOnlyList<RemoteEntityView> RemoteEntities => _entities;
    public List<RemoteEntityView> Entities => _entities;
    public bool IsReady => true;
    public ulong WorldSeed => 1337UL;
    public string WorldId { get; set; } = "overworld";
    public WorldKind WorldKind { get; set; } = WorldKind.Overworld;
    public Carbon.App.Abstractions.World.Ports.ISkyView Sky => this;

    public Carbon.App.Abstractions.World.Ports.INeedsView Needs => this;

    public Carbon.App.Abstractions.World.Ports.ISkillWaitsView Waits => this;

    public Carbon.Contracts.Maps.Environment.MoonPhase? MoonPhase => null;

    public Carbon.Contracts.Maps.Environment.NightEventKind NightEvent => default;

    public Carbon.Contracts.Maps.Environment.NightEventPhase NightEventPhase => default;

    public double? ServerSeconds { get; set; }

    public float? TimeHour { get; set; } = 22f;
    public bool? IsNight => true;
    public WeatherKind? Weather { get; set; } = WeatherKind.Rain;
    public float? RainIntensity { get; set; } = 1f;
    public int? DayNumber => 3;

    public void DrainDirtyChunks(List<(int ChunkX, int ChunkY)> destination) => destination.Clear();

    public SyncedProgressionConfig Progression { get; }
    public SyncedSkillCatalog Skills { get; }
    public SyncedMonsterCatalog Monsters { get; }
    public Entity LocalPlayer { get; set; }
    public float LocalPlayerHealth => 60f;
    public float LocalPlayerMaxHealth => 100f;
    public ulong LocalPlayerPower => 12_000UL;
    public ulong LocalPlayerPotential => 34_000UL;
    public float LocalPlayerMana => 40f;
    public float LocalPlayerMaxMana => 80f;
    public float LocalPlayerStamina => 70f;
    public float LocalPlayerMaxStamina => 100f;
    public bool LocalPlayerStaminaExhausted => false;
    public float LocalPlayerStaminaFlash => 0f;
    public float Food => 50f;
    public float MaxFood => 100f;
    public byte HungerState => 0;
    public bool FoodPoisoned => false;
    public float EatProgress { get; set; }
    public float Rest => 50f;
    public float MaxRest => 100f;
    public byte RestState => 0;
    public RestMode RestMode { get; set; }
    public FishingView LocalFishing { get; set; }

    FishingView Carbon.App.Abstractions.World.Activities.IFishingSession.View => this.LocalFishing;

    Carbon.App.Abstractions.World.Activities.FishFightView Carbon.App.Abstractions.World.Activities.IFishingSession.Fight => this.LocalFight;

    void Carbon.App.Abstractions.World.Activities.IFishingSession.Advance(float seconds, bool held)
    {
    }

    public Carbon.App.Abstractions.World.Activities.FishFightView LocalFight { get; set; }

    public Carbon.App.Abstractions.World.Activities.IFishingSession Fishing => this;

    public Carbon.App.Abstractions.World.Exploration.IFarmingSession Farming => QuietFeatures.Instance;

    public Carbon.App.Abstractions.World.Activities.ITreasureSession Treasure => QuietFeatures.Instance;

    public Carbon.App.Abstractions.World.Combat.IDefenceSession Defence => QuietFeatures.Instance;

    public Carbon.App.Abstractions.World.Exploration.ILightningSession Lightning => QuietFeatures.Instance;

    public Carbon.App.Abstractions.World.Exploration.IChargeSession Charges => QuietFeatures.Instance;

    public Carbon.App.Abstractions.World.Activities.Runs.IWorldBossSession WorldBoss => QuietFeatures.Instance;

    public Carbon.App.Abstractions.World.Activities.ISeasonSession Season => QuietFeatures.Instance;

    public Carbon.App.Abstractions.World.Activities.Runs.IQuestSession Quests => QuietFeatures.Instance;

    public Carbon.App.Abstractions.World.Activities.IPetSession Pets { get; set; } = QuietFeatures.Instance;

    public Carbon.App.Abstractions.World.Activities.ICodexSession Codex => QuietFeatures.Instance;

    public Carbon.App.Abstractions.World.Activities.Runs.IBountySession Bounties => QuietFeatures.Instance;

    public Carbon.App.Abstractions.World.Activities.IAchievementSession Achievements => QuietFeatures.Instance;

    public Carbon.App.Abstractions.World.Ports.IDeathSession Death => this;
    public bool IsLocalPlayerFlying { get; set; }
    public float Cooldown(ushort skillId) => 0f;

    public float LockRemaining => 0f;

    public float LockDuration => 0f;
    public HeroArchetypeClass HeroClass => default;
    public CharacterTraits LocalCharacterTraits => default;
    public CharacterSkillMask UnlockedSkillMask => default;
    public uint GetAttributePoints(PrimaryAttributeId attribute) => 5U;
    public byte GetSkillRank(ushort skillId) => 1;
    public Vector2 AimDirection => Vector2.UnitX;
    public float SwingTimer { get; set; } = 0.15f;
    public float HitFlashTimer => 0f;
    public ActionState Action => default;
    public ulong LockedTargetNetworkId => 4UL;

    public global::Carbon.App.Abstractions.World.Ports.IHeroGrowth Growth => this;

    public global::Carbon.App.Abstractions.World.Ports.IHeroPose Pose => this;

    public global::Carbon.App.Abstractions.World.Ports.ICombatEventFeed Events => this;

    public global::Carbon.App.Abstractions.World.Ports.IChunkChanges ChunkChanges => this;

    public ushort RaceId => 1;

    public ushort TrainingSkillId => 0;

    public byte TrainingTargetRank => 0;

    public long TrainingFinishUtcMs => 0L;

    public void CopyEquippedSkillSlots(Span<ushort> destination)
    {
        destination.Clear();
        destination[0] = this.EquippedSkill;
    }

    /// <summary>Gets or sets the skill on the first slot of the bar; 0 for none.</summary>
    public ushort EquippedSkill { get; set; }

    public bool TryAllocateCharacterPoint(global::Carbon.Contracts.Entities.Growth.PointAllocationKind kind, ushort targetId, ushort amount = 1) => false;

    public bool TryRespecAttributes() => false;

    public bool TryStartSkillTraining(ulong npcNetworkId, ushort skillId) => false;

    public bool TrySkipSkillTraining(ulong npcNetworkId) => false;

    public bool TryCancelSkillTraining(ulong npcNetworkId) => false;

    public bool TryEquipSkillSlot(byte slotIndex, ushort skillId) => false;

    public bool TryToggleRest() => false;

    /// <summary>Puts an item into the selected hotbar slot, or empties it with 0.</summary>
    public void Hold(uint itemId) => _slots[this.SelectedHotbarSlot] = itemId == 0U ? ItemSlot.Empty : new ItemSlot(itemId, 1);

    /// <summary>
    /// Gives the hero a body that stands still: no swing, no meal, on the given point, so the local presenter draws them.
    /// </summary>
    public void StandHero(Vector2 position)
    {
        this.LocalPlayerInterpolatedPosition = position;
        this.SwingTimer = 0f;
        this.EatProgress = -1f;
        this.LocalPlayer = this.Simulation.SpawnEntity(position, 7f);
    }

    /// <summary>Puts one hit on the monster in front of the hero into the next drain.</summary>
    public void Strike() => _hit = new CombatFeedbackEvent(
        this.LocalPlayerInterpolatedPosition + new Vector2(2 * Tile, 0f), Amount: 25f, IsCritical: true, IsHeal: false);

    /// <summary>Tells of one blow at the next drain.</summary>
    public void Combat(CombatFeedbackEvent blow) => _hit = blow;

    public void DrainCombatEvents(List<CombatFeedbackEvent> destination)
    {
        destination.Clear();
        if (_hit is { } hit)
        {
            destination.Add(hit);
            _hit = null;
        }
    }

    public void DrainPropImpactEvents(List<PropImpactEvent> destination) => destination.Clear();

    public SyncedItemCatalog Items { get; }
    public SyncedFoodCatalog Foods { get; }
    public byte SelectedHotbarSlot => 0;
    public InventoryContainer Inventory { get; }

    public void CopyInventorySlots(Span<ItemSlot> destination) =>
        _slots.AsSpan(0, Math.Min(_slots.Length, destination.Length)).CopyTo(destination);

    public long LocalPlayerGold => 1_234L;
    public long LocalPlayerDiamonds => 5L;
    public int GetRepairStationTier(global::Carbon.Contracts.Items.Forge.RepairVenue venue) => 0;
    public global::Carbon.App.Abstractions.World.Economy.IForgeSession Forge => QuietFeatures.Instance;

    public global::Carbon.App.Abstractions.World.Economy.ILuckyWheelSession LuckyWheel => QuietFeatures.Instance;

    public global::Carbon.App.Abstractions.World.Activities.Runs.IRiftSession Rift => this;

    DeathView? Carbon.App.Abstractions.World.Ports.IDeathSession.View => null;

    bool Carbon.App.Abstractions.World.Ports.IDeathSession.IsDown => this.RiftState.IsSelfDown;

    bool Carbon.App.Abstractions.World.Ports.IDeathSession.IsRespawnPending => false;

    bool Carbon.App.Abstractions.World.Ports.IDeathSession.TryRequestRespawn(Carbon.Contracts.Entities.Death.RespawnMode mode) => false;

    bool Carbon.App.Abstractions.World.Ports.IDeathSession.IsLookingOn => false;

    bool Carbon.App.Abstractions.World.Ports.IDeathSession.LookOn() => false;

    int Carbon.App.Abstractions.World.Ports.IDeathSession.EndedOnDay => 0;

    RiftView global::Carbon.App.Abstractions.World.Activities.Runs.IRiftSession.View => this.RiftState;

    bool global::Carbon.App.Abstractions.World.Activities.Runs.IRiftSession.TryView(ulong npcNetworkId) => false;

    bool global::Carbon.App.Abstractions.World.Activities.Runs.IRiftSession.TryOpen(ulong npcNetworkId, byte tier) => false;

    bool global::Carbon.App.Abstractions.World.Activities.Runs.IRiftSession.TryAnswer(bool accept) => false;

    bool global::Carbon.App.Abstractions.World.Activities.Runs.IRiftSession.TryLeave() => false;

    public global::Carbon.App.Abstractions.World.Activities.Runs.ITowerSession Tower => QuietFeatures.Instance;

    public global::Carbon.App.Abstractions.World.Exploration.ITravelSession Travel => QuietFeatures.Instance;

    public global::Carbon.Progression.Actors.NpcCapabilities GetNpcCapabilities(ushort archetypeId) => default;

    public string GetGuildTag(string playerName) => string.Empty;

    public global::Carbon.Configuration.Modding.Assets.ModAssetSyncProgress ModAssetSyncProgress => global::Carbon.Configuration.Modding.Assets.ModAssetSyncProgress.Idle;

    public bool IsNearForgeStation(float maxDistance = InteractionReach.TalkPx) => false;
    public void DrainHudNotifications(List<HudNotice> destination) => destination.Clear();

    public float BuildReachTiles => 6f;
    public void CopyConstructionMarkers(List<ConstructionMarker> destination) => destination.Clear();

    public BuildOutcomeCode PreviewPlacement(
        int tileX, int tileY, StructureKind type, StructureRotation rotation, out int width, out int height)
    {
        width = 1;
        height = 1;
        return BuildOutcomeCode.Ok;
    }

    private static void Require(bool applied, string document)
    {
        if (!applied)
        {
            throw new InvalidOperationException($"The shipped {document} document was refused.");
        }
    }

    // A walled room with a door, a floor and lights beside the hero.
    private void BuildHouse()
    {
        for (int y = 0; y < 5; y++)
        {
            for (int x = 0; x < 6; x++)
            {
                bool wall = x is 0 or 5 || y is 0 or 4;
                StructureKind kind = !wall ? StructureKind.WoodFloor : (x == 3 && y == 4 ? StructureKind.WoodDoor : StructureKind.WoodWall);
                this.ChunkWorld.Buildings.ForcePlaceStructure(_heroTileX - 8 + x, _heroTileY - 3 + y, kind);
            }
        }

        this.ChunkWorld.Buildings.ForcePlaceStructure(_heroTileX - 1, _heroTileY + 2, StructureKind.Campfire);
        this.ChunkWorld.Buildings.ForcePlaceStructure(_heroTileX + 1, _heroTileY + 2, StructureKind.StandingTorch);
    }

    // A bag with a tool, a stack and a perishable, whose tooltip and spoil bar have their own drawing.
    private void FillBag()
    {
        _slots[0] = new ItemSlot(1U, 1, InstanceId: 1UL, Durability: 50f, UpgradeLevel: 3);
        _slots[1] = new ItemSlot(2U, 20);
        int next = 2;
        foreach (uint id in (ReadOnlySpan<uint>)[3U, 4U, 5U, 6U, 7U, 8U])
        {
            _slots[next++] = new ItemSlot(id, 2, InstanceId: (ulong)next, FreshnessSeconds: 90f);
        }
    }

    private void Populate()
    {
        Vector2 hero = this.LocalPlayerInterpolatedPosition;
        this.Add(1UL, EntityKind.Player, "Ally", hero + new Vector2(-2 * Tile, Tile), 0, weapon: 1);
        this.Add(2UL, EntityKind.Npc, "Keeper", hero + new Vector2(0f, -3 * Tile), 1);
        this.Add(3UL, EntityKind.Monster, "Slime", hero + new Vector2(3 * Tile, -Tile), 1);
        this.Add(4UL, EntityKind.Monster, "Golem", hero + new Vector2(2 * Tile, 0f), 3, flash: 0.1f);
        this.Add(5UL, EntityKind.Projectile, "", hero + new Vector2(Tile, -Tile), 0);
        this.Add(6UL, EntityKind.LootDrop, "Loot", hero + new Vector2(Tile, 2 * Tile), 2, loot: 3);
        this.Add(7UL, EntityKind.Pet, "Pet", hero + new Vector2(-Tile, -Tile), 1);
    }

    public void Add(
        ulong id, EntityKind kind, string name, Vector2 position, ushort archetype, ushort weapon = 0, float flash = 0f, int loot = 0) =>
        _entities.Add(new RemoteEntityView(
            id, kind, name, position, Vector2.Zero, 12f, 40f, 80f, archetype, Vector2.UnitX,
            HitFlashRemaining: flash, EquippedWeaponId: weapon, LootCount: loot,
            Look: kind == EntityKind.Player ? this.LocalPlayerLook : default));
}
