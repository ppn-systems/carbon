// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.Chat;

namespace Carbon.Desktop.Hud.Social.Invitations;

/// <summary>One invitation that waits, as a card shows it.</summary>
/// <param name="Kind">What is asked.</param>
/// <param name="Key">The other player's network id, or the chat offer's notice id for a party.</param>
/// <param name="Name">Who asks, or who was asked for one's own.</param>
/// <param name="IsOwn">Whether the local player sent it and waits for the answer.</param>
/// <param name="ArrivedAt">When it came; the cards stand in this order.</param>
/// <param name="ExpiresAt">When it runs out.</param>
/// <param name="Line">The chat line that carries the offer (party), or <see langword="null"/>.</param>
internal readonly record struct Invitation(
    InvitationKind Kind,
    ulong Key,
    string Name,
    bool IsOwn,
    DateTimeOffset ArrivedAt,
    DateTimeOffset ExpiresAt,
    ChatLine? Line = null)
{
    /// <summary>Gets the share of the waiting time that is left at <paramref name="now"/>, 1 to 0.</summary>
    public float ShareLeft(DateTimeOffset now)
    {
        double total = Math.Max(0.001d, (this.ExpiresAt - this.ArrivedAt).TotalSeconds);
        return (float)Math.Clamp((this.ExpiresAt - now).TotalSeconds / total, 0d, 1d);
    }
}
