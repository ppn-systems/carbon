// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.App.Abstractions.Configuration;
using Carbon.App.Abstractions.Configuration.Profiles;
using Carbon.App.Abstractions.Localization;
using Carbon.App.Abstractions.Session;
using Carbon.App.Networking.Session;
using Carbon.App.VectorArt;
using Nalix.Codec.DataFrames;
using Nalix.Framework.Memory.Objects;

namespace Carbon.App;

/// <summary>
/// What the game has before there is a window: the mod packs, the player's files, the words, the packet pools and the
/// session, which is built while the window opens.
/// </summary>
internal sealed class GameStart : IAsyncDisposable
{
    private readonly ObjectPoolManager _packetPool;
    private readonly Task<MultiplayerSession> _connecting;
    private readonly Action<IWorldSession>? _sessionOpened;

    /// <summary>
    /// Reads the player's files and starts building the session. The words are read before this
    /// (<see cref="GameText.Load"/>); here the mod packs' words join them and the language is picked.
    /// </summary>
    /// <param name="options">How the client is started.</param>
    /// <param name="sessionOpened">Hears of the session once, before any scene: a capture composes its pictures from it.</param>
    public GameStart(DesktopOptions options, Action<IWorldSession>? sessionOpened = null)
    {
        ArgumentNullException.ThrowIfNull(options);
        _sessionOpened = sessionOpened;
        this.ModAssets = ClientModPacks.Discover(options.Paths.ResolveEffectiveModsDirectory());
        this.Files = PlayerFiles.OfPlayer(options.Paths.PlayerFolder);
        _ = GameText.Initialize(this.Files.Settings.Settings.General.Language, this.ModAssets.Localization, options.View.Language);
        GameText.UseKeys(this.Files.Settings.Settings.Keys.Bindings);

        _packetPool = new ObjectPoolManager();
        ObjectPoolManager.Configure(_packetPool);
        PacketRegistry.Configure(ObjectPoolManager.Shared);
        // The session reads the game config, which needs neither the window nor OpenGL: build it while the window opens.
        _connecting = Task.Run(() => new MultiplayerSession(options.Server, options.Paths));
    }

    /// <summary>Gets the mod packs found at start.</summary>
    public ModAssetRoots ModAssets { get; }

    /// <summary>Gets the player's files.</summary>
    public PlayerFiles Files { get; }

    /// <summary>Waits for the session and hands it over; called once, when the game is composed.</summary>
    public IWorldSession OpenSession()
    {
        MultiplayerSession opened = _connecting.GetAwaiter().GetResult();
        _sessionOpened?.Invoke(opened);
        return opened;
    }

    /// <summary>Ends the session and lets go of the packet pools.</summary>
    public async ValueTask DisposeAsync()
    {
        try
        {
            MultiplayerSession session = await _connecting.ConfigureAwait(false);
            await session.DisposeAsync().ConfigureAwait(false);
            PacketRegistry.Configure(null);
        }
        finally
        {
            _packetPool.Dispose();
        }
    }
}
