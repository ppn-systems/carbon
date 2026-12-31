// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Hud.Composition;
using Carbon.Desktop.Hud.Settings.Diagnostics;
using Carbon.Desktop.Menu;
using Carbon.Graphics.Scenes.Base;

namespace Carbon.Desktop.CaptureHooks;

/// <summary>
/// Optional automation hook injected by external screenshot/review tools (<c>Carbon.ScreenshotTool</c>);
/// <see langword="null"/> in the shipping game executable.
/// </summary>
internal interface ICaptureSession
{
    /// <summary>Gets whether the studio boot splash screen should be skipped immediately.</summary>
    bool SkipSplash { get; }

    /// <summary>
    /// Attempts to handle <c>CARBON_CAPTURE_SCENE</c> redirection when entering the start scene.
    /// </summary>
    bool TryStartCaptureScene(MenuFlow flow, out Func<GameScene>? nextSceneFactory);

    /// <summary>Gets the facts the debug panel shows in the picture; <see langword="null"/> leaves it to the player's switch.</summary>
    DebugFacts? PinnedDebugFacts { get; }

    /// <summary>Creates a menu-scene capture driver for <paramref name="sceneName"/> if active.</summary>
    IMenuSceneCapture? CreateMenuCapture(string sceneName);

    /// <summary>Creates a world-scene capture driver once the HUD renderer has initialized.</summary>
    IWorldSceneCapture? CreateWorldCapture(IWorldSession session, HudOverlayRenderer hud);
}
