// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Text.RegularExpressions;
using Carbon.Abstractions.Persistence;
using Carbon.Application.World;
using Carbon.Application.World.Players;
using Carbon.Contracts.Common;
using Carbon.Contracts.Common.Characters;
using Carbon.Creatures;
using Carbon.Economy;
using Carbon.Economy.Loot;
using Carbon.Items.Catalog;
using Carbon.Items.Components;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Items.Serialization;
using Carbon.Maps.Biomes;
using Carbon.Maps.Data;
using Carbon.Maps.Props;
using Carbon.Maps.Props.Growth;
using Carbon.Progression.Achievements;
using Carbon.Simulation.ECS;
using Carbon.Simulation.Networking;
using Carbon.Testing;
using FluentAssertions;

namespace Carbon.Host.Tests;

/// <summary>
/// One hero on bare level ground, and a text of what happens to the ground, the bag and the client after each step. The
/// props of a step are laid by the script, so that every kind is met whatever the seed generates.
/// </summary>
internal sealed partial class GatheringRun
{
    public const ulong Conn = 41UL;
    public const float Tile = 32f;

    // Messages that move bodies and meters are left out.
    private static readonly string[] s_kept =
    [
        "SendEntityEnteredViewEvent", "SendEntityLeftViewEvent", "SendPropChanged", "SendInventorySlotChangedEvent", "SendWalletChangedEvent",
        "SendStructureChanged", "SendSystemNoticeEvent", "SendCodexProgress", "SendQuestChangedEvent", "SendActionRefused", "SendPlayerActedEvent",
    ];

    private static readonly GameEconomy s_economy = GameEconomy.LoadFromDirectory(GameEconomy.FindConfigDirectory(AppContext.BaseDirectory)!);

    private readonly StringBuilder _text = new();
    private readonly TranscriptSink _sink = new();
    private readonly AchievementProbe _achievements = new();
    private Dictionary<ulong, string> _ground = [];
    private string _hero = string.Empty;
    private int _read;
    private int _placed;

    public GatheringRun(bool creative = false)
    {
        CreatureContent creatures = TestCreatures.WithoutWanderers();
        this.World = TestWorld.Create(_sink, d => d with
        {
            Economy = s_economy,
            Creatures = creatures,
            Entropy = TestGameplayEntropy.Create(273UL),
            Time = new ManualClock(DateTimeOffset.FromUnixTimeSeconds(1_800_000_000L)),
            PropRegrowth = RegrowthWorldFixture.Rules(matureSaplingChance: 0.5f, stumpSaplingChance: 0.5f),
        });
        this.World.Shared.Achievements.Set(_achievements.Ledger);

        InventoryContainer bag = new(PlayerInventoryLayout.TotalCapacity);
        Vector2 spawn = this.World.DefaultSpawnWorldPosition;
        CharacterRecord hero = new(
            new Guid("00000000-0000-0000-0000-000000000273"), new Guid("00000000-0000-0000-0000-000000000274"), "Gatherer",
            Power: 1_000UL, Look: default, PositionX: spawn.X, PositionY: spawn.Y, CurrentHealth: 100f, MaxHealth: 100f,
            SelectedHotbarSlot: 0, InventoryBlob: InventoryBinaryCodec.Serialize(bag), UpdatedAtUtc: DateTimeOffset.UnixEpoch,
            Flags: CharacterTraits.StarterLoadoutGranted | (creative ? CharacterTraits.CreativeMode : 0));
        this.World.TryEnterWorld(Conn, hero).Status.Should().Be(OpStatus.Ok);
        this.Hero = this.World.Players.TryGetByConnection(Conn, out PlayerState? state) ? state : throw new InvalidOperationException();

        Vector2 at = this.Position;
        this.BaseX = (int)MathF.Floor(at.X / Tile);
        this.BaseY = (int)MathF.Floor(at.Y / Tile);
        this.Level(this.BaseX - 6, this.BaseY - 6, this.BaseX + 60, this.BaseY + 40);
        this.Step(2);
        _read = _sink.Text.Length;
    }

    public AuthoritativeWorld World { get; }

    public PlayerState Hero { get; }

    public int BaseX { get; }

    public int BaseY { get; }

    public string Text => _text.ToString();

