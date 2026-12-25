// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Configuration.Modding.Assets;
using Carbon.Contracts.Identity;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.Identity;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Abstractions.Singleplayer;
using Carbon.Desktop.Audio;
using Carbon.Desktop.CaptureHooks;
using Carbon.Desktop.Menu.Backdrop;
using Carbon.Desktop.Networking.Servers;
using Carbon.Desktop.Networking.Singleplayer;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.VectorArt;
using Carbon.Graphics.Batching.Camera;
using Carbon.Graphics.Windowing.Abstractions;
using Carbon.Progression.Races;
using Nalix.SDK.Options;
using Carbon.Desktop.Networking.Session;
using Carbon.Desktop.Abstractions.Configuration.Servers;

namespace Carbon.Desktop.Menu;

/// <summary>
/// What the menu scenes share (ADR-037, ADR-064): the session, local worlds &amp; host, remembered per-server accounts,
/// the server list and the chosen server.
/// </summary>
internal sealed class MenuFlow : IDisposable
{
    private static readonly string[] s_titleSplashKeys =
    [
        "login.splash.explore",
        "login.splash.solo_or_coop",
        "login.splash.blood_moon",
        "login.splash.skyhaven",
        "login.splash.forge_enchant",
        "login.splash.shelter_dusk",
        "login.splash.double_chest",
        "login.splash.attribute_points",
        "login.splash.mods_welcome",
        "login.splash.campfire_night",
        "login.splash.smelt_legends",
        "login.splash.jump_cliffs",
        "login.splash.hunger_rest",
        "login.splash.frontier_bosses",
        "login.splash.wilds",
        "login.splash.craft_story",
    ];

    private readonly Func<UiSettings> _loadProfileSettings;
    private bool _disposed;
    private StrongBox<LocalWorldStop>? _unsavedWorld;
    private ModAssetRoots _localModAssets;
    private SyncedServerModAssets _serverModAssets;
    private SyncedServerModAssets? _pendingServerAssets;
    private readonly SharedVectorArt _vectorArt;
    private RaceCatalog? _shippedRaces;

    public MenuFlow(
        IWorldSession session,
        DesktopOptions options,
        Camera2D camera,
        IRememberedAccountStore accounts,
        ServerDirectory servers,
        IServerProbe? probe = null,
        Func<float?>? readUiScaleChoice = null,
        ILocalWorldStore? worlds = null,
        ILocalWorld? localWorld = null,
        ModAssetRoots? modAssets = null,
        int? titleSplashIndex = null,
        Func<UiSettings>? loadProfileSettings = null)
    {
        this.Probe = probe ?? new TcpServerProbe();
        this.Ui = new UiScaleState(readUiScaleChoice ?? (static () => null));
        _loadProfileSettings = loadProfileSettings ?? (static () => UiSettings.LoadOrDefault());
        this.TitleSplashIndex = titleSplashIndex is int idx
            ? ((idx % s_titleSplashKeys.Length) + s_titleSplashKeys.Length) % s_titleSplashKeys.Length
            : Random.Shared.Next(s_titleSplashKeys.Length);
        this.Session = session ?? throw new ArgumentNullException(nameof(session));
        this.Options = options ?? throw new ArgumentNullException(nameof(options));
        this.Camera = camera ?? throw new ArgumentNullException(nameof(camera));
        this.Accounts = accounts ?? throw new ArgumentNullException(nameof(accounts));
        this.Servers = servers ?? throw new ArgumentNullException(nameof(servers));
        this.Worlds = worlds ?? new FileLocalWorldStore(options.WorldsDirectory);
        this.LocalWorld = localWorld ?? new LocalWorld(options);
        _localModAssets = modAssets ?? ModAssetRoots.Empty;
        _serverModAssets = session.ServerModAssets ?? SyncedServerModAssets.Empty;
        this.ModAssets = ModAssetRoots.Compose(_serverModAssets, _localModAssets);
        // An automatic sign-in joins the server of the options, listed or not.
        this.SelectedServer = servers.Find(options.ServerHost, options.ServerTcpPort)
            ?? (options.AutoLogin ? new GameServer(ServerDirectory.CustomId, string.Empty, options.ServerHost, options.ServerTcpPort) : servers.Servers[0]);
        _vectorArt = new SharedVectorArt(this.ModAssets.Art);
        this.Backdrop = new MenuBackdrop(options.MenuMotion, _vectorArt);
        _ = _vectorArt.WarmAsync();
        session.ServerModAssetsChanged += this.OnServerModAssetsChanged;
    }

