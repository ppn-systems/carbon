// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Desktop.Abstractions.Configuration.Servers;
using Carbon.Desktop.Ui.Menu.Server;

namespace Carbon.Desktop.Menu.Browsing.Servers;

/// <summary>The probes of the listed servers: which are running and what each has answered.</summary>
internal sealed class ServerChecks(IServerProbe probe) : IDisposable
{
    private readonly List<ServerStatus> _status = [];
    private readonly List<Task<TimeSpan?>?> _probes = [];
    private CancellationTokenSource? _probing;

    /// <summary>Gets what server <paramref name="index"/> of the last <see cref="Start"/> shows.</summary>
    public ServerStatus this[int index] => _status[index];

    /// <summary>Cancels what is running and probes every one of <paramref name="servers"/>.</summary>
    public void Start(IReadOnlyList<GameServer> servers)
    {
        ArgumentNullException.ThrowIfNull(servers);
        this.Cancel();
        _probing = new CancellationTokenSource();
        _status.Clear();
        _probes.Clear();
        for (int i = 0; i < servers.Count; i++)
        {
            _status.Add(ServerStatus.Checking);
            _probes.Add(probe.ProbeAsync(servers[i], _probing.Token));
        }
    }

    /// <summary>Takes the answers that have arrived.</summary>
    public void Collect()
    {
        for (int i = 0; i < _probes.Count; i++)
        {
            if (_probes[i] is not { IsCompleted: true } done)
            {
                continue;
            }

            _probes[i] = null;
            _ = done.Exception; // observed: a probe that failed reads as unreachable
            _status[i] = ServerStatus.FromProbe(done.IsCompletedSuccessfully ? done.Result : null);
        }
    }

    /// <summary>Stops the running probes; what has answered stays.</summary>
    public void Cancel()
    {
        _probing?.Cancel();
        _probing?.Dispose();
        _probing = null;
    }

    /// <inheritdoc/>
    public void Dispose() => this.Cancel();
}
