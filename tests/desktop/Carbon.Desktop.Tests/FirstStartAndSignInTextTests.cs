// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.Configuration.Servers;
using Carbon.Desktop.Abstractions.Configuration.Settings;
using Carbon.Desktop.Abstractions.Identity;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Menu;
using Carbon.Desktop.Scenes;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Graphics.Batching.Camera;
using Carbon.Graphics.Scenes.Abstractions;
using Carbon.Graphics.Scenes.Director;
using Carbon.Graphics.Scenes.Transitions;
using Carbon.Graphics.Windowing.Abstractions;
using Carbon.Graphics.Windowing.Input;
using FluentAssertions;
using NSubstitute;
using Silk.NET.Input;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The language question of the first start and the words for a locked sign-in.</summary>
[Collection("GameText")]
public sealed class FirstStartAndSignInTextTests : IDisposable
{
    private readonly string _settingsPath = Path.Combine(Path.GetTempPath(), $"carbon-first-{Guid.NewGuid():N}.ini");
    private readonly IInputState _input = Substitute.For<IInputState>();
    private readonly ISceneDirector _scenes = Substitute.For<ISceneDirector>();
    private readonly List<IScene> _changes = [];
    private readonly SceneContext _context;
    private KeyboardSnapshot _keyboard = new(new bool[512], new bool[512]);

    public FirstStartAndSignInTextTests()
    {
        _ = GameText.Initialize("en");
        _input.Keyboard.Returns(_ => _keyboard);
        _input.Mouse.Returns(new MouseSnapshot(Vector2.Zero, Vector2.Zero, Vector2.Zero, new bool[8], new bool[8]));
        IGameWindow window = Substitute.For<IGameWindow>();
        window.Width.Returns(1280);
        window.Height.Returns(720);
        window.Input.Returns(_input);
        _scenes.When(m => m.ChangeScene(Arg.Any<IScene>(), Arg.Any<SceneTransitionPayload?>(), Arg.Any<float>()))
            .Do(call => _changes.Add(call.Arg<IScene>()));
        _context = new SceneContext(window, new Camera2D(1280f, 720f), _scenes);
    }

    public void Dispose()
    {
        _ = GameText.Initialize("en");
        foreach (IScene scene in _changes)
        {
            scene.Dispose();
        }

        _scenes.Dispose();
        File.Delete(_settingsPath);
    }

    [Theory]
    [InlineData("", false, null, true)]
    [InlineData("vi", false, null, false)]
    [InlineData("", true, null, false)]
    [InlineData("", false, "vi", false)]
    public void BootSplash_AsksForALanguageOnlyOnAFirstStartNobodyDecided(string saved, bool autoLogin, string? forced, bool asks)
    {
        UiSettingsStore store = new(_settingsPath);
        store.Settings.General.Language = saved;
        store.Save(store.Settings.General);
        using MenuFlow flow = this.Flow(autoLogin, forced);
        using BootSplashScene splash = new(flow);
        splash.Enter(_context);

        splash.Update(_context, BootSplashScene.SplashSeconds * 2);

        _changes.Should().ContainSingle().Which.GetType().Should().Be(asks ? typeof(LanguageScene) : typeof(StartScene));
    }

    [Fact]
    public void FirstStartLanguage_LeftWithoutAPick_IsSavedAndNotAskedAgain()
    {
        using MenuFlow flow = this.Flow(autoLogin: false);
        using LanguageScene language = new(flow, isFirstStart: true);
        language.Enter(_context);

        this.Press(Key.Escape);
        language.Update(_context, 0.016);

        SettingsFiles.Load(_settingsPath).General.Language.Should().Be("en");
        _changes.Should().ContainSingle().Which.Should().BeOfType<StartScene>();
    }

    [Fact]
    public void LanguageScene_TabWalksToDoneAndEnterUsesIt()
    {
        using MenuFlow flow = this.Flow(autoLogin: false);
        using LanguageScene language = new(flow);
        language.Enter(_context);
        int languages = language.Page.Selection.Listed.Count;

        for (int i = 0; i < languages; i++)
        {
            this.Press(Key.Tab);
            language.Update(_context, 0.016);
        }

        this.Press(Key.Enter);
        language.Update(_context, 0.016);

        _changes.Should().ContainSingle().Which.Should().BeOfType<StartScene>();
    }

    [Theory]
    [InlineData("en", "Sign-in is locked. Wait a few minutes, or ask the server's admin.")]
    [InlineData("vi", "Đăng nhập đang bị khóa. Đợi vài phút hoặc hỏi quản trị máy chủ.")]
    public void LockedSignIn_SaysToWaitOrAskTheAdmin(string language, string expected)
    {
        _ = GameText.Initialize(language);

        GameText.Get("auth.locked").Should().Be(expected);
    }

    private MenuFlow Flow(bool autoLogin, string? forced = null) => new MenuFlowBuilder
    {
        Session = QuietWorld.For<IWorldSession>(),
        Options = new DesktopOptions { Server = new() { AutoLogin = autoLogin }, View = new() { Language = forced } },
        Camera = new Camera2D(1280f, 720f),
        Accounts = Substitute.For<IRememberedAccountStore>(),
        Servers = ServerDirectory.FromIni(null, "127.0.0.1", 57207),
        Probe = Substitute.For<IServerProbe>(),
        Files = SettingsFiles.At(_settingsPath),
    }.Build();

    private void Press(Key key)
    {
        bool[] current = new bool[512];
        current[(int)key] = true;
        _keyboard = new KeyboardSnapshot(current, new bool[512]);
    }
}
