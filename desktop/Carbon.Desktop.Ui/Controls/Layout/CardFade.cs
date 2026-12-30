// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Ui.Skin;

namespace Carbon.Desktop.Ui.Controls.Layout;

/// <summary>
/// When a card or tip shows: after 80 ms on one thing, at once within 250 ms of another one, fading in within 100 ms.
/// Nothing moves, so it is the same with reduced motion.
/// </summary>
internal sealed class CardFade
{
    public const float Delay = 0.08f;
    public const float Warm = 0.25f;
    public const float Fade = 0.1f;

    private int _key;
    private bool _has;
    private float _since;
    private float _lastShown = float.NegativeInfinity;

    /// <summary>Gets the alpha of the card of <paramref name="key"/> at <paramref name="time"/>; 0 while it waits.</summary>
    public float Alpha(int key, float time)
    {
        if (!_has || key != _key || time < _since)
        {
            // Back-dated so a card that follows another one is there at once.
            _since = time - _lastShown <= Warm && time >= _lastShown ? time - Delay - Fade : time;
            _key = key;
            _has = true;
        }

        // A frame that was not asked for the card for a while starts over.
        float age = time - _since - Delay;
        float alpha = age <= 0f ? 0f : UiMotion.EaseOutCubic(MathF.Min(1f, age / Fade));
        if (alpha > 0f)
        {
            _lastShown = time;
        }

        return alpha;
    }

    /// <summary>Forgets the card, when nothing is hovered.</summary>
    public void Reset() => _has = false;
}
