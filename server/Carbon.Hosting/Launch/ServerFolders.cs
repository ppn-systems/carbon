// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Hosting.Launch;

/// <summary>Where a server writes what is not its database.</summary>
public sealed record ServerFolders
{
    /// <summary>Gets the folder the first passwords of owner accounts are written to (ADR-137).</summary>
    public required string Settings { get; init; }

    /// <summary>Gets the key and history of a dedicated server; a local world uses neither.</summary>
    public ObservabilityPaths? Observability { get; init; }

    /// <summary>Gets the file a health check reads; a local world writes none.</summary>
    public string? HeartbeatFile { get; init; }
}
