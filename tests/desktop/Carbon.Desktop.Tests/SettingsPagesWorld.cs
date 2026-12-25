// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Tests.Fakes;
using System;
using System.Collections.Generic;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Abstractions.World;
using Carbon.Contracts.Items;
using Carbon.Desktop.Hud;
using Carbon.Desktop.Hud.Settings;
using Carbon.Desktop.Hud.Windows;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.VectorArt;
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
    private readonly bool _inRun;
    private readonly SettingsPage _page;
    private readonly bool _solo;

    public SettingsPagesWorld(SettingsPagesStage stage, SettingsPage page, bool solo, bool inRun)
    {
        _page = page;
        _solo = solo;
        this.Path = stage.PathOf($"world-{Guid.NewGuid():N}.ini");
        PlayerFiles files = SettingsFiles.At(this.Path);
        this.Settings = files.Settings.Settings;
        HudUiState state = new() { IsSingleplayer = solo };
        _hud = new HudOverlayRenderer(
            Substitute.For<IGraphicsDevice>(), string.Empty, Substitute.For<IVectorArtLibrary>(), state, _ui, files);
        _ui.Choice = null;
        _inRun = inRun;
        this.Window = SettingsPagesStage.Window();
        _hud.Window = this.Window;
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
        IWorldSession session = Substitute.For<IWorldSession>();
        session.Rift.View.Returns(new RiftView { Phase = _inRun ? RiftPhase.Run : default });
        _hud.SettingsWindow.CollectFocus(targets, session, SettingsPagesStage.Width, SettingsPagesStage.Height);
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

    /// <summary>The rows that are not keyboard stops: the five volume sliders.</summary>
    public IReadOnlyList<RectangleF> Sliders()
    {
        List<RectangleF> rects = [];
        if (_page == SettingsPage.Audio)
        {
            (float ox, float oy, _, _) = SettingsModalLayout.Frame(_page, SettingsPagesStage.Width, SettingsPagesStage.Height);
            for (int i = 0; i < 5; i++)
            {
                rects.Add(SettingsModalLayout.GetOptionButtonRect(ox, oy, i / 2, i % 2));
            }
        }

        return rects;
    }

    public void Dispose()
    {
        _hud.Dispose();
        _ui.Dispose();
    }
}
