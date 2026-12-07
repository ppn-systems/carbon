// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Menu.Server;
using Carbon.Desktop.Rendering.UiSkin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Menu.Widgets;

/// <summary>
/// Shared procedural vector emblems and status indicators drawn on browser cards (ADR-037, ADR-064).
/// </summary>
internal static class MenuEmblems
{
    /// <summary>Draws a seed-derived sky/terrain/sun miniature icon for a singleplayer local world card.</summary>
    internal static void DrawWorldEmblem(GeometryBatch geometry, in RectangleF rect, ulong seed)
    {
        byte r = (byte)(64 + ((seed >> 4) % 90));
        byte g = (byte)(96 + ((seed >> 12) % 96));
        byte b = (byte)(140 + ((seed >> 20) % 90));
        ColorRgba sky = new(r, g, b, 240);
        ColorRgba land = new((byte)(42 + (seed % 48)), (byte)(108 + ((seed >> 8) % 64)), (byte)(52 + ((seed >> 16) % 36)), 255);

        geometry.FillRectangle(in rect, sky);
        geometry.FillRectangle(new RectangleF(rect.X, rect.Y + (rect.Height * 0.56f), rect.Width, rect.Height * 0.44f), land);
        geometry.FillCircle(new Vector2(rect.X + (rect.Width * 0.72f), rect.Y + (rect.Height * 0.28f)), 6f, UiPalette.TextWarm, segments: 12);
        geometry.DrawRectangle(in rect, UiPalette.BorderOuter, 1.5f);
    }

    /// <summary>Draws 4-bar server latency/reachability signal bars on a multiplayer server card.</summary>
    internal static void DrawSignal(GeometryBatch geometry, in RectangleF card, ServerStatus status)
    {
        ColorRgba lit = status.Quality switch
        {
            ConnectionQuality.Poor => MenuPalette.ErrorText,
            ConnectionQuality.Fair => MenuPalette.WarningText,
            ConnectionQuality.Unknown => MenuPalette.MeterTrack,
            ConnectionQuality.Excellent or ConnectionQuality.Good => MenuPalette.SuccessText,
            _ => MenuPalette.MeterTrack,
        };
        float x = card.Right - 50f;
        float baseY = card.Y + (card.Height * 0.5f) + 10f;
        for (int bar = 0; bar < 4; bar++)
        {
            float h = 6f + (bar * 5f);
            geometry.FillRectangle(new RectangleF(x + (bar * 8f), baseY - h, 5f, h), bar < status.Bars ? lit : MenuPalette.MeterTrack);
        }

        if (status.Health == ServerHealth.Unreachable)
        {
            geometry.DrawLine(new Vector2(x - 2f, baseY - 20f), new Vector2(x + 31f, baseY + 1f), MenuPalette.ErrorText, 2f);
        }
    }
}
