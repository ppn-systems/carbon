// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.Configuration.Profiles;
using Carbon.Desktop.Abstractions.Configuration.Servers;
using Carbon.Desktop.Abstractions.Identity;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Abstractions.Singleplayer;
using Carbon.Desktop.Abstractions.Singleplayer.Storage;
using Carbon.Desktop.Audio.Playback;
using Carbon.Desktop.Menu;
using Carbon.Desktop.Networking.Connection.Transport;
using Carbon.Desktop.Ui.Fonts;
using Carbon.Desktop.VectorArt;
using Carbon.Graphics.Batching.Camera;
using NSubstitute;

namespace Carbon.Desktop.Tests.Fakes;

/// <summary>
/// Builds the <see cref="MenuFlow"/> of a test, with its parts as the program makes them: what the test does not set is a
/// substitute, or the program's own object where making it touches nothing.
/// </summary>
internal sealed class MenuFlowBuilder
{
    public IWorldSession Session { get; init; } = QuietWorld.For<IWorldSession>();

    public DesktopOptions Options { get; init; } = new();

    public Camera2D Camera { get; init; } = new(1280f, 720f);

    public IRememberedAccountStore Accounts { get; init; } = Substitute.For<IRememberedAccountStore>();

    public ServerDirectory Servers { get; init; } = ServerDirectory.FromIni(null, "127.0.0.1", 7777);

    public IServerProbe? Probe { get; init; }

    public ILocalWorldStore? Worlds { get; init; }

    public ILocalWorld? LocalWorld { get; init; }

    public ModAssetRoots ModAssets { get; init; } = ModAssetRoots.Empty;

    public GameAudio? Audio { get; init; }

    /// <summary>Gets what compiles the vector art; the program's own when not set.</summary>
    public Func<IReadOnlyList<string>?, IVectorArtLibrary?>? CompileArt { get; init; }

    public Func<float?> ReadUiScaleChoice { get; init; } = static () => null;

    /// <summary>Gets the player's files; in memory unless the test keeps them on disk.</summary>
    public PlayerFiles Files { get; init; } = PlayerFiles.InMemory();

    /// <summary>Gets the roll of the line under the title.</summary>
    public int Splash { get; init; }

    public MenuFlow Build()
    {
        UiScaleState? ui = null;
        EffectiveModAssets? mods = null;
        try
        {
            ui = new UiScaleState(this.ReadUiScaleChoice);
            mods = new EffectiveModAssets(this.Session, this.Options.Paths, this.ModAssets, ui, this.Audio, this.Files.Settings.Settings, this.CompileArt);
            MenuNotice notice = new();
            PlayTarget target = new(this.Options.Server, this.Servers);
            LocalWorlds worlds = new(
                this.Worlds ?? new FileLocalWorldStore(this.Options.Paths.WorldsDirectory), this.LocalWorld ?? Substitute.For<ILocalWorld>());
            MenuStage stage = new(this.Camera, ui, this.Audio, mods, this.Options, this.Files, new TitleSplash(this.Splash));
            PlayEntrance entrance = new(
                this.Session,
                target,
                new RememberedSignIns(this.Session, this.Accounts, target, notice),
                new HeroWorldEntry(this.Session, this.Files.Heroes),
                notice,
                worlds);
            KnownServers servers = new(this.Accounts, this.Servers, this.Probe ?? new TcpServerProbe());
            MenuFlow flow = new(this.Session, this.Options, this.Files, servers, worlds, stage, entrance);

            // The flow disposes both.
            ui = null;
            mods = null;
            return flow;
        }
        finally
        {
            mods?.Dispose();
            ui?.Dispose();
        }
    }
}