    public IWorldSession Session { get; }

    /// <summary>Gets all localized title splash keys rolled randomly per app launch.</summary>
    internal static IReadOnlyList<string> TitleSplashKeys => s_titleSplashKeys;

    /// <summary>Gets the index of the splash line rolled for this app launch.</summary>
    public int TitleSplashIndex { get; }

    /// <summary>Resolves the active localized splash line for the title screen.</summary>
    public string ResolveTitleSplash() =>
        GameText.Current.TryGet(s_titleSplashKeys[this.TitleSplashIndex], out string splash)
            ? splash
            : GameText.Get("login.subtitle");

    /// <summary>Gets or sets whether the title screen has been shown once; its entrance plays only the first time.</summary>
    public bool TitleShown { get; set; }

    public DesktopOptions Options { get; }

    public Camera2D Camera { get; }

    public IRememberedAccountStore Accounts { get; }

    public ServerDirectory Servers { get; }

    /// <summary>Gets the local singleplayer worlds repository (ADR-064).</summary>
    public ILocalWorldStore Worlds { get; }

    /// <summary>Gets the local singleplayer host sidecar controller (ADR-064).</summary>
    public ILocalWorld LocalWorld { get; }

    /// <summary>Gets effective client mod asset directories (server-synced overlaid by local packs, ADR-071).</summary>
    public ModAssetRoots ModAssets { get; private set; }

    /// <summary>Monotonic counter incremented each time effective mod assets reload (ADR-071).</summary>
    public int ModAssetsVersion { get; private set; }

    /// <summary>Gets or sets whether the current or most recent session is an offline singleplayer run (ADR-064).</summary>
    public bool IsSingleplayer { get; set; }

    /// <summary>Gets or sets the active local singleplayer world metadata while in singleplayer (ADR-064).</summary>
    public LocalWorldEntry? ActiveLocalWorld { get; set; }

    /// <summary>Gets the reachability check the Server screen runs once per visit.</summary>
    public IServerProbe Probe { get; }

    /// <summary>
    /// Gets the UI scale the menus and the in-game HUD share: one choice, one scale and one font cache. Each menu screen
    /// re-reads the saved choice once when it loads.
    /// </summary>
    public UiScaleState Ui { get; }

    /// <summary>Gets the camp behind the menus; shared so it keeps its time across screen changes.</summary>
    public MenuBackdrop Backdrop { get; }

    /// <summary>Gets or sets the server Login, Register and Continue connect to.</summary>
    public GameServer SelectedServer { get; set; }

    /// <summary>
    /// Gets the name of where the player is playing: the single-player world, or the server's address and port
    /// (ADR-116 D1). A local world's port changes on every start, so it is named by its id.
    /// </summary>
    internal string PlayPlace => this.IsSingleplayer && this.ActiveLocalWorld is { } world
        ? $"world:{world.Id}"
        : string.Create(CultureInfo.InvariantCulture, $"server:{this.SelectedServer.Host.ToLowerInvariant()}:{this.SelectedServer.Port}");

    /// <summary>Gets or sets the client audio service (ADR-057); <see langword="null"/> in tests and tools.</summary>
    public GameAudio? Audio { get; set; }

    /// <summary>Gets or sets the game window the display settings act on; <see langword="null"/> in tests and tools.</summary>
    public IGameWindow? Window { get; set; }

