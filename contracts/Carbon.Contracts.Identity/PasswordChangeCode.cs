// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Contracts.Identity;

/// <summary>
/// What became of a <see cref="C2S.PasswordChangeRequest"/> (ADR-127). Append-only values for wire compatibility.
/// </summary>
public enum PasswordChangeCode : byte
{
    /// <summary>Done: every other session and remembered sign-in of the account is gone.</summary>
    Ok = 0,

    /// <summary>The current password is not the account's.</summary>
    WrongPassword = 1,

    /// <summary>The new password is shorter or longer than allowed.</summary>
    InvalidNewPassword = 2,

    /// <summary>The new password is the current one.</summary>
    SamePassword = 3,

    /// <summary>Too many tries or wrong passwords; ask again later.</summary>
    TooManyTries = 4,

    /// <summary>This server has no account passwords to change (a single-player world).</summary>
    Unavailable = 5,
}
