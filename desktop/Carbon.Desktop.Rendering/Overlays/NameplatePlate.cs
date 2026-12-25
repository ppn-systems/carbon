// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Rendering.Overlays;

/// <summary>One plate as <see cref="NameplateLayout"/> placed it, ready to draw.</summary>
internal struct NameplatePlate
{
    public const float QuadPad = 4f;
    public const float LevelGap = 5f;
    public const float RowGap = 2f;
    public const float DiamondStep = 8f;
    public const float PipSize = 6f;

    public ulong Id;
    public NameplateTier Tier;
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
    public ColorRgba LevelColor;
    public ColorRgba RealmColor;
    public ColorRgba Accent;
    public int Diamonds;
    public float Alpha;

    /// <summary>Gets the width of the level and the name in one row.</summary>
    public readonly float NameRowWidth =>
        this.Title is not { } title ? 0f
        : title.Level.Length > 0 ? title.LevelWidth + LevelGap + title.NameWidth
        : title.NameWidth;

    /// <summary>Gets the y the text rows end at.</summary>
    public readonly float TextBottom => this.BarWidth > 0f ? this.Bottom - 1f - this.BarHeight - RowGap : this.Bottom;

    /// <summary>Gets the soft quad behind the text; it is measured with the fonts the text is drawn in.</summary>
    public readonly RectangleF TextQuad
    {
        get
        {
            if (this.Title is not { } title)
            {
                return default;
            }

            float width = MathF.Max(this.NameRowWidth, title.RealmWidth);
            float height = title.LineHeight + title.RealmHeight;
            return new RectangleF(MathF.Floor(this.CentreX - (width * 0.5f) - QuadPad), this.TextBottom - height, width + (QuadPad * 2f), height);
        }
    }
}
