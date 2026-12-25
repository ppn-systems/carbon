// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Desktop.Menu.Backdrop;

/// <summary>
/// The time of the title scene and the pointer it follows. Time moves only while a menu scene drives it; a still scene
/// never moves and shows the night.
/// </summary>
internal sealed class TitleSceneClock
{
    /// <summary>Seconds dusk takes to become night.</summary>
    public const float DuskSeconds = 90f;

    /// <summary>The moment a still picture shows.</summary>
    private const float StillTime = 7.3f;

    private const float PointerEaseSeconds = 0.13f;
    private float _elapsed;
    private float _pointer;

    /// <summary>Gets or sets a value indicating whether nothing moves (motion off or Reduce Motion).</summary>
    public bool Still { get; set; }

    public bool IsPaused { get; private set; }

    public float Time => this.Still ? StillTime : _elapsed;

    public float Dusk => this.Still ? 0f : MathF.Max(0f, 1f - (_elapsed / DuskSeconds));

    /// <summary>Gets the eased pointer position across the window, -1 to 1.</summary>
    public float Pointer => this.Still ? 0f : _pointer;

    public void Pause() => this.IsPaused = true;

    public void Resume() => this.IsPaused = false;

    /// <summary>Advances time and eases toward <paramref name="pointer"/> (-1 left edge, 1 right edge).</summary>
    public void Advance(float dt, float pointer)
    {
        if (this.IsPaused || this.Still || dt <= 0f)
        {
            return;
        }

        float step = MathF.Min(dt, 0.1f);
        _elapsed += step;
        _pointer += (Math.Clamp(pointer, -1f, 1f) - _pointer) * (1f - MathF.Exp(-step / PointerEaseSeconds));
    }

    /// <summary>Returns how many whole cells a layer of the given depth is shifted.</summary>
    public int Offset(int depth) => -(int)MathF.Round(this.Pointer * depth);
}
