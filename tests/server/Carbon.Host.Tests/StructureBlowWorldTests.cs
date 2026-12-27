// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Abstractions.Persistence;
using Carbon.Application.World;
using Carbon.Contracts.Common;
using Carbon.Contracts.Maps.Building;
using Carbon.Economy;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Serialization;
using Carbon.Maps.Biomes;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>A tool too weak for a piece leaves no mark on it; one hard enough does.</summary>
public sealed class StructureBlowWorldTests
{
    private const float TileSize = 32f;
    private const ulong Striker = 7_000UL;

    [Theory]
    [InlineData("wood_pickaxe", false)]
    [InlineData("stone_pickaxe", true)]
    public void Swing_AtAStoneWall_MarksItOnlyWithAToolHardEnough(string tool, bool marks)
    {
        GameEconomy economy = GameEconomy.LoadFromDirectory(GameEconomy.FindConfigDirectory(AppContext.BaseDirectory)!);
        AuthoritativeWorld world = TestWorld.Create(new TestSinks(), d => d with
        {
            TileSize = TileSize,
            Economy = economy,
            Creatures = TestCreatures.WithoutWanderers(),
            Entropy = TestGameplayEntropy.Create(302UL),
        });
        (int x, int y) = world.Chunks.SpawnTile;
        for (int dx = 0; dx <= 1; dx++)
        {
            world.Chunks.LayTile(x + dx, y, new MapTile(BiomeKind.LushPlains, 0.5f, 0.5f, 0.5f, false, 0));
        }

        InventoryContainer bag = new(PlayerInventoryLayout.TotalCapacity);
        bag.SetSlot(0, new ItemSlot(economy.ItemRules.ItemCatalog.ResolveId(tool), 1, 0UL, 100f));
        CharacterRecord record = new(
            Guid.NewGuid(), Guid.NewGuid(), "Striker", 1, default, (x + 0.5f) * TileSize, (y + 0.5f) * TileSize, 100f, 100f,
            SelectedHotbarSlot: 0, InventoryBinaryCodec.Serialize(bag), DateTimeOffset.UnixEpoch);
        world.TryEnterWorld(Striker, record).Status.Should().Be(OpStatus.Ok);
        world.Chunks.Buildings.ForcePlaceStructure(x + 1, y, StructureKind.StoneWall);

        world.EnqueueAttackInput(Striker, 0UL, new Vector2((x + 1.5f) * TileSize, (y + 0.5f) * TileSize), 0).Should().Be(OpStatus.Ok);
        for (int i = 0; i < 2 * TestWorld.TickRate; i++)
        {
            world.StepFixedTick();
        }

        world.Chunks.Buildings.TryGetStructure(x + 1, y, out StructureTile wall).Should().BeTrue();
        (wall.CurrentDurability < wall.MaxDurability).Should().Be(marks);
    }
}
