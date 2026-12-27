// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Contracts.Identity.Passwords;

/// <summary>
/// The rules of an account password, shared by the server, which decides, and the client, which warns before it sends
/// (ADR-127 D3).
/// </summary>
public static class PasswordRules
{
    /// <summary>Minimum length of a password an account is given.</summary>
    public const int MinLength = 6;

    /// <summary>Longest password accepted anywhere.</summary>
    public const int MaxLength = 128;

    /// <summary>Gets whether an account may be given <paramref name="password"/>.</summary>
    public static bool IsAllowedLength(string? password) => password is not null && password.Length is >= MinLength and <= MaxLength;

    /// <summary>Gets whether <paramref name="next"/> differs from <paramref name="current"/>, as a change requires.</summary>
    public static bool IsDifferent(string? current, string? next) => !string.Equals(current, next, StringComparison.Ordinal);
}
