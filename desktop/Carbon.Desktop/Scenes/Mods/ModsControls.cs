// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.Audio;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Hud.Settings.Mods;
using Carbon.Desktop.Scenes.Browsing;
using Carbon.Desktop.Ui.Menu.Widgets;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Graphics.Windowing.Input;
using Silk.NET.Input;

namespace Carbon.Desktop.Scenes.Mods;

/// <summary>
/// The footer buttons of the Mods screen and where the keys are: on the search box, in a column or on a button.
/// </summary>
internal sealed class ModsControls
{
    private readonly MenuTextField _search;
    private readonly ModPackList _packs;
    private readonly ModPackCursor _cursor;
    private readonly MenuButton _openFolder = new(GameText.Get("settings.mods_open_folder"), MenuButtonStyle.Secondary);
    private readonly MenuButton _refresh = new(GameText.Get("settings.mods_refresh"), MenuButtonStyle.Secondary);
    private readonly MenuButton _done = new(GameText.Get("settings.done"), MenuButtonStyle.Primary);
    private readonly MenuButtonRing<ModsStop> _ring;

    public ModsControls(MenuTextField search, ModPackList packs, ModPackCursor cursor, IUiSoundSink? sounds)
    {
        _search = search ?? throw new ArgumentNullException(nameof(search));
        _packs = packs ?? throw new ArgumentNullException(nameof(packs));
        _cursor = cursor ?? throw new ArgumentNullException(nameof(cursor));
        _ring = new MenuButtonRing<ModsStop>(
            sounds,
            new(ModsStop.Search),
            new(ModsStop.Available, Available: () => _packs.Available.Count > 0),
            new(ModsStop.Chosen, Available: () => _packs.Chosen.Count > 0),
            new(ModsStop.OpenFolder, _openFolder),
            new(ModsStop.Refresh, _refresh),
            new(ModsStop.Done, _done));
    }

    /// <summary>Gets whether a footer button has the focus.</summary>
    public bool OnButton => _ring.Current >= ModsStop.OpenFolder;

    /// <summary>Gets the rectangle of the Done button (tests).</summary>
    public RectangleF DoneBounds => _done.Bounds;

    /// <summary>Places the buttons under the columns, which reach from <paramref name="left"/> to <paramref name="right"/>.</summary>
    public void Layout(float left, float right, float top)
    {
        const float height = 40f;
        const float openWidth = 228f;
        const float doneWidth = 236f;
        _openFolder.Bounds = new RectangleF(left, top, openWidth, height);
        _refresh.Bounds = new RectangleF(left + openWidth + 12f, top, 148f, height);
        _done.Bounds = new RectangleF(right - doneWidth, top, doneWidth, height);
    }

    /// <summary>Takes the focus off the buttons, as a click or an arrow does.</summary>
    public void LeaveButtons() => _ring.Current = ModsStop.None;

    /// <summary>
    /// Takes the keys that move the focus: Tab walks the stops, and outside the search box Up and Down move in a column
    /// and Left and Right change it.
    /// </summary>
    public void Move(in KeyboardSnapshot keys, bool backwards)
    {
        if (keys.IsKeyPressed(Key.Tab))
        {
            this.Tab(backwards);
        }
        else if (!_search.IsFocused && _cursor.Arrows(in keys))
        {
            this.LeaveButtons();
        }
    }

    /// <summary>Updates the buttons and returns the one pressed.</summary>
    public ModsStop? Update(in MenuFrame frame, bool activate)
    {
        _ring.Show();
        return _ring.Update(in frame, activate);
    }

    public void DrawSkins(SpriteBatch spriteBatch, NineSliceUiSkin skin) => _ring.DrawSkins(spriteBatch, skin);

    public void DrawOverlays(GeometryBatch geometry) => _ring.DrawOverlays(geometry);

    public void DrawTexts(SpriteBatch spriteBatch, BitmapFont font) => _ring.DrawTexts(spriteBatch, font);

    private void Tab(bool backwards)
    {
        // The field and the cursor say where the keys are; the ring only remembers a button.
        _ring.Current = _search.IsFocused ? ModsStop.Search : _cursor.Column switch
        {
            ModPackColumn.Available => ModsStop.Available,
            ModPackColumn.Chosen => ModsStop.Chosen,
            ModPackColumn.None or _ => this.OnButton ? _ring.Current : ModsStop.None,
        };
        _ring.Move(backwards);
        _search.IsFocused = _ring.Is(ModsStop.Search);
        if (_ring.Is(ModsStop.Available))
        {
            _cursor.Enter(ModPackColumn.Available);
        }
        else if (_ring.Is(ModsStop.Chosen))
        {
            _cursor.Enter(ModPackColumn.Chosen);
        }
        else
        {
            _cursor.Clear();
        }
    }
}
