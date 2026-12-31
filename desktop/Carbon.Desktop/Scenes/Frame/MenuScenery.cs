// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Menu.Backdrop;
using Carbon.Graphics.Scenes.Abstractions;

namespace Carbon.Desktop.Scenes.Frame;

/// <summary>What goes on behind every menu screen while it is entered: the backdrop and the menu music.</summary>
internal sealed class MenuScenery(MenuBackdrop backdrop, Action refresh, Action playMusic)
{
    /// <summary>Starts, or takes up again, what the screen before may have left.</summary>
    public void Enter()
    {
        refresh();
        backdrop.Resume();
        playMusic();
    }

    /// <summary>Moves the backdrop on one frame, toward the side of the window the pointer is on.</summary>
    public void Advance(SceneContext context, float dt)
    {
        ArgumentNullException.ThrowIfNull(context);

        // -1 at the left edge of the window and 1 at the right.
        float across = context.WindowWidth > 0 ? (context.Input.Mouse.Position.X / context.WindowWidth * 2f) - 1f : 0f;
        backdrop.Advance(dt, across);
    }

    /// <summary>Rests the backdrop.</summary>
    public void Leave(bool forTheWorld)
    {
        backdrop.Pause();
        if (forTheWorld)
        {
            // No menu draws the backdrop again until the player comes back; free its meshes for the world.
            backdrop.ReleaseGpu();
        }
    }
}
