// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using System.Reflection;
using System.Runtime.CompilerServices;
using Carbon.Desktop.Abstractions.Configuration.Settings;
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
        _flow = new MenuFlowBuilder { Files = SettingsFiles.At(this.Path) }.Build();
        _scene = new MenuSettingsScene(_flow);
        _scene.Enter(_context);
        this.Frame();
    }

    public string Path { get; }

    public IGameWindow Window { get; }

    public string Page => _scene.CurrentPage == SettingsPage.Menu ? "Hub" : _scene.CurrentPage.ToString();

    public int Changes => _scenes.ReceivedCalls() is { } calls ? System.Linq.Enumerable.Count(calls) : 0;

    /// <summary>The page the scene shows, as a number of <see cref="SettingsPage"/>; the hub for <see langword="null"/>.</summary>
    public void Open(SettingsPage? page)
    {
        _scene.SelectHubView(page ?? SettingsPage.Menu);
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
        if (key is Key.Left or Key.Right)
        {
            // The window tells an editing key as an event too, in order with what is typed.
            _input.EditingKeyTyped += Raise.Event<Action<EditingKeyPress>>(new EditingKeyPress((EditingKey)key));
        }

        this.Frame();
        _keyboard = new KeyboardSnapshot(new bool[512], new bool[512]);
        this.Frame();
    }

    public IReadOnlyList<(string Text, RectangleF Bounds)> Tiles()
    {
        object hub = typeof(MenuSettingsScene).GetField("_hub", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(_scene)!;
        System.Array entries = (System.Array)hub.GetType().GetField("_tiles", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(hub)!;
        List<(string, RectangleF)> tiles = [];
        foreach (ITuple entry in entries)
        {
            MenuButton button = (MenuButton)entry[2]!;
            tiles.Add((button.Text, button.Bounds));
        }

        return tiles;
    }

    public string Draw(SettingsPagesStage stage, SettingsPage page)
    {
        SettingsModalWidget widget = new(new UiSettingsStore(this.Path));
        widget.SelectTab(page);
        SettingsModalContext context = new(Window: this.Window);
        const int width = SettingsPagesStage.Width;
        const int height = SettingsPagesStage.Height;
        return stage.Read(
            (sprites, skin) => widget.DrawSkin(sprites, skin, width, height, null, context),
            (geometry, font) => widget.DrawGeometry(geometry, font, width, height, null, context),
            (sprites, font) => widget.DrawText(sprites, font, width, height, context, showTitle: false));
    }

    public IReadOnlyList<RectangleF> Stops(SettingsPage page)
    {
        SettingsModalWidget widget = new(new UiSettingsStore());
        widget.SelectTab(page);
        List<RectangleF> stops = [];
        for (int i = 0; i < widget.Open.FocusCount; i++)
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
