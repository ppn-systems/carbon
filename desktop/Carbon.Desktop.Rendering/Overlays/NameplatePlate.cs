// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Rendering.Overlays;

/// <summary>One plate as <see cref="NameplateLayout"/> placed it, ready to draw.</summary>
internal struct NameplatePlate
{
    public const float QuadPad = 4f;
    public const float LeadGap = 5f;
    public const float RowGap = 2f;
    public const float DiamondStep = 8f;
    public const float PipSize = 6f;

    /// <summary>Units from the middle of the goal sign to its tips: 10 wide.</summary>
    public const float SignRadius = 5f;

    public ulong Id;
    public OverlayScale Scale;
    public PlateContent Shows;
    public bool Wanted;
    public float CentreX;

    /// <summary>The sail beside the owner on screen, which the plate stands clear of; empty without one.</summary>
    public RectangleF Sail;

    /// <summary>The upper left corner of the plate's own place, before anything moved it.</summary>
    public System.Numerics.Vector2 Own;
    public float Bottom;
    public NameplateTitle? Title;
    public BitmapFont? NameFont;
    public BitmapFont? RealmFont;
    public float BarWidth;
    public float BarHeight;
    public float Health;
    public float Ghost;
    public bool Attacking;
    public ColorRgba Fill;
    public ColorRgba NameColor;
    public ColorRgba LeadColor;
    public ColorRgba RealmColor;
    public ColorRgba Accent;
    public float Alpha;

    /// <summary>Gets the width in pixels of the leading word and the name in one row.</summary>
    public readonly float NameRowWidth =>
        this.Title is not { } title ? 0f
        : this.Scale.Span(title.Lead.Length > 0 ? title.LeadWidth + LeadGap + title.NameWidth : title.NameWidth);

    /// <summary>Gets the width in pixels of the wider row.</summary>
    public readonly float TextWidth => this.Title is { } title ? MathF.Max(this.NameRowWidth, this.Scale.Span(title.RealmWidth)) : 0f;

    /// <summary>Gets the width in pixels of the diamonds that stand beside a name without a bar.</summary>
    public readonly float Marks => this.Shows.Diamonds * this.Scale.Round(DiamondStep);

    /// <summary>Gets the height in pixels of the name's row.</summary>
    public readonly float LineHeight => this.Title is { } title ? this.Scale.Span(title.LineHeight) : 0f;

    /// <summary>Gets the height in pixels of the title's row.</summary>
    public readonly float RealmHeight => this.Title is { } title ? this.Scale.Span(title.RealmHeight) : 0f;

    /// <summary>Gets the y the text rows end at.</summary>
    public readonly float TextBottom =>
        this.BarWidth > 0f ? this.Bottom - this.Scale.Line(1f) - this.BarHeight - this.Scale.Round(RowGap) : this.Bottom;

    /// <summary>
    /// Gets the soft quad behind the name's row or the title's, only as wide as that row; empty for a row without words.
    /// </summary>
    public readonly RectangleF RowQuad(bool titleRow)
    {
        float width = titleRow ? this.Scale.Span(this.Title?.RealmWidth ?? 0f) : this.NameRowWidth;
        float height = titleRow ? this.RealmHeight : this.LineHeight;
        if (width <= 0f)
        {
            return default;
        }

        float pad = this.Scale.Round(QuadPad);
        float top = this.TextBottom - this.LineHeight - (titleRow ? height : 0f);
        return new RectangleF(MathF.Floor(this.CentreX - (width * 0.5f) - pad), top, width + (pad * 2f), height);
    }

    /// <summary>Gets the box of the soft quads behind the text, measured with the fonts the text is drawn in.</summary>
    public readonly RectangleF TextQuad
    {
        get
        {
            if (this.Title is null)
            {
                return default;
            }

            float width = this.TextWidth;
            float height = this.LineHeight + this.RealmHeight;
            float pad = this.Scale.Round(QuadPad);
            return new RectangleF(MathF.Floor(this.CentreX - (width * 0.5f) - pad), this.TextBottom - height, width + (pad * 2f), height);
        }
    }
}
