// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading;
using Carbon.Host.Launch.Settings;
using Carbon.Host.Lifecycle.Singleplayer;

namespace Carbon.Host.Composition.Commands;

/// <summary>What kind of run the commands are in: a local world's sidecar or a public server, and what stops it.</summary>
internal sealed record CommandSession(SingleplayerSettings? Singleplayer, int? ParentPid, CancellationTokenSource Stop, WorldPause? Pause = null, LocalNetworkControl? Network = null);
