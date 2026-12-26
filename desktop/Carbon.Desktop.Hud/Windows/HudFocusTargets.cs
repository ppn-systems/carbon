// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Desktop.Hud.Settings;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Windowing.Input;

namespace Carbon.Desktop.Hud.Windows;

/// <summary>
/// The rectangles the keyboard can focus, collected only when a key asks for them. A slider is a stop that Enter does not
/// press: it takes the editing keys instead.
/// </summary>
internal sealed class HudFocusTargets
{
    private readonly List<RectangleF> _rects = new(96);
    private readonly List<(SettingsPageView? Page, int Stop, bool Fixed)> _sliders = new(96);

    public int Count => _rects.Count;

    public RectangleF this[int index] => _rects[index];

    public void Clear()
    {
        _rects.Clear();
        _sliders.Clear();
    }

    public void Add(in RectangleF rect) => this.Add(in rect, null, 0, isFixed: false);

    /// <summary>
    /// Adds a button that is always at its place and nothing else ever is: it keeps the focus when stops before it come
    /// or go.
    /// </summary>
    public void AddFixed(in RectangleF rect) => this.Add(in rect, null, 0, isFixed: true);

    /// <summary>Adds slider <paramref name="stop"/> of <paramref name="page"/>.</summary>
    public void AddSlider(in RectangleF rect, SettingsPageView page, int stop) => this.Add(in rect, page, stop, isFixed: false);

    public bool IsFixed(int index) => _sliders[index].Fixed;

    public bool IsSlider(int index) => _sliders[index].Page is not null;

    /// <summary>Gives <paramref name="key"/> to the slider at <paramref name="index"/>; other stops take none.</summary>
    public void TakeKey(int index, EditingKey key)
    {
        (SettingsPageView? page, int stop, _) = _sliders[index];
        _ = page?.TakeKey(stop, key);
    }

    private void Add(in RectangleF rect, SettingsPageView? page, int stop, bool isFixed)
    {
        if (rect.Width > 0f && rect.Height > 0f)
        {
            _rects.Add(rect);
            _sliders.Add((page, stop, isFixed));
        }
    }
}