    /// <summary>Gets or sets the optional automated screenshot session hook; <see langword="null"/> in play.</summary>
    public ICaptureSession? Capture { get; init; }

    /// <summary>
    /// Returns the compiled declarative vector-art repository for the current <see cref="ModAssetsVersion"/>, the same
    /// one the menu backdrop draws with, so the blueprints are parsed once per version.
    /// </summary>
    public IVectorArtLibrary? GetOrLoadVectorArt() => _vectorArt.Value;

    /// <summary>Starts compiling the vector art on a worker thread, so entering the world does not wait for it.</summary>
    public void WarmVectorArt() => _ = _vectorArt.WarmAsync();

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

    private string? _notice;

    /// <summary>
    /// Gets the sign-in being ended behind a screen that was left; the next one waits for it, so it cannot be ended too.
    /// </summary>
    internal Task Leaving { get; private set; } = Task.CompletedTask;

    /// <summary>Gets what the next screen has to tell the player, if anything, and forgets it.</summary>
    internal string? TakeNotice() => Interlocked.Exchange(ref _notice, null);

    /// <summary>Keeps <paramref name="message"/> for the screen the player is in.</summary>
    internal void Tell(string message) => Volatile.Write(ref _notice, message);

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
    /// After a password sign-in with "Remember me": asks the server for a token and keeps it keyed per server.
    /// The password is not a parameter: it can never reach the store.
    /// </summary>
    /// <returns>Whether the account is now remembered.</returns>
    public async Task<bool> RememberAsync(string username, GameServer server)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(username);
        ArgumentNullException.ThrowIfNull(server);
        RememberTokenGrant? grant = await this.Session.RequestRememberTokenAsync().ConfigureAwait(false);
        if (grant is null)
        {
            return false;
        }

        return await this.SaveRememberedAsync(new RememberedAccount(username, server.Host, server.Port, grant.Token, grant.ExpiresAtUtc))
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Changes the password, or with an empty new one only signs out other devices, and replaces this server's remembered
    /// sign-in, whose token the server revoked (ADR-127).
    /// </summary>
    /// <returns>The server's answer, or <see langword="null"/> when none came.</returns>
    public async Task<PasswordChangeCode?> ChangePasswordAsync(string currentPassword, string newPassword)
    {
        GameServer server = this.SelectedServer;
        RememberedAccount? remembered = this.Accounts.LoadForServer(server.Host, server.Port);
        PasswordChangeOutcome outcome = await this.Session.ChangePasswordAsync(currentPassword, newPassword, remembered?.Username).ConfigureAwait(false);
        if (remembered is not null && outcome.Grant is { } grant)
        {
            _ = await this.SaveRememberedAsync(remembered with { Token = grant.Token, ExpiresAtUtc = grant.ExpiresAtUtc }).ConfigureAwait(false);
        }

        return outcome.Code;
    }

    // A store that cannot be written costs the remembered sign-in, not the signed-in session.
    private async Task<bool> SaveRememberedAsync(RememberedAccount account)
    {
        try
        {
            this.Accounts.Save(account);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            await Console.Error.WriteLineAsync($"[Account] Could not remember the sign-in: {ex.Message}").ConfigureAwait(false);
            this.Tell(GameText.Get("login.status.account_not_saved"));
            return false;
        }
    }

    /// <summary>Forgets a remembered account for its server: deletes the local copy now, then revokes its token on the server.</summary>
    public Task ForgetAsync(RememberedAccount? account)
    {
        _ = this.TryClearRemembered(account);
        return account is null
            ? Task.CompletedTask
            : this.Session.RevokeRememberTokenAsync(account.ServerHost, account.ServerPort, account.Token);
    }

