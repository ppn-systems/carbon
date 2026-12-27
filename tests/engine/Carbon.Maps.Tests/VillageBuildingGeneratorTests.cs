// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Contracts.Maps.Building;
using Carbon.Maps.Building.Structures;
using Xunit;
using Carbon.Maps.Settlements.Buildings;

namespace Carbon.Maps.Tests;

public sealed class VillageBuildingGeneratorTests
{
    private static readonly StructureCatalog s_structures = StructureCatalog.LoadEmbedded();

    private const int Seeds = 300;

    private static readonly (int Dx, int Dy)[] s_steps = [(1, 0), (-1, 0), (0, 1), (0, -1)];

    [Theory]
    [InlineData(VillageBuildingRole.House)]
    [InlineData(VillageBuildingRole.Smithy)]
    [InlineData(VillageBuildingRole.Store)]
    public void Generate_SameSeed_ReturnsTheSameBuilding(VillageBuildingRole role)
    {
        for (ulong seed = 1; seed <= 50; seed++)
        {
            VillageBuildingTemplate a = VillageBuildingGenerator.Generate(role, seed, s_structures);
            VillageBuildingTemplate b = VillageBuildingGenerator.Generate(role, seed, s_structures);

            Assert.True(a.HasSameFootprint(b), $"seed {seed} gave two different footprints");
            Assert.Equal(a.Furniture, b.Furniture);
            Assert.Equal(a.NpcSpot, b.NpcSpot);
        }
    }

    [Fact]
    public void Generate_Houses_VaryInSizeShapeAndRoomCount()
    {
        HashSet<(int, int)> sizes = [];
        HashSet<int> roomCounts = [];
        int lShapes = 0;
        for (ulong seed = 1; seed <= Seeds; seed++)
        {
            VillageBuildingTemplate t = VillageBuildingGenerator.Generate(VillageBuildingRole.House, seed, s_structures);
            _ = sizes.Add((t.Width, t.Height));
            _ = roomCounts.Add(CountRooms(t));
            lShapes += IsLShaped(t) ? 1 : 0;
        }

        Assert.True(sizes.Count >= 10, $"only {sizes.Count} different house sizes");
        Assert.Contains(1, roomCounts);
        Assert.Contains(2, roomCounts);
        Assert.Contains(3, roomCounts);
        Assert.True(lShapes >= Seeds / 10, $"only {lShapes} of {Seeds} houses are L-shaped");
        Assert.True(lShapes <= Seeds * 6 / 10, $"{lShapes} of {Seeds} houses are L-shaped; rectangles should stay common");
    }

    [Theory]
    [InlineData(VillageBuildingRole.House)]
    [InlineData(VillageBuildingRole.Smithy)]
    [InlineData(VillageBuildingRole.Store)]
    [InlineData(VillageBuildingRole.OreExchange)]
    [InlineData(VillageBuildingRole.FoodMarket)]
    [InlineData(VillageBuildingRole.Shrine)]
    public void Generate_EveryBuilding_IsEnclosedWithItsEntranceOnTheSouthWall(VillageBuildingRole role)
    {
        for (ulong seed = 1; seed <= Seeds; seed++)
        {
            VillageBuildingTemplate t = VillageBuildingGenerator.Generate(role, seed, s_structures);
            int entrances = 0;
            for (int y = 0; y < t.Height; y++)
            {
                for (int x = 0; x < t.Width; x++)
                {
                    char c = t.CellAt(x, y);
                    if (c == VillageBuildingTemplate.FloorCell)
                    {
                        foreach ((int dx, int dy) in s_steps)
                        {
                            char n = t.CellAt(x + dx, y + dy);
                            Assert.True(
                                n is VillageBuildingTemplate.FloorCell or VillageBuildingTemplate.WallCell or VillageBuildingTemplate.DoorCell,
                                $"{t.Id} (seed {seed}) floor {x},{y} touches open ground");
                        }
                    }

                    if (c == VillageBuildingTemplate.DoorCell && t.CellAt(x, y + 1) is VillageBuildingTemplate.PorchCell or VillageBuildingTemplate.YardCell)
                    {
                        entrances++;
                    }
                }
            }

            Assert.True(entrances == 1, $"{t.Id} (seed {seed}) has {entrances} entrances on its south wall");
            Assert.Equal(CountRooms(t), t.RoomCount);
        }
    }

