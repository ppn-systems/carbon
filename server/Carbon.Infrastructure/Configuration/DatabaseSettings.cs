// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Abstractions.Persistence;

namespace Carbon.Infrastructure.Configuration;

/// <summary>Where the world is kept.</summary>
public sealed record DatabaseSettings
{
    /// <summary>Gets the persistence provider.</summary>
    public required DatabaseProvider Provider { get; init; }

    /// <summary>Gets the connection string. It may hold a password, so it is left out of <see cref="ToString"/>.</summary>
    public required string ConnectionString { get; init; }

    /// <summary>Everything but what is secret.</summary>
    public override string ToString() => $"{nameof(DatabaseSettings)} {{ Provider = {this.Provider} }}";
}