    /// <summary>
    /// Forgets whatever is remembered for <paramref name="server"/>. The file is cleared even when nothing can be read
    /// from it, so a sign-in that stays on the disk is always said.
    /// </summary>
    public Task ForgetSignInAsync(GameServer server)
    {
        ArgumentNullException.ThrowIfNull(server);
        if (this.Accounts.LoadForServer(server.Host, server.Port) is { } remembered)
        {
            return this.ForgetAsync(remembered);
        }

        _ = this.TryClear(() => this.Accounts.Clear(server.Host, server.Port));
        return Task.CompletedTask;
    }

    /// <summary>Deletes the local copy of a remembered sign-in, or of all of them; says so when the file cannot be written.</summary>
    /// <returns>Whether it is gone.</returns>
    public bool TryClearRemembered(RememberedAccount? account) => this.TryClear(account is null
        ? this.Accounts.Clear
        : () => this.Accounts.Clear(account.ServerHost, account.ServerPort));

    private bool TryClear(Action clear)
    {
        try
        {
            clear();
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Console.Error.WriteLine($"[Account] Could not forget the sign-in: {ex.Message}");
            this.Tell(GameText.Get("login.status.account_not_removed"));
            return false;
        }
    }

    /// <summary>
    /// Gives the backdrop the hero's saved look and the player's comfort and graphics settings, from
    /// <paramref name="inHand"/> when the caller holds them, else from disk.
    /// </summary>
    public void RefreshBackdrop(UiSettings? inHand = null)
    {
        UiSettings profile = inHand ?? this.LoadProfileSettings();
        this.Backdrop.Apply(
            profile.GetCharacterLook(),
            this.Session.Races?.Current ?? (_shippedRaces ??= RaceCatalog.LoadShippedDefaults()),
            profile.ReduceMotion,
            profile.ReduceFlashes,
            profile.EffectiveGraphicsQuality == GraphicsQuality.Low);
    }

    /// <summary>Loads the user's saved settings and profile (overridable in tests).</summary>
    public UiSettings LoadProfileSettings() => _loadProfileSettings();

    /// <summary>
    /// Enters the authoritative world directly using the player's saved profile name and skin (ADR-074):
    /// selects the existing character (syncing any updated skin) or auto-creates one when none exists.
    /// </summary>
    public async Task<(bool Succeeded, string Message)> EnterWorldWithProfileAsync(CancellationToken ct = default)
    {
        WorldEntryOutcome outcome = await this.EnterWorldFromProfileAsync(ct).ConfigureAwait(false);
        return (outcome.Succeeded, outcome.Message);
    }

    /// <summary>
    /// Enters the authoritative world from the saved profile and reports whether creation hit a name conflict (ADR-075).
    /// </summary>
    internal async Task<WorldEntryOutcome> EnterWorldFromProfileAsync(CancellationToken ct = default)
    {
        try
        {
            return await this.EnterProfileCharacterAsync(ct).ConfigureAwait(false);
        }
        catch (TimeoutException)
        {
            // The character list is a stream; entering and creating report their own silence.
            return new WorldEntryOutcome(false, GameText.Get("auth.no_answer"));
        }
        catch (RequestRejectedException ex)
        {
            return new WorldEntryOutcome(false, RequestRejections.EnterFailureText(ex));
        }
    }

    private async Task<WorldEntryOutcome> EnterProfileCharacterAsync(CancellationToken ct)
    {
        UiSettings profile = this.LoadProfileSettings();
        RaceCatalog? races = this.Session.Races.Current;
        CharacterLook desiredLook = ResolveValidLook(profile.GetCharacterLook(), races);
        IReadOnlyList<CharacterRosterEntry> roster = await this.Session.ListCharactersAsync(ct).ConfigureAwait(false);
        if (roster.Count > 0)
        {
            (bool enteredExisting, string enterExistingMsg) = await this.Session.EnterWorldAsync(roster[0].CharacterId, desiredLook, ct).ConfigureAwait(false);
            return new WorldEntryOutcome(enteredExisting, enterExistingMsg);
        }

        string name = CharacterNameRules.IsValid(profile.CharacterName)
            ? profile.CharacterName
            : UiSettings.DefaultCharacterName;
        CharacterCreationOutcome created = await this.Session.CreateCharacterAsync(name, desiredLook, ct).ConfigureAwait(false);
        if (!created.Succeeded)
        {
            return new WorldEntryOutcome(false, SignInWording.Of(in created, name), created.Status == CharacterCreationStatus.NameTaken);
        }

        IReadOnlyList<CharacterRosterEntry> updated = await this.Session.ListCharactersAsync(ct).ConfigureAwait(false);
        if (updated.Count == 0)
        {
            return new WorldEntryOutcome(false, GameText.Get("auth.no_character"));
        }

        (bool entered, string enterMsg) = await this.Session.EnterWorldAsync(updated[0].CharacterId, desiredLook, ct).ConfigureAwait(false);
        return new WorldEntryOutcome(entered, enterMsg);
    }

