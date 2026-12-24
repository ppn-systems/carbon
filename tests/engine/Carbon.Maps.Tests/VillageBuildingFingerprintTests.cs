// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Globalization;
using System.Text;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Settlements.Buildings;
using Carbon.Primitives.Hashing;
using FluentAssertions;
using Xunit;

namespace Carbon.Maps.Tests;

/// <summary>
/// Golden fingerprints of the compound village buildings over 300 seeds: cells, furniture with its rotation, the place of the
/// NPC and the number of rooms.
/// </summary>
public sealed class VillageBuildingFingerprintTests
{
    private const ulong Seeds = 300;

    private static readonly StructureCatalog s_structures = StructureCatalog.LoadEmbedded();

    [Theory]
    [InlineData(VillageBuildingRole.House, false, 9179045974338085512UL)]
    [InlineData(VillageBuildingRole.House, true, 13984944550263081185UL)]
    [InlineData(VillageBuildingRole.Smithy, false, 16734052732429566918UL)]
    [InlineData(VillageBuildingRole.Smithy, true, 16150974791960981056UL)]
    [InlineData(VillageBuildingRole.Store, false, 17254613372934330458UL)]
    [InlineData(VillageBuildingRole.Store, true, 18434311180158628266UL)]
    public void Generate_ThreeHundredSeeds_MatchesTheGoldenFingerprint(VillageBuildingRole role, bool compact, ulong golden)
    {
        StringBuilder text = new();
        for (ulong seed = 1; seed <= Seeds; seed++)
        {
            VillageBuildingTemplate building = VillageBuildingGenerator.Generate(role, seed, s_structures, compact);
            _ = text.Append(CultureInfo.InvariantCulture, $"{building.Id} {building.Width}x{building.Height} r{building.RoomCount} ");
            _ = text.Append(CultureInfo.InvariantCulture, $"npc {(building.NpcSpot is (int x, int y) ? $"{x},{y}" : "none")} ");
            for (int cy = 0; cy < building.Height; cy++)
            {
                for (int cx = 0; cx < building.Width; cx++)
                {
                    _ = text.Append(building.CellAt(cx, cy));
                }
            }

            foreach (VillageFurniture piece in building.Furniture)
            {
                _ = text.Append(CultureInfo.InvariantCulture, $" {piece.Type}@{piece.X},{piece.Y}:{piece.Rotation}");
            }

            _ = text.Append('\n');
        }

        Fnv1a64.Hash(Encoding.UTF8.GetBytes(text.ToString())).Should().Be(golden);
    }
}
