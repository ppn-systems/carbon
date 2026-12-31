// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Hud.ItemCells.Cards;
using Carbon.Desktop.Abstractions.Configuration.Profiles;
using Carbon.Desktop.Abstractions.Configuration.Settings;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Hud.Banners;
using Carbon.Desktop.Hud.Common;
using Carbon.Desktop.Hud.Common.Toasts;
using Carbon.Desktop.VectorArt;
using Carbon.Graphics.Windowing.Abstractions;

namespace Carbon.Desktop.Hud.Elements;

/// <summary>What every part of the HUD that takes the mouse shares: the window state, the settings and the canvas mapping.</summary>
internal sealed class HudSurface(HudUiState state, PlayerFiles files, HudResourceSet resources) : IHudDisplay
{
    public HudUiState State { get; } = state;

    public UiSettingsStore Store { get; } = files.Settings;

    public UiSettings Settings { get; } = files.Settings.Settings;

    public bool IsOwnWorld => this.State.IsOwnWorld;

    public HeroStore Heroes { get; } = files.Heroes;

    /// <summary>Gets or sets the graphics quality the renderer draws with; the chosen one until it has drawn.</summary>
    public GraphicsQuality QualityInUse { get; set; } = files.Settings.Settings.Display.GraphicsQuality ?? GraphicsQualityPolicy.BeforeFirstFrame;

    public HudResourceSet Resources { get; } = resources;

    /// <summary>Where the top-centre cards of this frame start.</summary>
    public HudTopStack TopStack { get; } = new();

    /// <summary>Where the top-left frames of this frame stand.</summary>
    public HudLeftColumn LeftColumn { get; } = new();

    /// <summary>This frame's low-health warning, read by the screen's edge and the health bar.</summary>
    public LowHealthWatch LowHealth { get; } = new();

    /// <summary>The death screen's clock, read by the veil and the dialog.</summary>
    public DeathMotion Death { get; } = new();

    /// <summary>Gets or sets the vector art the windows draw icons from.</summary>
    public IVectorArtLibrary? Art { get; set; }

    /// <summary>Gets or sets the game window the display settings act on; <see langword="null"/> in tests and tools.</summary>
    public IGameWindow? Window { get; set; }

    /// <summary>Gets or sets what makes the item cards of the windows and the hotbar; the HUD sets it when it is built.</summary>
    public ItemCardFactory Cards { get; set; } = null!;

    /// <summary>Gets or sets where the ping is read; <see langword="null"/> in tools and most tests.</summary>
    public ILinkPing? Link { get; set; }

    /// <summary>Gets the ping to show: a capture's own, or the session's.</summary>
    public PingReading Ping => this.PinnedPing ?? this.Link?.Ping ?? default;

    /// <summary>Gets or sets the ping a capture shows instead of the session's.</summary>
    public PingReading? PinnedPing { get; set; }

    /// <summary>Gets or sets what opens the folder of the log; <see langword="null"/> in tests and tools.</summary>
    public Action? OpenLogFolder { get; set; }

    /// <summary>Gets or sets how a text is put on the clipboard, and whether it was taken; <see langword="null"/> offers no copy.</summary>
    public Func<string, bool>? CopyText { get; set; }

    /// <summary>Maps a window-pixel point and window size onto the UI-scale canvas.</summary>
    public (Vector2 Point, int Width, int Height) ToCanvas(Vector2 windowPoint, int windowWidth, int windowHeight) =>
        this.Resources.ToCanvas(windowPoint, windowWidth, windowHeight);

    /// <summary>Maps a window-pixel point and window width onto the canvas, with the window height last seen (width-only callers).</summary>
    public (Vector2 Point, int Width) ToCanvas(Vector2 windowPoint, int windowWidth) =>
        this.Resources.ToCanvas(windowPoint, windowWidth);
}
