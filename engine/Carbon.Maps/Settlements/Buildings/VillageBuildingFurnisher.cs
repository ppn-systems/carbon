// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Maps.Building.Structures;
using Carbon.Primitives.Random;

namespace Carbon.Maps.Settlements.Buildings;

/// <summary>
/// Role-based interior and apron furnishing for compound village buildings.
/// </summary>
internal static class VillageBuildingFurnisher
{
    public static void Furnish(VillageBuildingRole role, VillageRoomPlan plan, VillageFurniturePlacer placer, ref DeterministicRandom rng)
    {
        int main = plan.EntranceRoom;
        switch (role)
        {
            case VillageBuildingRole.Smithy:
                // The anvil and the workbench stand out in the open yard, the smith beside the anvil; the forge fire
                // (stove), stock and tools are inside the stone hall.
                if (!placer.TryPlaceInApron(StructureKind.ForgeAnvil, withNpc: true, ref rng))
                {
                    _ = placer.TryPlaceWithNpc(StructureKind.ForgeAnvil, main, ref rng);
                }

                _ = placer.TryPlaceInApron(StructureKind.Workbench, withNpc: false, ref rng);
                _ = placer.TryPlace(StructureKind.Stove, main, StructureRotation.North, againstWall: true, ref rng);
                _ = placer.TryPlace(StructureKind.WoodShelf, main, StructureRotation.North, againstWall: true, ref rng);
                _ = placer.TryPlaceChest(main, ref rng);
                _ = FurnishBackRooms(plan, placer, main, ref rng, bedroomFirst: true);
                break;

            case VillageBuildingRole.Store:
                // Shelves along the walls, then a counter of two tables (a single table in a cramped shop) with the
                // trader behind it, then more shelves where there is room.
                _ = placer.TryPlace(StructureKind.WoodShelf, main, StructureRotation.North, againstWall: true, ref rng);
                _ = placer.TryPlace(StructureKind.WoodShelf, main, StructureRotation.North, againstWall: true, ref rng);
                if (!placer.TryPlaceCounter(main, ref rng))
                {
                    _ = placer.TryPlaceWithNpc(StructureKind.WoodTable, main, ref rng);
                }

                _ = placer.TryPlace(StructureKind.WoodShelf, main, StructureRotation.North, againstWall: true, ref rng);
                _ = placer.TryPlace(StructureKind.WoodShelf, main, StructureRotation.North, againstWall: true, ref rng);
                _ = placer.TryPlaceChest(main, ref rng);
                _ = FurnishBackRooms(plan, placer, main, ref rng, bedroomFirst: false);
                break;

            case VillageBuildingRole.House:
            case VillageBuildingRole.Stall:
            case VillageBuildingRole.Plaza:
            case VillageBuildingRole.Shrine:
            case VillageBuildingRole.OreExchange:
            case VillageBuildingRole.FoodMarket:
            default:
                bool allowChest = rng.NextBool(0.28f);
                FurnishHouseBackRooms(plan, placer, main, allowChest, ref rng, out bool placedBed, out bool placedChest);
                if (!placedBed)
                {
                    _ = placer.TryPlaceBed(main, ref rng);
                }

                _ = placer.TryPlace(StructureKind.Stove, main, StructureRotation.North, againstWall: true, ref rng);
                _ = placer.TryPlace(StructureKind.WoodTable, main, StructureRotation.North, againstWall: false, ref rng);
                if (allowChest && !placedChest)
                {
                    placedChest = placer.TryPlaceChest(main, ref rng);
                }

                if (!placedChest || rng.NextBool())
                {
                    _ = placer.TryPlace(StructureKind.WoodShelf, main, StructureRotation.North, againstWall: true, ref rng);
                }
                break;
        }
    }

    private static void FurnishHouseBackRooms(VillageRoomPlan plan, VillageFurniturePlacer placer, int main, bool allowChest, ref DeterministicRandom rng, out bool placedBed, out bool placedChest)
    {
        placedBed = false;
        placedChest = false;
        int order = 0;
        for (int room = 0; room < plan.RoomCount; room++)
        {
            if (room == main)
            {
                continue;
            }

            if (order == 0)
            {
                placedBed = placer.TryPlaceBed(room, ref rng);
                if (allowChest)
                {
                    placedChest = placer.TryPlaceChest(room, ref rng);
                }
            }
            else
            {
                if (rng.NextBool(0.4f))
                {
                    _ = placer.TryPlace(StructureKind.Workbench, room, StructureRotation.North, againstWall: true, ref rng);
                }

                _ = placer.TryPlace(StructureKind.WoodShelf, room, StructureRotation.North, againstWall: true, ref rng);
                if (allowChest && !placedChest)
                {
                    placedChest = placer.TryPlaceChest(room, ref rng);
                }
            }

            order++;
        }
    }

    // Returns whether a bed was placed.
    private static bool FurnishBackRooms(VillageRoomPlan plan, VillageFurniturePlacer placer, int main, ref DeterministicRandom rng, bool bedroomFirst)
    {
        bool bed = false;
        int order = 0;
        for (int room = 0; room < plan.RoomCount; room++)
        {
            if (room == main)
            {
                continue;
            }

            bool bedroom = order == 0 ? bedroomFirst : rng.NextBool(0.5f);
            order++;
            if (bedroom)
            {
                bed |= placer.TryPlaceBed(room, ref rng);
                if (plan.RoomSize(room) >= 9)
                {
                    bed |= placer.TryPlaceBed(room, ref rng);
                }
            }
            else
            {
                // A storeroom or a small workroom.
                if (rng.NextBool(0.4f))
                {
                    _ = placer.TryPlace(StructureKind.Workbench, room, StructureRotation.North, againstWall: true, ref rng);
                }

                _ = placer.TryPlace(StructureKind.WoodShelf, room, StructureRotation.North, againstWall: true, ref rng);
            }
        }

        return bed;
    }
}
