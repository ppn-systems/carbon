// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Hud.Windows;

/// <summary>The rectangles the keyboard can focus, collected only when a key asks for them.</summary>
internal sealed class HudFocusTargets
{
    private readonly List<RectangleF> _rects = new(96);

    public int Count => _rects.Count;

    public RectangleF this[int index] => _rects[index];

    public void Clear() => _rects.Clear();

    public void Add(in RectangleF rect)
    {
        if (rect.Width > 0f && rect.Height > 0f)
        {
            _rects.Add(rect);
        }
    }
}
