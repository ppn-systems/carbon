// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Ui.Menu;
using Carbon.Desktop.Ui.Menu.Forms;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Scenes.Joining;

/// <summary>The four bars under a new password that say how strong it is.</summary>
internal static class PasswordStrengthMeter
{
    private const int Steps = 4;
    private const float SegmentWidth = 34f;
    private const float Gap = 4f;

    public static void Draw(GeometryBatch geometry, in RectangleF field, PasswordStrengthLevel level)
    {
        ArgumentNullException.ThrowIfNull(geometry);
        int lit = (int)level;
        ColorRgba color = level switch
        {
            PasswordStrengthLevel.TooShort or PasswordStrengthLevel.Weak => MenuPalette.ErrorText,
            PasswordStrengthLevel.Fair => MenuPalette.WarningText,
            PasswordStrengthLevel.Good or PasswordStrengthLevel.Strong => MenuPalette.SuccessText,
            _ => MenuPalette.SuccessText,
        };
        float x = field.Right - ((SegmentWidth + Gap) * Steps) + Gap;
        float y = field.Bottom + 10f;
        for (int i = 0; i < Steps; i++)
        {
            geometry.FillRectangle(new RectangleF(x + (i * (SegmentWidth + Gap)), y, SegmentWidth, 5f), i < lit ? color : MenuPalette.MeterTrack);
        }
    }
}
