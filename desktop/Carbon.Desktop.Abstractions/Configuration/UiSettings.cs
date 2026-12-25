// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Carbon.Contracts.Identity;
using Carbon.Configuration.Ini;

namespace Carbon.Desktop.Abstractions.Configuration;

/// <summary>
/// Persisted per-user client preferences (language, HUD visibility, camera zoom, audio) stored AOT-safely as
/// <c>settings.ini</c> via <see cref="UiSettingsStore"/> (ADR-023 D3, SRP):
/// <code>
/// [general]
/// language = vi
///
/// [display]
/// show_minimap = true
/// camera_zoom = 1
/// graphics_quality = auto
/// pixel_art = true
/// pixel_scale = auto
/// ui_scale = auto
/// </code>
/// The file also has a <c>[window]</c> section, written by <see cref="WindowPreferences"/> alone.
/// <c>CARBON_LANG</c> overrides <c>[general] language</c> at startup.
/// </summary>
public sealed class UiSettings
{
    /// <summary>Default hero name used before a player customizes their local profile (ADR-074).</summary>
    public const string DefaultCharacterName = "adventurer";

    /// <summary>Gets or sets the player's local hero name used for direct world entry (ADR-074).</summary>
    public string CharacterName { get; set; } = DefaultCharacterName;

    /// <summary>Gets or sets the player's local skin race id (ADR-074).</summary>
    public ushort CharacterRaceId { get; set; } = 1;

    /// <summary>Gets or sets the player's local skin body type id (ADR-074).</summary>
    public byte CharacterBodyType { get; set; }

    /// <summary>Gets or sets the player's local skin appearance choices (ADR-074).</summary>
    public byte[] CharacterAppearanceOptions { get; set; } = [0, 0, 0, 0];

    /// <summary>Gets or sets whether the minimap under the HUD clock is visible (on by default; <c>[M]</c> toggles it).</summary>
    public bool ShowMinimap { get; set; } = true;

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

    /// <summary>Gets or sets discrete camera zoom preset (<c>0</c>=Wide, <c>1</c>=Standard, <c>2</c>=Close).</summary>
    public int CameraZoomPreset { get; set; } = 2;

    /// <summary>
    /// Gets or sets the chosen graphics quality preset (<see langword="null"/> = auto: picked from the GPU, ADR-041).
    /// Cosmetic only; nothing gameplay-relevant reads it.
    /// </summary>
    public GraphicsQuality? GraphicsQuality { get; set; } = Configuration.GraphicsQuality.High;

    /// <summary>Gets or sets whether the world renders as pixel art: a low-resolution target with nearest upscale (on by default, ADR-051).</summary>
    public bool PixelArtMode { get; set; } = true;

    /// <summary>
    /// Gets or sets the pixel scale (<see langword="null"/> = auto: from the window height, <see cref="PixelArtPolicy.AutoScale"/>;
    /// otherwise 2, 3 or 4).
    /// </summary>
    public int? PixelScaleChoice { get; set; }

    /// <summary>
    /// Gets or sets the preset the world renderer is actually using (the auto choice resolved, or an override), so the
    /// Settings window can highlight it. Not saved.
    /// </summary>
    public GraphicsQuality EffectiveGraphicsQuality { get; set; } = Configuration.GraphicsQuality.High;

    /// <summary>Optional path recorded by <see cref="UiSettingsStore.LoadOrDefault"/> so <see cref="Save"/> writes back to the same file.</summary>
    internal string? SourcePath { get; set; }

    /// <summary>Whether these are defaults because the file could not be opened; its content is then kept aside before a save.</summary>
    internal bool MissedFile { get; set; }

    /// <summary>
    /// Gets or sets the chosen UI scale preset (<see langword="null"/> = auto: picked from the window size,
    /// <see cref="UiScale.Resolve"/>).
    /// </summary>
    public float? UiScaleChoice { get; set; }

    /// <summary>
    /// Gets or sets the chosen UI language code (empty = default). <c>CARBON_LANG</c> overrides it at startup (ADR-023 D3).
    /// </summary>
    public string Language { get; set; } = string.Empty;

