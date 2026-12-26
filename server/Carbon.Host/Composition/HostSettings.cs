// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Host.Configuration;
using Carbon.Infrastructure.Configuration;

namespace Carbon.Host.Composition;

/// <summary>What the operator asked for: the launch and how the server is run.</summary>
internal sealed record HostSettings(ServerLaunch Launch, OperationsOptions Operations);
