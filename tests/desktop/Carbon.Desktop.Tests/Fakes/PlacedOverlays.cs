// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Desktop.Rendering.Camera;
using Carbon.Desktop.Rendering.Common;
using Carbon.Desktop.Rendering.Feedback;
using Carbon.Desktop.Rendering.Overlays;
using Carbon.Desktop.Rendering.Overlays.LootAndFishing;
using Carbon.Desktop.Rendering.Overlays.Nameplates;
using Carbon.Desktop.Rendering.World.Loot;
using Carbon.Desktop.Ui.Fonts;
using Carbon.Graphics.Batching.Camera;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Tests.Fakes;

/// <summary>Where the plates and the loot names of a still world stand, frame after frame.</summary>
internal sealed class PlacedOverlays
{
    public const float Frame = 1f / 60f;

    private readonly OverlayLayout _layout = new(new LootLabelLayout(new LootDropTracker()));
    private readonly CombatFeedbackTracker _feedback = new();
    private readonly StillWorld _world;
    private readonly GameFontSet _fonts;
    private float _time;

    public PlacedOverlays(StillWorld world, GameFontSet fonts)
    {
        _world = world;
        _fonts = fonts;
        this.Camera = new CameraRig2D(new Camera2D(1280, 720), false);
        this.Camera.SnapTo(world.LocalPlayerInterpolatedPosition);
    }

    public CameraRig2D Camera { get; }

    public void Run(int frames)
    {
        for (int i = 0; i < frames; i++)
        {
            _time += Frame;
            _feedback.Update(_world, _world, _world.Events, Frame, _time, null);
            OverlayFrame frame = TestOverlay.Frame(_feedback, this.Camera, _fonts, _time) with { Art = HeroArt.Library };
            _layout.Layout(in frame, _world.Figures(), _world.Own(), _world.Roll());
        }
    }

    /// <summary>Gets the room of every plate shown, by owner: its text and bar.</summary>
    public Dictionary<ulong, RectangleF> Plates()
    {
        Dictionary<ulong, RectangleF> boxes = [];
        foreach (NameplatePlate plate in _layout.Plates)
        {
            if (plate.Alpha <= 0f || plate.Title is null)
            {
                continue;
            }

            RectangleF name = plate.RowQuad(titleRow: false);
            RectangleF title = plate.RowQuad(titleRow: true);
            RectangleF text = title.Width <= 0f ? name : new RectangleF(
                MathF.Min(name.X, title.X), title.Y, MathF.Max(name.Width, title.Width), name.Y + name.Height - title.Y);
            float bottom = MathF.Max(text.Y + text.Height, plate.Bottom);
            boxes[plate.Id] = new RectangleF(text.X, text.Y, text.Width, bottom - text.Y);
        }

        return boxes;
    }

    /// <summary>Gets the soft quad of every loot name shown; <paramref name="names"/> are those of the drops, in world order.</summary>
    public List<RectangleF> Loot(params string[] names)
    {
        List<RectangleF> quads = [];
        foreach (LootLine line in _layout.Loot.Lines)
        {
            if (!line.Shown)
            {
                continue;
            }

            string label = line.Source < 0 ? "+" + line.More : names[line.Source];
            quads.Add(LootLabelRenderer.QuadOf(new Vector2(line.CentreX, line.Bottom), label, _fonts.Ui, OverlayScale.One));
        }

        return quads;
    }

    public RectangleF Hero()
    {
        RectangleF body = HeroOutline.LocalBox(_world.Figures(), _world.Own(), HeroArt.Library);
        Vector2 top = this.Camera.Camera.WorldToScreen(new Vector2(body.X, body.Y));
        Vector2 end = this.Camera.Camera.WorldToScreen(new Vector2(body.X + body.Width, body.Y + body.Height));
        return new RectangleF(top.X, top.Y, end.X - top.X, end.Y - top.Y);
    }
}
