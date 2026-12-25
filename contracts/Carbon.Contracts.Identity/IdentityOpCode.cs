// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Contracts.Identity;

/// <summary>
/// Carbon identity, authentication, and character selection protocol opcodes.
/// <para>Range <c>0x0100–0x01FF</c> is reserved for the Identity module.</para>
/// </summary>
public static class IdentityOpCode
{
    // ── C2S: Client → Server (0x0101–0x010F) ────────────────────────────────

    /// <summary>Registers a new player account.</summary>
    public const ushort Register = 0x0101;

    /// <summary>Authenticates an existing player account.</summary>
    public const ushort Login = 0x0102;

    /// <summary>Requests the authenticated account's character roster.</summary>
    public const ushort CharacterListRequest = 0x0103;

    /// <summary>Creates a new playable character under the authenticated account.</summary>
    public const ushort CharacterCreate = 0x0104;

    /// <summary>Selects a character to enter the authoritative world simulation.</summary>
    public const ushort CharacterSelect = 0x0105;

    /// <summary>Logs out the active session and clears identity binding.</summary>
    public const ushort Logout = 0x0106;

    /// <summary>Requests a remember-me device token for the signed-in account (ADR-037).</summary>
    public const ushort RememberTokenRequest = 0x0107;

    /// <summary>Signs in using a previously issued remember-me token (ADR-037).</summary>
    public const ushort TokenSignInRequest = 0x0108;

    /// <summary>Revokes a remember-me token on log out (ADR-037).</summary>
    public const ushort RememberTokenRevoke = 0x0109;

    /// <summary>Checks whether a unified profile name is available, registered, or online (ADR-075).</summary>
    public const ushort ProfileStatusRequest = 0x010A;

    /// <summary>Changes the password, or only signs the other devices out (ADR-127).</summary>
    public const ushort PasswordChange = 0x010B;

    // ── S2C: Server → Client request-response (0x0110–0x011F) ───────────────

    /// <summary>Server response to <see cref="Register"/> or <see cref="Login"/>.</summary>
    public const ushort AuthResult = 0x0110;

    /// <summary>Server response to <see cref="CharacterSelect"/> authorizing world entry.</summary>
    public const ushort CharacterEnterWorld = 0x0111;

    /// <summary>Server response to <see cref="RememberTokenRequest"/> with the issued token (ADR-037).</summary>
    public const ushort RememberTokenResult = 0x0112;

    /// <summary>Server response to <see cref="ProfileStatusRequest"/> with availability and spawn world metadata (ADR-075).</summary>
    public const ushort ProfileStatusReply = 0x0113;

    /// <summary>Server response to <see cref="PasswordChange"/> (ADR-127).</summary>
    public const ushort PasswordChangeResult = 0x0114;

    // ── S2C: Server → Client stream (0x0120–0x012F) ─────────────────────────

    /// <summary>One character summary item streamed in response to <see cref="CharacterListRequest"/>.</summary>
    public const ushort CharacterSummary = 0x0120;
}
