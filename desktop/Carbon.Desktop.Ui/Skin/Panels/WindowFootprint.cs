// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Ui.Skin.Panels;

/// <summary>
/// The area that the windows drawn since the last <see cref="Reset"/> cover, so the open and close veil can cover what a
/// window drew without knowing its layout.
/// </summary>
public sealed class WindowFootprint
{
    /// <summary>Gets the union of the windows' bounds; empty when none was drawn.</summary>
    public RectangleF Area { get; private set; }

    /// <summary>Forgets <see cref="Area"/>.</summary>
    public void Reset() => this.Area = default;

    internal void Add(in RectangleF window)
    {
        if (this.Area.Width <= 0f)
        {
            this.Area = window;
            return;
        }

        float left = MathF.Min(this.Area.X, window.X);
        float top = MathF.Min(this.Area.Y, window.Y);
        float right = MathF.Max(this.Area.Right, window.Right);
        float bottom = MathF.Max(this.Area.Bottom, window.Bottom);
        this.Area = new RectangleF(left, top, right - left, bottom - top);
    }
}
