// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Rendering.Atmospherics;

/// <summary>The hour of the day and the clock the sky's animations run on.</summary>
/// <param name="startHour">Hour of day at start.</param>
/// <param name="dayLength">Real seconds per in-game day; zero or less stops the offline day.</param>
internal sealed class DayClock(float startHour, float dayLength)
{
    /// <summary>Gets the hour of day, 0..24.</summary>
    public float Hour { get; private set; } = Wrap(startHour);

    /// <summary>
    /// Gets the animation clock in seconds: rain, shade, birds and fireflies move with it. It runs on frame time, so it
    /// goes on while the server owns the hour.
    /// </summary>
    public float AnimationTime { get; private set; }

    /// <summary>Takes the server's hour.</summary>
    public void SyncTo(float hour) => this.Hour = Wrap(hour);

    /// <summary>Advances the animation clock.</summary>
    public void Animate(float dt) => this.AnimationTime += dt;

    /// <summary>Advances the offline day cycle.</summary>
    public void PassDay(float dt)
    {
        if (dt > 0f && dayLength > 0f)
        {
            this.Hour = (this.Hour + (dt * 24f / dayLength)) % 24f;
        }
    }

    private static float Wrap(float hour) => ((hour % 24f) + 24f) % 24f;
}
