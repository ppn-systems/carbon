// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Nalix.Abstractions.Primitives;

namespace Carbon.Abstractions.Identity;

/// <summary>A newly issued remember-me token (ADR-037). The plaintext token exists only here and on the client.</summary>
/// <param name="Token">The bearer token: 32 random bytes.</param>
/// <param name="ExpiresAtUtc">When it stops working.</param>
public readonly record struct RememberTokenIssue(Bytes32 Token, DateTimeOffset ExpiresAtUtc);