    /// <summary>Gets or sets the master volume slider (<c>0..100</c>, ADR-057).</summary>
    public int MasterVolume { get; set; } = 100;

    /// <summary>Gets or sets the music volume slider (<c>0..100</c>).</summary>
    public int MusicVolume { get; set; } = 70;

    /// <summary>Gets or sets the sound effects volume slider (<c>0..100</c>).</summary>
    public int SfxVolume { get; set; } = 80;

    /// <summary>Gets or sets the ambience volume slider (<c>0..100</c>).</summary>
    public int AmbienceVolume { get; set; } = 70;

    /// <summary>Gets or sets the interface sounds volume slider (<c>0..100</c>).</summary>
    public int UiVolume { get; set; } = 70;

    /// <summary>Gets or sets whether music plays at all.</summary>
    public bool MusicEnabled { get; set; } = true;

    /// <summary>Gets or sets whether every sound is muted.</summary>
    public bool MuteAll { get; set; }

    /// <summary>Gets or sets whether the game goes silent while its window is unfocused (on by default).</summary>
    public bool MuteWhenUnfocused { get; set; } = true;

    /// <summary>Gets or sets whether combat and boss music replace exploration music during fights.</summary>
    public bool CombatMusic { get; set; } = true;

    /// <summary>Gets or sets the audio output device name (empty = system default).</summary>
    public string AudioDevice { get; set; } = string.Empty;

    /// <summary>Gets the player's key bindings (<c>[keybinds]</c>).</summary>
    public KeyBindings Keys { get; } = new();

    /// <summary>
    /// Gets the skill training last seen running per character id, kept until its end has been announced.
    /// </summary>
    public Dictionary<string, (ushort SkillId, byte Rank)> PendingTrainings { get; } = new(StringComparer.Ordinal);

    /// <summary>Gets the favourite item ids per character id (<see cref="CharacterMarks"/>).</summary>
    public Dictionary<string, HashSet<uint>> FavoriteItems { get; } = new(StringComparer.Ordinal);

    /// <summary>Gets the pinned recipe ids per character id (<see cref="CharacterMarks"/>).</summary>
    public Dictionary<string, List<uint>> PinnedRecipes { get; } = new(StringComparer.Ordinal);

    /// <summary>Loads settings from <paramref name="filePath"/> (or the default <c>settings.ini</c>) if present.</summary>
    /// <param name="filePath">Optional settings file path.</param>
    /// <returns>The loaded settings; defaults for what is missing or cannot be read.</returns>
    public static UiSettings LoadOrDefault(string? filePath = null) => UiSettingsStore.LoadOrDefault(filePath);

    /// <summary>Writes current preferences to <paramref name="filePath"/> (or the default <c>settings.ini</c>) without reflection.</summary>
    /// <param name="filePath">Optional settings file path.</param>
    public void Save(string? filePath = null) => UiSettingsStore.Save(this, filePath);

    /// <summary>Cycles camera zoom preset: Wide (0) -&gt; Standard (1) -&gt; Close (2) -&gt; Wide (0).</summary>
    public void CycleCameraZoom() => this.CameraZoomPreset = NextCameraZoomPreset(this.CameraZoomPreset);

    /// <summary>Cycles graphics quality preset: Low -&gt; Medium -&gt; High -&gt; Low, keeping effective quality aligned.</summary>
    public void CycleGraphicsQuality()
    {
        GraphicsQuality next = NextGraphicsQuality(this.GraphicsQuality ?? this.EffectiveGraphicsQuality);
        this.GraphicsQuality = next;
        this.EffectiveGraphicsQuality = next;
    }

    /// <summary>Cycles UI scale override: Auto -&gt; 1 -&gt; 1.25 -&gt; 1.5 -&gt; 2 -&gt; Auto.</summary>
    public void CycleUiScale() => this.UiScaleChoice = NextUiScaleChoice(this.UiScaleChoice);

    /// <summary>Cycles pixel scale override: Auto -&gt; 2 -&gt; 3 -&gt; 4 -&gt; Auto.</summary>
    public void CyclePixelScale() => this.PixelScaleChoice = NextPixelScaleChoice(this.PixelScaleChoice);

