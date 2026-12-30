// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using Carbon.Abstractions.Persistence;
using Carbon.Application.World;
using Carbon.Contracts.Common;
using Carbon.Contracts.Maps.Building;
using Carbon.Economy;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Serialization;
using Carbon.Maps.Biomes;
using Carbon.Maps.Building.Construction;
using Carbon.Maps.Building.Placement;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>Twenty builders at work at once: frames going up, walls being repaired and walls being taken down.</summary>
public sealed class BuilderTickAllocationTests
{
    private const int Builders = 20;
    private const int Ticks = 120;

    // What the tick allocated with these builders when the budget was set, before the engine was split (prompt 302).
    private const long BytesPerTickBudget = 504L;

    [Fact]
    public void TickWithBuildersAtWork_StaysWithinItsBudget()
    {
        BuilderCrowd crowd = BuilderCrowd.AtWork(Builders);
        for (int i = 0; i < Ticks; i++)
        {
            crowd.World.StepFixedTick();
        }

        float framesBefore = crowd.FrameWork();
        float healthBefore = crowd.RepairedHealth();

        AllocationResult window = AllocationProbe.Measure(Ticks, warmupIterations: 0, i => crowd.World.StepFixedTick());

        crowd.FrameWork().Should().BeGreaterThan(framesBefore, "the frames are being built while the tick is measured");
        crowd.RepairedHealth().Should().BeGreaterThan(healthBefore, "the walls are being repaired while the tick is measured");
        window.BytesPerIteration.Should().BeLessThanOrEqualTo(BytesPerTickBudget, window.ToString());
    }
}

/// <summary>
/// Builders four tiles apart on laid plain, each at one job that does not end: by turns a frame, a damaged wall under
/// repair and a wall being taken down.
/// </summary>
internal sealed class BuilderCrowd
{
    private const float TileSize = 32f;
    private const int PerRow = 5;
    private const int Spacing = 4;
    private readonly List<(int X, int Y)> _frames = [];
    private readonly List<(int X, int Y)> _repaired = [];

    private BuilderCrowd(AuthoritativeWorld world) => this.World = world;

    public AuthoritativeWorld World { get; }

    public static BuilderCrowd AtWork(int builders)
    {
        string config = GameEconomy.FindConfigDirectory(AppContext.BaseDirectory)!;
        StructureCatalog catalog = StructureCatalog.Parse(File.ReadAllText(Path.Combine(config, "structures.json"))
            .Replace("\"work\": 120,", "\"work\": 500000,", StringComparison.Ordinal)
            .Replace("\"hitPoints\": 150,", "\"hitPoints\": 100000,", StringComparison.Ordinal));
        AuthoritativeWorld world = TestWorld.Create(new TestSinks(), d => d with
        {
            TileSize = TileSize,
            StructureCatalog = catalog,
            Creatures = TestCreatures.WithoutWanderers(),
            Entropy = TestGameplayEntropy.Create(302UL),
            Time = new ManualClock(TickAllocationHarness.DefaultClockStart),
        });
        BuilderCrowd crowd = new(world);
        (int originX, int originY) = world.Chunks.SpawnTile;
        for (int i = 0; i < builders; i++)
        {
            crowd.Enter(i, originX + (i % PerRow * Spacing), originY + (i / PerRow * Spacing));
        }

        return crowd;
    }

    /// <summary>Gets the work put into all the frames.</summary>
    public float FrameWork()
    {
        float work = 0f;
        foreach ((int x, int y) in _frames)
        {
            this.World.Chunks.SiteBook.TryGetSiteAt(x, y, out _, out _, out ConstructionSite site).Should().BeTrue();
            work += site.WorkDone;
        }

        return work;
    }

    /// <summary>Gets the durability of all the walls under repair.</summary>
    public float RepairedHealth()
    {
        float health = 0f;
        foreach ((int x, int y) in _repaired)
        {
            this.World.Chunks.Buildings.TryGetStructure(x, y, out StructureTile wall).Should().BeTrue();
            health += wall.CurrentDurability;
        }

        return health;
    }

    private void Enter(int index, int left, int top)
    {
        for (int y = top - 1; y <= top + 1; y++)
        {
            for (int x = left - 1; x <= left + 1; x++)
            {
                this.World.Chunks.LayTile(x, y, new MapTile(BiomeKind.LushPlains, 0.5f, 0.5f, 0.5f, false, 0));
            }
        }

        InventoryContainer bag = new(PlayerInventoryLayout.TotalCapacity);
        bag.SetSlot(0, new ItemSlot(StarterGameCatalog.WoodHammer, 1, 0UL, 100_000f));
        bag.SetSlot(1, new ItemSlot(StarterGameCatalog.WoodLog, 30));
        CharacterRecord record = new(
            Guid.NewGuid(), Guid.NewGuid(), $"Builder{index}", 1, default, (left + 0.5f) * TileSize, (top + 0.5f) * TileSize, 100f, 100f,
            SelectedHotbarSlot: 0, InventoryBinaryCodec.Serialize(bag), DateTimeOffset.UnixEpoch);
        ulong connection = 5_000UL + (ulong)index;
        this.World.TryEnterWorld(connection, record).Status.Should().Be(OpStatus.Ok);

        (int X, int Y) beside = (left + 1, top);
        if (index % 3 == 0)
        {
            this.World.TryPlaceStructure(connection, beside.X, beside.Y, StructureKind.WoodWall).Status.Should().Be(OpStatus.Ok);
            _frames.Add(beside);
            return;
        }

        this.World.PlaceOwnedStructure(record.Id, beside.X, beside.Y, StructureKind.WoodWall, StructureRotation.North).Should().Be(BuildOutcomeCode.Ok);
        if (index % 3 == 1)
        {
            this.World.Chunks.Buildings.ApplyDamage(beside.X, beside.Y, 50_000f, out _).Should().BeTrue();
            this.World.TryRepairStructure(connection, beside.X, beside.Y).Status.Should().Be(OpStatus.Ok);
            _repaired.Add(beside);
            return;
        }

        this.World.TryDemolishStructure(connection, beside.X, beside.Y).Status.Should().Be(OpStatus.Ok);
    }
}
