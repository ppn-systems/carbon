// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Hud.Social.Invitations;

/// <summary>Where on the invitation cards a point lies.</summary>
internal enum InvitationHit : byte
{
    /// <summary>On no card.</summary>
    None = 0,

    /// <summary>On a card, but on neither button.</summary>
    Card = 1,

    /// <summary>On the accept button of an incoming invitation.</summary>
    Accept = 2,

    /// <summary>On the other button: decline, or take one's own back.</summary>
    Dismiss = 3,
}
