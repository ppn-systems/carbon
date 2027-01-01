// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.App.Abstractions.Configuration.Profiles;
using Carbon.App.Abstractions.Configuration.Settings;
using Carbon.App.Abstractions.Session;
using Carbon.App.Abstractions.World.Views;
using Carbon.App.Hud.Common;
using Carbon.App.Hud.Composition;
using Carbon.App.Hud.Elements;
using Carbon.App.Hud.Settings;
using Carbon.App.Ui.Fonts;
using Carbon.App.VectorArt;
using Carbon.Contracts.Adventures.Rifts;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.OpenGL.Abstractions;
using Carbon.Graphics.Windowing.Abstractions;
using NSubstitute;

namespace Carbon.Desktop.Tests;

/// <summary>A settings page over a world, as <see cref="SettingsPagesStage"/> reads it.</summary>
internal sealed class SettingsPagesWorld : IDisposable
{
    private readonly UiScaleState _ui = new(static () => null);
    private readonly HudOverlayRenderer _hud;
    private readonly IWorldSession _session = QuietWorld.For<IWorldSession>();
    private readonly bool _solo;

    public SettingsPagesWorld(SettingsPagesStage stage, SettingsPage page, bool solo, bool inRun)
    {
        _solo = solo;
        _session.Rift.View.Returns(new RiftView { Phase = inRun ? RiftPhase.Run : default });
        this.Path = stage.PathOf($"world-{Guid.NewGuid():N}.ini");
        PlayerFiles files = SettingsFiles.At(this.Path);
        this.Settings = files.Settings.Settings;
        HudUiState state = new() { IsOwnWorld = solo };
        _hud = new HudOverlayRenderer(_session, Substitute.For<IGraphicsDevice>(), new HudStores(string.Empty, TestMachine.Resources, files), Substitute.For<IVectorArtLibrary>(), state, _ui);
        _ui.Choice = null;
        this.Window = SettingsPagesStage.Window();
        _hud.Surface.Window = this.Window;
        _hud.OpenSettings(page);
        _hud.SettingsWindow.Widget.Audio.Devices = ["OpenAL Soft on Speakers", "Headset"];
        _hud.SettingsWindow.Widget.Clock = static () => 100.0;
    }

    public string Path { get; }

    public UiSettings Settings { get; }

    public IGameWindow Window { get; }

    public string Page => _hud.SettingsWindow.Widget.CurrentPage.ToString();

    public string Question => _hud.SettingsWindow.Widget.Display.IsConfirmingCheats ? "cheats" : string.Empty;

    public IReadOnlyList<RectangleF> Stops()
    {
        HudFocusTargets targets = new();
        _hud.SettingsWindow.CollectFocus(targets, SettingsPagesStage.Width, SettingsPagesStage.Height);
        List<RectangleF> stops = new(targets.Count);
        for (int i = 0; i < targets.Count; i++)
        {
            stops.Add(targets[i]);
        }

        return stops;
    }

    public SettingsModalAction Click(System.Numerics.Vector2 point)
    {
        SettingsModalAction action = _hud.SettingsWindow.HandleSettingsClick(point, SettingsPagesStage.Width, SettingsPagesStage.Height);
        _hud.SettingsWindow.ReleaseSlider();
        return action;
    }

    public string Draw(SettingsPagesStage stage)
    {
        _ = this.Stops();
        SettingsModalWidget widget = _hud.SettingsWindow.Widget;
        SettingsModalContext context = new(_solo, InWorld: true, Window: this.Window);
        const int width = SettingsPagesStage.Width;
        const int height = SettingsPagesStage.Height;
        return stage.Read(
            (sprites, skin) => widget.DrawSkin(sprites, skin, width, height, null, context),
            (geometry, font) => widget.DrawGeometry(geometry, font, width, height, null, context),
            (sprites, font) => widget.DrawText(sprites, font, width, height, context));
    }

    public void Dispose()
    {
        _session.DisposeAsync().AsTask().GetAwaiter().GetResult();
        _hud.Dispose();
        _ui.Dispose();
    }
}