    private static CharacterLook ResolveValidLook(CharacterLook look, RaceCatalog? races)
    {
        if (races is null || races.Races.Count == 0)
        {
            return look;
        }

        if (races.Check(in look) == CharacterLookStatus.Valid)
        {
            return look;
        }

        RaceDefinition race = races.FindRace(look.RaceId) ?? races.Races[0];
        BodyTypeDefinition body = race.FindBody(look.BodyType) ?? race.Bodies[0];
        byte[] clamped = new byte[race.Options.Count];
        for (int i = 0; i < race.Options.Count; i++)
        {
            int count = race.Options[i].Choices.Count;
            byte raw = look.GetOption(i);
            clamped[i] = count > 0 && raw < count ? raw : (byte)0;
        }

        return new CharacterLook(race.Id, body.Id, clamped);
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
            if (this.IsSingleplayer || this.LocalWorld.IsRunning)
            {
                LocalWorldStop stop = await this.LocalWorld.StopAsync().ConfigureAwait(false);
                if (stop.Save != LocalWorldSave.Saved)
                {
                    _unsavedWorld = new(stop);
                }

                this.IsSingleplayer = false;
                this.ActiveLocalWorld = null;
            }
        }
    }

    /// <summary>Hands over, once, how the last local world stopped when it was not saved.</summary>
    public LocalWorldStop? TakeUnsavedWorld() => Interlocked.Exchange(ref _unsavedWorld, null)?.Value;

    /// <summary>Logs out of the session and forgets the remembered account for the active server.</summary>
    public async Task SignOutAsync()
    {
        if (this.IsSingleplayer)
        {
            await this.ReturnToTitleAsync().ConfigureAwait(false);
            return;
        }

        GameServer server = this.SelectedServer;
        await this.Session.LogoutAsync().ConfigureAwait(false);
        await this.ForgetSignInAsync(server).ConfigureAwait(false);
    }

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
        _localModAssets = ClientModPacks.Discover(this.Options.ResolveEffectiveModsDirectory());
        this.ApplyEffectiveModAssets(keepArtWithoutOverlays: false);
    }

    private void OnServerModAssetsChanged(SyncedServerModAssets next) =>
        _ = Interlocked.Exchange(ref _pendingServerAssets, next ?? SyncedServerModAssets.Empty);

    private void ApplyEffectiveModAssets(bool keepArtWithoutOverlays)
    {
        ModAssetRoots effective = ModAssetRoots.Compose(_serverModAssets, _localModAssets);
        bool keepArt = keepArtWithoutOverlays && this.ModAssets.Art.Count == 0 && effective.Art.Count == 0;
        this.ModAssets = effective;
        _ = GameText.Initialize(GameText.Current.Language, effective.Localization);
        this.Ui.ResetFonts();
        this.Audio?.ReloadOverlays(effective.Audio, this.LoadProfileSettings());
        if (!keepArt)
        {
            _vectorArt.Reset(effective.Art);
        }

        this.ModAssetsVersion++;
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        this.Session.ServerModAssetsChanged -= this.OnServerModAssetsChanged;
        this.Ui.Dispose();
        this.Backdrop.Dispose();
    }
}
