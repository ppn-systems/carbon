// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Menu.Backdrop;

/// <summary>
/// The backdrop of the account menus: a night sky with drifting fireflies. It belongs to <see cref="MenuFlow"/>, so it
/// survives screen changes and never restarts.
/// </summary>
internal sealed class MenuBackdrop(bool animate)
{
    private float _time;

    /// <summary>Gets the seconds the backdrop has moved.</summary>
    public float Time => _time;

    public bool IsPaused { get; private set; }

    public void Advance(float dt)
    {
        if (animate && !this.IsPaused && dt > 0f)
        {
            _time += MathF.Min(dt, 0.1f);
        }
    }

    public void Pause() => this.IsPaused = true;

    public void Resume() => this.IsPaused = false;

    /// <summary>
    /// Draws the backdrop over the whole viewport; <paramref name="geometry"/> must not be in a batch.
    /// Pass <paramref name="endBatch"/> = <see langword="false"/> to keep the window-pixel geometry batch open.
    /// </summary>
    public void Render(GeometryBatch geometry, int width, int height, bool endBatch = true)
    {
        ArgumentNullException.ThrowIfNull(geometry);
        if (width <= 0 || height <= 0)
        {
            return;
        }

        geometry.Begin(Matrix4x4.CreateOrthographicOffCenter(0f, width, height, 0f, -1f, 1f));
        MenuBackdropRenderer.DrawSky(geometry, width, height, _time, 1f);
        MenuBackdropRenderer.DrawAtmosphere(geometry, width, height, _time);
        MenuBackdropRenderer.DrawFireflies(geometry, width, height, _time);
        if (endBatch)
        {
            geometry.End();
        }
    }
}
