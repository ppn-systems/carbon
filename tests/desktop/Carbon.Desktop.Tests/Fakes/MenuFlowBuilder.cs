// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.App.Abstractions.Configuration;
using Carbon.App.Abstractions.Configuration.Profiles;
using Carbon.App.Abstractions.Configuration.Servers;
using Carbon.App.Abstractions.Identity;
using Carbon.App.Abstractions.Session;
using Carbon.App.Abstractions.Singleplayer;
using Carbon.App.Abstractions.Singleplayer.Storage;
using Carbon.App.Audio.Playback;
using Carbon.App.Networking.Connection.Transport;
using Carbon.App.Ui.Fonts;
using Carbon.App.VectorArt;
using Carbon.App.Menu;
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

    public DesktopOptions Options { get; init; } = new(TestMachine.Paths(), TestMachine.Resources);

    public Camera2D Camera { get; init; } = new(1280f, 720f);

    public IRememberedAccountStore Accounts { get; init; } = Substitute.For<IRememberedAccountStore>();

    public ServerDirectory Servers { get; init; } = ServerDirectory.FromIni(null, "127.0.0.1", 7777);

    public IServerProbe? Probe { get; init; }

    public ILocalWorldStore? Worlds { get; init; }

    public ILocalWorld? LocalWorld { get; init; }

    /// <summary>Gets whether the machine offers no local world, so the flow is handed none.</summary>
    public bool OffersNoLocalWorld { get; init; }

    public ModAssetRoots ModAssets { get; init; } = ModAssetRoots.Empty;

    public GameAudio? Audio { get; init; }

    /// <summary>Gets what compiles the vector art; the shipped art with the overlays when not set.</summary>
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
            mods = new EffectiveModAssets(this.Session, this.Options.Paths, this.ModAssets, ui, this.Audio, this.Files.Settings.Settings,
                this.CompileArt ?? (static overlays => VectorArtLibrary.LoadOrDefault(TestMachine.Resources, overlayDirectories: overlays)));
            MenuNotice notice = new();
            PlayTarget target = new(this.Options.Server, this.Servers);
            Carbon.App.Menu.LocalWorlds worlds = new(
                this.Worlds ?? new FileLocalWorldStore(this.Options.Paths.WorldsDirectory), this.OffersNoLocalWorld ? null : this.LocalWorld ?? Substitute.For<ILocalWorld>());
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
