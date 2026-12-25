// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using System.Reflection;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Hud.Settings;
using Carbon.Desktop.Menu;
using Carbon.Desktop.Scenes;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Desktop.Ui.Menu.Widgets;
using Carbon.Graphics.Batching.Camera;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Scenes.Abstractions;
using Carbon.Graphics.Scenes.Director;
using Carbon.Graphics.Windowing.Abstractions;
using Carbon.Graphics.Windowing.Input;
using NSubstitute;
using Silk.NET.Input;

namespace Carbon.Desktop.Tests;

/// <summary>The menu's settings scene and the pages it shows, as <see cref="SettingsPagesStage"/> reads them.</summary>
internal sealed class SettingsPagesMenu : IDisposable
{
    private readonly IInputState _input = Substitute.For<IInputState>();
    private readonly ISceneDirector _scenes = Substitute.For<ISceneDirector>();
    private readonly SceneContext _context;
    private readonly MenuFlow _flow;
    private readonly MenuSettingsScene _scene;
    private MouseSnapshot _mouse = new(Vector2.Zero, Vector2.Zero, Vector2.Zero, new bool[8], new bool[8]);
    private KeyboardSnapshot _keyboard = new(new bool[512], new bool[512]);

    public SettingsPagesMenu(SettingsPagesStage stage)
    {
        this.Path = stage.PathOf($"menu-{Guid.NewGuid():N}.ini");
        this.Window = SettingsPagesStage.Window();
        this.Window.Input.Returns(_input);
        _input.Keyboard.Returns(_ => _keyboard);
        _input.Mouse.Returns(_ => _mouse);
        _context = new SceneContext(this.Window, new Camera2D(SettingsPagesStage.Width, SettingsPagesStage.Height), _scenes);
        _flow = new MenuFlowBuilder { LoadProfileSettings = () => SettingsPagesStage.Load(this.Path) }.Build();
        _scene = new MenuSettingsScene(_flow, SettingsPagesStage.Load(this.Path));
        _scene.Enter(_context);
        this.Frame();
    }

    public string Path { get; }

    public IGameWindow Window { get; }

    public string Page => _scene.ActiveView == MenuSettingsScene.SettingsHubPage.Hub ? "Hub" : _scene.CurrentPage.ToString();

    public int Changes => _scenes.ReceivedCalls() is { } calls ? System.Linq.Enumerable.Count(calls) : 0;

    /// <summary>The page the scene shows, as a number of <see cref="SettingsPage"/>; the hub for <see langword="null"/>.</summary>
    public void Open(SettingsPage? page)
    {
        _scene.SelectHubView(
            page == SettingsPage.Options ? MenuSettingsScene.SettingsHubPage.Display
            : page == SettingsPage.Audio ? MenuSettingsScene.SettingsHubPage.Audio
            : page == SettingsPage.Controls ? MenuSettingsScene.SettingsHubPage.Controls
            : MenuSettingsScene.SettingsHubPage.Hub);
        this.Frame();
    }

    public void Click(Vector2 point)
    {
        bool[] down = new bool[8];
        down[(int)MouseButton.Left] = true;
        _mouse = new MouseSnapshot(point, Vector2.Zero, Vector2.Zero, down, new bool[8]);
        this.Frame();
        _mouse = new MouseSnapshot(point, Vector2.Zero, Vector2.Zero, new bool[8], down);
        this.Frame();
    }

    public void Press(Key key)
    {
        bool[] down = new bool[512];
        down[(int)key] = true;
        _keyboard = new KeyboardSnapshot(down, new bool[512]);
        this.Frame();
        _keyboard = new KeyboardSnapshot(new bool[512], new bool[512]);
        this.Frame();
    }

    public IReadOnlyList<(string Text, RectangleF Bounds)> Tiles()
    {
        FieldInfo field = typeof(MenuSettingsScene).GetField("_hubButtons", BindingFlags.Instance | BindingFlags.NonPublic)!;
        List<(string, RectangleF)> tiles = [];
        foreach (MenuButton button in (MenuButton[])field.GetValue(_scene)!)
        {
            tiles.Add((button.Text, button.Bounds));
        }

        return tiles;
    }

    public string Draw(SettingsPagesStage stage, SettingsPage page)
    {
        SettingsModalWidget widget = new();
        widget.SelectTab(page);
        SettingsModalContext context = new(Window: this.Window);
        UiSettings settings = SettingsPagesStage.Load(this.Path);
        const int width = SettingsPagesStage.Width;
        const int height = SettingsPagesStage.Height;
        return stage.Read(
            (sprites, skin) => widget.DrawSkin(sprites, skin, settings, width, height, null, context),
            (geometry, font) => widget.DrawGeometry(geometry, font, width, height, null, context),
            (sprites, font) => widget.DrawText(sprites, font, settings, width, height, context, showTitle: false));
    }

    public IReadOnlyList<RectangleF> Stops(SettingsPage page)
    {
        SettingsModalWidget widget = new();
        widget.SelectTab(page);
        List<RectangleF> stops = [];
        for (int i = 0; i < widget.FocusCount; i++)
        {
            stops.Add(widget.FocusRect(i, SettingsPagesStage.Width, SettingsPagesStage.Height));
        }

        return stops;
    }

    public void Dispose()
    {
        _scene.Dispose();
        _flow.Dispose();
        _scenes.Dispose();
    }

    private void Frame() => _scene.Update(_context, 0.016);
}
