// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.App.Abstractions.Configuration;
using Carbon.App.Abstractions.Configuration.Profiles;
using Carbon.App.Abstractions.Configuration.Settings;
using Carbon.App.Audio.Playback;
using Carbon.App.Ui.Fonts;
using Carbon.Desktop.Diagnostics;
using Carbon.Desktop.Menu.Browsing;
using Carbon.Graphics.Batching.Camera;
using Carbon.Graphics.Windowing.Abstractions;

namespace Carbon.Desktop.Menu;

/// <summary>
/// What the menu screens are shown and heard with: the camera, the scale, the sound, the art, the line under the title and,
/// once there is a window, what belongs to it.
/// </summary>
internal sealed class MenuStage(
    Camera2D camera,
    UiScaleState ui,
    GameAudio? audio,
    EffectiveModAssets mods,
    DesktopOptions options,
    PlayerFiles files,
    TitleSplash splash)
{
    private readonly DesktopOptions _options = options ?? throw new ArgumentNullException(nameof(options));
    private readonly PlayerFiles _files = files ?? throw new ArgumentNullException(nameof(files));

    public Camera2D Camera { get; } = camera ?? throw new ArgumentNullException(nameof(camera));

    /// <summary>
    /// Gets the UI scale the menus and the in-game HUD share: one choice, one scale and one font cache. Each menu screen
    /// re-reads the saved choice once when it loads.
    /// </summary>
    public UiScaleState Ui { get; } = ui ?? throw new ArgumentNullException(nameof(ui));

    /// <summary>Gets the client audio service (ADR-057); <see langword="null"/> in tests and tools.</summary>
    public GameAudio? Audio { get; } = audio;

    /// <summary>Gets the mod assets in effect and what is built from them.</summary>
    public EffectiveModAssets Mods { get; } = mods ?? throw new ArgumentNullException(nameof(mods));

    /// <summary>Gets the line under the title.</summary>
    public TitleSplash Splash { get; } = splash ?? throw new ArgumentNullException(nameof(splash));

    /// <summary>Gets or sets the name of the graphics chip, known once the window is loaded; auto judges by it.</summary>
    public string? GraphicsChip { get; set; }

    /// <summary>Gets the quality the menus are drawn in: the forced one, the chosen one, or the one judged for the chip.</summary>
    public GraphicsQuality QualityInUse => GraphicsQualityPolicy.Resolve(
        _options.View.GraphicsQualityOverride, _files.Settings.Settings.Display.GraphicsQuality, this.GraphicsChip);

    /// <summary>Gets or sets the game window the display settings act on; <see langword="null"/> in tests and tools.</summary>
    public IGameWindow? Window { get; set; }

    /// <summary>Gets or sets the optional automated screenshot session hook; <see langword="null"/> in play.</summary>
    public ICaptureSession? Capture { get; set; }

    /// <summary>Gets or sets the debug panel over every screen; <see langword="null"/> in tests.</summary>
    public DebugOverlay? Overlay { get; set; }

    /// <summary>Gets or sets what opens the folder of the log; <see langword="null"/> in tests and tools.</summary>
    public Action? OpenLogFolder { get; set; }

    /// <summary>Gets or sets what opens the folder of the mod packs; <see langword="null"/> in tests and tools.</summary>
    public Func<MenuStatus>? OpenModsFolder { get; set; }

    /// <summary>Gets or sets how the machine shows a folder; <see langword="null"/> in tests and tools.</summary>
    public Func<string, bool>? ShowFolder { get; set; }

    /// <summary>Starts the title music and fades out world ambience (every menu screen).</summary>
    public void PlayMenuMusic()
    {
        if (this.Audio is null)
        {
            return;
        }

        this.Audio.StopAllVoices();
        this.Audio.PlayAmbience(null);
        this.Audio.PlayMusic(AudioCueIds.MusicMenu);
    }
}
