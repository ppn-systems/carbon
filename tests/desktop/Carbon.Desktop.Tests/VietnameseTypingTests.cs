// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Desktop.Abstractions.Auction;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.Configuration.Servers;
using Carbon.Desktop.Abstractions.Configuration.Synced;
using Carbon.Desktop.Abstractions.Identity;
using Carbon.Desktop.Abstractions.Mail;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Hud.Composition;
using Carbon.Desktop.Menu;
using Carbon.Desktop.Scenes;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Graphics.Batching.Camera;
using Carbon.Graphics.Scenes.Abstractions;
using Carbon.Graphics.Scenes.Director;
using Carbon.Graphics.Windowing.Abstractions;
using Carbon.Graphics.Windowing.Input;
using Carbon.Maps.Generators;
using Carbon.Maps.Streaming;
using FluentAssertions;
using NSubstitute;
using Silk.NET.Input;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>
/// Unikey and EVKey replace a letter by sending Backspace and then the new one, several within one frame. These tests
/// drive the real <see cref="InputState"/> with those events and read what each kind of text field holds.
/// </summary>
[Collection("GameText")]
public sealed class VietnameseTypingTests : IDisposable
{
    // "dduowngf" in Telex: each '\b' is a Backspace the input method sends before the letter that replaces it.
    private const string Telex = "d\bđuo\b\bương\b\b\bờng";

    private readonly IInputContext _silk = Substitute.For<IInputContext>();
    private readonly IKeyboard _keyboard = Substitute.For<IKeyboard>();
    private readonly InputState _input;
    private readonly SubstituteWorldSession _fake = new();
    private readonly ISceneDirector _scenes = Substitute.For<ISceneDirector>();
    private readonly SceneContext _context;
    private readonly MenuFlow _flow;

    public VietnameseTypingTests()
    {
        _silk.Keyboards.Returns([_keyboard]);
        _silk.Mice.Returns([]);
        _input = new InputState(_silk);
        IWorldSession session = _fake.Inner;
        ChunkWorld2D world = new(new ProceduralWorldGenerator(1337UL));
        session.IsReady.Returns(true);
        session.ChunkWorld.Returns(world);
        session.WorldSeed.Returns(1337UL);
        session.LocalPlayerInterpolatedPosition.Returns(world.SpawnWorldPosition);
        session.RemoteEntities.Returns(new List<RemoteEntityView>());
        session.Items.Returns(new SyncedItemCatalog());
        IGameWindow window = Substitute.For<IGameWindow>();
        window.Width.Returns(1280);
        window.Height.Returns(720);
        window.Input.Returns(_input);
        _context = new SceneContext(window, new Camera2D(1280f, 720f), _scenes);
        _flow = new MenuFlowBuilder
        {
            Session = _fake,
            Options = new DesktopOptions(),
            Camera = new Camera2D(1280f, 720f),
            Accounts = Substitute.For<IRememberedAccountStore>(),
            Servers = ServerDirectory.FromIni(null, "127.0.0.1", 7777),
        }.Build();
    }

    public void Dispose()
    {
        _flow.Dispose();
        _input.Dispose();
        _silk.Dispose();
        _scenes.Dispose();
        ((IAsyncDisposable)_fake).DisposeAsync().AsTask().GetAwaiter().GetResult();
    }

    [Fact]
    public void MenuField_UnikeyTyping_ReadsTheWord()
    {
        using LanguageScene scene = new(_flow);
        scene.Enter(_context);
        scene.Page.SearchField.IsFocused = true;

        this.Type(Telex);

        scene.Page.SearchField.Text.Should().Be("đường");
    }

    [Fact]
    public void ChatLine_UnikeyTyping_ReadsTheWord()
    {
        using WorldGameplayScene scene = this.World();
        scene.HudState.Chat.BeginTypingOnTab();

        this.Type(Telex);
        scene.Update(_context, 1.0 / 60.0);

        scene.HudState.Chat.Draft.Text.Should().Be("đường");
    }

    [Fact]
    public void LetterAndAuctionSearch_UnikeyTyping_ReadTheWord()
    {
        using WorldGameplayScene scene = this.World();
        HudOverlayRenderer hud = scene.HudRenderer!;
        hud.MailWindow.Show(new MailContents(0, 0, [], 0L, 0L, 0, 0L));
        hud.MailWindow.View.Message.IsFocused = true;

        this.Type(Telex);

        hud.MailWindow.View.Message.Text.Should().Be("đường");

        hud.MailWindow.Show(null);
        hud.AuctionWindow.Show(new AuctionContents(default, 0, 0, [], [], []));
        hud.AuctionWindow.View.Name.IsFocused = true;

        this.Type(Telex);

        hud.AuctionWindow.View.Name.Text.Should().Be("đường");
    }

    [Fact]
    public void Backspace_AutoRepeatedKeyDown_DeletesOneLetter()
    {
        using LanguageScene scene = new(_flow);
        scene.Enter(_context);
        scene.Page.SearchField.IsFocused = true;
        this.Type("abc");

        this.Down(Key.Backspace);
        this.Down(Key.Backspace);
        this.Down(Key.Backspace);
        _input.Update();
        scene.Update(_context, 1.0 / 60.0);

        scene.Page.SearchField.Text.Should().Be("ab", "one press deletes one letter; holding is repeated by the field's own timer");

        for (int frame = 0; frame < 30; frame++)
        {
            _input.Update();
            scene.Update(_context, 1.0 / 60.0);
        }

        scene.Page.SearchField.Text.Should().BeEmpty("a held Backspace repeats as before");
    }

    private WorldGameplayScene World()
    {
        WorldGameplayScene scene = new(_flow);
        scene.Load(_context);
        scene.Enter(_context);
        return scene;
    }

    private void Down(Key key) => _keyboard.KeyDown += Raise.Event<Action<IKeyboard, Key, int>>(_keyboard, key, 0);

    private void Type(string events)
    {
        foreach (char ch in events)
        {
            if (ch == '\b')
            {
                this.Down(Key.Backspace);
                _keyboard.KeyUp += Raise.Event<Action<IKeyboard, Key, int>>(_keyboard, Key.Backspace, 0);
            }
            else
            {
                _keyboard.KeyChar += Raise.Event<Action<IKeyboard, char>>(_keyboard, ch);
            }
        }
    }
}
