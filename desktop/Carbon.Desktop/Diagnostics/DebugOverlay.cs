// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Configuration.Settings;
using Carbon.Desktop.Hud.Settings.Diagnostics;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Graphics.OpenGL.Abstractions;

namespace Carbon.Desktop.Diagnostics;

/// <summary>
/// The debug panel over the menus and the world, while the player has it on. <see cref="DebugSampler"/> says when its
/// facts are taken again.
/// </summary>
internal sealed class DebugOverlay(DisplaySettings display, DebugPanelText text, Func<DebugSample, DebugFacts> facts)
{
    private readonly DebugSampler _sampler = new();

    /// <summary>Gets or sets the facts a capture shows instead of the game's.</summary>
    public DebugFacts? Pinned { get; set; }

    /// <summary>Gets whether the panel is drawn.</summary>
    public bool IsShown => display.ShowDebug || this.Pinned is not null;

    /// <summary>Times the frame and, when the panel is shown, draws it.</summary>
    public void Draw(IGraphicsDevice device, SpriteBatch spriteBatch, NineSliceUiSkin skin, BitmapFont font, in Matrix4x4 projection, in DebugOverlayFrame frame)
    {
        ArgumentNullException.ThrowIfNull(device);
        ArgumentNullException.ThrowIfNull(spriteBatch);
        _sampler.Time(frame.Seconds);
        if (!this.IsShown)
        {
            _sampler.Forget();
            return;
        }

        if (_sampler.TryTake(frame.Seconds, device.DrawCallCount, device.VertexCount, frame.InWorld, frame.Quality, out DebugSample sample))
        {
            DebugFacts taken = this.Pinned is { } pinned
                ? pinned with { Place = frame.InWorld ? pinned.Place : null }
                : facts(sample);
            text.Take(in taken);
        }

        spriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: projection);
        DebugPanelWidget.Draw(spriteBatch, skin, font, frame.Top, frame.Bottom, text);
        spriteBatch.End();
        _sampler.Drawn(device.DrawCallCount, device.VertexCount);
    }
}
