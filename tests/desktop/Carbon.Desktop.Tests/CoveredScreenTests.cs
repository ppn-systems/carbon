// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.App.Abstractions.Configuration;
using Carbon.App.Abstractions.Configuration.Input;
using Carbon.App.Abstractions.Configuration.Profiles;
using Carbon.App.Abstractions.Configuration.Servers;
using Carbon.App.Abstractions.Identity;
using Carbon.App.Abstractions.Session;
using Carbon.App.Abstractions.Singleplayer;
using Carbon.App.Abstractions.World.Activities;
using Carbon.App.Abstractions.World.Social;
using Carbon.App.Abstractions.World.Views;
using Carbon.App.Hud.Composition;
using Carbon.App.Hud.Elements;
using Carbon.App.Hud.Social.GuildWars;
using Carbon.App.Hud.Windows.Menus;
using Carbon.App.Hud.Windows.Stations;
using Carbon.Contracts.Common.Worlds;
using Carbon.Contracts.Entities.Pets;
using Carbon.Contracts.Items.Forge;
using Carbon.Contracts.Social.GuildWars;
using Carbon.App.Menu;
using Carbon.App.Scenes;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Graphics.Batching.Camera;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.OpenGL.Device;
using Carbon.Graphics.Scenes.Abstractions;
using Carbon.Graphics.Windowing.Abstractions;
using Carbon.Graphics.Windowing.Input;
using Carbon.Maps.Generators;
using Carbon.Maps.Streaming;
using Carbon.Testing;
using FluentAssertions;
using NSubstitute;
using Silk.NET.OpenGL;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>What is not on the screen takes no key and no time (prompt 301). The HUD is drawn, so it needs a GPU.</summary>
public sealed class CoveredScreenTests : IDisposable
{
    private const int Width = 1280;
    private const int Height = 720;

    // The longest step the flight takes in one frame.
    private const float FlightStep = 1f / 15f;

    private static readonly Vector2 s_ground = new(640f, 250f);

    private readonly SubstituteWorldSession _fake = new();

    // What each frame is stepped and painted from: a substitute session serves too little to draw. The elements of the HUD
    // hold the ports of the substitute, which they were built with.
    private readonly StillWorld _shown = new();
    private readonly IWorldSession _session;
    private readonly IInputState _input = Substitute.For<IInputState>();
    private readonly ISceneDirector _scenes = Substitute.For<ISceneDirector>();
    private readonly ILocalWorld _localWorld = Substitute.For<ILocalWorld>();
    private readonly GL _gl;
    private readonly GraphicsDevice _gpu;
    private readonly SpriteBatch _batch;
    private readonly SceneContext _context;
    private readonly MenuFlow _flow;
    private readonly WorldGameplayScene _scene;
    private KeyboardSnapshot _keyboard = new(new bool[512], new bool[512]);
    private MouseSnapshot _mouse = new(Vector2.Zero, Vector2.Zero, Vector2.Zero, new bool[8], new bool[8]);

    public CoveredScreenTests()
    {
        _gl = HeadlessGl.Create();
        _gpu = new GraphicsDevice(_gl);
        _batch = new SpriteBatch(_gpu);
        _session = _fake.Inner;
        ChunkWorld2D world = new(new ProceduralWorldGenerator(1337UL));
        _session.IsReady.Returns(true);
        _session.ChunkWorld.Returns(world);
        _session.WorldSeed.Returns(1337UL);
        _session.LocalPlayerInterpolatedPosition.Returns(world.SpawnWorldPosition);
        _session.RemoteEntities.Returns(new List<RemoteEntityView>());
        _session.Items.Returns(_shown.Items);
        _session.Foods.Returns(_shown.Foods);
        _session.Races.Returns(_shown.Races);
        _input.Keyboard.Returns(_ => _keyboard);
        _input.Mouse.Returns(_ => _mouse);
        IGameWindow window = Substitute.For<IGameWindow>();
        window.Width.Returns(Width);
        window.Height.Returns(Height);
        window.Input.Returns(_input);
        window.Device.Returns(_gpu);
        _context = new SceneContext(window, new Camera2D(Width, Height), _scenes);
        _flow = new MenuFlowBuilder
        {
            Files = PlayerFiles.InMemory(),
            Session = _fake,
            Options = new DesktopOptions(TestMachine.Paths(), TestMachine.Resources) { Paths = new(TestMachine.NewPlayerFolder(), TestMachine.FindModsFolder) { MapsDirectory = string.Empty } },
            Camera = new Camera2D(Width, Height),
            Accounts = Substitute.For<IRememberedAccountStore>(),
            Servers = ServerDirectory.FromIni(null, "127.0.0.1", 7777),
            Worlds = Substitute.For<ILocalWorldStore>(),
            LocalWorld = _localWorld,
        }.Build();
        _scene = new WorldGameplayScene(_flow);
        _scene.Load(_context);
        _scene.Enter(_context);
        this.Draw();
    }

    private HudUiState Hud => _scene.HudState;

