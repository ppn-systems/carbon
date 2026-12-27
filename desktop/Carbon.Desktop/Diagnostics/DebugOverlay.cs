// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Hud.Diagnostics;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Graphics.OpenGL.Abstractions;

namespace Carbon.Desktop.Diagnostics;

/// <summary>
/// The debug panel over the menus and the world, while the player has it on. It times every frame, and asks for its facts
/// at most four times a second.
/// </summary>
internal sealed class DebugOverlay(DisplaySettings display, DebugPanelText text, Func<DebugSample, DebugFacts> facts)
{
    private const double RefreshSeconds = 0.25;

    private readonly FramePace _pace = new();
    private double _due;
    private long _drawsAfter;
    private long _verticesAfter;
    private bool _counted;

    /// <summary>Gets or sets the facts a capture shows instead of the game's.</summary>
    public DebugFacts? Pinned { get; set; }

    /// <summary>Gets whether the panel is drawn.</summary>
    public bool IsShown => display.ShowDebug || this.Pinned is not null;

    /// <summary>Times the frame and, when the panel is shown, draws it.</summary>
    public void Draw(IGraphicsDevice device, SpriteBatch spriteBatch, NineSliceUiSkin skin, BitmapFont font, in Matrix4x4 projection, in DebugOverlayFrame frame)
    {
        ArgumentNullException.ThrowIfNull(device);
        ArgumentNullException.ThrowIfNull(spriteBatch);
        _pace.Add(frame.Seconds);
        if (!this.IsShown)
        {
            _counted = false;
            _due = 0d;
            return;
        }

        this.Refresh(device, in frame);
        spriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: projection);
        DebugPanelWidget.Draw(spriteBatch, skin, font, frame.Top, frame.Bottom, text);
        spriteBatch.End();
        _drawsAfter = device.DrawCallCount;
        _verticesAfter = device.VertexCount;
        _counted = true;
    }

    // The counters run on: a frame is what was counted since the panel last ended.
    private void Refresh(IGraphicsDevice device, in DebugOverlayFrame frame)
    {
        _due -= frame.Seconds;
        if (_due > 0d && _counted)
        {
            return;
        }

        _due = RefreshSeconds;
        DebugSample sample = new(
            _pace.Fps,
            _pace.WorstMs,
            _counted ? device.DrawCallCount - _drawsAfter : 0L,
            _counted ? device.VertexCount - _verticesAfter : 0L,
            frame.InWorld,
            frame.Quality);
        DebugFacts taken = this.Pinned is { } pinned
            ? pinned with { Place = frame.InWorld ? pinned.Place : null }
            : facts(sample);
        text.Take(in taken);
    }
}