    /// <summary>Toggles pixel-art low-resolution upscaling mode.</summary>
    public void TogglePixelArt() => this.PixelArtMode = !this.PixelArtMode;

    /// <summary>Builds the validated local skin look from saved profile settings (ADR-074).</summary>
    public CharacterLook GetCharacterLook() =>
        CharacterLook.TryCreate(this.CharacterRaceId, this.CharacterBodyType, this.CharacterAppearanceOptions, out CharacterLook look)
            ? look
            : new CharacterLook(1, 0, [0, 0, 0, 0]);

    /// <summary>Updates the saved local skin look from a configured <see cref="CharacterLook"/> (ADR-074).</summary>
    public void SetCharacterLook(CharacterLook look)
    {
        this.CharacterRaceId = look.RaceId;
        this.CharacterBodyType = look.BodyType;
        this.CharacterAppearanceOptions = look.ToOptionArray();
    }

    /// <summary>Returns the next discrete camera zoom preset (<c>0..2</c>).</summary>
    public static int NextCameraZoomPreset(int current) =>
        Math.Clamp(current + 1 >= 3 ? 0 : Math.Max(0, current + 1), 0, 2);

    /// <summary>Returns the next graphics quality preset in Low -&gt; Medium -&gt; High order.</summary>
    public static GraphicsQuality NextGraphicsQuality(GraphicsQuality current) =>
        (GraphicsQuality)(((int)current + 1) % 3);

    /// <summary>Returns the next UI scale choice in Auto -&gt; 1 -&gt; 1.25 -&gt; 1.5 -&gt; 2 order.</summary>
    public static float? NextUiScaleChoice(float? current)
    {
        if (current is not float value)
        {
            return UiScale.Presets[0];
        }

        for (int i = 0; i < UiScale.Presets.Length - 1; i++)
        {
            if (MathF.Abs(value - UiScale.Presets[i]) < 0.01f)
            {
                return UiScale.Presets[i + 1];
            }
        }

        return null;
    }

    /// <summary>Returns the next pixel scale choice in Auto -&gt; 2 -&gt; 3 -&gt; 4 order.</summary>
    public static int? NextPixelScaleChoice(int? current) => current switch
    {
        null => 2,
        2 => 3,
        3 => 4,
        _ => null,
    };

    private IEnumerable<string> ChangedKeyLines()
    {
        for (int i = 0; i < KeyBindings.ActionCount; i++)
        {
            GameAction action = (GameAction)i;
            if (this.Keys[action] != KeyBindings.Default(action))
            {
                yield return $"{KeyBindings.Id(action)} = {this.Keys[action].ToSetting()}";
            }
        }
    }

