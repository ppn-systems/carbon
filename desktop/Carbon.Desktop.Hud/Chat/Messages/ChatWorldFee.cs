// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Desktop.Hud.Chat.Messages;

/// <summary>What one line on the World channel costs, and the flash of its badge when a line could not be paid.</summary>
internal sealed class ChatWorldFee
{
    /// <summary>Seconds the badge flashes red.</summary>
    public const float FlashSeconds = 1.6f;

    /// <summary>Gets or sets the diamonds one World line costs (from the server).</summary>
    public int Diamonds { get; set; }

    /// <summary>Gets the seconds left of the flash.</summary>
    public float RefusalSeconds { get; private set; }

    /// <summary>Gets whether a balance is too small for a line; the server checks again.</summary>
    public bool IsBeyond(long balance) => this.Diamonds > 0 && balance < this.Diamonds;

    /// <summary>Flashes the badge red.</summary>
    public void Flash() => this.RefusalSeconds = FlashSeconds;

    /// <summary>Advances the flash.</summary>
    public void Step(float seconds) => this.RefusalSeconds = Math.Max(0f, this.RefusalSeconds - seconds);
}
