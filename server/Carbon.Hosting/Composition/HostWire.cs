// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Abstractions.World.Sinks;
using Carbon.Hosting.Networking;

namespace Carbon.Hosting.Composition;

/// <summary>The live connections and what the worlds send through them.</summary>
internal sealed record HostWire(SessionTransportRegistry Transports, StreamSender Sender, WorldSinks Sinks);
