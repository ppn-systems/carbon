// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Hud.Common.Toasts;

/// <summary>
/// Where the toasts lie: one width for the stack, the widest line within the limits; a line that does not fit breaks once
/// at a space and its plate grows, and the toasts below move down by its height. It measures again only when the toasts
/// or the font change.
/// </summary>
internal sealed class ToastLayout
{
    private BitmapFont? _font;
    private int _revision = -1;

    /// <summary>Gets the width of every toast.</summary>
    public float Width { get; private set; } = ToastFeedWidget.MinWidth;

    /// <summary>Gets the distance from a first line to the second.</summary>
    public float LinePitch { get; private set; }

    public void Arrange(IReadOnlyList<Toast> toasts, int revision, BitmapFont font)
    {
        ArgumentNullException.ThrowIfNull(toasts);
        ArgumentNullException.ThrowIfNull(font);
        if (revision == _revision && ReferenceEquals(font, _font))
        {
            return;
        }

        _revision = revision;
        _font = font;
        this.LinePitch = MathF.Ceiling(font.LineHeight);
        float widest = ToastFeedWidget.MinWidth;
        for (int i = 0; i < toasts.Count; i++)
        {
            float line = MathF.Ceiling(font.MeasureString(toasts[i].Wrapped, TextLayoutOptions.Default, 1f).Width);
            widest = MathF.Max(widest, line + ToastFeedWidget.TextX + ToastFeedWidget.TextRight);
        }

        this.Width = MathF.Min(widest, ToastFeedWidget.MaxWidth);
        float top = 0f;
        for (int i = 0; i < toasts.Count; i++)
        {
            ToastPlace place = toasts[i].Place;
            place.Lines.Fit(font, toasts[i].Wrapped, this.Width - ToastFeedWidget.TextX - ToastFeedWidget.TextRight, 1f, keepCompany: true);
            float height = ToastFeedWidget.BoxHeight + ((place.Lines.Lines - 1) * this.LinePitch);
            place.MoveTo(top, height);
            top += height + ToastFeedWidget.BoxGap;
        }
    }
}
