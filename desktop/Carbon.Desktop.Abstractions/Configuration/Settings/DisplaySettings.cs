// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Desktop.Abstractions.Configuration.Profiles;

namespace Carbon.Desktop.Abstractions.Configuration.Settings;

/// <summary>What the player sees: HUD parts, comfort, camera, graphics and scale (ADR-041, ADR-051).</summary>
public sealed class DisplaySettings : IPlayerFileGroup
{
    /// <summary>The camera zoom presets: <c>0</c> wide, <c>1</c> standard, <c>2</c> close.</summary>
    public const int CameraZoomPresets = 3;

    private int _zoom = 2;
    private GraphicsQuality? _quality;
    private int? _pixelScale;
    private float? _uiScale;

    /// <summary>Gets or sets whether the minimap under the HUD clock is visible (on by default; <c>[M]</c> toggles it).</summary>
    public bool ShowMinimap { get; set; } = true;

    /// <summary>Gets or sets whether the ping to the server shows at the top of the screen (on by default; never in the player's own world).</summary>
    public bool ShowPing { get; set; } = true;

    /// <summary>Gets or sets whether the debug panel lies over the menus and the world (off by default).</summary>
    public bool ShowDebug { get; set; }

    /// <summary>Gets or sets whether floating combat damage/heal/XP numbers render over actors.</summary>
    public bool ShowCombatNumbers { get; set; } = true;

    /// <summary>Gets or sets whether Dark Fantasy realm titles render over player nameplates.</summary>
    public bool ShowRealmTitles { get; set; } = true;

    /// <summary>Gets or sets whether hits shake the camera (on by default; off means no camera offset at all).</summary>
    public bool ScreenShake { get; set; } = true;

    /// <summary>Gets or sets whether hit flashes are softened to a gentle tint (off by default; accessibility).</summary>
    public bool ReduceFlashes { get; set; }

    /// <summary>Gets or sets whether slides, scaling, bounce and camera kicks stop and only fades stay (off by default; accessibility).</summary>
    public bool ReduceMotion { get; set; }

    /// <summary>Gets or sets whether the world renders as pixel art: a low-resolution target with nearest upscale (on by default).</summary>
    public bool PixelArtMode { get; set; } = true;

    /// <summary>Gets or sets the camera zoom preset, kept inside the presets.</summary>
    public int CameraZoomPreset
    {
        get => _zoom;
        set => _zoom = Math.Clamp(value, 0, CameraZoomPresets - 1);
    }

    /// <summary>
    /// Gets or sets the chosen graphics quality (<see langword="null"/> = auto: picked from the GPU, ADR-041). Cosmetic
    /// only. The quality in use is not a setting.
    /// </summary>
    public GraphicsQuality? GraphicsQuality
    {
        get => _quality;
        set => _quality = value is { } quality && !Enum.IsDefined(quality) ? null : value;
    }

    /// <summary>
    /// Gets or sets the pixel scale (<see langword="null"/> = auto, <see cref="PixelArtPolicy.AutoScale"/>); a scale that
    /// is not offered is auto.
    /// </summary>
    public int? PixelScaleChoice
    {
        get => _pixelScale;
        set => _pixelScale = value is { } scale && PixelArtPolicy.IsOffered(scale) ? value : null;
    }

    /// <summary>
    /// Gets or sets the UI scale (<see langword="null"/> = auto, <see cref="UiScale.Resolve"/>); a scale that is not one of
    /// <see cref="UiScale.Presets"/> is auto.
    /// </summary>
    public float? UiScaleChoice
    {
        get => _uiScale;
        set => _uiScale = value is { } scale && UiScale.Presets.IndexOf(scale) >= 0 ? value : null;
    }

    /// <inheritdoc/>
    public string Prefix => "display";

    /// <summary>Returns the next camera zoom preset.</summary>
    public static int NextCameraZoomPreset(int current) => (Math.Clamp(current, -1, CameraZoomPresets - 1) + 1) % CameraZoomPresets;

    /// <summary>Returns the next graphics quality choice in Auto -&gt; Low -&gt; Medium -&gt; High order.</summary>
    public static GraphicsQuality? NextGraphicsQualityChoice(GraphicsQuality? current) => current switch
    {
        null => Carbon.Desktop.Abstractions.Configuration.Settings.GraphicsQuality.Low,
        Carbon.Desktop.Abstractions.Configuration.Settings.GraphicsQuality.Low => Carbon.Desktop.Abstractions.Configuration.Settings.GraphicsQuality.Medium,
        Carbon.Desktop.Abstractions.Configuration.Settings.GraphicsQuality.Medium => Carbon.Desktop.Abstractions.Configuration.Settings.GraphicsQuality.High,
        Carbon.Desktop.Abstractions.Configuration.Settings.GraphicsQuality.High or _ => null,
    };

