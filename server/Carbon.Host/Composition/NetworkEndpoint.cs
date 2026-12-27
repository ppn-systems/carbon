// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Threading;
using Carbon.Infrastructure.Configuration;
using Nalix.Abstractions.Middleware;
using Nalix.Abstractions.Networking.Packets;

namespace Carbon.Host.Composition;

/// <summary>Where the server listens and how its packets are taken.</summary>
/// <param name="Listeners">The ports.</param>
/// <param name="LoopbackOnly">A local world: only this machine signs in.</param>
/// <param name="Stop">Cancelled when the server stops.</param>
/// <param name="Probes">See every packet a handler is about to receive; the server has none.</param>
/// <param name="Observability">Key and history paths for a dedicated server; <see langword="null"/> on a local world.</param>
internal sealed record NetworkEndpoint(
    ListenerSettings Listeners,
    bool LoopbackOnly,
    CancellationToken Stop,
    IReadOnlyList<IPacketMiddleware<IPacket>> Probes,
    ObservabilityPaths? Observability = null);
