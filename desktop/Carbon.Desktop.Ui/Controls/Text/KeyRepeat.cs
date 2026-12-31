// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Ui.Controls.Text;

/// <summary>A held key or button: it repeats after 360 ms and then every 55 ms. The press itself is the caller's.</summary>
internal sealed class KeyRepeat
{
    public const float Delay = 0.36f;
    public const float Interval = 0.055f;

    private float _held;
    private float _since;

    /// <summary>Gets whether the key repeats this frame.</summary>
    public bool Step(bool pressed, bool down, float dt)
    {
        if (pressed || !down)
        {
            _held = 0f;
            _since = 0f;
            return false;
        }

        _held += dt;
        if (_held < Delay)
        {
            return false;
        }

        _since += dt;
        if (_since < Interval)
        {
            return false;
        }

        _since = 0f;
        return true;
    }
}
