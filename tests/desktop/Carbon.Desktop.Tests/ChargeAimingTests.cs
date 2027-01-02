// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.App.Abstractions.Catalogs;
using Carbon.App.Abstractions.Localization;
using Carbon.App.Abstractions.Session;
using Carbon.App.Abstractions.World.Exploration;
using Carbon.App.Gameplay.Input;
using Carbon.App.Gameplay.Trade;
using Carbon.App.Hud.Composition;
using Carbon.App.Hud.Elements;
using Carbon.App.Input;
using Carbon.App.Rendering.World;
using Carbon.App.VectorArt;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Graphics.OpenGL.Abstractions;
using Carbon.Items.Containers;
using Carbon.Maps.Biomes;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Streaming;
using Carbon.Testing;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>A charge in hand on the client (ADR-229 D3): what is shown on the aimed tile, and which press is sent.</summary>
public sealed class ChargeAimingTests : IDisposable
{
    private const int Width = 1280;
    private const int Height = 720;
    private const float Tile = 32f;

    private static readonly Vector2 s_hero = new(Tile / 2f);

    private readonly IWorldSession _session = QuietWorld.For<IWorldSession>();
    private readonly IChargeSession _charges = Substitute.For<IChargeSession>();
    private readonly HudState _state = new();
    private readonly HudOverlay _hud;
    private readonly WorldInteractionInput _input;

    public ChargeAimingTests()
    {
        ChunkWorld2D world = new(new ProceduralWorldGenerator(11UL), tileSize: Tile);
        for (int y = -3; y <= 3; y++)
        {
            for (int x = -3; x <= 4; x++)
            {
                world.LayTile(x, y, new MapTile(BiomeKind.LushPlains, 0.5f, 0.5f, 0.5f, false, 0));
                _ = world.Chunks.GetOrCreate(Chunk2D.ToChunkCoord(x), Chunk2D.ToChunkCoord(y)).Props.RemoveAll(static _ => true);
            }
        }

        // Rock on the tile one step down.
        world.LayTile(0, 1, new MapTile(BiomeKind.LushPlains, 0.5f, 0.5f, 0.5f, true, 0));

        SyncedItemCatalog items = new();
        items.Apply(ShippedConfig.Catalog("items", "recipes", "enhancement", "repair")).Should().BeTrue();
        _session.Items.Returns(items);
        _session.WorldKind.Returns(Carbon.Contracts.Common.Worlds.WorldKind.Overworld);
        _session.WorldId.Returns("skyhaven");
        _session.ChunkWorld.Returns(world);
        _session.TryGetChunkWorld().Returns(world);
        _session.LocalPlayerInterpolatedPosition.Returns(s_hero);
        _session.Hazards.Charges.Returns(_charges);
        _session.TryTriggerPrimaryAction(default).ReturnsForAnyArgs(true);
        this.Hold("small_charge");
        _hud = new HudOverlay(_session, Substitute.For<IGraphicsDevice>(), new HudStores(string.Empty, TestMachine.Resources), Substitute.For<IVectorArtLibrary>(), _state);
        _state.IsVisible = false;
        _input = new WorldInteractionInput(
            _session,
            _hud,
            Interactions.Controller(_session),
            new TraderSearch(_session, _session, _session.Trading),
            Interactions.Opener(_session, _hud));
    }

    public void Dispose()
    {
        _hud.Dispose();
        (_session as IDisposable)?.Dispose();
    }

    [Fact]
    public void APressOnATileThatTakesIt_IsSent_AndTheTileIsRemembered()
    {
        Vector2 aim = new((2f * Tile) + 3f, 5f);

        this.Press(aim);

        _session.Received(1).TryTriggerPrimaryAction(aim);
        _charges.Received(1).Asked(new Vector2(2.5f * Tile, 0.5f * Tile));
    }

    [Theory]
    [InlineData(3, 0, "hud.charge.too_far")]
    [InlineData(0, 1, "hud.charge.no_room")]
    [InlineData(0, 2, "hud.charge.behind_wall")]
    public void APressOnATileThatTakesNone_SaysWhy_AndSendsNothing(int x, int y, string key)
    {
        this.Press(new Vector2((x + 0.5f) * Tile, (y + 0.5f) * Tile));

        _session.DidNotReceiveWithAnyArgs().TryTriggerPrimaryAction(default);
        _charges.DidNotReceiveWithAnyArgs().Asked(default);
        _hud.Toasts.Count.Should().Be(1);
        _hud.Toasts.DisplayText(0).Should().Be(GameText.Get(key)).And.NotBe(key, "the words must exist");
    }

    [Theory]
    [InlineData(2, 0, false)]
    [InlineData(3, 0, true)]
    [InlineData(0, 1, true)]
    public void TheAimedTile_IsShown_AndMarkedWhereItTakesNone(int x, int y, bool refused)
    {
        ChargeAim aim = this.Look(new Vector2((x + 0.5f) * Tile, (y + 0.5f) * Tile));

        aim.Should().Be(new ChargeAim(IsShown: true, refused, x, y, 1.5f));
    }

    [Fact]
    public void InATown_TheTileIsMarkedAsRefused()
    {
        _session.WorldKind.Returns(Carbon.Contracts.Common.Worlds.WorldKind.TownHub);

        this.Look(s_hero).IsRefused.Should().BeTrue();
    }

    [Fact]
    public void NothingIsShown_WhileTheOwnChargeBurns_OrWithoutOneInHand()
    {
        _charges.IsOwnBurning.Returns(true);
        this.Look(s_hero).IsShown.Should().BeFalse();

        _charges.IsOwnBurning.Returns(false);
        this.Hold("bread");
        this.Look(s_hero).IsShown.Should().BeFalse();
    }

    [Fact]
    public void NothingIsShown_WhileTheHeroIsDown()
    {
        _session.Death.IsDown.Returns(true);

        this.Look(s_hero).IsShown.Should().BeFalse();
    }

    private ChargeAim Look(Vector2 aim) => _input.ChargeAimAt(new Vector2(640f, 360f), aim, Width, Height);

    private void Press(Vector2 aim)
    {
        DesktopInputFrame press = default(DesktopInputFrame) with
        {
            MouseScreenPosition = new Vector2(640f, 360f),
            AttackPressed = true,
            AttackDown = true,
            LeftClickPressed = true,
        };
        _input.Hear(in press);
        _input.Handle(in press, aim, Width, Height);
    }

    private void Hold(string code)
    {
        ItemSlot slot = new(_session.Items.Rules.ItemCatalog.ResolveId(code), 5);
        _session.SelectedHotbarSlot.Returns((byte)0);
        _session.GetInventorySlot(0).Returns(slot);
    }
}
