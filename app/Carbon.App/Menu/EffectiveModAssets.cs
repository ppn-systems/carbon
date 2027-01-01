// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using Carbon.App.Abstractions.Configuration;
using Carbon.App.Abstractions.Configuration.Launch;
using Carbon.App.Abstractions.Configuration.Settings;
using Carbon.App.Abstractions.Localization;
using Carbon.App.Audio.Playback;
using Carbon.App.Ui.Fonts;
using Carbon.App.VectorArt;
using Carbon.Configuration.Modding.Assets;

namespace Carbon.App.Menu;

/// <summary>
/// The client's mod assets in effect: what the server synced under what the local packs hold (ADR-071), and what is
/// built from them (words, fonts, sounds, vector art).
/// </summary>
internal sealed class EffectiveModAssets : IDisposable
{
    private readonly IServerModAssetSource _server;
    private readonly PathOptions _options;
    private readonly UiScaleState _ui;
    private readonly GameAudio? _audio;
    private readonly UiSettings _settings;
    private ModAssetRoots _localModAssets;
    private SyncedServerModAssets _serverModAssets;
    private SyncedServerModAssets? _pendingServerAssets;

    /// <summary>The same over the places the machine was searched for before they were handed in.</summary>
    public EffectiveModAssets(
        IServerModAssetSource server,
        PathOptions options,
        ModAssetRoots localPacks,
        UiScaleState ui,
        GameAudio? audio,
        UiSettings settings,
        Func<IReadOnlyList<string>?, IVectorArtLibrary?>? compileArt = null)
        : this(server, options, ResourcePathLocator.Machine(), localPacks, ui, audio, settings, compileArt)
    {
    }

    /// <param name="server">Tells when the server's assets change.</param>
    /// <param name="options">Names the local mods folder.</param>
    /// <param name="resources">Where the shipped art is searched for.</param>
    /// <param name="localPacks">What the local packs held at start.</param>
    /// <param name="ui">Whose fonts are built again after a change.</param>
    /// <param name="audio">Whose overlays are loaded again after a change; <see langword="null"/> without sound.</param>
    /// <param name="settings">The player's settings, for the sound.</param>
    /// <param name="compileArt">Compiles the vector art; <see cref="VectorArtLibrary"/> when <see langword="null"/>.</param>
    public EffectiveModAssets(
        IServerModAssetSource server,
        PathOptions options,
        ResourceRoots resources,
        ModAssetRoots localPacks,
        UiScaleState ui,
        GameAudio? audio,
        UiSettings settings,
        Func<IReadOnlyList<string>?, IVectorArtLibrary?>? compileArt = null)
    {
        _server = server ?? throw new ArgumentNullException(nameof(server));
        _options = options ?? throw new ArgumentNullException(nameof(options));
        _localModAssets = localPacks ?? throw new ArgumentNullException(nameof(localPacks));
        _ui = ui ?? throw new ArgumentNullException(nameof(ui));
        _audio = audio;
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        _serverModAssets = server.ServerModAssets ?? SyncedServerModAssets.Empty;
        this.Roots = ModAssetRoots.Compose(_serverModAssets, _localModAssets);
        this.VectorArt = new SharedVectorArt(resources, this.Roots.Art, compileArt);
        _ = this.VectorArt.WarmAsync();
        server.ServerModAssetsChanged += this.OnServerModAssetsChanged;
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

    public void Dispose() => _server.ServerModAssetsChanged -= this.OnServerModAssetsChanged;
}
