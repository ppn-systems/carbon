// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Hud.Chat.Input;

/// <summary>When the caret is lit: half of every second, and without a break while keys are pressed.</summary>
internal sealed class ChatCaretBlink
{
    private const float HalfPeriod = 0.5f;

    private float _seconds;
    private int _keys;

    /// <summary>Advances the blink; a key taken since the last step starts it over, lit.</summary>
    public void Step(float dt, int keysTaken)
    {
        _seconds = keysTaken == _keys ? (_seconds + dt) % (HalfPeriod * 2f) : 0f;
        _keys = keysTaken;
    }

    /// <summary>Gets whether the caret shows; with Reduce Motion it always does.</summary>
    public bool IsLit(bool reduceMotion) => reduceMotion || _seconds < HalfPeriod;
}
