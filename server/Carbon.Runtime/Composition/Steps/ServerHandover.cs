// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Runtime.Launch;

namespace Carbon.Runtime.Composition.Steps;

/// <summary>What the program that holds the server handed over for its listeners.</summary>
/// <param name="Folders">Where the server writes what is not its database.</param>
/// <param name="Stop">Ends the serving.</param>
/// <param name="OnReady">Called once the ports take connections.</param>
internal sealed record ServerHandover(ServerFolders Folders, CancellationToken Stop, Func<ServerPorts, Task>? OnReady);
