// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;

namespace Carbon.Desktop.Rendering.World.Flight;

/// <summary>The caption on its plate at the lower edge, which says where the flight goes.</summary>
internal static class FlightCaption
{
    private const float Height = 40f;
    private const float Gap = 24f;
    private const float Padding = 24f;

    public static void Draw(in FlightRequest request, bool ascending, float shown, float place)
    {
        if (shown <= 0f)
        {
            return;
        }

        string caption = GameText.Get(ascending ? "interact.airship_ascending" : "interact.airship_descending");
        float width = MathF.Round(request.Font.MeasureString(caption, TextLayoutOptions.Default).Width + (2f * Padding));
        float top = request.Canvas.Height - Gap - Height + MathF.Round((1f - place) * (Gap + Height));
        RectangleF plate = new(MathF.Round((request.Canvas.Width - width) * 0.5f), top, width, Height);
        byte alpha = (byte)(255f * shown);

        SpriteBatch sprites = request.Sprites;
        sprites.Begin(DepthSortMode.Immediate, transformMatrix: request.Projection);
        HudPlate.Draw(sprites, request.Skin, in plate, opacity: shown);
        NineSliceUiSkin.DrawCenteredText(sprites, request.Font, caption, plate, UiPalette.TextPrimary.WithAlpha(alpha), UiPalette.PlateGlass.WithAlpha(alpha), 1f);
        sprites.End();
    }
}
