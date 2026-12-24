// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Session;
using System.Numerics;
using Carbon.Desktop.Hud.Character;

namespace Carbon.Desktop.Hud.Windows;

/// <summary>One tab of the player window: the window draws, hit-tests and focuses through the active one.</summary>
public abstract class HudPlayerTab
{
    internal abstract PlayerModalTab Tab { get; }

    internal virtual int FocusPage => 0;

    internal abstract void Render(in HudWindowFrame frame);

    internal abstract bool HitCloseButton(Vector2 mouse, int width, int height);

    internal abstract bool Contains(Vector2 mouse, int width, int height);

    internal abstract void CollectFocus(HudFocusTargets targets, IWorldSession world, int width, int height);
}
