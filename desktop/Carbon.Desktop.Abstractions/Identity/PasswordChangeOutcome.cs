// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Identity.Passwords;

namespace Carbon.Desktop.Abstractions.Identity;

/// <summary>What came of a password change request (ADR-127).</summary>
/// <param name="Code">The server's answer, or <see langword="null"/> when none came.</param>
/// <param name="Grant">The new remember token that replaces the revoked one, when this client needs it.</param>
public readonly record struct PasswordChangeOutcome(PasswordChangeCode? Code, RememberTokenGrant? Grant = null);
