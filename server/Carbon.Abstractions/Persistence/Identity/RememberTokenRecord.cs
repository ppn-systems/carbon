// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Nalix.Abstractions.Primitives;

namespace Carbon.Abstractions.Persistence.Identity;

/// <summary>A stored remember-me token (ADR-037). Only the SHA-256 hash of the token is ever persisted.</summary>
/// <param name="TokenHash">SHA-256 of the token bytes.</param>
/// <param name="AccountId">Account the token signs in.</param>
/// <param name="ExpiresAtUtc">When the token stops working.</param>
public sealed record RememberTokenRecord(Bytes32 TokenHash, Guid AccountId, DateTimeOffset ExpiresAtUtc);
