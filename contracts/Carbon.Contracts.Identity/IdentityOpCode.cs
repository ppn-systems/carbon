// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Contracts.Identity;

/// <summary>
/// Opcodes of the identity module, band <c>0x2000-0x2FFF</c> (ADR-191 D2): a request is even, the packet that answers only it is the
/// request + 1, and everything else the server sends starts at the band + <c>0x800</c>.
/// </summary>
public static class IdentityOpCode
{
    // ── SignIn ──────────────────────────────────────────────────────────────────
    // Registering, signing in and signing out.

    /// <summary>Registers a new player account.</summary>
    public const ushort Register = 0x2000;

    /// <summary>Authenticates an existing player account.</summary>
    public const ushort Login = 0x2002;

    /// <summary>Logs out the active session and clears identity binding.</summary>
    public const ushort Logout = 0x2004;

    /// <summary>Server response to <see cref="Register"/> or <see cref="Login"/>.</summary>
    public const ushort AuthResult = 0x2800;

    // ── Tokens ──────────────────────────────────────────────────────────────────
    // The remember-me token of a device.

    /// <summary>Requests a remember-me device token for the signed-in account (ADR-037).</summary>
    public const ushort RememberTokenRequest = 0x2020;

    /// <summary>Signs in using a previously issued remember-me token (ADR-037).</summary>
    public const ushort TokenSignInRequest = 0x2022;

    /// <summary>Revokes a remember-me token on log out (ADR-037).</summary>
    public const ushort RememberTokenRevoke = 0x2024;

    /// <summary>Server response to <see cref="RememberTokenRequest"/> with the issued token (ADR-037).</summary>
    public const ushort RememberTokenResult = 0x2820;

    // ── Passwords ───────────────────────────────────────────────────────────────
    // Changing the password of an account.

    /// <summary>Changes the password, or only signs the other devices out (ADR-127).</summary>
    public const ushort PasswordChange = 0x2040;

    /// <summary>Server response to <see cref="PasswordChange"/> (ADR-127).</summary>
    public const ushort PasswordChangeResult = 0x2041;

    // ── Profiles ────────────────────────────────────────────────────────────────
    // What is known about a profile name before signing in.

    /// <summary>Checks whether a unified profile name is available, registered, or online (ADR-075).</summary>
    public const ushort ProfileStatusRequest = 0x2060;

    /// <summary>Server response to <see cref="ProfileStatusRequest"/> with availability and spawn world metadata (ADR-075).</summary>
    public const ushort ProfileStatusReply = 0x2061;

    // ── Characters ──────────────────────────────────────────────────────────────
    // The characters of an account and entering the world with one.

    /// <summary>Requests the authenticated account's character roster.</summary>
    public const ushort CharacterListRequest = 0x2080;

    /// <summary>One character summary item streamed in response to <see cref="CharacterListRequest"/>.</summary>
    public const ushort CharacterSummary = 0x2081;

    /// <summary>Creates a new playable character under the authenticated account.</summary>
    public const ushort CharacterCreate = 0x2082;

    /// <summary>Selects a character to enter the authoritative world simulation.</summary>
    public const ushort CharacterSelect = 0x2084;

    /// <summary>Server response to <see cref="CharacterSelect"/> authorizing world entry.</summary>
    public const ushort CharacterEnterWorld = 0x2085;
}
