// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Runtime.CompilerServices;
using Carbon.Desktop.Abstractions.Chat;

namespace Carbon.Desktop.Hud.Chat;

/// <summary>The box of the chat over time: hovered, coming in and leaving, and how long each line stands without it.</summary>
internal sealed class ChatBox
{
    /// <summary>Seconds after its arrival that a line stands over the world before it fades.</summary>
    public const float IdleFadeSeconds = 8f;

    /// <summary>Seconds the fade takes.</summary>
    public const float FadeSeconds = 1.2f;

    /// <summary>Seconds the box takes to come in.</summary>
    public const float EnterSeconds = 0.18f;

    /// <summary>Seconds the box takes to leave.</summary>
    public const float LeaveSeconds = 0.13f;

    private readonly ConditionalWeakTable<ChatLine, StrongBox<float>> _arrivals = [];
    private float _clock;

    /// <summary>Gets how far the box has come in, 0 (gone) to 1 (in place).</summary>
    public float Open { get; private set; }

    /// <summary>Gets whether the mouse was over the panel on the last step.</summary>
    public bool IsHovered { get; private set; }

    /// <summary>Starts the time a line stands.</summary>
    public void Arrive(ChatLine line) => _arrivals.GetOrCreateValue(line).Value = _clock;

    /// <summary>Advances the age of the lines.</summary>
    public void Age(float seconds) => _clock += seconds;

    /// <summary>Notes whether the mouse is over the panel.</summary>
    public void Hover(bool hovered) => this.IsHovered = hovered;

    /// <summary>Moves the box towards shown or gone.</summary>
    public void Move(float seconds, bool wanted) => this.Open = wanted
        ? Math.Min(1f, this.Open + (seconds / EnterSeconds))
        : Math.Max(0f, this.Open - (seconds / LeaveSeconds));

    /// <summary>
    /// Gets how visible a line is over the world: whole for <see cref="IdleFadeSeconds"/> after it arrived, then fading. A
    /// line with an offer still open stays whole.
    /// </summary>
    public float LineAlpha(ChatLine line)
    {
        ArgumentNullException.ThrowIfNull(line);
        if (line.HasOpenOffer)
        {
            return 1f;
        }

        return _arrivals.TryGetValue(line, out StrongBox<float>? arrived)
            ? Math.Clamp(1f - ((_clock - arrived.Value - IdleFadeSeconds) / FadeSeconds), 0f, 1f)
            : 0f;
    }
}
