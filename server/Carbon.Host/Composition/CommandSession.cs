// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading;
using Carbon.Host.Lifecycle;
using Carbon.Infrastructure.Configuration;

namespace Carbon.Host.Composition;

/// <summary>What kind of run the commands are in: a local world's sidecar or a public server, and what stops it.</summary>
internal sealed record CommandSession(SingleplayerSettings? Singleplayer, int? ParentPid, CancellationTokenSource Stop, WorldPause? Pause = null, LocalNetworkControl? Network = null);
