// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.App.Abstractions.Catalogs;
using Carbon.App.Abstractions.Connection;
using Carbon.App.Audio;
using Carbon.App.Audio.Environment;
using Carbon.App.Hud.Composition;
using Carbon.App.Hud.Elements;
using Carbon.App.VectorArt;
using Carbon.Contracts.Maps.Building;
using Carbon.App.Gameplay.Audio;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Graphics.OpenGL.Abstractions;
using Carbon.Items.Containers;
using Carbon.Maps.Biomes;
using Carbon.Maps.Building;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Generators;
using Carbon.Maps.Streaming;
using Carbon.Testing;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>
/// What the hero hears of the structures around: a door when that door moves and a furnace while it burns, each from
/// where it stands.
/// </summary>
public sealed class WorldSoundProbeTests : IDisposable
{
    private const float Frame = 0.05f;
    private const int HeroX = 20;
    private const int HeroY = 20;

    private readonly NamedAudio _sound = NamedAudio.Create();
    private readonly SubstituteWorldSession _session = new();
    private readonly ChunkWorld2D _world = new(new ProceduralWorldGenerator(1337UL));
    private readonly WorldSoundProbe _probe;
    private readonly HudState _hud = new();
    private readonly WorldSoundDirector _director;
    private Vector2 _hero;

    public WorldSoundProbeTests()
    {
        _director = new WorldSoundDirector(_sound.Audio);
        _session.Inner.ChunkWorld.Returns(_world);
        this.StandAt(HeroX, HeroY);
        _probe = new WorldSoundProbe(_session);
    }

    [Fact]
    public void Windows_OpeningSwitchingAndClosing_AreEachHeardOnce()
    {
        using HudOverlay hud = new(QuietWorld.Session(), Substitute.For<IGraphicsDevice>(), new HudStores(string.Empty, TestMachine.Resources), Substitute.For<IVectorArtLibrary>(), _hud);
        this.Look();
        _sound.Started.Clear();

        _hud.Windows.Open(hud.ForgeWindow);
        this.Look();
        this.Look();
        _sound.Started.Should().Equal("open");

        _hud.Windows.Open(hud.CodexWindow);
        this.Look();
        _sound.Started.Should().Equal(["open", "open"], "another window takes the place of the open one");

        _hud.Windows.CloseAll();
        this.Look();
        _sound.Started.Should().Equal("open", "open", "close");
    }

    [Fact]
    public void Read_TraderOpen_IsTrueOnlyWhileTheTradeWindowIsOnTop()
    {
        using HudOverlay hud = new(QuietWorld.Session(), Substitute.For<IGraphicsDevice>(), new HudStores(string.Empty, TestMachine.Resources), Substitute.For<IVectorArtLibrary>(), _hud);

        _hud.Windows.Open(hud.TradeWindow);
        WorldSoundFrame trading = this.Read();
        _hud.Windows.Open(hud.SettingsWindow);
        WorldSoundFrame covered = this.Read();

        trading.Results.Trader.Should().BeTrue();
        covered.Results.Trader.Should().BeFalse("Settings stands above the trader's window");
        covered.Results.Open.Should().BeTrue();
    }

    [Fact]
    public void WalkingPastAnOpenDoor_IsSilent()
    {
        this.Build(HeroX, HeroY + 1, DoorState.Open);

        for (int x = HeroX - 9; x <= HeroX + 9; x++)
        {
            this.StandAt(x, HeroY);
            this.Look();
        }

        this.Heard().Should().Be(0);
    }

    [Fact]
    public void ADoorHeldOpenAndShutAgain_IsHeardFromWhereItStands()
    {
        this.Build(HeroX + 3, HeroY, DoorState.Closed);
        this.Look();

        this.Set(HeroX + 3, HeroY, DoorState.HoldOpen);
        this.Look();
        this.Set(HeroX + 3, HeroY, DoorState.Closed);
        this.Look();

        _sound.Count("door_open").Should().Be(1);
        _sound.Count("door_close").Should().Be(1);
        _sound.Pans.Should().OnlyContain(pan => pan > 0f, "the door is to the right of the hero");
    }