    [Theory]
    [InlineData(VillageBuildingRole.House)]
    [InlineData(VillageBuildingRole.Smithy)]
    [InlineData(VillageBuildingRole.Store)]
    [InlineData(VillageBuildingRole.OreExchange)]
    [InlineData(VillageBuildingRole.FoodMarket)]
    [InlineData(VillageBuildingRole.Shrine)]
    public void Generate_EveryRoomAndNpcSpot_IsReachableFromTheEntranceAroundTheFurniture(VillageBuildingRole role)
    {
        StructureCatalog structures = StructureCatalog.LoadEmbedded();
        for (ulong seed = 1; seed <= Seeds; seed++)
        {
            VillageBuildingTemplate t = VillageBuildingGenerator.Generate(role, seed, s_structures);
            bool[] blocked = FurnitureMask(t, structures);
            HashSet<(int, int)> reach = Reach(t, blocked);
            for (int y = 0; y < t.Height; y++)
            {
                for (int x = 0; x < t.Width; x++)
                {
                    char c = t.CellAt(x, y);
                    bool free = c == VillageBuildingTemplate.FloorCell && !blocked[(y * t.Width) + x];
                    if (free || c == VillageBuildingTemplate.DoorCell)
                    {
                        Assert.True(reach.Contains((x, y)), $"{t.Id} (seed {seed}) cell {x},{y} '{c}' cannot be reached from the entrance");
                    }
                }
            }

            if (t.NpcSpot is (int nx, int ny))
            {
                Assert.False(blocked[(ny * t.Width) + nx], $"{t.Id} (seed {seed}) NPC spot is under furniture");
                Assert.True(reach.Contains((nx, ny)), $"{t.Id} (seed {seed}) NPC spot cannot be reached");
            }
        }
    }

    [Fact]
    public void Generate_Furniture_FitsWhatTheBuildingIsFor()
    {
        int housesWithChest = 0;
        for (ulong seed = 1; seed <= Seeds; seed++)
        {
            VillageBuildingTemplate house = VillageBuildingGenerator.Generate(VillageBuildingRole.House, seed, s_structures);
            Assert.True(Count(house, StructureKind.WoodBed) == 1, $"{house.Id} (seed {seed}) must have exactly one bed");
            int houseChests = Count(house, StructureKind.WoodChest);
            Assert.True(houseChests <= 1, $"{house.Id} (seed {seed}) must have at most one chest");
            housesWithChest += houseChests;
            AssertNoChestNearDoors(house, seed);
            Assert.True(Count(house, StructureKind.Stove) == 1, $"{house.Id} (seed {seed}) needs one stove to cook on");
            Assert.True(Count(house, StructureKind.WoodTable) >= 1, $"{house.Id} (seed {seed}) has no table");
            Assert.Equal(0, Count(house, StructureKind.ForgeAnvil));
            Assert.Null(house.NpcSpot);

            VillageBuildingTemplate smithy = VillageBuildingGenerator.Generate(VillageBuildingRole.Smithy, seed, s_structures);
            Assert.True(Count(smithy, StructureKind.WoodChest) <= 1, $"{smithy.Id} (seed {seed}) must have at most one chest");
            AssertNoChestNearDoors(smithy, seed);
            Assert.Equal(1, Count(smithy, StructureKind.ForgeAnvil));
            Assert.True(smithy.NpcSpot is (int sx, int sy) && NextTo(smithy, StructureKind.ForgeAnvil, sx, sy), $"{smithy.Id} (seed {seed}): the smith must stand at the anvil");

            Assert.True(OnApron(smithy, StructureKind.ForgeAnvil), $"{smithy.Id} (seed {seed}): the anvil stands out in the work yard");
            Assert.True(OnApron(smithy, StructureKind.Workbench), $"{smithy.Id} (seed {seed}): the workbench stands out in the work yard");
            Assert.Equal(2, CountCells(smithy, VillageBuildingTemplate.PillarCell));
            Assert.True(Count(smithy, StructureKind.Stove) == 1, $"{smithy.Id} (seed {seed}) needs its forge fire");

            VillageBuildingTemplate store = VillageBuildingGenerator.Generate(VillageBuildingRole.Store, seed, s_structures);
            Assert.True(Count(store, StructureKind.WoodChest) <= 1, $"{store.Id} (seed {seed}) must have at most one chest");
            AssertNoChestNearDoors(store, seed);
            Assert.True(Count(store, StructureKind.WoodShelf) >= 2, $"{store.Id} (seed {seed}) has fewer than two shelves");
            Assert.Equal(0, Count(store, StructureKind.ForgeAnvil));
            Assert.True(store.NpcSpot is (int tx, int ty) && NextTo(store, StructureKind.WoodTable, tx, ty), $"{store.Id} (seed {seed}): the trader must stand at the counter");
            Assert.True(CountCells(store, VillageBuildingTemplate.YardCell) >= 2 * store.Width, $"{store.Id} (seed {seed}): the store has a paved frontage");
        }

        Assert.InRange(housesWithChest, 45, 135);
    }