    /// <summary>Returns the next UI scale choice in Auto -&gt; 1 -&gt; 1.25 -&gt; 1.5 -&gt; 2 order.</summary>
    public static float? NextUiScaleChoice(float? current)
    {
        if (current is not float value)
        {
            return UiScale.Presets[0];
        }

        int next = UiScale.Presets.IndexOf(value) + 1;
        return next > 0 && next < UiScale.Presets.Length ? UiScale.Presets[next] : null;
    }

    /// <summary>Returns the next pixel scale choice in Auto -&gt; 2 -&gt; 3 -&gt; 4 order.</summary>
    public static int? NextPixelScaleChoice(int? current) =>
        current is not { } scale ? PixelArtPolicy.SmallestChoice
        : PixelArtPolicy.IsOffered(scale) && PixelArtPolicy.IsOffered(scale + 1) ? scale + 1
        : null;

    /// <summary>Takes the next camera zoom.</summary>
    public void CycleCameraZoom() => this.CameraZoomPreset = NextCameraZoomPreset(this.CameraZoomPreset);

    /// <summary>Takes the next graphics quality choice.</summary>
    public void CycleGraphicsQuality() => this.GraphicsQuality = NextGraphicsQualityChoice(this.GraphicsQuality);

    /// <summary>Takes the next UI scale.</summary>
    public void CycleUiScale() => this.UiScaleChoice = NextUiScaleChoice(this.UiScaleChoice);

    /// <summary>Takes the next pixel scale.</summary>
    public void CyclePixelScale() => this.PixelScaleChoice = NextPixelScaleChoice(this.PixelScaleChoice);

    /// <inheritdoc/>
    public bool TryRead(string name, string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        bool isBool = bool.TryParse(value, out bool flag);
        switch (name)
        {
            case "show_minimap" when isBool:
                this.ShowMinimap = flag;
                return true;
            case "show_ping" when isBool:
                this.ShowPing = flag;
                return true;
            case "show_debug" when isBool:
                this.ShowDebug = flag;
                return true;
            case "show_combat_numbers" when isBool:
                this.ShowCombatNumbers = flag;
                return true;
            case "show_realm_titles" when isBool:
                this.ShowRealmTitles = flag;
                return true;
            case "screen_shake" when isBool:
                this.ScreenShake = flag;
                return true;
            case "reduce_flashes" when isBool:
                this.ReduceFlashes = flag;
                return true;
            case "reduce_motion" when isBool:
                this.ReduceMotion = flag;
                return true;
            case "pixel_art" when isBool:
                this.PixelArtMode = flag;
                return true;
            case "camera_zoom" when SettingText.TryRead(value, out int zoom):
                this.CameraZoomPreset = zoom;
                return true;
            case "ui_scale":
                bool scaleRead = UiScale.TryParse(value, out float? uiScale);
                this.UiScaleChoice = uiScale;
                return scaleRead;
            case "pixel_scale":
                bool pixelRead = PixelArtPolicy.TryParseScale(value, out int? pixelScale);
                this.PixelScaleChoice = pixelScale;
                return pixelRead;
            case "quality":
                // An unknown preset falls back to auto.
                bool known = GraphicsQualityPolicy.TryParse(value, out GraphicsQuality quality);
                this.GraphicsQuality = known ? quality : null;
                return known || string.Equals(value.Trim(), "auto", StringComparison.OrdinalIgnoreCase);
            default:
                return false;
        }
    }

    /// <inheritdoc/>
    public IEnumerable<(string Name, string Value)> Entries() =>
    [
        ("show_minimap", SettingText.Of(this.ShowMinimap)),
        ("show_ping", SettingText.Of(this.ShowPing)),
        ("show_debug", SettingText.Of(this.ShowDebug)),
        ("show_combat_numbers", SettingText.Of(this.ShowCombatNumbers)),
        ("show_realm_titles", SettingText.Of(this.ShowRealmTitles)),
        ("screen_shake", SettingText.Of(this.ScreenShake)),
        ("reduce_flashes", SettingText.Of(this.ReduceFlashes)),
        ("reduce_motion", SettingText.Of(this.ReduceMotion)),
        ("camera_zoom", SettingText.Of(this.CameraZoomPreset)),
        ("quality", this.GraphicsQuality is { } quality ? GraphicsQualityPolicy.ToSettingValue(quality) : "auto"),
        ("pixel_art", SettingText.Of(this.PixelArtMode)),
        ("pixel_scale", PixelArtPolicy.ToSettingValue(this.PixelScaleChoice)),
        ("ui_scale", UiScale.ToSettingValue(this.UiScaleChoice)),
    ];
}
