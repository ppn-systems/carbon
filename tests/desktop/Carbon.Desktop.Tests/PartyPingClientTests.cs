// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Linq;
using System.Numerics;
using Carbon.Contracts.Social;
using Carbon.Contracts.Social.S2C;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Abstractions.World.Parties;
using Carbon.Desktop.Gameplay.Input;
using Carbon.Desktop.Gameplay.Interaction;
using Carbon.Desktop.Gameplay.Trade;
using Carbon.Desktop.Hud;
using Carbon.Desktop.Input;
using Carbon.Desktop.Networking.Parties;
using Carbon.Desktop.Scenes;
using Carbon.Desktop.VectorArt;
using Carbon.Graphics.OpenGL.Abstractions;
using Carbon.Maps.Generators;
using Carbon.Maps.Streaming;
using Carbon.Testing;
using Carbon.Desktop.Tests.Fakes;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>Party pings on the client (ADR-122 D5): what is shown, for how long, and which clicks send one.</summary>
public sealed class PartyPingClientTests : IDisposable
{
    private const int Width = 1280;
    private const int Height = 720;

    private readonly ManualClock _clock = new();
    private readonly PartySession _party;
    private readonly IWorldSession _session = QuietWorld.For<IWorldSession>();
    private readonly IPartySession _sent = Substitute.For<IPartySession>();
    private readonly HudUiState _state = new();
    private readonly HudOverlayRenderer _hud;
    private readonly WorldInteractionInput _input;

    public PartyPingClientTests()
    {
        _party = new PartySession(Outbox.Offline, _clock);
        using PartyStatus status = new() { Names = ["An", "Binh"], Online = [true, true] };
        _party.OnStatus(status);

        ChunkWorld2D world = new(new ProceduralWorldGenerator(11UL), tileSize: 32f);
        _session.ChunkWorld.Returns(world);
        _session.Parties.Returns(_sent);
        _hud = new HudOverlayRenderer(Substitute.For<IGraphicsDevice>(), string.Empty,
            Substitute.For<IVectorArtLibrary>(), _state);
        _hud.Settings.Display.ShowMinimap = true;
        _input = new WorldInteractionInput(
            _session,
            _hud,
            new InventoryInputController(_session),
            new InteractionController(_session),
            new TradeInteraction(_session, _hud, new DesktopOptions(), static (in _) => false, static () => false, static () => { }, _clock),
            new InteractionWindows(_session, _hud, static () => false, openBountyBoard: null));
    }

    public void Dispose()
    {
        _hud.Dispose();
        (_session as IDisposable)?.Dispose();
    }

    [Fact]
    public void APing_IsShownForFifteenSeconds_OnePerSender()
    {
        this.Receive("An", 1, PartyPingKind.Go);
        _clock.Advance(TimeSpan.FromSeconds(5));
        this.Receive("Binh", 2, PartyPingKind.Loot);
        this.Receive("An", 3, PartyPingKind.Danger);

        _party.Pings.Select(p => (p.SenderName, p.TileX, p.Kind))
            .Should().Equal(("Binh", 2, PartyPingKind.Loot), ("An", 3, PartyPingKind.Danger));
        _party.PingSerial.Should().Be(3U, "each ping sounds once");

        _clock.Advance(TimeSpan.FromSeconds(14.9));
        _party.Pings.Should().HaveCount(2);
        _clock.Advance(TimeSpan.FromSeconds(0.1));
        _party.Pings.Should().BeEmpty();
    }

    [Fact]
    public void Pings_GoWithTheParty_AndNonsenseIsNotShown()
    {
        this.Receive("An", 1, PartyPingKind.None);
        this.Receive(string.Empty, 1, PartyPingKind.Go);
        _party.Pings.Should().BeEmpty();

        this.Receive("An", 1, PartyPingKind.Go);
        using PartyStatus gone = new() { Names = [], Online = [] };
        _party.OnStatus(gone);

        _party.Pings.Should().BeEmpty();
        _party.TryPing(1, 1, PartyPingKind.Go).Should().BeFalse("there is no party to tell");
    }

