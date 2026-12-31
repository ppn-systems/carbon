// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Configuration.Input;

namespace Carbon.Desktop.Input;

/// <summary>
/// What of this frame's mouse buttons is read: a button's own click and the action bound to it, each or neither. The
/// default reads everything.
/// </summary>
/// <param name="MutedClicks">The buttons whose own click and hold are not read, one bit for each <see cref="InputButton"/>.</param>
/// <param name="MutedActions">The buttons whose bound action is not read, in the same bits.</param>
/// <param name="DismissesMenus">Whether a left press that only fires an action still closes what is open on the HUD.</param>
internal readonly record struct PressShare(byte MutedClicks, byte MutedActions, bool DismissesMenus)
{
    /// <summary>Whether <paramref name="button"/>'s own click and hold are read.</summary>
    public bool Clicks(InputButton button) => (this.MutedClicks & (1 << (int)button)) == 0;

    /// <summary>Whether the action bound to <paramref name="button"/> is read.</summary>
    public bool Acts(InputButton button) => (this.MutedActions & (1 << (int)button)) == 0;
}
