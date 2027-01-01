// Copyright (c) 2026 PPN Systems. All rights reserved.

using Nalix.Abstractions.Networking;
using Nalix.Abstractions.Security;
using Nalix.Framework.Injection;
using Nalix.Network.Connections;
using Nalix.Network.RateLimiting;
using Nalix.Runtime.Groups;

namespace Carbon.Hosting.Composition;

/// <summary>
/// Takes out of the process what Nalix keeps of a stopped server and would hand to the next one: the connection hub, on
/// which the stopped server's callbacks still hang, the guard with what it counted of each address, and the groups. The
/// packet registry, the pools and the configuration stay, as a client beside the server uses them too (ADR-221 D8).
/// </summary>
internal static class ServerLeftovers
{
    public static void Remove()
    {
        // Nalix disposes an instance when the last type it is registered under is removed.
        InstanceManager instances = InstanceManager.Instance;
        _ = instances.RemoveInstance(typeof(GroupMembershipObserver));
        _ = instances.RemoveInstance(typeof(IConnectionGroupRegistry));
        _ = instances.RemoveInstance(typeof(IConnectionBroadcaster));
        _ = instances.RemoveInstance(typeof(ConnectionHub));
        _ = instances.RemoveInstance(typeof(IConnectionHub));
        _ = instances.RemoveInstance(typeof(IProofOfWorkPolicy));
        _ = instances.RemoveInstance(typeof(ConnectionGuard));
        _ = instances.RemoveInstance(typeof(IConnectionGuard));
    }
}
