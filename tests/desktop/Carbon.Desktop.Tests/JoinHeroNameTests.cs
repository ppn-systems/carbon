// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Contracts.Identity.Characters;
using Carbon.Contracts.Identity.Profiles;
using Carbon.Desktop.Abstractions.Configuration.Profiles;
using Carbon.Desktop.Abstractions.Identity;
using Carbon.Desktop.Scenes;
using Carbon.Desktop.Ui.Menu.Forms;
using Carbon.Graphics.Windowing.Input;
using FluentAssertions;
using NSubstitute;
using Nalix.Abstractions.Primitives;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>A hero made on the way in has the name the player signed in with (ADR-075 D1).</summary>
[Collection("GameText")]
public sealed class JoinHeroNameTests : JoinTestsStage
{
    [Theory]
    [InlineData("magpie", "magpie")]
    [InlineData("Not A Hero!", HeroProfile.DefaultName)]
    public void ContinueAs_AnAccountWithoutAHero_MakesItUnderThatAccountsName(string account, string heroName)
    {
        Guid hero = Guid.NewGuid();
        Bytes32 token = this.Remember(account);
        this.Session.LoginWithTokenAsync(Host, Port, token, Arg.Any<CancellationToken>()).Returns(Answer(AuthenticationStatus.SignedIn));
        this.Probe("kestrel", ProfileAvailability.Available);
        this.Session.ListCharactersAsync(Arg.Any<CancellationToken>()).Returns(
            Task.FromResult<IReadOnlyList<CharacterRosterEntry>>([]),
            Task.FromResult<IReadOnlyList<CharacterRosterEntry>>([new CharacterRosterEntry(hero, heroName, 1, 1, 0f, 0f)]));
        this.Session.CreateCharacterAsync(Arg.Any<string>(), Arg.Any<CharacterLook>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new CharacterCreationOutcome(CharacterCreationStatus.Created)));
        this.Session.EnterWorldAsync(hero, Arg.Any<CharacterLook?>(), Arg.Any<CancellationToken>()).Returns(Task.FromResult((true, "entered")));

        ServerJoinScene scene = this.Enter();
        this.Settle(scene);
        this.TabTo(scene, ServerJoinFocus.Continue);
        this.Press(scene, Key.Enter);
        this.Settle(scene);

        _ = this.Session.Received(1).CreateCharacterAsync(heroName, Arg.Any<CharacterLook>(), Arg.Any<CancellationToken>());
        this.Changes.Should().ContainSingle().Which.Should().BeOfType<WorldGameplayScene>();
        this.SavedName().Should().Be("kestrel", "Continue as does not rename the saved hero");
    }
}