    [Fact]
    public void Generate_Stall_Plaza_And_Shrine_AreBuiltStrictlyFromStandardStructures()
    {
        VillageBuildingTemplate stall = VillageBuildingGenerator.Generate(VillageBuildingRole.Stall, 7UL, s_structures);
        Assert.Equal(0, stall.RoomCount);
        Assert.Equal(1, Count(stall, StructureKind.MarketStall));
        Assert.Equal(0, Count(stall, StructureKind.WoodChest));
        Assert.Equal(4, CountCells(stall, VillageBuildingTemplate.PillarCell));
        Assert.NotNull(stall.NpcSpot);

        VillageBuildingTemplate plaza = VillageBuildingGenerator.Generate(VillageBuildingRole.Plaza, 7UL, s_structures);
        Assert.Equal(0, plaza.RoomCount);
        Assert.Equal(1, Count(plaza, StructureKind.Campfire));
        Assert.Equal(2, Count(plaza, StructureKind.WoodTable));
        Assert.Equal(4, CountCells(plaza, VillageBuildingTemplate.PillarCell));
        Assert.NotNull(plaza.NpcSpot);

        VillageBuildingTemplate shrine = VillageBuildingGenerator.Generate(VillageBuildingRole.Shrine, 7UL, s_structures);
        Assert.Equal(9, shrine.Width);
        Assert.Equal(11, shrine.Height);
        Assert.Equal(1, shrine.RoomCount);
        Assert.Equal(2, Count(shrine, StructureKind.Campfire));
        Assert.Equal(1, Count(shrine, StructureKind.WoodTable));
        Assert.Equal(2, Count(shrine, StructureKind.WoodShelf));
        Assert.Equal(2, Count(shrine, StructureKind.WoodChest));
        Assert.Equal(4, CountCells(shrine, VillageBuildingTemplate.PillarCell));
        Assert.NotNull(shrine.NpcSpot);

        VillageBuildingTemplate compactShrine = VillageBuildingGenerator.Generate(VillageBuildingRole.Shrine, 7UL, s_structures, compact: true);
        Assert.Equal(7, compactShrine.Width);
        Assert.Equal(9, compactShrine.Height);
        Assert.Equal(1, compactShrine.RoomCount);
        Assert.Equal(2, Count(compactShrine, StructureKind.Campfire));
        Assert.Equal(1, Count(compactShrine, StructureKind.WoodTable));
        Assert.Equal(2, CountCells(compactShrine, VillageBuildingTemplate.PillarCell));
        Assert.NotNull(compactShrine.NpcSpot);
        bool[] compactBlocked = FurnitureMask(compactShrine, s_structures);
        HashSet<(int, int)> compactReach = Reach(compactShrine, compactBlocked);
        Assert.Contains(compactShrine.NpcSpot!.Value, compactReach);

        VillageBuildingTemplate oreExchange = VillageBuildingGenerator.Generate(VillageBuildingRole.OreExchange, 7UL, s_structures);
        Assert.Equal(7, oreExchange.Width);
        Assert.Equal(6, oreExchange.Height);
        Assert.Equal(1, oreExchange.RoomCount);
        Assert.Equal(1, Count(oreExchange, StructureKind.MarketStall));
        Assert.Equal(1, Count(oreExchange, StructureKind.WoodTable));
        Assert.Equal(1, Count(oreExchange, StructureKind.WoodChest));
        Assert.Equal(1, Count(oreExchange, StructureKind.WoodShelf));
        Assert.Equal(2, CountCells(oreExchange, VillageBuildingTemplate.PillarCell));
        Assert.NotNull(oreExchange.NpcSpot);

        VillageBuildingTemplate foodMarket = VillageBuildingGenerator.Generate(VillageBuildingRole.FoodMarket, 7UL, s_structures);
        Assert.Equal(7, foodMarket.Width);
        Assert.Equal(6, foodMarket.Height);
        Assert.Equal(1, foodMarket.RoomCount);
        Assert.Equal(1, Count(foodMarket, StructureKind.Stove));
        Assert.Equal(1, Count(foodMarket, StructureKind.WoodShelf));
        Assert.Equal(1, Count(foodMarket, StructureKind.WoodChest));
        Assert.Equal(1, Count(foodMarket, StructureKind.MarketStall));
        Assert.Equal(1, Count(foodMarket, StructureKind.WoodTable));
        Assert.Equal(4, CountCells(foodMarket, VillageBuildingTemplate.PillarCell));
        Assert.NotNull(foodMarket.NpcSpot);
    }

