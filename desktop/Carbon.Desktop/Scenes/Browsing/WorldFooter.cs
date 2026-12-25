// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.Audio;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Ui.Menu.Widgets;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Scenes.Browsing;

/// <summary>The two button rows under the world list, and the ring of the page's stops.</summary>
internal sealed class WorldFooter
{
    private const float Width = 720f;

    private readonly MenuButton _play = new(GameText.Get("singleplayer.play"), MenuButtonStyle.Primary);
    private readonly MenuButton _create = new(GameText.Get("singleplayer.create"), MenuButtonStyle.Secondary);
    private readonly MenuButton _edit = new(GameText.Get("singleplayer.edit"), MenuButtonStyle.Secondary);
    private readonly MenuButton _delete = new(GameText.Get("singleplayer.delete"), MenuButtonStyle.Danger);
    private readonly MenuButton _recreate = new(GameText.Get("singleplayer.recreate"), MenuButtonStyle.Secondary);
    private readonly MenuButton _back = new(GameText.Get("login.back"), MenuButtonStyle.Secondary);

    /// <summary><paramref name="chosen"/> says whether a world is selected; <paramref name="search"/> shows the focus of the search box.</summary>
    public WorldFooter(IUiSoundSink? sounds, Func<bool> chosen, Action<bool> search) =>
        this.Ring = new MenuButtonRing<WorldStop>(
            sounds,
            new(WorldStop.Search, Show: search),
            new(WorldStop.List),
            new(WorldStop.Play, _play, Available: chosen),
            new(WorldStop.Create, _create),
            new(WorldStop.Edit, _edit, Available: chosen),
            new(WorldStop.Delete, _delete, Available: chosen),
            new(WorldStop.Recreate, _recreate, Available: chosen),
            new(WorldStop.Back, _back))
        {
            Current = WorldStop.List,
        };

    public MenuButtonRing<WorldStop> Ring { get; }

    public RectangleF PlayBounds => _play.Bounds;

    public RectangleF DeleteBounds => _delete.Bounds;

    /// <summary>Gets the bottom of the lower row.</summary>
    public float Bottom => _back.Bounds.Bottom;

    /// <summary>Sets whether a world is selected for the buttons that need one.</summary>
    public void Allow(bool hasSelection)
    {
        _play.IsEnabled = hasSelection;
        _edit.IsEnabled = hasSelection;
        _delete.IsEnabled = hasSelection;
        _recreate.IsEnabled = hasSelection;
    }

    public void Layout(int width, float bandBottom)
    {
        float x = MathF.Floor((width - Width) * 0.5f);
        float row1Y = bandBottom + 10f;
        float row2Y = bandBottom + 52f;
        float halfW = MathF.Floor((Width - 12f) * 0.5f);
        _play.Bounds = new RectangleF(x, row1Y, halfW, 36f);
        _create.Bounds = new RectangleF(x + halfW + 12f, row1Y, Width - halfW - 12f, 36f);

        float quarterW = MathF.Floor((Width - 36f) * 0.25f);
        _edit.Bounds = new RectangleF(x, row2Y, quarterW, 34f);
        _delete.Bounds = new RectangleF(x + quarterW + 12f, row2Y, quarterW, 34f);
        _recreate.Bounds = new RectangleF(x + ((quarterW + 12f) * 2f), row2Y, quarterW, 34f);
        _back.Bounds = new RectangleF(x + ((quarterW + 12f) * 3f), row2Y, Width - ((quarterW + 12f) * 3f), 34f);
    }
}
