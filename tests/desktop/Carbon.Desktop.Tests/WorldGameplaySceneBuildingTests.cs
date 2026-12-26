// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Host.Tests;
using Carbon.Desktop.Abstractions.Configuration;
using System;
using System.Linq;
using System.Numerics;
using Carbon.Abstractions.Persistence;
using Carbon.Application.World;
using Carbon.Contracts.Common;
using Carbon.Desktop.Abstractions.Configuration.Synced;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Maps.Farming;
using Carbon.Maps.Building.Construction;
using Carbon.Maps.Building;
using Carbon.Maps.Building.Placement;
using Carbon.Maps.Building.Structures;
using FluentAssertions;
using NSubstitute;
using Silk.NET.Input;
using Xunit;
using Carbon.Testing;

namespace Carbon.Desktop.Tests;

/// <summary>What the ghost shows is what is built: the rotation sent for every piece, from the palette to the server.</summary>
public sealed partial class WorldGameplaySceneInputTests
{
    private const ulong BuilderConn = 1073UL;

    [Fact]
    public void PlacingEveryPieceWithEveryRotation_SendsWhatTheServerTakes()
    {
        StructureCatalog catalog = StructureCatalog.LoadEmbedded();
        _session.StructureDefinitions.Returns(catalog);
        _session.Items.Returns(new SyncedItemCatalog());
        AuthoritativeWorld server = CreateServerWorld();
        int tileX = (int)MathF.Floor(server.DefaultSpawnWorldPosition.X / 32f) + 2;
        int tileY = (int)MathF.Floor(server.DefaultSpawnWorldPosition.Y / 32f);
        ConstructionEngine validator = ConstructionEngine.ForWorld(server.Chunks, server.StructureCatalog, new BuildPermissionTable());
        StructureDefinition[] pieces = [.. catalog.Definitions.Where(d => d.Buildable)];
        pieces.Should().Contain(d => d.Rotatable).And.Contain(d => !d.Rotatable);

        foreach (StructureDefinition piece in pieces)
        {
            this.Hud.BuildPalette.SelectStructure(piece.Type, piece.Category);
            for (int turn = 0; turn < 4; turn++)
            {
                StructureRotation chosen = (StructureRotation)turn;
                this.Hud.BuildPalette.Rotation.Should().Be(chosen);
                StructureRotation expected = piece.Rotatable ? chosen : StructureRotation.North;
                _session.ClearReceivedCalls();
                _session.Building.ClearReceivedCalls();

                this.Click(MouseButton.Left, new Vector2(640f, 300f));
                this.Frame();

                _session.Building.Received(1).TryPlaceStructure(Arg.Any<int>(), Arg.Any<int>(), piece.Type, expected);
                BuildOutcomeCode code = validator.Placement.Validate(tileX, tileY, piece.Type, expected);
                code.Should().NotBe(BuildOutcomeCode.RotationNotAllowed, "{0} turned {1}", piece.Type, expected);
                // An open frame of the same piece is not in the way: the order takes up the work on it (prompt 227 D2).
                if (server.Chunks.Construction.TryGetSiteAt(tileX, tileY, out _, out _, out ConstructionSite frame) && frame.Type == piece.Type)
                {
                    code = BuildOutcomeCode.Ok;
                }

                OpStatus answer = server.TryPlaceStructure(BuilderConn, tileX, tileY, piece.Type, expected).Status;

                // Plots and sprinklers also answer to the soil, a rule of the world service that the validator does not hold.
                if (!FarmingRules.IsFarmStructure(piece.Type))
                {
                    answer.Should().Be(BuildMutationOutcome.Fail(code).ToOpStatus(), "{0} turned {1}", piece.Type, expected);
                }
                this.Press((Key)KeyBindings.Default(GameAction.Rotate).Key);
            }
        }
    }

