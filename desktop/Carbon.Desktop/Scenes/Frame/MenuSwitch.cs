// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Graphics.Scenes.Abstractions;
using Carbon.Graphics.Scenes.Base;

namespace Carbon.Desktop.Scenes.Frame;

/// <summary>Leaves a menu screen for the next scene.</summary>
internal static class MenuSwitch
{
    /// <summary>Switches to the scene <paramref name="create"/> builds, disposing it if the switch throws.</summary>
    public static void To(SceneContext context, Func<GameScene> create)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(create);
        GameScene? pending = null;
        try
        {
            pending = create();

            // Menu to menu: no fade to black, the shared backdrop and title stay and the new panel slides in.
            context.Scenes.ChangeScene(pending, transitionDuration: pending is MenuScene ? 0f : 0.15f);
            pending = null;
        }
        finally
        {
            pending?.Dispose();
        }
    }
}
