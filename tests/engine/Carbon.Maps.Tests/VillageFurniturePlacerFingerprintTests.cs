// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Globalization;
using System.Text;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Settlements.Buildings;
using Carbon.Primitives.Hashing;
using Carbon.Primitives.Random;
using FluentAssertions;
using Xunit;

namespace Carbon.Maps.Tests;

/// <summary>
/// Golden fingerprint of the furniture placer over many small plain rooms with narrow aprons, where the branches the
/// village buildings never take are reached: an apron piece that would cut the apron off or leaves its villager no spot,
/// and a counter whose shopkeeper could not be reached.
/// </summary>
public sealed class VillageFurniturePlacerFingerprintTests
{
    private const ulong Seeds = 2000;

    private static readonly StructureCatalog s_structures = StructureCatalog.LoadEmbedded();

    [Fact]
    public void Placer_ManySmallRooms_MatchesTheGoldenFingerprint()
    {
        StringBuilder text = new();
        for (ulong seed = 1; seed <= Seeds; seed++)
        {
            DeterministicRandom rng = new(seed);
            VillageBuildingShell shell = new(
                rng.NextInt(4, 10), rng.NextInt(4, 8), rng.NextInt(1, 4), VillageBuildingTemplate.YardCell);
            shell.BuildWalls();
            shell.PlaceEntrance(ref rng);
            if (rng.NextBool())
            {
                shell.SetPillars();
            }

            VillageRoomPlan plan = new(shell, minEntranceRoom: 4);
            _ = plan.TrySplit(ref rng);
            plan.LabelRooms();
            VillageFurniturePlacer placer = new(shell, plan, s_structures);

            for (int step = 0; step < 16; step++)
            {
                int room = rng.NextInt(0, plan.RoomCount);
                bool placed = rng.NextInt(0, 6) switch
                {
                    0 => placer.TryPlaceBed(room, ref rng),
                    1 => placer.TryPlaceChest(room, ref rng),
                    2 => placer.TryPlace(StructureKind.WoodShelf, room, StructureRotation.North, againstWall: rng.NextBool(), ref rng),
                    3 => placer.TryPlaceWithNpc(StructureKind.ForgeAnvil, room, ref rng),
                    4 => placer.TryPlaceInApron(
                        rng.NextBool() ? StructureKind.Workbench : StructureKind.ForgeAnvil, rng.NextBool(), ref rng),
                    _ => placer.TryPlaceCounter(room, ref rng),
                };
                _ = text.Append(placed ? '1' : '0');
            }

            _ = text.Append(CultureInfo.InvariantCulture, $" npc {placer.Npc} rng {rng.NextULong()}");
            foreach (VillageFurniture piece in placer.Furniture)
            {
                _ = text.Append(CultureInfo.InvariantCulture, $" {piece.Type}@{piece.X},{piece.Y}:{piece.Rotation}");
            }

            _ = text.Append('\n');
        }

        Fnv1a64.Hash(Encoding.UTF8.GetBytes(text.ToString())).Should().Be(2335808726985894036UL);
    }
}
