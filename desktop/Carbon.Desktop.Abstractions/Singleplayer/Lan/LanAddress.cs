// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Primitives.Net;

namespace Carbon.Desktop.Abstractions.Singleplayer.Lan;

/// <summary>An address a guest may reach this machine at, and the kind of network it is on.</summary>
/// <param name="Origin">The kind of network.</param>
/// <param name="Host">The address, as "Direct connection" takes it.</param>
public readonly record struct LanAddress(AddressOrigin Origin, string Host);