    [Theory]
    [InlineData(PartyPingKind.Go)]
    [InlineData(PartyPingKind.Danger)]
    public void AClickWithThePingKeyHeld_PingsTheTileUnderTheCursor_AndDoesNothingElse(PartyPingKind kind)
    {
        DesktopInputFrame click = Frame(new Vector2(640f, 360f)) with { LeftClickPressed = true, PingHeld = true, PingKind = kind };

        // With the HUD hidden its hit tests stay out of the way of the substituted world.
        _state.IsVisible = false;
        _input.Handle(in click, new Vector2((5 * 32) + 3f, (-2 * 32) + 1f), Width, Height);

        _sent.Received(1).TryPing(5, -2, kind);
        _session.DidNotReceiveWithAnyArgs().TryTriggerPrimaryAction(default, out _);
    }

    [Fact]
    public void APingBoundToAMouseButton_PingsOnItsPressAlone()
    {
        DesktopInputFrame press = Frame(new Vector2(640f, 360f)) with { PingPressed = true, PingKind = PartyPingKind.Go };

        _state.IsVisible = false;
        _input.Handle(in press, new Vector2((3 * 32) + 1f, (4 * 32) + 1f), Width, Height);

        _sent.Received(1).TryPing(3, 4, PartyPingKind.Go);
    }

    [Fact]
    public void AMiddleClickOnTheRadar_PingsTheTileThere()
    {
        Vector2 onRadar = Enumerable.Range(0, Height / 8).SelectMany(y => Enumerable.Range(0, Width / 8).Select(x => new Vector2(x * 8, y * 8)))
            .First(p => _hud.MinimapPanel.TryGetMinimapTile(p, Width, out _, out _));
        DesktopInputFrame click = Frame(onRadar) with { MiddleClickPressed = true, PingKind = PartyPingKind.Go };

        _input.Handle(in click, Vector2.Zero, Width, Height);
        DesktopInputFrame elsewhere = Frame(new Vector2(640f, 360f)) with { MiddleClickPressed = true };
        _input.Handle(in elsewhere, Vector2.Zero, Width, Height);

        _sent.ReceivedWithAnyArgs(1).TryPing(default, default, default);
    }

    [Fact]
    public void TheWorldMap_GivesTheTileUnderTheCursor_OnlyOverItsTerrain()
    {
        _hud.State.Windows.Open(_hud.WorldMapWindow);
        _hud.WorldMapWindow.Map.Camera.Place(new Vector2(100f, -40f));

        _hud.WorldMapWindow.TryGetTileAt(new Vector2(0f, 0f), Width, Height, out _, out _).Should().BeFalse();
        bool centre = _hud.WorldMapWindow.TryGetTileAt(new Vector2(560f, 370f), Width, Height, out int x, out int y);

        centre.Should().BeTrue();
        x.Should().BeInRange(0, 200);
        y.Should().BeInRange(-140, 60);
    }

    [Fact]
    public void AMiddleClickOnTheWorldMap_PingsTheTileThere()
    {
        _hud.State.Windows.Open(_hud.WorldMapWindow);
        _hud.WorldMapWindow.Map.Camera.Place(new Vector2(100f, -40f));
        Vector2 onTerrain = new(560f, 370f);
        _hud.WorldMapWindow.TryGetTileAt(onTerrain, Width, Height, out int x, out int y).Should().BeTrue();
        WorldModalInputRouter router = new(
            _session, _hud, _state, new InventoryInputController(_session), new DesktopOptions(), null!, static _ => { }, static _ => { });
        DesktopInputFrame click = Frame(onTerrain) with { MiddleClickPressed = true, PingKind = PartyPingKind.Danger };

        router.HandleWorldMapModalInput(in click, Width, Height);

        _sent.Received(1).TryPing(x, y, PartyPingKind.Danger);
    }

    private static DesktopInputFrame Frame(Vector2 mouse) => default(DesktopInputFrame) with { MouseScreenPosition = mouse };

    private void Receive(string sender, int tileX, PartyPingKind kind)
    {
        using PartyPingShown packet = new() { SenderName = sender, TileX = tileX, TileY = 0, Kind = kind };
        _party.OnPing(packet);
    }
}
