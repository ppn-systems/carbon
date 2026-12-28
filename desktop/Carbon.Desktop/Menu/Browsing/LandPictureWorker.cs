// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;

namespace Carbon.Desktop.Menu.Browsing;

/// <summary>
/// Draws one picture at a time away from the frame. A new request gives up the one before it, whose picture never arrives.
/// </summary>
internal sealed class LandPictureWorker(Func<ulong, CancellationToken, LandPicture?> draw)
{
    private readonly Lock _gate = new();
    private CancellationTokenSource? _current;
    private Arrival? _arrived;

    /// <summary>Gets the work in hand, for tests.</summary>
    internal Task Running { get; private set; } = Task.CompletedTask;

    /// <summary>Starts on the picture of <paramref name="seed"/>.</summary>
    public void Request(ulong seed)
    {
        CancellationTokenSource request = new();
        CancellationToken token = request.Token;
        lock (_gate)
        {
            this.GiveUp();
            _current = request;
        }

        this.Running = Task.Run(() => this.Work(seed, request, token), CancellationToken.None);
    }

    /// <summary>Gives up the work in hand; nothing of it arrives.</summary>
    public void Cancel()
    {
        lock (_gate)
        {
            this.GiveUp();
        }
    }

    /// <summary>
    /// Takes what the last request came to, once: <see langword="false"/> while it is still being drawn. A picture that
    /// could not be made arrives as <see langword="null"/>.
    /// </summary>
    public bool TryTake(out LandPicture? picture)
    {
        picture = null;
        if (Volatile.Read(ref _arrived) is null)
        {
            return false;
        }

        lock (_gate)
        {
            if (_arrived is not { } arrived)
            {
                return false;
            }

            picture = arrived.Picture;
            _arrived = null;
            return true;
        }
    }

    private void Work(ulong seed, CancellationTokenSource request, CancellationToken token)
    {
        LandPicture? picture = null;
        try
        {
            picture = draw(seed, token);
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
            if (ReferenceEquals(_current, request))
            {
                _arrived = new Arrival(picture);
            }
        }
    }

    private void GiveUp()
    {
        _current?.Cancel();
        _current?.Dispose();
        _current = null;
        _arrived = null;
    }

    private sealed record Arrival(LandPicture? Picture);
}
