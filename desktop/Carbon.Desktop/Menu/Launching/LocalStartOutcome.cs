// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Singleplayer;

namespace Carbon.Desktop.Menu.Launching;

/// <summary>How the start of a local world ended: in a world, with a reason, or cancelled.</summary>
internal readonly record struct LocalStartOutcome(LocalWorldEntry? World, string ErrorMessage, bool IsCanceled, bool MustChoose = false)
{
    public static LocalStartOutcome Canceled { get; } = new(null, string.Empty, IsCanceled: true);

    /// <summary>The host serves the world: with a hero in it, or with the hero still to be chosen.</summary>
    public static LocalStartOutcome Entered(LocalWorldEntry world, bool mustChoose) => new(world, string.Empty, IsCanceled: false, mustChoose);

    public static LocalStartOutcome Failed(string message) => new(null, message, IsCanceled: false);
}