    [Theory]
    [InlineData(StructureKind.WoodWall)]
    [InlineData(StructureKind.WoodDoor)]
    public void DraggingAfterTurning_SendsAPieceThatCannotBeTurnedUnturned(StructureKind type)
    {
        StructureCatalog catalog = StructureCatalog.LoadEmbedded();
        catalog.TryGet(type, out StructureDefinition piece).Should().BeTrue();
        _session.StructureDefinitions.Returns(catalog);
        _session.Items.Returns(new SyncedItemCatalog());
        this.Hud.BuildPalette.SelectStructure(piece.Type, piece.Category);
        this.Hud.BuildPalette.DrawMode = Abstractions.World.Construction.BuildDrawMode.Line;
        this.Press((Key)KeyBindings.Default(GameAction.Rotate).Key);

        this.Drag(new Vector2(520f, 300f), new Vector2(760f, 300f));

        _fake.Batches.Should().ContainSingle().Which.Rotation.Should().Be(piece.Rotatable ? StructureRotation.East : StructureRotation.North);
    }

    [Fact]
    public void AKitInTheHandAfterTurning_IsSentTurned()
    {
        StructureCatalog catalog = StructureCatalog.LoadEmbedded();
        SyncedItemCatalog items = new();
        items.Rules.ItemCatalog.TryGetByCode("kumquat_tree", out ItemCatalogEntry? entry).Should().BeTrue();
        _session.StructureDefinitions.Returns(catalog);
        _session.Items.Returns(items);
        _fake.Inventory[0] = new ItemSlot(entry!.Id, 1);
        this.Press((Key)KeyBindings.Default(GameAction.Rotate).Key);

        this.Click(MouseButton.Left, new Vector2(640f, 300f));

        _session.Building.Received(1).TryPlaceStructure(Arg.Any<int>(), Arg.Any<int>(), (StructureKind)entry.PlaceableStructureType, StructureRotation.East);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AKitInTheHandNotTurned_IsPlacedSoARefusalSaysWhy_ButCreativeKeepsThePrimaryAction(bool creative)
    {
        SyncedItemCatalog items = new();
        items.Rules.ItemCatalog.TryGetByCode("kumquat_tree", out ItemCatalogEntry? entry).Should().BeTrue();
        _session.StructureDefinitions.Returns(StructureCatalog.LoadEmbedded());
        _session.Items.Returns(items);
        _session.IsLocalPlayerCreative.Returns(creative);
        _fake.Inventory[0] = new ItemSlot(entry!.Id, 1);

        this.Click(MouseButton.Left, new Vector2(640f, 300f));

        _session.Building.Received(creative ? 0 : 1).TryPlaceStructure(
            Arg.Any<int>(), Arg.Any<int>(), (StructureKind)entry.PlaceableStructureType, StructureRotation.North);
        _session.Received(creative ? 1 : 0).TryTriggerPrimaryAction(Arg.Any<Vector2>(), out Arg.Any<(int ChunkX, int ChunkY)>());
    }

    [Fact]
    public void ASaplingInTheHand_KeepsThePrimaryAction()
    {
        SyncedItemCatalog items = new();
        items.Rules.ItemCatalog.TryGetByCode("sapling", out ItemCatalogEntry? entry).Should().BeTrue();
        _session.StructureDefinitions.Returns(StructureCatalog.LoadEmbedded());
        _session.Items.Returns(items);
        _fake.Inventory[0] = new ItemSlot(entry!.Id, 1);

        this.Click(MouseButton.Left, new Vector2(640f, 300f));

        _session.Received(1).TryTriggerPrimaryAction(Arg.Any<Vector2>(), out Arg.Any<(int ChunkX, int ChunkY)>());
        _session.Building.DidNotReceive().TryPlaceStructure(Arg.Any<int>(), Arg.Any<int>(), Arg.Any<StructureKind>(), Arg.Any<StructureRotation>());
    }

    [Fact]
    public void AttackOnAKey_WithABuildToolActive_DoesNotStrike()
    {
        StructureCatalog catalog = StructureCatalog.LoadEmbedded();
        catalog.TryGet(StructureKind.WoodWall, out StructureDefinition piece).Should().BeTrue();
        _session.StructureDefinitions.Returns(catalog);
        _session.Items.Returns(new SyncedItemCatalog());
        _ = _scene.Settings.Keys.Bindings.Assign(GameAction.Attack, InputBinding.Of(InputKey.H));
        this.Hud.BuildPalette.SelectStructure(piece.Type, piece.Category);

        this.Press(Key.H);

        _session.DidNotReceive().TryTriggerPrimaryAction(Arg.Any<Vector2>(), out Arg.Any<(int ChunkX, int ChunkY)>());
    }

    [Fact]
    public void MiddleClickOnAWallInCreative_PutsThePaletteOnThatWall()
    {
        StructureCatalog catalog = StructureCatalog.LoadEmbedded();
        catalog.TryGet(StructureKind.StoneWall, out StructureDefinition wall).Should().BeTrue();
        _session.StructureDefinitions.Returns(catalog);
        _session.Items.Returns(new SyncedItemCatalog());
        _session.IsLocalPlayerCreative.Returns(true);
        StructureTile tile = wall.CreateTile();
        int x = (int)MathF.Floor(_player.X / _world.TileSize);
        int y = (int)MathF.Floor(_player.Y / _world.TileSize);
        _world.Buildings.PlaceStructure(x, y, in tile);
        this.Hud.BuildPalette.SelectCategory(StructureCategory.Furniture);
        this.Hud.BuildPalette.Toggle();
        this.Hud.BuildPalette.SelectOrderTool(Abstractions.World.Construction.BuildToolMode.Demolish);

        this.Click(MouseButton.Middle, new Vector2(640f, 360f));

        Abstractions.World.Construction.BuildPaletteState palette = this.Hud.BuildPalette;
        palette.IsOpen.Should().BeTrue();
        palette.SelectedStructure.Should().Be(StructureKind.StoneWall);
        palette.ToolMode.Should().Be(Abstractions.World.Construction.BuildToolMode.Place);
        palette.IsOrdersTabSelected.Should().BeFalse();
        palette.ActiveCategory.Should().Be(StructureCategory.Wall);
        palette.DrawMode.Should().Be(Abstractions.World.Construction.BuildDragPlanner.DefaultDrawModeFor(StructureCategory.Wall));
    }

    private void Drag(Vector2 from, Vector2 to)
    {
        bool[] down = new bool[8];
        down[(int)MouseButton.Left] = true;
        _mouse = new Graphics.Windowing.Input.MouseSnapshot(from, from, Vector2.Zero, new bool[8], new bool[8]);
        this.Frame();
        _mouse = new Graphics.Windowing.Input.MouseSnapshot(from, from, Vector2.Zero, down, new bool[8]);
        _scene.Update(_context, 1.0 / 60.0);
        _mouse = new Graphics.Windowing.Input.MouseSnapshot(to, from, Vector2.Zero, down, down);
        _scene.Update(_context, 1.0 / 60.0);
        _mouse = new Graphics.Windowing.Input.MouseSnapshot(to, to, Vector2.Zero, new bool[8], down);
        this.Frame();
    }

    private static AuthoritativeWorld CreateServerWorld()
    {
        AuthoritativeWorld world = TestWorld.Create(new TestSinks());
        CharacterRecord record = new(
            Guid.Parse("10700000-0000-0000-0000-000000000003"),
            Guid.NewGuid(),
            "Builder",
            1,
            default,
            world.DefaultSpawnWorldPosition.X,
            world.DefaultSpawnWorldPosition.Y,
            100f,
            100f,
            SelectedHotbarSlot: 0,
            [],
            DateTimeOffset.UnixEpoch);
        world.TryEnterWorld(BuilderConn, record).Status.Should().Be(OpStatus.Ok);
        return world;
    }
}
