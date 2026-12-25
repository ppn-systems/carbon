// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Infrastructure.Configuration;

/// <summary>Who is an owner, and how many accounts an address may register.</summary>
public sealed record AccountSettings
{
    /// <summary>Gets the user names that are owners, separated by commas or semicolons (ADR-065).</summary>
    public required string Owners { get; init; }

    /// <summary>Gets how many accounts one address may register in ten minutes; 0 is no limit.</summary>
    public required int MaxRegistrationsPerAddress { get; init; }
}
