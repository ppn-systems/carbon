// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Hud.Targeting;
using Carbon.Desktop.Hud.Villages;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Maps.Landmarks;

namespace Carbon.Desktop.Hud.Elements;

/// <summary>
/// The name of the village over its sign, in the frame of the interaction prompt without a key, while the hero stands by
/// the sign and nothing to interact with is nearer (ADR-152 D5).
/// </summary>
internal sealed class VillageSignElement(HudSurface surface) : HudElementView
{
    private const float Height = 24f;
    private const float Padding = 10f;
    private const float Above = 4f;
    private const float Margin = 4f;

    private (int X, int Y) _sign;
    private ulong _seed;
    private BitmapFont? _font;
    private int _localeVersion = -1;
    private string? _name;
    private float _nameWidth;

    internal override void DrawSkin(SpriteBatch spriteBatch, in HudFrame f)
    {
        if (this.TryLayout(in f, out RectangleF box))
        {
            f.Skin.DrawInset(spriteBatch, in box, UiPalette.WindowFill, UiPalette.BorderOuter);
        }
    }

    internal override void DrawText(SpriteBatch spriteBatch, in HudFrame f)
    {
        if (this.TryLayout(in f, out RectangleF box))
        {
            UiText.DrawCenteredText(spriteBatch, f.Fonts.Ui, _name, in box, UiPalette.TextWarm, UiPalette.TextOutline);
        }
    }

    /// <summary>Gets where the caption stands, on the canvas; false when none is shown.</summary>
    internal bool TryLayout(in HudFrame f, out RectangleF box)
    {
        box = default;
        if (surface.State.Windows.HasOpen || f.PlayerCanvasPos is not { } hero ||
            !NearbyVillageSign.TryFind(f.World, out int tileX, out int tileY) || !this.TryName(in f, tileX, tileY))
        {
            return false;
        }

        float size = f.World.ChunkWorld.TileSize;
        float perWorldPixel = f.CameraZoom / surface.Resources.UiScale.Scale;
        Vector2 feet = f.World.LocalPlayerInterpolatedPosition - new Vector2(0f, f.World.LocalPlayerJumpHeight);
        Vector2 centre = hero + ((new Vector2((tileX + 0.5f) * size, (tileY + 0.5f) * size) - feet) * perWorldPixel);
        if (this.IsSomethingNearer(hero, Vector2.Distance(hero, centre)))
        {
            return false;
        }

        float width = _nameWidth + (Padding * 2f);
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

    // The village is asked for once per sign, its name once per sign and language.
    private bool TryName(in HudFrame f, int tileX, int tileY)
    {
        int version = GameText.Current.Version;
        if (_sign != (tileX, tileY) || _seed != f.World.WorldSeed || _localeVersion != version || !ReferenceEquals(_font, f.Fonts.Ui))
        {
            _sign = (tileX, tileY);
            _seed = f.World.WorldSeed;
            _localeVersion = version;
            _font = f.Fonts.Ui;
            _name = VillageLookup.TryGetAt(f.World, tileX, tileY, out PointOfInterest village)
                ? VillageNames.Of(_seed, village.Type, village.TileX, village.TileY)
                : null;
            _nameWidth = _name is null ? 0f : _font.MeasureString(_name, TextLayoutOptions.Default, 1f).Width;
        }

        return _name is not null;
    }
}
