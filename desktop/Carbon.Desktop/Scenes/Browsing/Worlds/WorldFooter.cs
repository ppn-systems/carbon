// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.Audio;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Ui.Menu.Widgets;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Scenes.Browsing.Worlds;

/// <summary>The two button rows under the world list, and the ring of the page's stops.</summary>
internal sealed class WorldFooter
{
    private const float Width = 720f;
    private const float BackAloneWidth = 240f;

    private readonly MenuButton _play = new(GameText.Get("singleplayer.play"), MenuButtonStyle.Primary);
    private readonly MenuButton _create = new(GameText.Get("singleplayer.create"), MenuButtonStyle.Secondary);
    private readonly MenuButton _edit = new(GameText.Get("singleplayer.edit"), MenuButtonStyle.Secondary);
    private readonly MenuButton _delete = new(GameText.Get("singleplayer.delete"), MenuButtonStyle.Danger);
    private readonly MenuButton _recreate = new(GameText.Get("singleplayer.recreate"), MenuButtonStyle.Secondary);
    private readonly MenuButton _backup = new(GameText.Get("singleplayer.backup"), MenuButtonStyle.Secondary);
    private readonly MenuButton _openFolder = new(GameText.Get("singleplayer.open_folder"), MenuButtonStyle.Secondary);
    private readonly MenuButton _back = new(GameText.Get("login.back"), MenuButtonStyle.Secondary);
    private readonly MenuButton[] _needWorld;

    /// <summary><paramref name="chosen"/> says whether a world is selected; <paramref name="search"/> shows the focus of the search box.</summary>
    public WorldFooter(
        IUiSoundSink? sounds, Func<bool> chosen, Action<bool> search, Func<bool>? backupBusy = null, Func<bool>? listed = null)
    {
        _needWorld = [_play, _edit, _delete, _recreate, _backup, _openFolder];
        this.Ring = new MenuButtonRing<WorldStop>(
            sounds,
            new(WorldStop.Search, Show: search),
            new(WorldStop.List, Available: listed),
            new(WorldStop.Play, _play, Available: chosen),
            new(WorldStop.Create, _create),
            new(WorldStop.Edit, _edit, Available: chosen),
            new(WorldStop.Delete, _delete, Available: chosen),
            new(WorldStop.Recreate, _recreate, Available: chosen),
            new(WorldStop.Backup, _backup, Available: () => chosen() && !(backupBusy?.Invoke() ?? false)),
            new(WorldStop.OpenFolder, _openFolder, Available: chosen),
            new(WorldStop.Back, _back))
        {
            Current = WorldStop.List,
        };
    }

    public MenuButtonRing<WorldStop> Ring { get; }

    public RectangleF PlayBounds => _play.Bounds;

    public RectangleF CreateBounds => _create.Bounds;

    internal MenuButtonStyle CreateStyle => _create.Style;

    public RectangleF EditBounds => _edit.Bounds;

    public RectangleF DeleteBounds => _delete.Bounds;

    public RectangleF RecreateBounds => _recreate.Bounds;

    public RectangleF BackupBounds => _backup.Bounds;

    public RectangleF OpenFolderBounds => _openFolder.Bounds;

    public RectangleF BackBounds => _back.Bounds;

    /// <summary>Gets the bottom of the lower row.</summary>
    public float Bottom => _back.Bounds.Bottom;

    /// <summary>Sets whether a world is selected for the buttons that need one.</summary>
    public void Allow(bool hasSelection, bool backupBusy = false)
    {
        _play.IsEnabled = hasSelection;
        _edit.IsEnabled = hasSelection;
        _delete.IsEnabled = hasSelection;
        _recreate.IsEnabled = hasSelection;
        _backup.IsEnabled = hasSelection && !backupBusy;
        _backup.IsBusy = backupBusy;
        _openFolder.IsEnabled = hasSelection;
    }

    /// <summary>
    /// Places the two rows under the band. With no world to act on, <paramref name="emptyCreate"/> is where Create
    /// stands, inside the empty box: it is the one thing to do, only Back stays with it and the rest is not shown.
    /// </summary>
    public void Layout(int width, float bandBottom, RectangleF? emptyCreate = null)
    {
        bool empty = emptyCreate is not null;
        _create.Style = empty ? MenuButtonStyle.Primary : MenuButtonStyle.Secondary;
        foreach (MenuButton button in _needWorld)
        {
            button.Appear = empty ? 0f : 1f;
        }

        if (emptyCreate is { } inBox)
        {
            foreach (MenuButton button in _needWorld)
            {
                button.Bounds = default;
            }

            _create.Bounds = inBox;
            _back.Bounds = new RectangleF(MathF.Floor((width - BackAloneWidth) * 0.5f), bandBottom + 10f, BackAloneWidth, 36f);
            return;
        }

        float x = MathF.Floor((width - Width) * 0.5f);
        float row1Y = bandBottom + 10f;
        float row2Y = bandBottom + 52f;
        float halfW = MathF.Floor((Width - 12f) * 0.5f);
        _play.Bounds = new RectangleF(x, row1Y, halfW, 36f);
        _create.Bounds = new RectangleF(x + halfW + 12f, row1Y, Width - halfW - 12f, 36f);

        const float gap = 8f;
        float sixthW = MathF.Floor((Width - (gap * 5f)) / 6f);
        _edit.Bounds = new RectangleF(x, row2Y, sixthW, 34f);
        _delete.Bounds = new RectangleF(x + sixthW + gap, row2Y, sixthW, 34f);
        _recreate.Bounds = new RectangleF(x + ((sixthW + gap) * 2f), row2Y, sixthW, 34f);
        _backup.Bounds = new RectangleF(x + ((sixthW + gap) * 3f), row2Y, sixthW, 34f);
        _openFolder.Bounds = new RectangleF(x + ((sixthW + gap) * 4f), row2Y, sixthW, 34f);
        _back.Bounds = new RectangleF(x + ((sixthW + gap) * 5f), row2Y, Width - ((sixthW + gap) * 5f), 34f);
    }
}
