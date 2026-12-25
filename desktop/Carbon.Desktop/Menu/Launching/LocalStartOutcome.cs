// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Singleplayer;

namespace Carbon.Desktop.Menu.Launching;

/// <summary>How the start of a local world ended: in a world, with a reason, or cancelled.</summary>
internal readonly record struct LocalStartOutcome(LocalWorldEntry? World, string ErrorMessage, bool IsCanceled)
{
    public static LocalStartOutcome Canceled { get; } = new(null, string.Empty, IsCanceled: true);

    public static LocalStartOutcome Entered(LocalWorldEntry world) => new(world, string.Empty, IsCanceled: false);

    public static LocalStartOutcome Failed(string message) => new(null, message, IsCanceled: false);
}
