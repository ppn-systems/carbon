// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Desktop.Rendering.UiSkin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Rendering.Hud;

/// <summary>Manages and draws fading right-aligned loot, craft, and warning toast notifications (SRP).</summary>
internal sealed class ToastFeedWidget
{
    private readonly List<NotificationToast> _toasts = new(8);

    public void Push(string message)
    {
        if (string.IsNullOrWhiteSpace(message))
        {
            return;
        }

        _toasts.Add(new NotificationToast(message.Trim(), 2.8f));
        if (_toasts.Count > 5)
        {
            _toasts.RemoveAt(0);
        }
    }

    public void Step(float frameDt)
    {
        for (int i = _toasts.Count - 1; i >= 0; i--)
        {
            float rem = _toasts[i].RemainingSeconds - frameDt;
            if (rem <= 0f)
            {
                _toasts.RemoveAt(i);
            }
            else
            {
                _toasts[i] = _toasts[i] with { RemainingSeconds = rem };
            }
        }
    }

    public void DrawSkin(SpriteBatch spriteBatch, NineSliceUiSkin skin, BitmapFont font, int viewportWidth, float topY)
    {
        float baseY = topY;
        for (int i = 0; i < _toasts.Count; i++)
        {
            NotificationToast toast = _toasts[i];
            byte alpha = (byte)(Math.Clamp(toast.RemainingSeconds / 0.8f, 0f, 1f) * 235f);
            TextMeasureOutcome size = font.MeasureString(toast.Message, TextLayoutOptions.Default, 1f);
            float w = size.Width + 24f;
            float x = viewportWidth - w - 14f;
            float y = baseY + (i * 29f);
            ColorRgba border = toast.Message.StartsWith('+')
                ? new ColorRgba(UiPalette.ConfirmBorder.R, UiPalette.ConfirmBorder.G, UiPalette.ConfirmBorder.B, alpha)
                : new ColorRgba(UiPalette.BorderOuter.R, UiPalette.BorderOuter.G, UiPalette.BorderOuter.B, alpha);
            skin.DrawInset(
                spriteBatch,
                new RectangleF(x, y, w, 25f),
                new ColorRgba(UiPalette.WindowFill.R, UiPalette.WindowFill.G, UiPalette.WindowFill.B, alpha),
                border);
        }
    }

    public void DrawText(SpriteBatch spriteBatch, BitmapFont font, int viewportWidth, float topY)
    {
        float baseY = topY;
        for (int i = 0; i < _toasts.Count; i++)
        {
            NotificationToast toast = _toasts[i];
            byte alpha = (byte)(Math.Clamp(toast.RemainingSeconds / 0.8f, 0f, 1f) * 255f);
            TextMeasureOutcome size = font.MeasureString(toast.Message, TextLayoutOptions.Default, 1f);
            float w = size.Width + 24f;
            float x = viewportWidth - w - 14f;
            float y = baseY + (i * 29f);
            ColorRgba textColor = toast.Message.StartsWith('+')
                ? new ColorRgba(168, 226, 186, alpha)
                : new ColorRgba(UiPalette.TextPrimary.R, UiPalette.TextPrimary.G, UiPalette.TextPrimary.B, alpha);
            NineSliceUiSkin.DrawCenteredText(
                spriteBatch,
                font,
                toast.Message,
                new RectangleF(x, y, w, 25f),
                textColor,
                new ColorRgba(UiPalette.TextOutline.R, UiPalette.TextOutline.G, UiPalette.TextOutline.B, alpha),
                1f);
        }
    }

    private readonly record struct NotificationToast(string Message, float RemainingSeconds);
}
