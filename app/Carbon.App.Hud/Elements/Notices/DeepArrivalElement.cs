// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.App.Hud.Banners;
using Carbon.App.Hud.Common.Toasts;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Maps.Biomes;

namespace Carbon.App.Hud.Elements.Notices;

/// <summary>The name that comes up out of the dark when the hero comes into a land of the underworld.</summary>
internal sealed class DeepArrivalElement(HudSurface surface, UnderworldSense sense) : ElementView, ITopBanner
{
    /// <summary>Seconds the hero has to stay in a land before it is named, so that a ragged border names nothing.</summary>
    internal const float SettleSeconds = 2f;

    /// <summary>Seconds before a land is named again.</summary>
    internal const float AgainSeconds = 120f;

    private const int LandCount = (int)BiomeKind.SeaOfFire + 1;

    private readonly DeepArrivalWidget _widget = new();
    private readonly float[] _named = new float[LandCount];
    private readonly int[] _visits = new int[LandCount];
    private BiomeKind? _standing;
    private float _stood;
    private float _clock = AgainSeconds;

    private bool IsHeld => surface.TopStack.IsHeld(TopBanner.Deep);

    internal DeepArrivalWidget Widget => _widget;

    /// <summary>Gets whether a name is on the screen now: what would lie under it waits.</summary>
    internal bool IsNaming => _widget.IsVisible && !this.IsHeld;

    /// <summary>Gets the room the name and its smear take on a canvas that wide; empty while none shows.</summary>
    internal RectangleF Room(BitmapFont font, int viewportWidth)
    {
        _widget.Top = surface.TopStack.Deep;
        return this.IsNaming ? _widget.Room(font, viewportWidth) : default;
    }

    public TopCard CardOf(BitmapFont font) => _widget.CardOf(font);

    public float GetVisibleBottom()
    {
        _widget.Top = surface.TopStack.Deep;
        return this.IsHeld || !_widget.IsVisible ? 0f : _widget.Top + DeepArrivalWidget.Height;
    }

    internal override void Step(in ElementStep step)
    {
        _clock += step.FrameDt;
        _widget.ReduceFlashes = surface.Settings.Display.ReduceFlashes;
        _widget.Step(step.FrameDt, step.Covered || this.IsHeld || sense.IsFilmed);
        // A fall takes the name with it: the death screen has the dark to itself.
        if (surface.TopStack.IsEvicted(TopBanner.Deep) || surface.Death.Age > 0f)
        {
            _widget.Dismiss();
        }

        BiomeKind? land = sense.Land;
        if (land != _standing)
        {
            _standing = land;
            _stood = 0f;
            if (land is null)
            {
                _widget.Dismiss();
            }

            return;
        }

        if (land is not { } here || (int)here >= LandCount)
        {
            return;
        }

        float before = _stood;
        _stood += sense.IsFilmed ? 0f : step.FrameDt;
        if (before < SettleSeconds && _stood >= SettleSeconds && (_visits[(int)here] == 0 || _clock - _named[(int)here] >= AgainSeconds))
        {
            _widget.Show(here, _visits[(int)here]++);
            _named[(int)here] = _clock;
        }
    }

    internal override void DrawGeometry(in ElementFrame f)
    {
        if (!this.IsHeld)
        {
            _widget.Top = surface.TopStack.Deep;
            _widget.DrawSmear(f.Geometry, f.Fonts.Ui, f.ViewportWidth);
        }
    }

    internal override void DrawText(SpriteBatch spriteBatch, in ElementFrame f)
    {
        if (!this.IsHeld)
        {
            _widget.Top = surface.TopStack.Deep;
            _widget.DrawText(spriteBatch, f.Font, f.ViewportWidth);
        }
    }
}
