// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Maps.Building.Structures;
using Carbon.Primitives.Random;

namespace Carbon.Maps.Settlements.Buildings;

/// <summary>
/// Generates the footprint of a village building from a seed (ADR-027): a rectangle or an L-shape of varied size, one to
/// three rooms split by interior walls with doors, an entrance on the south wall, an apron in front of it (a porch, a
/// shop's paved frontage, or the smithy's open-sided work yard) and furniture chosen by the building's role: a home gets
/// beds, a stove, a table and storage; the smithy its anvil and workbench out in the yard with the smith beside them; the
/// store shelves and a counter; the stall an open pillared pavilion; the plaza a pillared square with campfire; the shrine
/// a stone sanctuary. The result is a pure function of <c>(role, seed, structures)</c>: furniture is sized by the
/// <c>structures.json</c> footprints, so the server and every client generate the same building as long as they pass the
/// same catalog (the client's synced copy). Plan time only.
/// </summary>
public static class VillageBuildingGenerator
{
    /// <summary>Generates a building.</summary>
    /// <param name="role">What the building is for.</param>
    /// <param name="seed">Seed; the same seed always gives the same building.</param>
    /// <param name="structures">Building catalog whose footprints size the furniture.</param>
    /// <param name="compact">Whether to keep to the smallest sizes (for a crowded site).</param>
    /// <returns>The building footprint.</returns>
    public static VillageBuildingTemplate Generate(VillageBuildingRole role, ulong seed, StructureCatalog structures, bool compact = false)
    {
        ArgumentNullException.ThrowIfNull(structures);
        return role switch
        {
            VillageBuildingRole.Stall => VillagePrefabTemplates.CreateStall(seed),
            VillageBuildingRole.Plaza => VillagePrefabTemplates.CreatePlaza(),
            VillageBuildingRole.Shrine => compact ? VillagePrefabTemplates.CreateCompactShrine() : VillagePrefabTemplates.CreateShrine(),
            VillageBuildingRole.OreExchange => VillagePrefabTemplates.CreateOreExchange(),
            VillageBuildingRole.FoodMarket => VillagePrefabTemplates.CreateFoodMarket(),
            VillageBuildingRole.House or VillageBuildingRole.Store or VillageBuildingRole.Smithy or _ => GenerateCompound(role, seed, structures, compact),
        };
    }

    private static VillageBuildingTemplate GenerateCompound(VillageBuildingRole role, ulong seed, StructureCatalog structures, bool compact)
    {
        DeterministicRandom rng = new(seed);
        VillageBuildingShell shell = Shape(role, compact, ref rng);
        VillageRoomPlan plan = new(shell, role == VillageBuildingRole.House ? 8 : 14);
        int rooms = TargetRooms(role, shell, ref rng);
        for (int i = 1; i < rooms; i++)
        {
            if (!plan.TrySplit(ref rng))
            {
                break;
            }
        }

        plan.LabelRooms();
        VillageFurniturePlacer placer = new(shell, plan, structures);
        VillageBuildingFurnisher.Furnish(role, plan, placer, ref rng);
        string id = $"{role.ToString().ToLowerInvariant()}-{shell.Width}x{shell.BodyHeight}-{(shell.IsLShaped ? "l" : "rect")}-{plan.RoomCount}r";
        return new VillageBuildingTemplate(
            id, role, new VillageFootprint(shell.Width, shell.Height, shell.ToCells()), placer.Furniture.AsReadOnly(), placer.Npc, plan.RoomCount);
    }

    private static VillageBuildingShell Shape(VillageBuildingRole role, bool compact, ref DeterministicRandom rng)
    {
        // Sizes include the walls: a 3x4 bedroom needs a 5x6 shell. Aprons: homes get a porch row,
        // the store a two-row paved frontage, the smithy a three-row work yard with roof pillars at its outer corners.
        (int minW, int maxW, int minH, int maxH, float lChance) = compact ? (7, 8, 6, 7, 0f) : role switch
        {
            VillageBuildingRole.House => (8, 12, 7, 10, 0.4f),
            VillageBuildingRole.Smithy => (9, 11, 7, 8, 0f),
            VillageBuildingRole.Store => (8, 10, 7, 9, 0.3f),
            VillageBuildingRole.Stall or VillageBuildingRole.Plaza or VillageBuildingRole.Shrine or
            VillageBuildingRole.OreExchange or VillageBuildingRole.FoodMarket or _ => (7, 10, 6, 8, 0f),
        };
        (int apronRows, char apronCell) = role switch
        {
            VillageBuildingRole.Smithy => (3, VillageBuildingTemplate.YardCell),
            VillageBuildingRole.Store => (2, VillageBuildingTemplate.YardCell),
            VillageBuildingRole.House or VillageBuildingRole.Stall or VillageBuildingRole.Plaza or VillageBuildingRole.Shrine or
            VillageBuildingRole.OreExchange or VillageBuildingRole.FoodMarket or _ => (1, VillageBuildingTemplate.PorchCell),
        };

        int w = rng.NextInt(minW, maxW + 1);
        int bodyH = rng.NextInt(minH, maxH + 1);
        VillageBuildingShell shell = new(w, bodyH, apronRows, apronCell);
        if (role == VillageBuildingRole.Smithy)
        {
            shell.SetPillars();
        }

        if (w >= 7 && bodyH >= 6 && rng.NextBool(lChance))
        {
            // Cut a notch out of a back corner; the south (entrance) wall always spans the full width.
            int nw = rng.NextInt(3, w - 3);
            int nh = rng.NextInt(2, bodyH - 3);
            bool left = rng.NextBool();
            shell.CutNotch(left ? 0 : w - nw, 0, nw, nh);
        }

        shell.BuildWalls();
        shell.PlaceEntrance(ref rng);
        return shell;
    }

    private static int TargetRooms(VillageBuildingRole role, VillageBuildingShell shell, ref DeterministicRandom rng)
    {
        int floor = shell.FloorCount;
        int max = floor >= 30 ? 3 : floor >= 15 ? 2 : 1;
        float roll = rng.NextFloat();
        int rooms = role == VillageBuildingRole.House
            ? (roll < 0.2f ? 1 : roll < 0.7f ? 2 : 3)
            : (roll < 0.4f ? 1 : 2);
        return Math.Min(rooms, max);
    }
}
