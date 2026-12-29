// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace Carbon.Desktop.Menu.Browsing;

/// <summary>
/// Small pictures of the land of the listed worlds, one per seed. They are drawn one after another away from the frame
/// and kept until <see cref="Dispose"/>.
/// </summary>
internal sealed class LandThumbnails(Func<ulong, CancellationToken, LandPicture?> draw) : IDisposable
{
    /// <summary>Pixels along one edge of a thumbnail: twice the row's square, for large windows.</summary>
    public const int Side = 112;

    private readonly Lock _gate = new();
    private readonly Dictionary<ulong, byte[]?> _pixels = [];
    private readonly Queue<ulong> _waiting = new();
    private CancellationTokenSource _closing = new();
    private bool _working;

    /// <summary>Gets the work in hand, for tests.</summary>
    internal Task Running { get; private set; } = Task.CompletedTask;

    /// <summary>Gets whether nothing is being drawn.</summary>
    public bool IsIdle
    {
        get
        {
            lock (_gate)
            {
                return !_working;
            }
        }
    }

    /// <summary>
    /// Gets the RGBA rows of <paramref name="seed"/>'s thumbnail, <see cref="Side"/> square, asking for it the first
    /// time. <see langword="null"/> while it is being drawn, and for good when there is no land to show.
    /// </summary>
    public byte[]? Of(ulong seed)
    {
        lock (_gate)
        {
            if (_pixels.TryGetValue(seed, out byte[]? pixels))
            {
                return pixels;
            }

            _pixels.Add(seed, null);
            _waiting.Enqueue(seed);
            if (!_working)
            {
                _working = true;
                CancellationToken token = _closing.Token;
                this.Running = Task.Run(() => this.Work(token), CancellationToken.None);
            }

            return null;
        }
    }

    /// <summary>Gives up the work in hand and forgets every picture; the next <see cref="Of"/> starts again.</summary>
    public void Dispose()
    {
        lock (_gate)
        {
            _closing.Cancel();
            _closing.Dispose();
            _closing = new CancellationTokenSource();
            _pixels.Clear();
            _waiting.Clear();
            _working = false;
        }
    }

    private void Work(CancellationToken token)
    {
        while (true)
        {
            ulong seed;
            lock (_gate)
            {
                if (token.IsCancellationRequested)
                {
                    return;
                }

                if (!_waiting.TryDequeue(out seed))
                {
                    _working = false;
                    return;
                }
            }

            byte[]? small = null;
            try
            {
                if (draw(seed, token) is { } picture)
                {
                    small = LandShrink.ToSide(picture.Pixels, picture.Side, Side);
                }
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested)
            {
                return;
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                Console.Error.WriteLine($"[Worlds] The land of seed {seed} could not be drawn: {ex}");
            }

            lock (_gate)
            {
                if (!token.IsCancellationRequested)
                {
                    _pixels[seed] = small;
                }
            }
        }
    }
}
