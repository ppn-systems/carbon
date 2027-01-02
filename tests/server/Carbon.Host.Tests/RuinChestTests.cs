// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence.Identity;
using Carbon.Abstractions.World.Admin;
using Carbon.Application.World;
using Carbon.Application.World.Admin.Navigation;
using Carbon.Contracts.Common;
using Carbon.Contracts.Identity.Characters;
using Carbon.Application.World.Caverns;
using Carbon.Contracts.Maps.Building;
using Carbon.Maps.Generators;
using Carbon.Maps.Landmarks.Places;
using Carbon.Maps.Settlements;
using Carbon.Maps.Streaming;
using Carbon.Economy;
using Carbon.Maps.Building.Storage;
using Carbon.Maps.Data;
using Carbon.Maps.Topography;
using Carbon.Maps.Worlds;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>The chests of the ruins take their strength from their own tile (ADR-227 D12), not from a mine.</summary>
public sealed class RuinChestTests
{
    private const ulong Conn = 462UL;

    [Theory]
    [InlineData(PlaceKind.LeftHome)]
    [InlineData(PlaceKind.MinersCamp)]
    [InlineData(PlaceKind.RootTemple)]
    [InlineData(PlaceKind.GreatTemple)]
    public async Task ARuin_SomeoneComesTo_HasItsChestFilledOnceItStands(PlaceKind kind)
    {
        string treasure = await File.ReadAllTextAsync(Path.Combine(GameEconomy.FindConfigDirectory(AppContext.BaseDirectory)!, "treasure.json")).ConfigureAwait(true);
        GameEconomy economy = GameEconomy.Load(ShippedDocuments.With(("treasure.json", treasure)));
        WorldDirectory directory = new(
            WorldTemplateCatalog.LoadEmbedded(), template => TestWorld.Dependencies(template, new TestSinks()) with { Economy = economy });
        await directory.InitializeAllFromStoreAsync().ConfigureAwait(true);
        directory.TryGetWorld("underworld", out AuthoritativeWorld? world).Should().BeTrue();
        PlaceSites sites = ((IPlaceWorld)world!.Chunks.Generator).Places.Single(p => p.Kind == kind);
        (PlaceSite site, VillagePlacement chest) = FirstWithAChest(sites);
        Vector2 beside = new((site.TileX + 0.5f) * 32f, (site.TileY + 0.5f) * 32f);
        CharacterRecord hero = new(
            Guid.NewGuid(), Guid.NewGuid(), "Delver", 1, new CharacterLook(1, 0, []), beside.X, beside.Y, 100f, 100f, 0, [],
            ManualClock.DefaultStart, WorldId: "underworld");

        directory.TryEnterWorld(Conn, hero).Status.Should().Be(OpStatus.Ok);
        world.StepFixedTick();

        world.Chunks.TryGetDelta(Chunk2D.ToChunkCoord(chest.X), Chunk2D.ToChunkCoord(chest.Y), out ChunkDelta? delta).Should().BeTrue();
        delta!.Contents.TryGetChest(Chunk2D.ToLocalCoord(chest.X), Chunk2D.ToLocalCoord(chest.Y), out ChestState? held).Should().BeTrue();
        held!.IsEmpty.Should().BeFalse();
        held.FilledAtUnixMs.Should().BeGreaterThan(0L);
    }

    private static (PlaceSite Site, VillagePlacement Chest) FirstWithAChest(PlaceSites sites)
    {
        List<VillagePlacement> pieces = [];
        for (int y = 0; y < 8; y++)
        {
            for (int x = 0; x < 8; x++)
            {
                PlaceSite site = sites.GetCell(x, y);
                if (site.Exists)
                {
                    sites.Expand(in site, pieces);
                    return (site, pieces.First(p => p.Type is StructureKind.OldChest or StructureKind.MinerCache));
                }
            }
        }

        throw new InvalidOperationException("No ruin near the origin.");
    }

    [Fact]
    public void Strength_InTheUnderworld_IsThatOfTheTile()
    {
        UnderworldWorldGenerator below = new(1337UL);
        MineStrength strength = new(new ChunkWorld2D(below));

        foreach ((int x, int y) in (ReadOnlySpan<(int, int)>)[(40, 60), (900, -1200), (-2500, 1800)])
        {
            (int tier, double tiles) = strength.At(x, y);

            tier.Should().Be(ZoneProgression.GetZoneTier(1337UL, x, y));
            tiles.Should().BeApproximately(Math.Sqrt(((double)x * x) + ((double)y * y)), 0.001);
        }
    }

    [Theory]
    [InlineData(PlaceKind.LeftHome, "lefthome")]
    [InlineData(PlaceKind.MinersCamp, "minerscamp")]
    [InlineData(PlaceKind.RootTemple, "roottemple")]
    [InlineData(PlaceKind.GreatTemple, "greattemple")]
    public void Locate_OfARuin_AnswersItsPlaceByName(PlaceKind kind, string name)
    {
        UnderworldWorldGenerator below = new(1337UL);
        PlaceSites sites = below.Places.Single(s => s.Kind == kind);
        sites.TryFindNearest(0, 0, 4, out PlaceSite site).Should().BeTrue();

        WorldAdminOutcome outcome = WorldLandmarkLocator.LocateTarget(below, name, 0, 0);

        (outcome.Status, outcome.Arg0).Should().Be((OpStatus.Ok, kind.ToString()));
        outcome.Arg1.Should().Be(site.TileX.ToString(CultureInfo.InvariantCulture));
        outcome.Arg2.Should().Be(site.TileY.ToString(CultureInfo.InvariantCulture));
    }
}
