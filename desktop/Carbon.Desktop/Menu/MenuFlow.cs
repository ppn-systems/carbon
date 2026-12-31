// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.Configuration.Profiles;
using Carbon.Desktop.Abstractions.Configuration.Servers;
using Carbon.Desktop.Abstractions.Configuration.Settings;
using Carbon.Desktop.Abstractions.Discovery;
using Carbon.Desktop.Abstractions.Identity;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Abstractions.Singleplayer;
using Carbon.Desktop.Abstractions.Singleplayer.Storage;
using Carbon.Desktop.Audio;
using Carbon.Desktop.CaptureHooks;
using Carbon.Desktop.Diagnostics;
using Carbon.Desktop.Menu.Backdrop;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Camera;
using Carbon.Graphics.Windowing.Abstractions;
using Carbon.Progression.Races;

namespace Carbon.Desktop.Menu;

/// <summary>
/// What the menu scenes share (ADR-037, ADR-064): the objects every screen needs, the parts that each do one job for
/// them, the way back to the title and the leaving of a sign-in.
/// </summary>
internal sealed class MenuFlow : IDisposable
{
    private readonly SettingsEffects _effects;
    private bool _disposed;
    private StrongBox<LocalWorldStop>? _unsavedWorld;
    private RaceCatalog? _shippedRaces;

    public MenuFlow(
        IWorldSession session,
        DesktopOptions options,
        Camera2D camera,
        IRememberedAccountStore accounts,
        ServerDirectory servers,
        IServerProbe probe,
        ILocalWorldStore worlds,
        ILocalWorld localWorld,
        UiScaleState ui,
        GameAudio? audio,
        PlayerFiles files,
        MenuNotice notice,
        TitleSplash splash,
        PlayTarget target,
        EffectiveModAssets mods,
        RememberedSignIns signIns,
        HeroWorldEntry hero)
    {
        this.Session = session ?? throw new ArgumentNullException(nameof(session));
        this.Options = options ?? throw new ArgumentNullException(nameof(options));
        this.Camera = camera ?? throw new ArgumentNullException(nameof(camera));
        this.Accounts = accounts ?? throw new ArgumentNullException(nameof(accounts));
        this.Servers = servers ?? throw new ArgumentNullException(nameof(servers));
        this.Probe = probe ?? throw new ArgumentNullException(nameof(probe));
        this.Worlds = worlds ?? throw new ArgumentNullException(nameof(worlds));
        this.LocalWorld = localWorld ?? throw new ArgumentNullException(nameof(localWorld));
        this.Ui = ui ?? throw new ArgumentNullException(nameof(ui));
        this.Audio = audio;
        this.Files = files ?? throw new ArgumentNullException(nameof(files));
        this.Notice = notice ?? throw new ArgumentNullException(nameof(notice));
        this.Splash = splash ?? throw new ArgumentNullException(nameof(splash));
        this.Target = target ?? throw new ArgumentNullException(nameof(target));
        this.Mods = mods ?? throw new ArgumentNullException(nameof(mods));
        this.SignIns = signIns ?? throw new ArgumentNullException(nameof(signIns));
        this.Hero = hero ?? throw new ArgumentNullException(nameof(hero));
        this.Backdrop = new MenuBackdrop(options.View.MenuMotion, mods.VectorArt);
        _effects = new SettingsEffects(files.Settings, ui, audio, this.RefreshBackdrop);
    }

    public IWorldSession Session { get; }

    public DesktopOptions Options { get; }

    public Camera2D Camera { get; }

    public IRememberedAccountStore Accounts { get; }

    public ServerDirectory Servers { get; }

    /// <summary>Gets the local singleplayer worlds repository (ADR-064).</summary>
    public ILocalWorldStore Worlds { get; }

    /// <summary>Gets the local singleplayer host sidecar controller (ADR-064).</summary>
    public ILocalWorld LocalWorld { get; }

    /// <summary>Gets the reachability check the Server screen runs once per visit.</summary>
    public IServerProbe Probe { get; }

    /// <summary>
    /// Gets or sets what hears the worlds on the local network (ADR-203 D11); <see langword="null"/> in tests and tools.
    /// </summary>
    public ILanWorldWatch? Nearby { get; set; }

    /// <summary>
    /// Gets the UI scale the menus and the in-game HUD share: one choice, one scale and one font cache. Each menu screen
    /// re-reads the saved choice once when it loads.
    /// </summary>
    public UiScaleState Ui { get; }

