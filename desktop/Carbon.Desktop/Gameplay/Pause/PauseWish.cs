// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Desktop.Gameplay.Pause;

/// <summary>
/// What the local server was last told: the wish is worked out from the state of each frame, sent when it changes and
/// sent again when a send failed (ADR-199 D3).
/// </summary>
/// <param name="send">Tells the server to pause or go on; whether the line was sent.</param>
internal sealed class PauseWish(Func<bool, bool> send)
{
    private readonly Func<bool, bool> _send = send ?? throw new ArgumentNullException(nameof(send));

    /// <summary>Gets whether the server was told to pause and not yet to go on.</summary>
    public bool IsPaused { get; private set; }

    /// <summary>Takes a frame's situation; whether the world is paused after it.</summary>
    public bool Step(in PauseSituation situation) => this.Want(situation.WantsPause);

    /// <summary>Lets the world go on, as it is left.</summary>
    public void Release() => _ = this.Want(paused: false);

    private bool Want(bool paused)
    {
        if (paused != this.IsPaused && _send(paused))
        {
            this.IsPaused = paused;
        }

        return this.IsPaused;
    }
}
