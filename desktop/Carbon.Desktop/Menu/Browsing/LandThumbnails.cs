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

    // Each pixel is the average of the square of the land it covers, so a river does not flicker in and out.
    internal static byte[] Shrink(byte[] source, int sourceSide)
    {
        byte[] result = new byte[Side * Side * 4];
        for (int y = 0; y < Side; y++)
        {
            int top = y * sourceSide / Side;
            int bottom = Math.Max(top + 1, (y + 1) * sourceSide / Side);
            for (int x = 0; x < Side; x++)
            {
                int left = x * sourceSide / Side;
                int right = Math.Max(left + 1, (x + 1) * sourceSide / Side);
                int r = 0, g = 0, b = 0, a = 0;
                for (int row = top; row < bottom; row++)
                {
                    for (int column = left; column < right; column++)
                    {
                        int at = ((row * sourceSide) + column) * 4;
                        r += source[at];
                        g += source[at + 1];
                        b += source[at + 2];
                        a += source[at + 3];
                    }
                }

                int count = (bottom - top) * (right - left);
                int into = ((y * Side) + x) * 4;
                result[into] = (byte)(r / count);
                result[into + 1] = (byte)(g / count);
                result[into + 2] = (byte)(b / count);
                result[into + 3] = (byte)(a / count);
            }
        }

        return result;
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
                    small = Shrink(picture.Pixels, picture.Side);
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
