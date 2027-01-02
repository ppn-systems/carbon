// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.App.Abstractions.Localization;
using Carbon.App.Abstractions.World.Ports;
using Carbon.App.Hud.Status.Targeting;
using Carbon.App.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.App.Hud.Elements.Notices;

/// <summary>
/// A line of words over something that stands in the world, in the frame of the interaction prompt without a key, while
/// the hero stands by it and nothing to interact with is nearer (ADR-152 D5).
/// </summary>
internal abstract class CaptionElement(HudSurface surface, IWorldTerrainView terrain) : ElementView
{
    private const float Height = 24f;
    private const float Padding = 10f;
    private const float Above = 4f;
    private const float Margin = 4f;

    private (int X, int Y) _at;
    private ulong _seed;
    private BitmapFont? _font;
    private int _localeVersion = -1;
    private string? _words;
    private float _width;

    internal override void DrawSkin(SpriteBatch spriteBatch, in ElementFrame f)
    {
        if (this.TryLayout(in f, out RectangleF box))
        {
            f.Skin.DrawInset(spriteBatch, in box, UiPalette.WindowFill, UiPalette.BorderOuter);
        }
    }

    internal override void DrawText(SpriteBatch spriteBatch, in ElementFrame f)
    {
        if (this.TryLayout(in f, out RectangleF box))
        {
            UiText.DrawCenteredText(spriteBatch, f.Fonts.Ui, _words, in box, UiPalette.TextWarm, UiPalette.TextOutline);
        }
    }

    /// <summary>Gets where the caption stands, on the canvas; false when none is shown.</summary>
    internal bool TryLayout(in ElementFrame f, out RectangleF box)
    {
        box = default;
        if (surface.State.Windows.HasOpen || f.PlayerCanvasPos is not { } hero ||
            !this.TryFind(out int tileX, out int tileY) || !this.TryRead(in f, tileX, tileY))
        {
            return false;
        }

        float size = terrain.ChunkWorld.TileSize;
        float perWorldPixel = f.CameraZoom / surface.Resources.UiScale.Scale;
        Vector2 feet = terrain.LocalPlayerInterpolatedPosition - new Vector2(0f, terrain.LocalPlayerJumpHeight);
        Vector2 centre = hero + ((new Vector2((tileX + 0.5f) * size, (tileY + 0.5f) * size) - feet) * perWorldPixel);
        if (this.IsSomethingNearer(hero, Vector2.Distance(hero, centre)))
        {
            return false;
        }

        float width = _width + (Padding * 2f);
        float x = Math.Clamp(centre.X - (width * 0.5f), Margin, Math.Max(Margin, f.ViewportWidth - width - Margin));
        float y = centre.Y - (size * perWorldPixel * 0.5f) - Above - Height;
        box = new RectangleF(MathF.Floor(x), MathF.Floor(Math.Max(Margin, y)), MathF.Ceiling(width), Height);
        return true;
    }

    private bool IsSomethingNearer(Vector2 hero, float signAway)
    {
        if (surface.State.InteractPrompt is not { } prompt || InteractionPromptWidget.LabelKey(prompt.Kind) is null)
        {
            return false;
        }

        Vector2 thing = surface.Resources.UiScale.ToCanvas(
            new Vector2(prompt.Thing.X + (prompt.Thing.Width * 0.5f), prompt.Thing.Y + (prompt.Thing.Height * 0.5f)));
        return Vector2.Distance(hero, thing) < signAway;
    }

    /// <summary>Finds what the hero stands by that has words.</summary>
    protected abstract bool TryFind(out int tileX, out int tileY);

    /// <summary>Gets the words of the thing on the tile, or <see langword="null"/> when it has none.</summary>
    protected abstract string? WordsAt(int tileX, int tileY);

    // The words are asked for once per thing and language.
    private bool TryRead(in ElementFrame f, int tileX, int tileY)
    {
        int version = GameText.Current.Version;
        if (_at != (tileX, tileY) || _seed != terrain.WorldSeed || _localeVersion != version || !ReferenceEquals(_font, f.Fonts.Ui))
        {
            _at = (tileX, tileY);
            _seed = terrain.WorldSeed;
            _localeVersion = version;
            _font = f.Fonts.Ui;
            _words = this.WordsAt(tileX, tileY);
            _width = _words is null ? 0f : _font.MeasureString(_words, TextLayoutOptions.Default, 1f).Width;
        }

        return _words is not null;
    }
}
