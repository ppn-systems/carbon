// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Desktop.Abstractions.Audio;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Scenes.Browsing;

/// <summary>
/// The stops of a page in Tab order and its buttons: which stop has the focus, how Tab moves it, and which button a
/// frame clicked or activated.
/// </summary>
internal sealed class MenuButtonRing<TStop>
    where TStop : struct, Enum
{
    private readonly MenuStop<TStop>[] _stops;
    private int _updated = -1;

    /// <summary>Takes the stops in Tab order, which is also the order their buttons draw in.</summary>
    public MenuButtonRing(IUiSoundSink? sounds, params MenuStop<TStop>[] stops)
    {
        ArgumentNullException.ThrowIfNull(stops);
        _stops = stops;
        foreach (MenuStop<TStop> stop in _stops)
        {
            stop.Button?.Sounds = sounds;
        }
    }

    /// <summary>Gets or sets the focused stop.</summary>
    public TStop Current { get; set; }

    /// <summary>Gets whether <paramref name="id"/> has the focus.</summary>
    public bool Is(TStop id) => EqualityComparer<TStop>.Default.Equals(this.Current, id);

    /// <summary>
    /// Moves the focus to the next stop, or the previous one, that can be stopped on, going round. From no stop,
    /// backwards goes to the last one.
    /// </summary>
    public void Move(bool reverse)
    {
        int at = this.IndexOf(this.Current);
        if (at < 0 && reverse)
        {
            at = 0;
        }

        int step = reverse ? _stops.Length - 1 : 1;
        do
        {
            at = (at + step) % _stops.Length;
        }
        while (_stops[at].Available?.Invoke() == false);

        this.Current = _stops[at].Id;
    }

    /// <summary>Puts the focus mark on the focused stop and takes it off the others.</summary>
    public void Show()
    {
        for (int i = 0; i < _stops.Length; i++)
        {
            bool focused = this.Is(_stops[i].Id);
            _stops[i].Button?.IsFocused = focused;
            _stops[i].Show?.Invoke(focused);
        }
    }

    /// <summary>
    /// Updates the button of <paramref name="id"/> ahead of the others and returns whether it was clicked; the next
    /// <see cref="Update"/> leaves it alone.
    /// </summary>
    public bool Click(TStop id, in MenuFrame frame)
    {
        _updated = this.IndexOf(id);
        return _stops[_updated].Button!.Update(frame.Pointer, frame.LeftDown, frame.LeftPressed, frame.Dt);
    }

    /// <summary>
    /// Updates the buttons, so their animations run, and returns the stop of the one clicked, or of the enabled one
    /// that has the focus when <paramref name="activate"/> is set.
    /// </summary>
    public TStop? Update(in MenuFrame frame, bool activate)
    {
        int updated = _updated;
        _updated = -1;
        for (int i = 0; i < _stops.Length; i++)
        {
            if (_stops[i].Button is not { } button)
            {
                continue;
            }

            bool clicked = i != updated && button.Update(frame.Pointer, frame.LeftDown, frame.LeftPressed, frame.Dt);
            if (clicked || (activate && button.IsEnabled && this.Is(_stops[i].Id)))
            {
                return _stops[i].Id;
            }
        }

        return null;
    }

    public void DrawSkins(SpriteBatch spriteBatch, NineSliceUiSkin skin)
    {
        foreach (MenuStop<TStop> stop in _stops)
        {
            stop.Button?.DrawSkin(spriteBatch, skin);
        }
    }

    public void DrawOverlays(GeometryBatch geometry)
    {
        foreach (MenuStop<TStop> stop in _stops)
        {
            stop.Button?.DrawOverlay(geometry);
        }
    }

    public void DrawTexts(SpriteBatch spriteBatch, BitmapFont font)
    {
        foreach (MenuStop<TStop> stop in _stops)
        {
            stop.Button?.DrawText(spriteBatch, font);
        }
    }

    private int IndexOf(TStop id)
    {
        for (int i = 0; i < _stops.Length; i++)
        {
            if (EqualityComparer<TStop>.Default.Equals(_stops[i].Id, id))
            {
                return i;
            }
        }

        return -1;
    }
}
