// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading;
using Carbon.Hosting.Launch.Settings;
using Carbon.Hosting.Lifecycle.Singleplayer;

namespace Carbon.Hosting.Composition.Commands;

/// <summary>What kind of run the commands are in: a local world's sidecar or a public server, and what stops it.</summary>
internal sealed record CommandSession(SingleplayerSettings? Singleplayer, CancellationTokenSource Stop, WorldPause? Pause = null, LocalNetworkControl? Network = null);
