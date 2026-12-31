// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using Carbon.Configuration.Modding.Assets;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.Configuration.Launch;
using Carbon.Desktop.Abstractions.Configuration.Settings;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Audio.Playback;
using Carbon.Desktop.Ui.Fonts;
using Carbon.Desktop.VectorArt;

namespace Carbon.Desktop.Menu;

/// <summary>
/// The client's mod assets in effect: what the server synced under what the local packs hold (ADR-071), and what is
/// built from them (words, fonts, sounds, vector art).
/// </summary>
internal sealed class EffectiveModAssets : IDisposable
{
    private readonly IWorldSession _session;
    private readonly PathOptions _options;
    private readonly UiScaleState _ui;
    private readonly GameAudio? _audio;
    private readonly UiSettings _settings;
    private ModAssetRoots _localModAssets;
    private SyncedServerModAssets _serverModAssets;
    private SyncedServerModAssets? _pendingServerAssets;

    /// <param name="session">Tells when the server's assets change.</param>
    /// <param name="options">Names the local mods folder.</param>
    /// <param name="localPacks">What the local packs held at start.</param>
    /// <param name="ui">Whose fonts are built again after a change.</param>
    /// <param name="audio">Whose overlays are loaded again after a change; <see langword="null"/> without sound.</param>
    /// <param name="settings">The player's settings, for the sound.</param>
    /// <param name="compileArt">Compiles the vector art; <see cref="VectorArtLibrary"/> when <see langword="null"/>.</param>
    public EffectiveModAssets(
        IWorldSession session,
        PathOptions options,
        ModAssetRoots localPacks,
        UiScaleState ui,
        GameAudio? audio,
        UiSettings settings,
        Func<IReadOnlyList<string>?, IVectorArtLibrary?>? compileArt = null)
    {
        _session = session ?? throw new ArgumentNullException(nameof(session));
        _options = options ?? throw new ArgumentNullException(nameof(options));
        _localModAssets = localPacks ?? throw new ArgumentNullException(nameof(localPacks));
        _ui = ui ?? throw new ArgumentNullException(nameof(ui));
        _audio = audio;
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        _serverModAssets = session.ServerModAssets ?? SyncedServerModAssets.Empty;
        this.Roots = ModAssetRoots.Compose(_serverModAssets, _localModAssets);
        this.VectorArt = new SharedVectorArt(this.Roots.Art, compileArt);
        _ = this.VectorArt.WarmAsync();
        session.ServerModAssetsChanged += this.OnServerModAssetsChanged;
    }

    /// <summary>Gets the effective asset directories (server-synced overlaid by local packs).</summary>
    public ModAssetRoots Roots { get; private set; }

    /// <summary>Gets a number that grows each time the effective assets are loaded again.</summary>
    public int ModAssetsVersion { get; private set; }

    /// <summary>Gets the compiled vector art of the current assets, the one the menu backdrop draws with too.</summary>
    public SharedVectorArt VectorArt { get; }

    /// <summary>Polls server-synced mod asset updates on the main thread and hot-reloads client assets (ADR-071).</summary>
    public bool PollModAssetRefresh()
    {
        // One exchange of the reference alone: nothing there means nothing new.
        if (Interlocked.Exchange(ref _pendingServerAssets, null) is not { } next)
        {
            return false;
        }

        _serverModAssets = next;
        // Signing in syncs a snapshot even with no mods; with no art overlay before or after, the art is unchanged.
        this.ApplyEffectiveModAssets(keepArtWithoutOverlays: true);
        return true;
    }

    /// <summary>Re-discovers local client mod packs and hot-reloads client assets on the main thread (ADR-071).</summary>
    public void ReloadLocalModAssets()
    {
        _localModAssets = ClientModPacks.Discover(_options.ResolveEffectiveModsDirectory());
        this.ApplyEffectiveModAssets(keepArtWithoutOverlays: false);
    }

    private void OnServerModAssetsChanged(SyncedServerModAssets next) =>
        _ = Interlocked.Exchange(ref _pendingServerAssets, next ?? SyncedServerModAssets.Empty);

    private void ApplyEffectiveModAssets(bool keepArtWithoutOverlays)
    {
        ModAssetRoots effective = ModAssetRoots.Compose(_serverModAssets, _localModAssets);
        bool keepArt = keepArtWithoutOverlays && this.Roots.Art.Count == 0 && effective.Art.Count == 0;
        this.Roots = effective;
        _ = GameText.Initialize(GameText.Current.Language, effective.Localization);
        _ui.ResetFonts();
        _audio?.ReloadOverlays(effective.Audio, _settings.Audio);
        if (!keepArt)
        {
            this.VectorArt.Reset(effective.Art);
        }

        this.ModAssetsVersion++;
    }

    public void Dispose() => _session.ServerModAssetsChanged -= this.OnServerModAssetsChanged;
}