    internal string[] ToIniLines() =>
    [
        "; Carbon client settings. CARBON_LANG overrides [general] language.",
        "[general]",
        $"language = {IniDocument.Escape(this.Language)}",
        string.Empty,
        "[display]",
        $"show_minimap = {Bool(this.ShowMinimap)}",
        $"show_combat_numbers = {Bool(this.ShowCombatNumbers)}",
        $"show_realm_titles = {Bool(this.ShowRealmTitles)}",
        $"screen_shake = {Bool(this.ScreenShake)}",
        $"reduce_flashes = {Bool(this.ReduceFlashes)}",
        $"reduce_motion = {Bool(this.ReduceMotion)}",
        $"camera_zoom = {this.CameraZoomPreset.ToString(CultureInfo.InvariantCulture)}",
        $"graphics_quality = {(this.GraphicsQuality is { } quality ? GraphicsQualityPolicy.ToSettingValue(quality) : "auto")}",
        $"pixel_art = {Bool(this.PixelArtMode)}",
        $"pixel_scale = {PixelArtPolicy.ToSettingValue(this.PixelScaleChoice)}",
        $"ui_scale = {UiScale.ToSettingValue(this.UiScaleChoice)}",
        string.Empty,
        "[audio]",
        $"master_volume = {this.MasterVolume.ToString(CultureInfo.InvariantCulture)}",
        $"music_volume = {this.MusicVolume.ToString(CultureInfo.InvariantCulture)}",
        $"sfx_volume = {this.SfxVolume.ToString(CultureInfo.InvariantCulture)}",
        $"ambience_volume = {this.AmbienceVolume.ToString(CultureInfo.InvariantCulture)}",
        $"ui_volume = {this.UiVolume.ToString(CultureInfo.InvariantCulture)}",
        $"music = {Bool(this.MusicEnabled)}",
        $"mute_all = {Bool(this.MuteAll)}",
        $"mute_when_unfocused = {Bool(this.MuteWhenUnfocused)}",
        $"combat_music = {Bool(this.CombatMusic)}",
        $"device = {IniDocument.Escape(this.AudioDevice)}",
        string.Empty,
        "[keybinds]",
        .. this.ChangedKeyLines(),
        string.Empty,
        "[profile]",
        $"character_name = {IniDocument.Escape(CharacterNameRules.IsValid(this.CharacterName) ? this.CharacterName : DefaultCharacterName)}",
        $"race_id = {this.CharacterRaceId.ToString(CultureInfo.InvariantCulture)}",
        $"body_type = {this.CharacterBodyType.ToString(CultureInfo.InvariantCulture)}",
        $"appearance_options = {FormatByteCsv(this.CharacterAppearanceOptions)}",
        string.Empty,
        "[training]",
        .. this.PendingTrainings.Select(static entry => string.Create(
            CultureInfo.InvariantCulture,
            $"{entry.Key} = {entry.Value.SkillId},{entry.Value.Rank}")),
        string.Empty,
        "[favorites]",
        .. this.FavoriteItems.Where(static entry => entry.Value.Count > 0).Select(static entry => $"{entry.Key} = {FormatIdCsv(entry.Value)}"),
        string.Empty,
        "[pins]",
        .. this.PinnedRecipes.Where(static entry => entry.Value.Count > 0).Select(static entry => $"{entry.Key} = {FormatIdCsv(entry.Value)}"),
    ];

    private static string FormatIdCsv(IEnumerable<uint> ids) => string.Join(',', ids.Select(static id => id.ToString(CultureInfo.InvariantCulture)));

    private static IEnumerable<uint> ParseIdCsv(string value)
    {
        foreach (string part in value.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            if (uint.TryParse(part, NumberStyles.Integer, CultureInfo.InvariantCulture, out uint id) && id > 0)
            {
                yield return id;
            }
        }
    }

