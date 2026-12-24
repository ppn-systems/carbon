// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Abstractions.Commands;

/// <summary>
/// Narrow operational port invoked by <c>/reload</c> and <c>/stop</c> without coupling application handlers to host shutdown primitives.
/// </summary>
public interface IServerLifecyclePort
{
    /// <summary>
    /// Reloads roles and config, both or neither. Returns whether it did, the active manifest version and, when it did
    /// not, what was refused.
    /// </summary>
    (bool Ok, uint ManifestVersion, string Refused) ReloadConfig();

    /// <summary>Requests an orderly host shutdown.</summary>
    void RequestShutdown();
}
