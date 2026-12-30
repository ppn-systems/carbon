// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Ui.Skin.Elements;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Hud.Social;

/// <summary>
/// The pointer over the Social window this frame, and the text a tab had to cut under it, which the window shows in a
/// tooltip. One instance is reused, so a frame allocates nothing.
/// </summary>
internal sealed class SocialPointer
{
    /// <summary>Gets or sets the cursor, or <see langword="null"/> when the window must not react to it.</summary>
    public Vector2? Mouse { get; set; }

    /// <summary>Gets or sets whether the left button is held.</summary>
    public bool Down { get; set; }

    /// <summary>Gets the cut text under the cursor, or <see langword="null"/>.</summary>
    public string? Tooltip { get; private set; }

    /// <summary>Gets the rectangle the cut text is in.</summary>
    public RectangleF Anchor { get; private set; }

    public bool Over(in RectangleF bounds) => this.Mouse is { } point && bounds.Contains(point);

    public UiButtonState State(in RectangleF bounds, bool enabled = true) => UiButton.Resolve(in bounds, this.Mouse, this.Down, enabled);

    /// <summary>Forgets the tooltip of the last frame.</summary>
    public void ClearTooltip() => this.Tooltip = null;

    /// <summary>Offers <paramref name="text"/> as the tooltip when it was cut and the cursor is over its row.</summary>
    public void OfferCutText(string text, float textWidth, float maxWidth, in RectangleF row)
    {
        if (textWidth > maxWidth && this.Over(in row))
        {
            this.Tooltip = text;
            this.Anchor = row;
        }
    }
}
