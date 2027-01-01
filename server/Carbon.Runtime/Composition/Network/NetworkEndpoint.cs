// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Threading;
using Carbon.Runtime.Launch.Settings;
using Carbon.Runtime.Launch;
using Nalix.Abstractions.Middleware;
using Nalix.Abstractions.Networking.Packets;

namespace Carbon.Runtime.Composition.Network;

/// <summary>Where the server listens and how its packets are taken.</summary>
/// <param name="Listeners">The ports.</param>
/// <param name="Stop">Cancelled when the server stops.</param>
/// <param name="Probes">See every packet a handler is about to receive; the server has none.</param>
/// <param name="Observability">Key and history paths for a dedicated server; <see langword="null"/> on a local world.</param>
internal sealed record NetworkEndpoint(
    ListenerSettings Listeners,
    CancellationToken Stop,
    IReadOnlyList<IPacketMiddleware<IPacket>> Probes,
    ObservabilityPaths? Observability = null);
