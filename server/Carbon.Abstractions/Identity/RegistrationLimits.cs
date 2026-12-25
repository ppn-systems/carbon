// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Abstractions.Identity;

/// <summary>Limits on making accounts.</summary>
public static class RegistrationLimits
{
    /// <summary>Accounts one client address may register in ten minutes unless the server configures another number.</summary>
    public const int DefaultPerAddress = 5;
}