    [Fact]
    public void OneDoorOpensAsAnotherShuts_BothAreHeard()
    {
        this.Build(HeroX - 2, HeroY, DoorState.Open);
        this.Build(HeroX + 2, HeroY, DoorState.Closed);
        this.Look();

        this.Set(HeroX - 2, HeroY, DoorState.Closed);
        this.Set(HeroX + 2, HeroY, DoorState.Open);
        this.Look();

        _sound.Count("door_open").Should().Be(1);
        _sound.Count("door_close").Should().Be(1);
    }

    [Fact]
    public void ADoorBuiltOrBrokenOpen_IsSilent()
    {
        this.Look();

        this.Build(HeroX + 1, HeroY, DoorState.Open);
        this.Look();
        _world.Buildings.TryDemolishStructure(HeroX + 1, HeroY);
        this.Look();

        this.Heard().Should().Be(0);
    }

    [Fact]
    public void TheFirstLookInAWorld_IsSilent()
    {
        this.Build(HeroX + 1, HeroY, DoorState.Closed);
        this.Look();

        _session.WorldId = "rift";
        this.Set(HeroX + 1, HeroY, DoorState.Open);
        this.Look();

        this.Heard().Should().Be(0);
    }

    [Fact]
    public void ALitFurnace_IsHeardWhereItBurns_WithItsWindowClosed()
    {
        this.Furnace(HeroX - 5, HeroY, lit: true);
        this.Furnace(HeroX + 2, HeroY, lit: true);

        this.Look();
        this.Look();

        _sound.Count("furnace_loop").Should().Be(1);
        _sound.Pans.Should().ContainSingle().Which.Should().BePositive("the nearer furnace is to the right");
    }

    [Fact]
    public void AFurnace_FallsSilent_WhenItsFireGoesOut()
    {
        this.Furnace(HeroX + 2, HeroY, lit: false);
        this.Look();
        _sound.Count("furnace_loop").Should().Be(0, "a cold furnace is silent");

        _world.Buildings.SetFurnaceLit(HeroX + 2, HeroY, lit: true, out _);
        this.Look();
        _world.Buildings.SetFurnaceLit(HeroX + 2, HeroY, lit: false, out _);
        this.Look();

        _sound.Count("furnace_loop").Should().Be(1);
        _sound.VoicesStopped.Should().Be(1);
    }

    [Fact]
    public void ALitFurnace_OutOfReach_IsSilent()
    {
        this.Furnace(HeroX + FireSearch.RadiusTiles + 1, HeroY, lit: true);

        this.Look();

        _sound.Count("furnace_loop").Should().Be(0);
    }

    [Fact]
    public void AShaft_IsHeardAsWind_WhileItIsNear()
    {
        _world.Buildings.ForcePlaceStructure(HeroX + 3, HeroY, StructureKind.DeepShaft);

        this.Look();
        this.Look();
        _sound.Count("sky").Should().Be(1, "one wind, kept while the shaft is near");
        _sound.Pans.Should().OnlyContain(pan => pan > 0f, "the shaft is to the right of the hero");

        this.StandAt(HeroX - FireSearch.RadiusTiles, HeroY);
        this.Look();
        _sound.VoicesStopped.Should().Be(1);
    }

    [Theory]
    [InlineData(SessionLinkState.Online, false)]
    [InlineData(SessionLinkState.Reconnecting, true)]
    public void Read_TheLink_IsSeveredWhileItIsNotUp(SessionLinkState link, bool severed)
    {
        _session.Inner.LinkState.Returns(link);

        this.Read().Around.Severed.Should().Be(severed);
    }

    [Theory]
    [InlineData(BoatStage.Rowing, true)]
    [InlineData(0U, false)]
    public void Read_ABoatInHandOnOpenWater_IsAboard(uint held, bool aboard)
    {
        _session.Inner.Items.Returns(new SyncedItemCatalog());
        _session.Inventory[0] = held == 0U ? ItemSlot.Empty : new ItemSlot(held, 1);
        _session.Inner.GetInventorySlot(0).Returns(_session.Inventory[0]);
        this.StandOnOpenWater();

        this.Read().Stance.Aboard.Should().Be(aboard);
    }

