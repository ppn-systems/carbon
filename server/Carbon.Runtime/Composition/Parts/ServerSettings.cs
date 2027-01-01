// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Runtime.Launch;
using Carbon.Runtime.Launch.Settings;

namespace Carbon.Runtime.Composition.Parts;

/// <summary>What the operator asked for: the launch and how the server is run.</summary>
internal sealed record ServerSettings(ServerLaunch Launch, OperationsSettings Operations);