    internal void Apply(IniDocument document)
    {
        if (document.TryGetValue("general.language", out string language))
        {
            this.Language = language;
        }

        foreach (IniEntry entry in document.InSection("display"))
        {
            this.Set(entry.Key, entry.Value);
        }

        if (this.GraphicsQuality is { } explicitQuality)
        {
            this.EffectiveGraphicsQuality = explicitQuality;
        }

        foreach (IniEntry entry in document.InSection("audio"))
        {
            this.SetAudio(entry.Key, entry.Value);
        }

        foreach (IniEntry entry in document.InSection("keybinds"))
        {
            // An unknown name or a key that cannot be bound leaves the default.
            if (KeyBindings.TryGetAction(entry.Key, out GameAction action) && InputBinding.TryParse(entry.Value, out InputBinding binding))
            {
                this.Keys.Load(action, binding);
            }
        }

        foreach (IniEntry entry in document.InSection("training"))
        {
            string[] parts = entry.Value.Split(',', StringSplitOptions.TrimEntries);
            if (parts.Length == 2 &&
                ushort.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out ushort skillId) &&
                byte.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out byte rank))
            {
                this.PendingTrainings[entry.Key] = (skillId, rank);
            }
        }

        foreach (IniEntry entry in document.InSection("favorites"))
        {
            this.FavoriteItems[entry.Key] = [.. ParseIdCsv(entry.Value)];
        }

        foreach (IniEntry entry in document.InSection("pins"))
        {
            this.PinnedRecipes[entry.Key] = [.. ParseIdCsv(entry.Value).Distinct().Take(CharacterMarks.MaxPins)];
        }

        foreach (IniEntry entry in document.InSection("profile"))
        {
            if (entry.Key == "character_name")
            {
                string trimmed = entry.Value.Trim();
                this.CharacterName = CharacterNameRules.IsValid(trimmed) ? trimmed : DefaultCharacterName;
            }
            else if (entry.Key == "race_id" &&
                ushort.TryParse(entry.Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out ushort raceId) &&
                raceId > 0)
            {
                this.CharacterRaceId = raceId;
            }
            else if (entry.Key == "body_type" &&
                byte.TryParse(entry.Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out byte bodyType))
            {
                this.CharacterBodyType = bodyType;
            }
            else if (entry.Key == "appearance_options")
            {
                this.CharacterAppearanceOptions = ParseByteCsv(entry.Value);
            }
        }
    }

    private static string FormatByteCsv(byte[] values)
    {
        if (values is null || values.Length == 0)
        {
            return "0,0,0,0";
        }

        string[] parts = new string[values.Length];
        for (int i = 0; i < values.Length; i++)
        {
            parts[i] = values[i].ToString(CultureInfo.InvariantCulture);
        }

        return string.Join(',', parts);
    }

    private static byte[] ParseByteCsv(string csv)
    {
        if (string.IsNullOrWhiteSpace(csv))
        {
            return [0, 0, 0, 0];
        }

        string[] parts = csv.Split(',', StringSplitOptions.TrimEntries);
        int count = Math.Clamp(parts.Length, 1, CharacterLook.MaxOptions);
        byte[] result = new byte[count];
        for (int i = 0; i < count; i++)
        {
            result[i] = byte.TryParse(parts[i], NumberStyles.Integer, CultureInfo.InvariantCulture, out byte v) ? v : (byte)0;
        }

        return result;
    }

    private static string Bool(bool value) => value ? "true" : "false";

    private static int Volume(string value, int fallback) =>
        int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int v) ? Math.Clamp(v, 0, 100) : fallback;

    private void SetAudio(string key, string value)
    {
        bool isBool = bool.TryParse(value, out bool flag);
        switch (key)
        {
            case "master_volume":
                this.MasterVolume = Volume(value, this.MasterVolume);
                break;
            case "music_volume":
                this.MusicVolume = Volume(value, this.MusicVolume);
                break;
            case "sfx_volume":
                this.SfxVolume = Volume(value, this.SfxVolume);
                break;
            case "ambience_volume":
                this.AmbienceVolume = Volume(value, this.AmbienceVolume);
                break;
            case "ui_volume":
                this.UiVolume = Volume(value, this.UiVolume);
                break;
            case "music" when isBool:
                this.MusicEnabled = flag;
                break;
            case "mute_all" when isBool:
                this.MuteAll = flag;
                break;
            case "mute_when_unfocused" when isBool:
                this.MuteWhenUnfocused = flag;
                break;
            case "combat_music" when isBool:
                this.CombatMusic = flag;
                break;
            case "device":
                this.AudioDevice = value.Trim();
                break;
            default:
                break;
        }
    }

    private void Set(string key, string value)
    {
        bool isBool = bool.TryParse(value, out bool flag);
        switch (key)
        {
            case "show_minimap" when isBool:
                this.ShowMinimap = flag;
                break;
            case "show_combat_numbers" when isBool:
                this.ShowCombatNumbers = flag;
                break;
            case "show_realm_titles" when isBool:
                this.ShowRealmTitles = flag;
                break;
            case "screen_shake" when isBool:
                this.ScreenShake = flag;
                break;
            case "reduce_flashes" when isBool:
                this.ReduceFlashes = flag;
                break;
            case "reduce_motion" when isBool:
                this.ReduceMotion = flag;
                break;
            case "camera_zoom" when int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int zoom):
                this.CameraZoomPreset = Math.Clamp(zoom, 0, 2);
                break;
            case "ui_scale":
                this.UiScaleChoice = UiScale.TryParse(value, out float? scale) ? scale : null;
                break;
            case "graphics_quality":
                this.GraphicsQuality = GraphicsQualityPolicy.TryParse(value, out GraphicsQuality quality) ? quality : null;
                break;
            case "pixel_art" when isBool:
                this.PixelArtMode = flag;
                break;
            case "pixel_scale":
                this.PixelScaleChoice = PixelArtPolicy.TryParseScale(value, out int? pixelScale) ? pixelScale : null;
                break;
            default:
                break;
        }
    }
}