    private HudOverlayRenderer Renderer => _scene.HudRenderer!;

    public void Dispose()
    {
        _scene.Dispose();
        _batch.Dispose();
        _gpu.Dispose();
        _gl.Dispose();
        _flow.Dispose();
        _scenes.Dispose();
        ((IAsyncDisposable)_fake).DisposeAsync().AsTask().GetAwaiter().GetResult();
        _localWorld.DisposeAsync().AsTask().GetAwaiter().GetResult();
    }

    [Theory]
    [InlineData(GameAction.Inventory)]
    [InlineData(GameAction.Craft)]
    [InlineData(GameAction.Map)]
    [InlineData(GameAction.Social)]
    [InlineData(GameAction.Quests)]
    [InlineData(GameAction.Codex)]
    [InlineData(GameAction.Pets)]
    public void AWindow_OpenedByItsKey_ClosesTheNameMenu_SoOneEscapeClosesTheWindow(GameAction action)
    {
        this.Hud.Chat.Menu.Open("Ann", new Vector2(100f, 100f));

        this.Press((Key)_scene.Settings.Keys.Bindings[action].Key);
        this.Draw();
        this.Renderer.State.Windows.HasOpen.Should().BeTrue();
        this.Press(Key.Escape);
        this.Draw();

        this.Renderer.State.Windows.HasOpen.Should().BeFalse("one Escape closes the window");
        this.Hud.Chat.Menu.IsOpen.Should().BeFalse("nothing returns behind it");
    }

    [Theory]
    [InlineData(nameof(SettingsWindow))]
    [InlineData(nameof(RepairWindow))]
    [InlineData(nameof(SocialWindow))]
    public void AWindow_OpenedWithoutAKey_ClosesTheNameMenu(string kind)
    {
        this.Hud.Chat.Menu.Open("Ann", new Vector2(100f, 100f));

        if (kind == nameof(RepairWindow))
        {
            this.Renderer.RepairWindow.Open(RepairVenue.Blacksmith);
        }
        else if (kind == nameof(SocialWindow))
        {
            this.Renderer.State.Windows.Open(this.Renderer.SocialWindow);
        }
        else
        {
            this.Renderer.OpenSettings();
        }

        this.Draw();

        this.Hud.Chat.Menu.IsOpen.Should().BeFalse();
    }

    [Fact]
    public void ALine_ThatArrivesUnderAWindow_StaysUnread()
    {
        this.Hud.Chat.Menu.Open("Ann", new Vector2(100f, 100f));
        this.Press((Key)_scene.Settings.Keys.Bindings[GameAction.Inventory].Key);
        this.Draw();

        this.Hud.Chat.Add(new Carbon.App.Abstractions.Chat.ChatLine { Channel = Contracts.Social.Chat.ChatChannel.World, SenderName = "Bo", Text = "hello" });
        this.Frame();

        this.Hud.Chat.Log.Unread(Carbon.App.Abstractions.Chat.ChatTab.World).Should().Be(1);
    }

    [Fact]
    public void Flight_TakesNoStepNoPressNoKeyAndNoButton_WhileTheSessionGoesOn()
    {
        GuildWarView war = new(
            GuildWarPhase.SignUp, default, "Wolves", "WLF", false, false, default, 0, 0, 0, 0, default, default, default, 0,
            DateTimeOffset.MaxValue, null, DateTimeOffset.MaxValue);
        _session.GuildWars.Current.Returns(war);
        RectangleF button = GuildWarWidget.ButtonRect(Width, war);
        this.FlyToTown();
        _session.ClearReceivedCalls();

        this.Hold(Key.W, wasDown: false);
        this.Click(s_ground);
        this.Click(new Vector2(button.X + (button.Width * 0.5f), button.Y + (button.Height * 0.5f)));
        this.Press(Key.Number3);
        this.Press((Key)_scene.Settings.Keys.Bindings[GameAction.Inventory].Key);
        this.Renderer.State.Windows.HasOpen.Should().BeFalse("a window key opens nothing");
        this.Press(Key.Escape);
        this.Renderer.State.Windows.HasOpen.Should().BeFalse("Escape opens no menu");

        _session.Bag.DidNotReceiveWithAnyArgs().SelectHotbarSlot(default);
        _session.DidNotReceiveWithAnyArgs().TryTriggerPrimaryAction(default);
        _session.GuildWars.ReceivedCalls().Should().NotContain(static c => c.GetMethodInfo().Name.StartsWith("Try", StringComparison.Ordinal));
        _session.Received(6).Update(Arg.Any<double>(), Vector2.Zero, false, false);
    }

