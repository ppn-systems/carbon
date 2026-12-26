// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;

namespace Carbon.Desktop.Tests.Fakes;

/// <summary>
/// Passes TCP, and UDP when it is told the server's port for it, on to a server from a loopback address of its own. The
/// server keeps request limits and lockouts per address for the whole process, so a test that trips one through a relay
/// leaves <c>127.0.0.1</c> to the others. The links that stand can be cut; one opened afterwards passes as before.
/// </summary>
internal sealed class LoopbackRelay : IAsyncDisposable
{
    private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
    private readonly CancellationTokenSource _stop = new();
    private readonly IPAddress _from;
    private readonly ushort _serverPort;
    private readonly LoopbackDatagramRelay? _datagrams;
    private readonly Lock _lock = new();
    private readonly List<RelayedLink> _links = [];
    private readonly List<Task> _pumps = [];
    private readonly Task _accepting;
    private long _serverDelayTicks;
    private volatile TaskCompletionSource _serverHeld = Released();

    public LoopbackRelay(string fromAddress, ushort serverPort, ushort datagramPort = 0)
    {
        _from = IPAddress.Parse(fromAddress);
        _serverPort = serverPort;
        _listener.Start();
        this.Port = (ushort)((IPEndPoint)_listener.LocalEndpoint).Port;
        if (datagramPort != 0)
        {
            _datagrams = new LoopbackDatagramRelay(_from, this.Port, datagramPort);
        }

        _accepting = this.AcceptAsync();
    }

    public ushort Port { get; }

    /// <summary>Gets how many connections were opened through the relay.</summary>
    public int Opened
    {
        get
        {
            lock (_lock)
            {
                return _links.Count;
            }
        }
    }

    /// <summary>Gets or sets how late the relay passes on each chunk the server sends, counted from its reading: a server that answers late.</summary>
    public TimeSpan ServerDelay
    {
        get => TimeSpan.FromTicks(Interlocked.Read(ref _serverDelayTicks));
        set => Interlocked.Exchange(ref _serverDelayTicks, value.Ticks);
    }

    /// <summary>Closes the links that stand, both ends at once: a lost line both sides see.</summary>
    public void Cut() => this.ForEachLink(static link => link.Cut());

    /// <summary>Passes nothing more on the links that stand and closes nothing: a path that died without a word.</summary>
    public void Silence()
    {
        _datagrams?.Silence();
        this.ForEachLink(static link => link.Silence());
    }

    /// <summary>Closes the client's end of the links that stand and keeps the server's: a loss the server has not seen.</summary>
    public void CutClientSide() => this.ForEachLink(static link => link.CutClientSide());

    /// <summary>Gets how many datagrams of the server reached a client.</summary>
    public int DatagramAnswers => _datagrams?.Answers ?? 0;

    /// <summary>Loses every datagram, on new flows too, until <see cref="PassDatagrams"/>.</summary>
    public void LoseDatagrams() => _datagrams?.Lose(true);

    /// <summary>Passes datagrams again.</summary>
    public void PassDatagrams() => _datagrams?.Lose(false);

    /// <summary>Holds what the server sends until <see cref="ReleaseServer"/>: a link that is still and then moves again.</summary>
    public void HoldServer() => _serverHeld = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>Passes on what was held.</summary>
    public void ReleaseServer() => _serverHeld.TrySetResult();

    public async ValueTask DisposeAsync()
    {
        await _stop.CancelAsync().ConfigureAwait(false);
        await _accepting.ConfigureAwait(false);
        await Task.WhenAll(_pumps).ConfigureAwait(false);
        this.ForEachLink(static link => link.Dispose());
        if (_datagrams is not null)
        {
            await _datagrams.DisposeAsync().ConfigureAwait(false);
        }

        _listener.Dispose();
        _stop.Dispose();
    }

    private static TaskCompletionSource Released()
    {
        TaskCompletionSource released = new();
        released.SetResult();
        return released;
    }

    // What a chunk from the server waits for before it is passed on, asked for as the chunk is read: its delay runs from
    // then, and a hold is looked at once the delay is over.
    private async Task HoldAsync(CancellationToken stop)
    {
        if (this.ServerDelay > TimeSpan.Zero)
        {
            await Task.Delay(this.ServerDelay, stop).ConfigureAwait(false);
        }

        await _serverHeld.Task.WaitAsync(stop).ConfigureAwait(false);
    }

    private void ForEachLink(Action<RelayedLink> act)
    {
        lock (_lock)
        {
            foreach (RelayedLink link in _links)
            {
                act(link);
            }
        }
    }

    private async Task AcceptAsync()
    {
        try
        {
            while (true)
            {
                Socket client = await _listener.AcceptSocketAsync(_stop.Token).ConfigureAwait(false);
                RelayedLink link = await RelayedLink
                    .OpenAsync(client, _from, _serverPort, this.HoldAsync, _stop.Token).ConfigureAwait(false);
                lock (_lock)
                {
                    _links.Add(link);
                }

                _pumps.Add(link.PumpAsync());
            }
        }
        catch (OperationCanceledException)
        {
            // The relay is closing.
        }
    }
}