    /// <summary>Gets the client audio service (ADR-057); <see langword="null"/> in tests and tools.</summary>
    public GameAudio? Audio { get; }

    /// <summary>Gets what this computer keeps of the player: settings and heroes.</summary>
    public PlayerFiles Files { get; }

    /// <summary>Gets what the next screen has to tell the player.</summary>
    public MenuNotice Notice { get; }

    /// <summary>Gets the line under the title.</summary>
    public TitleSplash Splash { get; }

    /// <summary>Gets where the player plays: the chosen server or the local world.</summary>
    public PlayTarget Target { get; }

    /// <summary>Gets the mod assets in effect and what is built from them.</summary>
    public EffectiveModAssets Mods { get; }

    /// <summary>Gets the sign-ins remembered per server.</summary>
    public RememberedSignIns SignIns { get; }

    /// <summary>Gets the way into the world with the saved hero.</summary>
    public HeroWorldEntry Hero { get; }

    /// <summary>Gets the camp behind the menus; shared so it keeps its time across screen changes.</summary>
    public MenuBackdrop Backdrop { get; }

    /// <summary>Gets or sets whether the title screen has been shown once; its entrance plays only the first time.</summary>
    public bool TitleShown { get; set; }

    /// <summary>Gets or sets the name of the graphics chip, known once the window is loaded; auto judges by it.</summary>
    public string? GraphicsChip { get; set; }

    /// <summary>Gets the quality the menus are drawn in: the forced one, the chosen one, or the one judged for the chip.</summary>
    public GraphicsQuality QualityInUse => GraphicsQualityPolicy.Resolve(
        this.Options.View.GraphicsQualityOverride, this.Files.Settings.Settings.Display.GraphicsQuality, this.GraphicsChip);

    /// <summary>Gets or sets the game window the display settings act on; <see langword="null"/> in tests and tools.</summary>
    public IGameWindow? Window { get; set; }

    /// <summary>Gets or sets the optional automated screenshot session hook; <see langword="null"/> in play.</summary>
    public ICaptureSession? Capture { get; set; }

    /// <summary>Gets or sets the debug panel over every screen; <see langword="null"/> in tests.</summary>
    public DebugOverlay? Overlay { get; set; }

    /// <summary>Gets or sets what opens the folder of the log; <see langword="null"/> in tests and tools.</summary>
    public Action? OpenLogFolder { get; set; }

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

    /// <summary>
    /// Gets the sign-in being ended behind a screen that was left; the next one waits for it, so it cannot be ended too.
    /// </summary>
    internal Task Leaving { get; private set; } = Task.CompletedTask;

    /// <summary>Signs out once <paramref name="pending"/>, the cancelled sign-in or world entry, has stopped.</summary>
    internal void EndSignIn(Task pending) => this.Leaving = this.EndSignInAsync(Task.WhenAll(this.Leaving, pending));

    private async Task EndSignInAsync(Task pending)
    {
        await pending.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        try
        {
            await this.Session.LogoutAsync().ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            await Console.Error.WriteLineAsync($"[Auth] Sign-out after leaving failed: {ex.Message}").ConfigureAwait(false);
        }
    }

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
            this.QualityInUse == GraphicsQuality.Low);
    }

    /// <summary>Disconnects the active game session cleanly, stopping the local sidecar if running in singleplayer.</summary>
    public async Task ReturnToTitleAsync()
    {
        try
        {
            await this.Session.LogoutAsync().ConfigureAwait(false);
        }
        finally
        {
            if (this.Target.IsOwnWorld || this.LocalWorld.IsRunning)
            {
                LocalWorldStop stop = await this.LocalWorld.StopAsync().ConfigureAwait(false);
                if (stop.Save != LocalWorldSave.Saved)
                {
                    _unsavedWorld = new(stop);
                }

                this.Target.LeaveLocalWorld();
            }
        }
    }

    /// <summary>Hands over, once, how the last local world stopped when it was not saved.</summary>
    public LocalWorldStop? TakeUnsavedWorld() => Interlocked.Exchange(ref _unsavedWorld, null)?.Value;

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _effects.Dispose();
        this.Nearby?.Dispose();
        this.Mods.Dispose();
        this.Ui.Dispose();
        this.Backdrop.Dispose();
    }
}