    [Fact]
    public void Rain_is_softer_under_a_roof()
    {
        this.House();
        this.StandAt(HeroX - 6, HeroY);
        float open = this.RainGain();

        this.StandAt(HeroX, HeroY);
        float roofed = this.RainGain();
        this.StandAt(HeroX - 6, HeroY);
        float outAgain = this.RainGain();

        roofed.Should().BeApproximately(open * 0.2f / 0.55f, 0.001f);
        outAgain.Should().Be(open, "a step out of the door brings the rain back");
    }

    [Fact]
    public void Snow_is_not_heard_as_rain()
    {
        this.StandInSnow();

        this.Look(rain: 0.8f);

        _sound.Count("rain").Should().Be(0);
    }

    public void Dispose()
    {
        ((IAsyncDisposable)_session).DisposeAsync().AsTask().GetAwaiter().GetResult();
        _sound.Dispose();
    }

    [Fact]
    public void Look_DoorsMovingEveryTime_AllocatesNothing()
    {
        DoorSounds doors = new();
        this.Build(HeroX + 1, HeroY, DoorState.Closed);
        BuildingGrid opened = new ChunkWorld2D(new ProceduralWorldGenerator(1337UL)).Buildings;
        opened.ForcePlaceStructure(HeroX + 1, HeroY, StructureKind.WoodDoor);
        opened.SetDoorState(HeroX + 1, HeroY, DoorState.Open, out _);

        AllocationResult window = AllocationProbe.Measure(400, warmupIterations: 400, i =>
            doors.Look(i % 2 == 0 ? _world.Buildings : opened, HeroX, HeroY, _world.TileSize, "overworld"));

        window.Bytes.Should().Be(0, $"the doors are looked at every frame ({window})");
    }

    // Stands where the hero is and returns how loud the rain is that starts there.
    private float RainGain()
    {
        _sound.Started.Clear();
        _sound.Gains.Clear();
        this.Look(rain: 0.8f);
        _sound.Started.Should().Equal("rain_loop");
        return _sound.Gains[0];
    }

    private void House()
    {
        for (int y = -2; y <= 2; y++)
        {
            for (int x = -3; x <= 3; x++)
            {
                bool wall = Math.Abs(x) == 3 || Math.Abs(y) == 2;
                _world.Buildings.ForcePlaceStructure(HeroX + x, HeroY + y, wall ? StructureKind.WoodWall : StructureKind.WoodFloor);
            }
        }

        _world.Buildings.Roofs.IsRoofedAt(HeroX, HeroY).Should().BeTrue();
    }

    private void StandInSnow()
    {
        for (int x = 0; x < 20000; x += 8)
        {
            this.StandAt(x, HeroY);
            if (_world.Chunks.LoadTile(x, HeroY).Biome is BiomeKind.FrozenTundra or BiomeKind.AlpinePeaks)
            {
                return;
            }
        }

        throw new InvalidOperationException("no snow on the way east");
    }

    private void StandOnOpenWater()
    {
        for (int x = 0; x < 2000; x++)
        {
            this.StandAt(x, HeroY);
            if (_world.Physics.FloatsHull(_hero))
            {
                return;
            }
        }

        throw new InvalidOperationException("no open water on the way east");
    }

    private int Heard() => _sound.Count("door_");

    private void StandAt(int tileX, int tileY)
    {
        _hero = new Vector2((tileX + 0.5f) * _world.TileSize, (tileY + 0.5f) * _world.TileSize);
        _session.Inner.LocalPlayerInterpolatedPosition.Returns(_hero);
    }

    private void Build(int tileX, int tileY, DoorState state)
    {
        _world.Buildings.ForcePlaceStructure(tileX, tileY, StructureKind.WoodDoor);
        _world.Buildings.SetDoorState(tileX, tileY, state, out _);
    }

    private void Furnace(int tileX, int tileY, bool lit)
    {
        _world.Buildings.ForcePlaceStructure(tileX, tileY, StructureKind.Furnace);
        _world.Buildings.SetFurnaceLit(tileX, tileY, lit, out _);
    }

    private void Set(int tileX, int tileY, DoorState state) =>
        _world.Buildings.SetDoorState(tileX, tileY, state, out _).Should().BeTrue();

    private WorldSoundFrame Read(float rain = 0f) => _probe.Read(_hud, _hero, night: false, rain);

    private void Look(float rain = 0f)
    {
        WorldSoundFrame frame = this.Read(rain);
        _director.Update(frame, [], Frame);
        _sound.Audio.Update(Frame);
    }
}
