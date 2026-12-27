// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Identity.SignIn;

namespace Carbon.Abstractions.Identity;

/// <summary>
/// Result of an authentication or account registration attempt.
/// </summary>
/// <param name="Status">Authentication outcome.</param>
/// <param name="AccountId">Authenticated account ID when <paramref name="Status"/> is <see cref="AuthStatus.Ok"/>.</param>
/// <param name="RoleId">Canonical RBAC role identifier persisted on the account (ADR-065).</param>
/// <param name="Username">Canonical username associated with the authenticated account.</param>
public readonly record struct AuthOutcome(
    AuthStatus Status,
    Guid AccountId,
    string RoleId = "player",
    string Username = "");
