// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Abstractions.Commands;

/// <summary>
/// Narrow operational port invoked by <c>/reload</c> and <c>/stop</c> without coupling application handlers to host shutdown primitives.
/// </summary>
public interface IServerLifecyclePort
{
    /// <summary>Reloads runtime config catalogs and returns whether the reload succeeded along with the active manifest version.</summary>
    (bool Ok, uint ManifestVersion) ReloadConfig();

    /// <summary>Requests an orderly host shutdown.</summary>
    void RequestShutdown();
}
