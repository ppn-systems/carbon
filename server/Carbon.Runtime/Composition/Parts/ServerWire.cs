// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Abstractions.World.Sinks;
using Carbon.Runtime.Networking;

namespace Carbon.Runtime.Composition.Parts;

/// <summary>The live connections and what the worlds send through them.</summary>
internal sealed record ServerWire(SessionTransportRegistry Transports, StreamSender Sender, WorldSinks Sinks);