    internal static int CountRooms(VillageBuildingTemplate t)
    {
        bool[] seen = new bool[t.Width * t.Height];
        int rooms = 0;
        for (int i = 0; i < seen.Length; i++)
        {
            if (seen[i] || t.CellAt(i % t.Width, i / t.Width) != VillageBuildingTemplate.FloorCell)
            {
                continue;
            }

            rooms++;
            Queue<int> queue = new();
            queue.Enqueue(i);
            seen[i] = true;
            while (queue.Count > 0)
            {
                int k = queue.Dequeue();
                foreach ((int dx, int dy) in s_steps)
                {
                    int x = (k % t.Width) + dx;
                    int y = (k / t.Width) + dy;
                    if (t.CellAt(x, y) == VillageBuildingTemplate.FloorCell && !seen[(y * t.Width) + x])
                    {
                        seen[(y * t.Width) + x] = true;
                        queue.Enqueue((y * t.Width) + x);
                    }
                }
            }
        }

        return rooms;
    }

    // An L-shaped building has an empty back corner inside its bounding box.
    private static bool IsLShaped(VillageBuildingTemplate t) =>
        t.CellAt(0, 0) == VillageBuildingTemplate.EmptyCell || t.CellAt(t.Width - 1, 0) == VillageBuildingTemplate.EmptyCell;

    private static int Count(VillageBuildingTemplate t, StructureKind type)
    {
        int n = 0;
        foreach (VillageFurniture f in t.Furniture)
        {
            n += f.Type == type ? 1 : 0;
        }

        return n;
    }

