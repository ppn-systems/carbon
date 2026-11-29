// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Identity;

namespace Carbon.Abstractions.Identity;

/// <summary>
/// Result of an authentication or account registration attempt.
/// </summary>
/// <param name="Status">Authentication outcome.</param>
/// <param name="AccountId">Authenticated account ID when <paramref name="Status"/> is <see cref="AuthStatus.Ok"/>.</param>
public readonly record struct AuthOutcome(AuthStatus Status, Guid AccountId);
