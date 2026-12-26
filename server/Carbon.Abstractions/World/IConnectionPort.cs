// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Abstractions.World;

/// <summary>Gives a feature's port in the world a connection plays in.</summary>
/// <typeparam name="TPort">The port of the feature.</typeparam>
public interface IConnectionPort<out TPort>
    where TPort : class
{
    /// <summary>Gets the port of the world of <paramref name="connectionId"/>, or of the default world.</summary>
    /// <param name="connectionId">The player's connection.</param>
    TPort Resolve(ulong connectionId);
}
