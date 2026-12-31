// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Hud.Social.Invitations;

/// <summary>What an invitation asks for.</summary>
internal enum InvitationKind : byte
{
    /// <summary>A trade request (ADR-059).</summary>
    Trade = 0,

    /// <summary>A duel challenge (ADR-084).</summary>
    Duel = 1,

    /// <summary>A party invitation (ADR-101).</summary>
    Party = 2,
}
