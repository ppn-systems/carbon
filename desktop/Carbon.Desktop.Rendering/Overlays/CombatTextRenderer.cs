// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Rendering.Camera;
using Carbon.Desktop.Rendering.Feedback;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Rendering.Overlays;

/// <summary>Floating combat numbers over the world.</summary>
internal static class CombatTextRenderer
{
    public static void DrawText(SpriteBatch spriteBatch, BitmapFont font, CombatTextFeed feed, CameraRig2D cameraRig)
    {
        for (int i = 0; i < CombatTextFeed.Capacity; i++)
        {
            ref readonly FloatingCombatText ft = ref feed.FromOldest(i);
            if (ft.RemainingSeconds <= 0f)
            {
                continue;
            }

            Vector2 ftWorld = ft.Position;
            Vector2 screenFt = cameraRig.Camera.WorldToScreen(in ftWorld);
            byte alpha = (byte)(Math.Clamp(ft.RemainingSeconds / 0.95f, 0f, 1f) * 255f);
            ColorRgba tint = new(ft.Color.R, ft.Color.G, ft.Color.B, alpha);
            ColorRgba fadeOutline = new(10, 12, 18, alpha);
            TextMeasureOutcome ftSize = font.MeasureString(ft.Text, TextLayoutOptions.Default, ft.Scale);
            Vector2 pos = new(MathF.Floor(screenFt.X - (ftSize.Width * 0.5f)), MathF.Floor(screenFt.Y));
            spriteBatch.DrawOutlinedString(font, ft.Text, pos, tint, fadeOutline, 1, ft.Scale);
        }
    }
}