    [Fact]
    public void Flight_GivesTheWorldBackAsTheSweepStarts_ToAHeldDirectionAndNoOldPress()
    {
        this.FlyToTown();
        this.Click(s_ground);
        this.HoldAttack(Key.W, wasDown: false);
        this.Fly(26);
        _session.DidNotReceiveWithAnyArgs().TryTriggerPrimaryAction(default);
        _session.ClearReceivedCalls();
        this.HoldAttack(Key.W);
        _session.Received().Update(Arg.Any<double>(), Vector2.Zero, false, false);

        this.Fly(2);
        _session.ClearReceivedCalls();
        this.HoldAttack(Key.W);
        this.HoldAttack(Key.W);

        _session.Received(2).Update(Arg.Any<double>(), Arg.Is<Vector2>(move => move.Y < 0f), false, false);
        _session.DidNotReceiveWithAnyArgs().TryTriggerPrimaryAction(default);
    }

    [Fact]
    public void HiddenHud_ChangeOfWorld_PlaysNoFlightLater()
    {
        this.Press(Key.F1);
        this.GoToTown();
        this.Draw();

        this.Press(Key.F1);
        this.Draw();
        _session.ClearReceivedCalls();
        this.Hold(Key.W, wasDown: false);

        _session.Received().Update(Arg.Any<double>(), Arg.Is<Vector2>(move => move.Y < 0f), false, false);
    }

    [Fact]
    public void HidingTheHud_EndsTheFlight()
    {
        this.FlyToTown();

        this.Press(Key.F1);
        this.Draw();
        _session.ClearReceivedCalls();
        this.Hold(Key.W, wasDown: false);
        this.Draw();
        this.Press(Key.F1);
        this.Draw();
        this.Hold(Key.W);

        _session.Received(2).Update(Arg.Any<double>(), Arg.Is<Vector2>(move => move.Y < 0f), false, false);
    }

    [Fact]
    public void ANotice_ThatRanOutWhileTheHudWasHidden_DoesNotShow_AndOneThatDidNotHasItsRest()
    {
        this.Renderer.Toasts.Push("short");
        float whole = this.Renderer.Toasts.RemainingSeconds(0);
        this.Press(Key.F1);
        this.Draw(whole - 1f);
        this.Renderer.Toasts.RemainingSeconds(0).Should().BeApproximately(1f, 0.001f);

        this.Draw(2f);
        this.Press(Key.F1);
        this.Draw();

        this.Renderer.Toasts.Count.Should().Be(0);
    }

    [Fact]
    public void ANotice_WithTheHudShown_AgesOnceAFrame()
    {
        this.Renderer.Toasts.Push("short");
        float whole = this.Renderer.Toasts.RemainingSeconds(0);

        this.Draw(0.5f);

        this.Renderer.Toasts.RemainingSeconds(0).Should().BeApproximately(whole - 0.5f, 0.001f);
    }

    [Fact]
    public void APetResult_ThatCameWhileTheHudWasHidden_IsToldThen_AndDoesNotShowLater()
    {
        IPetSession pets = _session.Pets;
        pets.View.Returns(PetView.Empty);
        this.Press(Key.F1);
        this.Draw();

        pets.View.Returns(PetView.Empty with { Serial = 1, Result = PetResult.Fed });
        this.Draw();
        this.Renderer.Toasts.Count.Should().Be(1);
        this.Draw(30f);
        this.Press(Key.F1);
        this.Draw();

        this.Renderer.Toasts.Count.Should().Be(0);
    }

    private void GoToTown()
    {
        _shown.WorldId = "town";
        _shown.WorldKind = WorldKind.TownHub;
    }

    private void FlyToTown()
    {
        this.GoToTown();
        this.Draw();
    }

    private void Fly(int frames)
    {
        for (int i = 0; i < frames; i++)
        {
            this.Draw(FlightStep);
        }
    }

    // The HUD's part of a drawn frame, which is where the flight runs.
    private void Draw(float dt = 1f / 60f)
    {
        this.Renderer.Stepper.Update(_shown, Width, Height, dt);
        this.Renderer.Painter.Render(_shown, _batch, Width, Height, dt);
    }

    private void Frame()
    {
        _scene.Update(_context, 1.0 / 60.0);
        _keyboard = new KeyboardSnapshot(new bool[512], new bool[512]);
        _mouse = new MouseSnapshot(_mouse.Position, _mouse.Position, Vector2.Zero, new bool[8], new bool[8]);
    }

    private void Press(Key key) => this.Hold(key, wasDown: false);

    private void Hold(Key key, bool wasDown = true)
    {
        bool[] down = new bool[512];
        bool[] before = new bool[512];
        down[(int)key] = true;
        before[(int)key] = wasDown;
        _keyboard = new KeyboardSnapshot(down, before);
        this.Frame();
    }

    // The key held, and with it the left button on the ground where it was pressed.
    private void HoldAttack(Key key, bool wasDown = true)
    {
        bool[] down = new bool[8];
        down[(int)MouseButton.Left] = true;
        _mouse = new MouseSnapshot(s_ground, s_ground, Vector2.Zero, down, (bool[])down.Clone());
        this.Hold(key, wasDown);
    }

    private void Click(Vector2 at)
    {
        bool[] down = new bool[8];
        down[(int)MouseButton.Left] = true;
        _mouse = new MouseSnapshot(at, at, Vector2.Zero, down, new bool[8]);
        this.Frame();
    }
}