    private static void AssertNoChestNearDoors(VillageBuildingTemplate t, ulong seed)
    {
        foreach (VillageFurniture f in t.Furniture)
        {
            if (f.Type != StructureKind.WoodChest)
            {
                continue;
            }

            for (int dy = -1; dy <= 1; dy++)
            {
                for (int dx = -1; dx <= 1; dx++)
                {
                    Assert.True(
                        t.CellAt(f.X + dx, f.Y + dy) != VillageBuildingTemplate.DoorCell,
                        $"{t.Id} (seed {seed}): chest at ({f.X},{f.Y}) is adjacent to door at ({f.X + dx},{f.Y + dy})");
                }
            }
        }
    }

    private static bool OnApron(VillageBuildingTemplate t, StructureKind type)
    {
        foreach (VillageFurniture f in t.Furniture)
        {
            if (f.Type == type)
            {
                return t.CellAt(f.X, f.Y) == VillageBuildingTemplate.YardCell;
            }
        }

        return false;
    }

    private static int CountCells(VillageBuildingTemplate t, char cell)
    {
        int n = 0;
        for (int y = 0; y < t.Height; y++)
        {
            for (int x = 0; x < t.Width; x++)
            {
                n += t.CellAt(x, y) == cell ? 1 : 0;
            }
        }

        return n;
    }

    private static bool NextTo(VillageBuildingTemplate t, StructureKind type, int x, int y)
    {
        foreach (VillageFurniture f in t.Furniture)
        {
            if (f.Type == type && Math.Abs(f.X - x) + Math.Abs(f.Y - y) == 1)
            {
                return true;
            }
        }

        return false;
    }

    private static bool[] FurnitureMask(VillageBuildingTemplate t, StructureCatalog structures)
    {
        bool[] blocked = new bool[t.Width * t.Height];
        foreach (VillageFurniture f in t.Furniture)
        {
            (int w, int h) = structures.TryGet(f.Type, out StructureDefinition def) ? def.GetFootprint(f.Rotation) : (1, 1);
            for (int y = f.Y; y < f.Y + h; y++)
            {
                for (int x = f.X; x < f.X + w; x++)
                {
                    Assert.True(t.CellAt(x, y) is VillageBuildingTemplate.FloorCell or VillageBuildingTemplate.YardCell, $"{t.Id}: {f.Type} stands on '{t.CellAt(x, y)}'");
                    Assert.False(blocked[(y * t.Width) + x], $"{t.Id}: two pieces of furniture overlap at {x},{y}");
                    blocked[(y * t.Width) + x] = true;
                }
            }
        }

        return blocked;
    }

    // Cells reachable on foot from outside: floor and yard paving (not under furniture), porches and doors.
    private static HashSet<(int, int)> Reach(VillageBuildingTemplate t, bool[] blocked)
    {
        HashSet<(int, int)> seen = [];
        Queue<(int, int)> queue = new();
        // Start on every open apron tile at the outline (the front row and the open sides of a yard): that is outside.
        for (int y = 0; y < t.Height; y++)
        {
            for (int x = 0; x < t.Width; x++)
            {
                bool outline = y == t.Height - 1 || x == 0 || x == t.Width - 1;
                if (outline && t.CellAt(x, y) is VillageBuildingTemplate.PorchCell or VillageBuildingTemplate.YardCell && !blocked[(y * t.Width) + x])
                {
                    _ = seen.Add((x, y));
                    queue.Enqueue((x, y));
                }
            }
        }

        while (queue.Count > 0)
        {
            (int cx, int cy) = queue.Dequeue();
            foreach ((int dx, int dy) in s_steps)
            {
                int x = cx + dx;
                int y = cy + dy;
                char c = t.CellAt(x, y);
                bool open = c is VillageBuildingTemplate.DoorCell or VillageBuildingTemplate.PorchCell ||
                    (c is VillageBuildingTemplate.FloorCell or VillageBuildingTemplate.YardCell && !blocked[(y * t.Width) + x]);
                if (open && seen.Add((x, y)))
                {
                    queue.Enqueue((x, y));
                }
            }
        }

        return seen;
    }
}
