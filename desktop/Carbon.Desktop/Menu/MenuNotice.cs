// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading;

namespace Carbon.Desktop.Menu;

/// <summary>The one line the next screen has to tell the player, such as that a file could not be written.</summary>
internal sealed class MenuNotice
{
    private string? _message;

    /// <summary>Gets what the next screen has to tell the player, if anything, and forgets it.</summary>
    public string? Take() => Interlocked.Exchange(ref _message, null);

    /// <summary>Keeps <paramref name="message"/> for the screen the player is in.</summary>
    public void Tell(string message) => Volatile.Write(ref _message, message);
}
