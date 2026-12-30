// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Abstractions.Security;

namespace Carbon.Abstractions.Persistence.Identity;

/// <summary>
/// Persisted player account record mapped cleanly without reflection.
/// </summary>
/// <param name="Id">Unique account identifier.</param>
/// <param name="Username">Original display username.</param>
/// <param name="NormalizedUsername">Invariant uppercase username used for uniqueness lookups.</param>
/// <param name="PasswordVerifier">What the password is checked against (ADR-131).</param>
/// <param name="CreatedAtUtc">Account creation UTC timestamp.</param>
/// <param name="IsBanned">Whether the account is prevented from signing in.</param>
/// <param name="RoleId">RBAC role identifier resolved against <c>resources/config/roles.json</c> (ADR-065).</param>
public sealed record AccountRecord(
    Guid Id,
    string Username,
    string NormalizedUsername,
    PasswordVerifier PasswordVerifier,
    DateTimeOffset CreatedAtUtc,
    bool IsBanned,
    string RoleId = "player");