    public Vector2 Position => this.World.Simulation.Entities.GetTransform(this.Hero.Entity).Position;

    /// <summary>Gets the harvests the hero's achievement counter stands at.</summary>
    public uint Harvested =>
        _achievements.CountAsync(this.Hero.SourceCharacter.Id, AchievementCounter.Harvested).GetAwaiter().GetResult();

    public static Vector2 Centre(int x, int y) => new((x + 0.5f) * Tile, (y + 0.5f) * Tile);

    public static uint Id(string code) => s_economy.ItemRules.ItemCatalog.ResolveId(code);

    public static ItemSlot Stack(string code, int quantity = 1)
    {
        uint id = Id(code);
        float durability = s_economy.ItemRules.Items.TryGet(id, out ItemArchetype? def) ? def.MaxDurability : 0f;
        return new ItemSlot(id, (ushort)quantity, Durability: durability);
    }

    /// <summary>Ground of one tile after another, so that the drops of one step lie apart from the next one's.</summary>
    public (int X, int Y) NextSpot()
    {
        int n = _placed++;
        return (this.BaseX + 1 + (n % 9 * 6), this.BaseY - 4 + (n / 9 * 5));
    }

    public void Level(int fromX, int fromY, int toX, int toY)
    {
        MapTile plain = new(BiomeKind.LushPlains, 0.5f, 0.5f, 0.5f, IsSolid: false, Variant: 0);
        for (int x = fromX; x <= toX; x++)
        {
            for (int y = fromY; y <= toY; y++)
            {
                _ = this.World.Chunks.Chunks.GetOrCreate(Chunk2D.ToChunkCoord(x), Chunk2D.ToChunkCoord(y)).Props.RemoveAll(static _ => true);
                this.World.Chunks.LayTile(x, y, plain);
            }
        }
    }

    public void Lay(MapPropKind kind, int x, int y, TreeGrowthStage stage = TreeGrowthStage.Mature)
    {
        Vector2 at = Centre(x, y);
        this.World.Chunks.Chunks.GetOrCreate(Chunk2D.ToChunkCoord(x), Chunk2D.ToChunkCoord(y)).Props.Add(
            MapProp.Create(kind, Chunk2D.ToLocalCoord(x), Chunk2D.ToLocalCoord(y), at.X, at.Y, 10f, isSolid: false, 0u, 0u));
        if (stage != TreeGrowthStage.Mature)
        {
            PropRegrowthRules rules = RegrowthWorldFixture.Rules();
            this.World.Chunks.PropEdits.Trees.TrySetTreeStageAt(x, y, stage, rules.Trees.StateOf(kind, stage), 0UL, out _).Should().BeTrue();
        }
    }

    /// <summary>Stands the hero a tile's width west of the spot.</summary>
    public void Approach(int x, int y) => this.Move(Centre(x, y) - new Vector2(Tile, 0f));

    public void Move(Vector2 to)
    {
        this.World.Simulation.Entities.SetTransform(this.Hero.Entity, new Carbon.Simulation.ECS.Components.Transform2D(to));
        this.World.Simulation.MarkDirty(this.Hero.Entity, EntityDirtyMask.Transform);
    }

    /// <summary>Puts the thing in the first slot and nothing else into the bag.</summary>
    public void Hold(string? code)
    {
        for (int i = 0; i < this.Hero.Inventory.Capacity; i++)
        {
            this.Hero.Inventory.SetSlot(i, ItemSlot.Empty);
        }

        if (code is not null)
        {
            this.Hero.Inventory.SetSlot(0, Stack(code));
        }
    }

    public bool IsGone(int x, int y) => this.World.Chunks.Props.TryGetPropAt(x, y, out MapProp prop) && prop.Destructibility.IsDestroyed;

    /// <summary>Swings on the tick until the prop on the tile is gone or nothing changes it.</summary>
    public void Swing(int x, int y, Vector2? aim = null, int swings = 40)
    {
        float last = float.NaN;
        for (int i = 0; i < swings && !this.IsGone(x, y); i++)
        {
            this.Line($"swing {this.World.EnqueueAttackInput(Conn, 0UL, aim ?? Centre(x, y), 0)}");
            this.Step(1);
            this.Note($"swung {i}");
            float now = this.World.Chunks.Props.TryGetPropAt(x, y, out MapProp prop) ? prop.Destructibility.CurrentDurability : 0f;
            if (now == last)
            {
                break;
            }

            last = now;
            this.Step(45);
        }

        this.Step(30);
        this.Note("after the swings");
    }

