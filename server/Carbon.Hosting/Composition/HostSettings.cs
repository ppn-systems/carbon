// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Hosting.Launch;
using Carbon.Hosting.Launch.Settings;

namespace Carbon.Hosting.Composition;

/// <summary>What the operator asked for: the launch and how the server is run.</summary>
internal sealed record HostSettings(ServerLaunch Launch, OperationsSettings Operations);
