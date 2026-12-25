// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Desktop.Ui.Skin;

/// <summary>
/// Shared HUD spacing and type scale in UI canvas units (1280x720 reference). Widgets use these instead of inline
/// offsets and text scales so spacing and readability can be tuned in one place.
/// </summary>
public static class UiMetrics
{
    /// <summary>Hairline gap (4 units).</summary>
    public const float Space1 = 4f;

    /// <summary>Default gap between related items (8 units).</summary>
    public const float Space2 = 8f;

    /// <summary>Panel padding (12 units).</summary>
    public const float Space3 = 12f;

    /// <summary>Gap between unrelated groups (16 units).</summary>
    public const float Space4 = 16f;

    /// <summary>Inset of a window's content from its sides and bottom.</summary>
    public const float WindowInset = 16f;

    /// <summary>Where a window's content starts below its top edge.</summary>
    public const float WindowContentTop = 46f;

    /// <summary>Gap between the cards of a window.</summary>
    public const float WindowCardGap = 8f;

    /// <summary>Inset of the content of a card.</summary>
    public const float CardInset = 12f;

    /// <summary>Text scale of captions, badges and key hints: 12 px from the 16 px baked fonts, the smallest readable size.</summary>
    public const float CaptionScale = 0.75f;

    /// <summary>Text scale of body and HUD values (14 px).</summary>
    public const float BodyScale = 0.875f;

    /// <summary>Text scale of panel titles (18 px).</summary>
    public const float TitleScale = 1.125f;

    /// <summary>Returns <paramref name="scale"/> raised to <see cref="CaptionScale"/> so no text drops below 12 px.</summary>
    /// <param name="scale">The requested text scale.</param>
    /// <returns>The readable text scale.</returns>
    internal static float Readable(float scale) => MathF.Max(scale, CaptionScale);
}
