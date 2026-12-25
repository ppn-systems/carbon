// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.Configuration.Servers;
using Carbon.Desktop.Abstractions.Identity;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Abstractions.Singleplayer;
using Carbon.Desktop.Menu;
using Carbon.Graphics.Batching.Camera;
using NSubstitute;

namespace Carbon.Desktop.Tests.Fakes;

/// <summary>
/// Builds the <see cref="MenuFlow"/> of a test: what the test does not set is a substitute, or the program's own part
/// where building it touches nothing.
/// </summary>
internal sealed class MenuFlowBuilder
{
    public IWorldSession Session { get; init; } = Substitute.For<IWorldSession>();

    public DesktopOptions Options { get; init; } = new();

    public Camera2D Camera { get; init; } = new(1280f, 720f);

    public IRememberedAccountStore Accounts { get; init; } = Substitute.For<IRememberedAccountStore>();

    public ServerDirectory Servers { get; init; } = ServerDirectory.FromIni(null, "127.0.0.1", 7777);

    public IServerProbe? Probe { get; init; }

    public ILocalWorldStore? Worlds { get; init; }

    public ILocalWorld? LocalWorld { get; init; }

    public Func<float?> ReadUiScaleChoice { get; init; } = static () => null;

    public Func<UiSettings> LoadProfileSettings { get; init; } = static () => UiSettings.LoadOrDefault();

    public MenuFlow Build() => new(
        this.Session,
        this.Options,
        this.Camera,
        this.Accounts,
        this.Servers,
        this.Probe,
        this.ReadUiScaleChoice,
        this.Worlds,
        this.LocalWorld,
        loadProfileSettings: this.LoadProfileSettings);
}
