// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;

namespace Carbon.Desktop.Tests.Fakes;

/// <summary>Passes UDP on for a <see cref="LoopbackRelay"/>: one socket towards the server for every client it hears.</summary>
internal sealed class LoopbackDatagramRelay : IAsyncDisposable
{
    private readonly Socket _listener = new(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
    private readonly CancellationTokenSource _stop = new();
    private readonly Dictionary<EndPoint, Flow> _flows = [];
    private readonly Lock _lock = new();
    private readonly List<Task> _pumps = [];
    private readonly IPAddress _from;
    private readonly IPEndPoint _server;
    private readonly Task _receiving;

    public LoopbackDatagramRelay(IPAddress from, ushort port, ushort serverPort)
    {
        _from = from;
        _server = new IPEndPoint(IPAddress.Loopback, serverPort);
        _listener.Bind(new IPEndPoint(IPAddress.Loopback, port));
        _receiving = this.ReceiveAsync();
    }

    private volatile bool _losing;

    private int _answers;

    /// <summary>Gets how many datagrams of the server reached a client.</summary>
    public int Answers => Volatile.Read(ref _answers);

    public void Lose(bool all) => _losing = all;

    public void Silence()
    {
        lock (_lock)
        {
            foreach (Flow flow in _flows.Values)
            {
                flow.Silent = true;
            }
        }
    }

    public async ValueTask DisposeAsync()
    {
        await _stop.CancelAsync().ConfigureAwait(false);
        await _receiving.ConfigureAwait(false);
        await Task.WhenAll(_pumps).ConfigureAwait(false);
        foreach (Flow flow in _flows.Values)
        {
            flow.Dispose();
        }

        _listener.Dispose();
        _stop.Dispose();
    }

    private async Task ReceiveAsync()
    {
        byte[] buffer = new byte[65536];
        while (!_stop.IsCancellationRequested)
        {
            try
            {
                SocketReceiveFromResult got = await _listener
                    .ReceiveFromAsync(buffer, SocketFlags.None, new IPEndPoint(IPAddress.Any, 0), _stop.Token).ConfigureAwait(false);
                Flow flow = this.FlowFrom(got.RemoteEndPoint);
                if (!flow.Silent && !_losing)
                {
                    _ = await flow.Up.SendToAsync(buffer.AsMemory(0, got.ReceivedBytes), SocketFlags.None, _server, _stop.Token).ConfigureAwait(false);
                }
            }
            catch (Exception ex) when (ex is OperationCanceledException or SocketException)
            {
                // Closing, or a client that is gone answered with a refusal.
            }
        }
    }

    private Flow FlowFrom(EndPoint client)
    {
        lock (_lock)
        {
            if (!_flows.TryGetValue(client, out Flow? flow))
            {
                flow = new Flow(_from);
                _flows.Add(client, flow);
                _pumps.Add(this.AnswerAsync(flow, client));
            }

            return flow;
        }
    }

    private async Task AnswerAsync(Flow flow, EndPoint client)
    {
        byte[] buffer = new byte[65536];
        while (!_stop.IsCancellationRequested)
        {
            try
            {
                SocketReceiveFromResult got = await flow.Up
                    .ReceiveFromAsync(buffer, SocketFlags.None, new IPEndPoint(IPAddress.Any, 0), _stop.Token).ConfigureAwait(false);
                if (!flow.Silent && !_losing)
                {
                    _ = await _listener.SendToAsync(buffer.AsMemory(0, got.ReceivedBytes), SocketFlags.None, client, _stop.Token).ConfigureAwait(false);
                    _ = Interlocked.Increment(ref _answers);
                }
            }
            catch (Exception ex) when (ex is OperationCanceledException or SocketException)
            {
                // Closing, or the other end is gone.
            }
        }
    }

    private sealed class Flow : IDisposable
    {
        private volatile bool _silent;

        public Flow(IPAddress from) => this.Up.Bind(new IPEndPoint(from, 0));

        public Socket Up { get; } = new(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);

        public void Dispose() => this.Up.Dispose();

        public bool Silent
        {
            get => _silent;
            set => _silent = value;
        }
    }
}