    /// <summary>Presses the harvest key until the prop on the tile is gone or refuses.</summary>
    public void Harvest(int x, int y, int strikes = 40)
    {
        for (int i = 0; i < strikes && !this.IsGone(x, y); i++)
        {
            OpStatus status = this.World.TryHarvestProp(Conn, x, y).Status;
            this.Step(1);
            this.Note($"harvest {i} {status}");
            if (status != OpStatus.Ok)
            {
                break;
            }

            this.Step(45);
        }

        this.Step(30);
        this.Note("after the harvest");
    }

    public void Step(int ticks)
    {
        for (int i = 0; i < ticks; i++)
        {
            this.World.StepFixedTick();
        }
    }

    public void Line(string text) => _ = _text.Append(text).Append('\n');

    /// <summary>Writes the step: the messages sent since the last one, the ground, the bag and what the hero has earned.</summary>
    public void Note(string step)
    {
        this.Line($"== {step} (tick {this.World.CurrentTick})");
        string sent = _sink.Text;
        foreach (string line in sent[_read..].Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            if (Array.Exists(s_kept, k => line.StartsWith(k + " ", StringComparison.Ordinal)))
            {
                this.Line(EmptyFields().Replace(Blocks().Replace(line, string.Empty), string.Empty));
            }
        }

        _read = sent.Length;
        // Of the ground only what changed since the last step is written.
        Dictionary<ulong, string> ground = WorldProbe.GroundStackIds(this.World).ToDictionary(id => id, this.Describe);
        foreach (ulong id in _ground.Keys.Where(id => !ground.ContainsKey(id)).Order())
        {
            this.Line($"gone {id}");
        }

        foreach ((ulong id, string line) in ground.OrderBy(g => g.Key))
        {
            if (!_ground.TryGetValue(id, out string? before) || before != line)
            {
                this.Line(line);
            }
        }

        _ground = ground;

        List<string> slots = [];
        for (int i = 0; i < this.Hero.Inventory.Capacity; i++)
        {
            ItemSlot slot = this.Hero.Inventory.GetSlot(i);
            if (!slot.IsEmpty)
            {
                slots.Add(string.Create(CultureInfo.InvariantCulture, $"{i}:{slot.ItemId}x{slot.Quantity}:{slot.Durability:R}"));
            }
        }

        uint harvested = this.Harvested;
        string hero =
            $"hero power={this.Hero.Power} potential={this.Hero.Potential} gold={this.Hero.Wallet.Gold} harvested={harvested} bag={string.Join(' ', slots)}";
        if (hero != _hero)
        {
            this.Line(hero);
            _hero = hero;
        }
    }

    // What a packet says of looks, and every field that says nothing.
    [GeneratedRegex(@"(Look|ArmorFx)=\w+\{[^{}]*\};")]
    private static partial Regex Blocks();

    [GeneratedRegex(@"(?<=[{;])(\w+=(0|None|False)|MonsterRank=Normal);")]
    private static partial Regex EmptyFields();

    private string Describe(ulong id)
    {
        this.World.LyingLoot.TryGet(id, out GroundDrop e).Should().BeTrue();
        this.World.Simulation.TryGetEntityByNetworkId(id, out Entity entity).Should().BeTrue();
        Vector2 at = this.World.Simulation.Entities.GetTransform(entity).Position;
        ulong despawn = this.World.Simulation.Entities.GetComponent<LootDropComponent>(entity).DespawnAtTick;
        return string.Create(
            CultureInfo.InvariantCulture,
            $"ground {id} {e.Item.ItemId}x{e.Item.Quantity} at {at.X},{at.Y} spawn={e.SpawnTick} owner={e.OwnerCharacterId} net={e.OwnerNetworkId} until={e.ProtectedUntilTick} life={e.LifetimeTicks} {e.Currency}:{e.CurrencyAmount}:{e.CreditReason} by={e.DroppedBy} rearmed={e.DropperRearmed} kill={e.IsKillLoot} prop={e.IsFromProp} despawn={despawn}");
    }
}
