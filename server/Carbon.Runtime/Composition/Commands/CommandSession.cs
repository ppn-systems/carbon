// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading;
using Carbon.Runtime.Launch.Settings;
using Carbon.Runtime.Lifecycle.LocalWorld;

namespace Carbon.Runtime.Composition.Commands;

/// <summary>What kind of run the commands are in: a local world's sidecar or a public server, and what stops it.</summary>
internal sealed record CommandSession(LocalWorldLaunch? LocalWorld, CancellationTokenSource Stop, WorldPause? Pause = null, LocalWorldDoor? Door = null);
