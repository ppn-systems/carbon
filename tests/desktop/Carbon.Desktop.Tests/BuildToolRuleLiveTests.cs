// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Maps.Building.Construction;
using Carbon.Desktop.Abstractions.World.Construction;
using System;
using System.Numerics;
using System.Reflection;
using System.Threading.Tasks;
using Carbon.Contracts.Common;
using Carbon.Maps.Building.Structures;
using Carbon.Desktop.Networking.Player;
using Carbon.Desktop.Networking.Session;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The client sends a build request wherever the server's rule would take it, and not "you need a hammer".</summary>
[Collection(LiveHostGroup.Name)]
public sealed class BuildToolRuleLiveTests
{
    [Fact]
    public async Task Batch_WithTheKitInTheHand_IsSent()
    {
        ItemRules rules = ItemRules.LoadShippedDefaults();
        rules.ItemCatalog.TryGetByCode("kumquat_tree", out ItemCatalogEntry? kit).Should().BeTrue();
        LiveHero hero = await LiveHero.EnterAsync(bag => bag.SetSlot(0, new ItemSlot(kit!.Id, 1))).ConfigureAwait(true);
        await using (hero.ConfigureAwait(true))
        {
            (int x, int y) = Beside(hero.Client);

            hero.Client.Building.TryPlaceStructureBatch([(x, y)], (StructureKind)kit!.PlaceableStructureType).Should().BeTrue();
        }
    }

    [Fact]
    public async Task CreativePlayer_WithoutAHammer_SendsBothRequests()
    {
        LiveHero hero = await LiveHero.EnterAsync(_ => { }).ConfigureAwait(true);
        await using (hero.ConfigureAwait(true))
        {
            (int x, int y) = Beside(hero.Client);
            hero.Client.Building.TryPlaceStructure(x, y, StructureKind.WoodWall).Should().BeFalse("survival asks for a hammer");
            LocalPlayerState local = (LocalPlayerState)typeof(MultiplayerSession)
                .GetField("_local", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(hero.Client)!;
            typeof(HeroGrowth).GetProperty(nameof(HeroGrowth.Traits))!
                .SetValue(local.Growth, local.Growth.Traits | CharacterTraits.CreativeMode);

            hero.Client.Building.TryPlaceStructure(x, y, StructureKind.WoodWall).Should().BeTrue();
            hero.Client.Building.TryPlaceStructureBatch([(x, y)], StructureKind.WoodWall).Should().BeTrue();
        }
    }

    [Fact]
    public async Task OpenFrameOfAKitPiece_WithoutKitOrHammer_IsSent()
    {
        LiveHero hero = await LiveHero.EnterAsync(_ => { }).ConfigureAwait(true);
        await using (hero.ConfigureAwait(true))
        {
            (int x, int y) = Beside(hero.Client);
            hero.Client.Building.TryPlaceStructure(x, y, StructureKind.Snowman).Should().BeFalse("nothing to take up and nothing to build with");

            hero.Client.ReplicatedWorld.Post(WorldInboxEvent.ForConstructionMarker(new ConstructionMarker(
                x, y, 1, 1, StructureKind.Snowman, StructureRotation.North, ConstructionStage.Frame, 0f, false)));
            hero.Client.Update(1.0 / 30.0, Vector2.Zero, sprint: false);

            hero.Client.Building.TryPlaceStructure(x, y, StructureKind.Snowman).Should().BeTrue();
        }
    }

    private static (int X, int Y) Beside(MultiplayerSession client)
    {
        Vector2 position = client.LocalPlayerInterpolatedPosition;
        float tile = client.ChunkWorld.TileSize;
        return ((int)MathF.Floor(position.X / tile) + 2, (int)MathF.Floor(position.Y / tile));
    }
}
