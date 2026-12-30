// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Application.World.Players.Ports;

/// <summary>The codex a returning player is told again.</summary>
internal interface ICodexResend
{
    /// <summary>Sends the player's codex once more.</summary>
    void Resend(PlayerState player);
}
