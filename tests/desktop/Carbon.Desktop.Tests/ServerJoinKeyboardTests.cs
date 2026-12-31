// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading;
using System.Threading.Tasks;
using Carbon.Contracts.Identity.Profiles;
using Carbon.Desktop.Abstractions.Configuration.Profiles;
using Carbon.Desktop.Abstractions.Identity;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Scenes;
using Carbon.Desktop.Ui.Menu.Forms;
using Carbon.Graphics.Windowing.Input;
using FluentAssertions;
using NSubstitute;
using Silk.NET.Input;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>Joining with the default name, and the sign-in card driven from the keyboard.</summary>
public sealed partial class ServerJoinSceneTests
{
    [Fact]
    public async Task DefaultName_AsksForANameFirstAndSendsNothing()
    {
        this.SaveName(HeroProfile.DefaultName);

        using ServerJoinScene scene = new(_flow);
        scene.Enter(_context);

        scene.Mode.Should().Be(ServerJoinMode.ChangeName);
        scene.Focus.Should().Be(ServerJoinFocus.Name);
        scene.NameField.IsFocused.Should().BeTrue();
        scene.Status.Message.Should().Be(GameText.Get("server_join.choose_name"));
        await _session.DidNotReceive().CheckProfileStatusAsync(Arg.Any<string>(), Arg.Any<ushort>(), Arg.Any<string>(), Arg.Any<CancellationToken>()).ConfigureAwait(true);

        scene.NameField.Text = HeroProfile.DefaultName;
        this.PressOn(scene, Key.Enter);
        scene.Mode.Should().Be(ServerJoinMode.ChangeName, "the default name is no choice");
    }

    [Fact]
    public async Task ConnectionError_EnterRetries()
    {
        _session.CheckProfileStatusAsync("127.0.0.1", 57207, "kestrel", Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new ProfileStatusOutcome(false, ProfileAvailability.Locked, "down")));
        using ServerJoinScene scene = new(_flow);
        scene.Enter(_context);
        await scene.PendingTask.ConfigureAwait(true);
        scene.Update(_context, 0.016);
        scene.Mode.Should().Be(ServerJoinMode.Error);

        this.PressOn(scene, Key.Enter);

        await _session.Received(2).CheckProfileStatusAsync("127.0.0.1", 57207, "kestrel", Arg.Any<CancellationToken>()).ConfigureAwait(true);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task LoginCard_TabReachesTheButtonAndEnterUsesIt(bool back)
    {
        ServerJoinFocus button = back ? ServerJoinFocus.Back : ServerJoinFocus.ChangeName;
        _session.CheckProfileStatusAsync("127.0.0.1", 57207, "kestrel", Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new ProfileStatusOutcome(true, ProfileAvailability.Registered)));
        using ServerJoinScene scene = new(_flow);
        scene.Enter(_context);
        await scene.PendingTask.ConfigureAwait(true);
        scene.Update(_context, 0.016);

        for (int i = 0; i < 8 && scene.Focus != button; i++)
        {
            this.PressOn(scene, Key.Tab);
        }

        scene.Focus.Should().Be(button);
        this.PressOn(scene, Key.Enter);

        scene.Mode.Should().Be(back ? ServerJoinMode.Login : ServerJoinMode.ChangeName);
        _changes.Should().HaveCount(back ? 1 : 0);
    }

    private void SaveName(string name)
    {
        HeroStore heroes = _flow.Files.Heroes;
        heroes.Profile.Name = name;
        heroes.Save(heroes.Profile);
    }

    private void PressOn(ServerJoinScene scene, Key key)
    {
        bool[] current = new bool[512];
        current[(int)key] = true;
        _keyboard = new KeyboardSnapshot(current, new bool[512]);
        scene.Update(_context, 0.016);
        this.ClearInput();
    }
}
