// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Configuration.Modding.Assets;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.Configuration.Profiles;
using Carbon.Desktop.Abstractions.Configuration.Settings;
using Carbon.Desktop.Abstractions.Connection;
using Carbon.Desktop.Abstractions.Identity;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Menu.Backdrop;
using Carbon.Progression.Races;

namespace Carbon.Desktop.Menu;

/// <summary>
/// What the menu scenes share (ADR-037, ADR-064): the groups of parts the screens ask, the camp behind them and the way
/// the whole of it is let go.
/// </summary>
internal sealed class MenuFlow : IDisposable
{
    private readonly SettingsEffects _effects;
    private bool _disposed;
    private RaceCatalog? _shippedRaces;

    public MenuFlow(
        IWorldSession session,
        DesktopOptions options,
        PlayerFiles files,
        KnownServers servers,
        LocalWorlds worlds,
        MenuStage stage,
        PlayEntrance entrance)
    {
        this.Session = session ?? throw new ArgumentNullException(nameof(session));
        this.Options = options ?? throw new ArgumentNullException(nameof(options));
        this.Files = files ?? throw new ArgumentNullException(nameof(files));
        this.Servers = servers ?? throw new ArgumentNullException(nameof(servers));
        this.Worlds = worlds ?? throw new ArgumentNullException(nameof(worlds));
        this.Stage = stage ?? throw new ArgumentNullException(nameof(stage));
        this.Entrance = entrance ?? throw new ArgumentNullException(nameof(entrance));
        this.Backdrop = new MenuBackdrop(options.View.MenuMotion, stage.Mods.VectorArt);
        _effects = new SettingsEffects(files.Settings, stage.Ui, stage.Audio, this.RefreshBackdrop);
    }

    /// <summary>Gets the whole session, which the world scene composes the world from. A menu screen asks for a part below.</summary>
    public IWorldSession Session { get; }

    /// <summary>Gets signing in and out.</summary>
    public IAuthenticationGateway Authentication => this.Session;

    /// <summary>Gets whether the server is reached.</summary>
    public IConnectionStatus Connection => this.Session;

    /// <summary>Gets the mod assets the server has.</summary>
    public IServerModAssetSource ServerMods => this.Session;

    /// <summary>Gets how far the download of the server's assets has come.</summary>
    public ModAssetSyncProgress ModAssetSyncProgress => this.Session.ModAssetSyncProgress;

    public DesktopOptions Options { get; }

    /// <summary>Gets what this computer keeps of the player: settings and heroes.</summary>
    public PlayerFiles Files { get; }

    /// <summary>Gets the servers the player can choose.</summary>
    public KnownServers Servers { get; }

    /// <summary>Gets the local singleplayer worlds (ADR-064).</summary>
    public LocalWorlds Worlds { get; }

    /// <summary>Gets what the screens are shown and heard with.</summary>
    public MenuStage Stage { get; }

    /// <summary>Gets the way into a world and back.</summary>
    public PlayEntrance Entrance { get; }

    /// <summary>Gets the camp behind the menus; shared so it keeps its time across screen changes.</summary>
    public MenuBackdrop Backdrop { get; }

    /// <summary>Gets or sets whether the title screen has been shown once; its entrance plays only the first time.</summary>
    public bool TitleShown { get; set; }

    /// <summary>
    /// Gets the races the menus show: the server's once it has sent them, and the shipped ones before the first join.
    /// </summary>
    public RaceCatalog Races => this.Session.Races?.Current ?? (_shippedRaces ??= RaceCatalog.LoadShippedDefaults());

    /// <summary>Gives the backdrop the hero's saved look and the player's comfort and graphics settings.</summary>
    public void RefreshBackdrop()
    {
        DisplaySettings display = this.Files.Settings.Settings.Display;
        this.Backdrop.Apply(
            this.Files.Heroes.Profile.Look,
            this.Races,
            display.ReduceMotion,
            display.ReduceFlashes,
            this.Stage.QualityInUse == GraphicsQuality.Low);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _effects.Dispose();
        this.Servers.Nearby?.Dispose();
        this.Stage.Mods.Dispose();
        this.Stage.Ui.Dispose();
        this.Backdrop.Dispose();
    }
}
