// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Rendering.Fonts;

/// <summary>
/// Cohesive set of baked <see cref="BitmapFont"/> instances for all <see cref="GameFontRole"/> semantics at one UI scale.
/// Disposes every unique font instance once when released.
/// </summary>
public sealed class GameFontSet : IDisposable
{
    /// <summary>Initializes a new instance reusing a single shared font across all roles (fallback / test mode).</summary>
    public GameFontSet(BitmapFont shared)
    {
        ArgumentNullException.ThrowIfNull(shared);
        this.Ui = shared;
        this.Display = shared;
        this.Arcane = shared;
        this.Numeric = shared;
        this.DisplayTitle = shared;
        this.Caption = shared;
        this.NumericCaption = shared;
    }

    /// <summary>Initializes a new instance with distinct role-specific baked fonts.</summary>
    public GameFontSet(BitmapFont ui, BitmapFont display, BitmapFont arcane, BitmapFont numeric)
        : this(ui, display, arcane, numeric, display)
    {
    }

    /// <summary>Initializes a new instance with distinct role-specific baked fonts plus a crisp 3x display title font.</summary>
    public GameFontSet(BitmapFont ui, BitmapFont display, BitmapFont arcane, BitmapFont numeric, BitmapFont displayTitle)
        : this(ui, display, arcane, numeric, displayTitle, ui, numeric)
    {
    }

    /// <summary>
    /// Initializes a new instance with distinct role fonts plus caption fonts baked at the caption pixel size, so small
    /// text is rasterized for its own size instead of being minified from the body atlas.
    /// </summary>
    public GameFontSet(BitmapFont ui, BitmapFont display, BitmapFont arcane, BitmapFont numeric, BitmapFont displayTitle, BitmapFont caption, BitmapFont numericCaption)
    {
        ArgumentNullException.ThrowIfNull(ui);
        ArgumentNullException.ThrowIfNull(display);
        ArgumentNullException.ThrowIfNull(arcane);
        ArgumentNullException.ThrowIfNull(numeric);
        ArgumentNullException.ThrowIfNull(displayTitle);
        ArgumentNullException.ThrowIfNull(caption);
        ArgumentNullException.ThrowIfNull(numericCaption);
        this.Ui = ui;
        this.Display = display;
        this.Arcane = arcane;
        this.Numeric = numeric;
        this.DisplayTitle = displayTitle;
        this.Caption = caption;
        this.NumericCaption = numericCaption;
    }

    /// <summary>Gets the primary UI font (<c>Inter</c>).</summary>
    public BitmapFont Ui { get; }

    /// <summary>Gets the display serif font (<c>Cinzel</c>).</summary>
    public BitmapFont Display { get; }

    /// <summary>Gets the arcane/relic uncial font (<c>Uncial Antiqua</c>).</summary>
    public BitmapFont Arcane { get; }

    /// <summary>Gets the condensed combat/stats numeric font (<c>Roboto Condensed</c>).</summary>
    public BitmapFont Numeric { get; }

    /// <summary>Gets the high-resolution display title font (<c>Cinzel</c> baked for 3x title rendering).</summary>
    public BitmapFont DisplayTitle { get; }

    /// <summary>Gets the UI font baked at the caption size (12 px at 1x); draw it at scale 1.</summary>
    public BitmapFont Caption { get; }

    /// <summary>Gets the numeric font baked at the caption size (12 px at 1x); draw it at scale 1.</summary>
    public BitmapFont NumericCaption { get; }

    /// <summary>Resolves the <see cref="BitmapFont"/> mapped to <paramref name="role"/>.</summary>
    public BitmapFont Resolve(GameFontRole role) => role switch
    {
        GameFontRole.Display => this.Display,
        GameFontRole.Arcane => this.Arcane,
        GameFontRole.Numeric => this.Numeric,
        GameFontRole.Ui or _ => this.Ui,
    };

    /// <inheritdoc/>
    public void Dispose()
    {
        BitmapFont[] fonts = [this.Ui, this.Display, this.Arcane, this.Numeric, this.DisplayTitle, this.Caption, this.NumericCaption];
        for (int i = 0; i < fonts.Length; i++)
        {
            if (Array.IndexOf(fonts, fonts[i], 0, i) < 0)
            {
                fonts[i].Dispose();
            }
        }
    }
}
