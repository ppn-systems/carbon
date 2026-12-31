// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Contracts.Identity.Profiles;
using Carbon.Desktop.Abstractions.Configuration.Profiles;
using Carbon.Desktop.Abstractions.Configuration.Servers;
using Carbon.Desktop.Abstractions.Identity;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Menu;
using Carbon.Desktop.Menu.Joining;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Desktop.Ui.Menu.Forms;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>
/// The state of joining on its own: each path of <see cref="JoinPathTests"/> as what the player does and what is answered,
/// and what is asked next, said and shown. No scene, window, batch or session.
/// </summary>
[Collection("GameText")]
public sealed class JoinStateTests : IDisposable
{
    private readonly ILocalizer _previous = GameText.Current;
    private readonly GameServer _server = new("home", "Home", "127.0.0.1", 57207);
    private readonly List<string> _asked = [];
    private readonly JoinState _state;

    public JoinStateTests()
    {
        GameText.Current = new KeyLocalizer();
        _state = new JoinState(_server);
    }

    public void Dispose() => GameText.Current = _previous;

    [Theory]
    [InlineData("token accepted", "TokenSignIn EnterWorld(kestrel) World | - | EnteringWorld")]
    [InlineData("token rejected", "TokenSignIn ClearRemembered(kestrel) Probe(kestrel) | - | Connecting")]
    [InlineData("token refused", "TokenSignIn Nothing | auth.server_closing | Error")]
    [InlineData("token thrown", "TokenSignIn Probe(kestrel) | - | Connecting")]
    [InlineData("token cancelled", "TokenSignIn Nothing | login.status.auth_error | Error")]
    [InlineData("continue accepted", "Probe(kestrel) Nothing TokenSignIn EnterWorld(magpie) | - | EnteringWorld")]
    [InlineData("continue rejected",
        "Probe(kestrel) Nothing TokenSignIn ClearRemembered(magpie) Probe(magpie) Nothing | login.status.remembered_expired | Login")]
    [InlineData("continue refused", "Probe(kestrel) Nothing TokenSignIn Probe(magpie) Nothing | auth.server_closing | Login")]
    [InlineData("continue thrown", "Probe(kestrel) Nothing TokenSignIn Probe(magpie) Nothing | login.status.auth_error | Login")]
    [InlineData("continue cancelled", "Probe(kestrel) Nothing TokenSignIn Nothing | login.status.auth_error | Register")]
    [InlineData("probe available", "Probe(kestrel) Nothing | - | Register")]
    [InlineData("probe registered", "Probe(kestrel) Nothing | - | Login")]
    [InlineData("probe name taken", "Probe(kestrel) Nothing | server says | ChangeName")]
    [InlineData("probe protocol", "Probe(kestrel) Nothing | server says | Error")]
    [InlineData("probe unreachable", "Probe(kestrel) Nothing | server says | Error")]
    [InlineData("probe thrown", "Probe(kestrel) Nothing | auth.server_unreachable | Error")]
    [InlineData("probe cancelled", "Probe(kestrel) Nothing | auth.server_unreachable | Error")]
    [InlineData("probe online", "Probe(kestrel) Nothing | server says | ChangeName")]
    [InlineData("probe invalid name", "Probe(kestrel) Nothing | server says | ChangeName")]
    [InlineData("probe locked", "Probe(kestrel) Nothing | server says | ChangeName")]
    [InlineData("sign-in cancelled", "Probe(kestrel) Nothing PasswordSignIn Nothing | login.status.auth_error | Login")]
    [InlineData("registration refused", "Probe(kestrel) Nothing PasswordSignIn Nothing | auth.password_length | Register")]
    [InlineData("back during sign-out", "AwaitSignOut ServerList(False, False) | - | Connecting")]
    [InlineData("sign-in refused", "Probe(kestrel) Nothing PasswordSignIn Nothing | auth.invalid_credentials | Login")]
    [InlineData("sign-in thrown", "Probe(kestrel) Nothing PasswordSignIn Nothing | login.status.auth_error | Login")]
    [InlineData("registration account exists",
        "Probe(kestrel) Nothing PasswordSignIn Nothing | server_join.error.name_taken kestrel | ChangeName")]
    [InlineData("sign-in account exists", "Probe(kestrel) Nothing PasswordSignIn Nothing | auth.username_exists | Login")]
    [InlineData("remember on", "Probe(kestrel) Nothing PasswordSignIn Remember(kestrel) EnterWorld(kestrel) World | - | EnteringWorld")]
    [InlineData("remember off",
        "Probe(kestrel) Nothing PasswordSignIn ForgetSignIn EnterWorld(kestrel) World | - | EnteringWorld")]
    [InlineData("forget", "Probe(kestrel) Nothing Forget(magpie) Nothing | login.status.logged_out | Login")]
    [InlineData("forget unwritable", "Probe(kestrel) Nothing Forget(magpie) Nothing | not removed | Login")]
    [InlineData("world refused", "TokenSignIn EnterWorld(kestrel) SignOut | world full | Error")]
    [InlineData("world thrown", "TokenSignIn EnterWorld(kestrel) SignOut | login.status.auth_error | Error")]
    [InlineData("world name taken", "TokenSignIn EnterWorld(kestrel) SignOut | server_join.error.name_taken kestrel | ChangeName")]
    [InlineData("back login", "Probe(kestrel) Nothing ServerList(False, False) | - | Login")]
    [InlineData("back error", "Probe(kestrel) Nothing ServerList(False, False) | server says | Error")]
    [InlineData("back name", "Nothing ServerList(False, False) | server_join.choose_name | ChangeName")]
    [InlineData("back name from login", "Probe(kestrel) Nothing Nothing Nothing | - | Login")]
    [InlineData("back during probe", "Probe(kestrel) ServerList(False, False) | - | Connecting")]
    [InlineData("back during token", "TokenSignIn ServerList(True, True) | login.status.continuing kestrel | Connecting")]
    [InlineData("back during enter", "TokenSignIn EnterWorld(kestrel) ServerList(True, True) | - | EnteringWorld")]
    [InlineData("back after a refused world",
        "TokenSignIn EnterWorld(kestrel) SignOut ServerList(True, False) | world full | Error")]
    [InlineData("sign-out running", "AwaitSignOut Probe(kestrel) Nothing | - | Login")]
    [InlineData("name saved", "Nothing SaveHeroName(wren) Probe(wren) | - | Connecting")]
    public void Path_AsksSaysAndShows(string path, string expected)
    {
        this.Run(path);

        JoinDisplay display = _state.Display;
        string said = display.Status.Length == 0 ? "-" : display.Status;
        $"{string.Join(' ', _asked)} | {said} | {display.Step}".Should().Be(expected);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Submit_WithNothingToSend_AsksNothing(bool answered)
    {
        this.Enter();
        if (answered)
        {
            this.Probed(ProfileAvailability.Registered);
        }

        _asked.Clear();
        this.Send(string.Empty);

        _asked.Should().Equal("Nothing");
        _state.Busy.Should().Be(!answered);
    }

    [Fact]
    public void CanGoBack_WhileAPasswordOrItsKeepingIsInFlight_IsFalse()
    {
        this.SignIn(ProfileAvailability.Registered);
        _state.CanGoBack.Should().BeFalse("the password is with the server");

        this.SignedIn();

        _state.InFlight.Should().Be(JoinInFlight.Remember);
        _state.CanGoBack.Should().BeFalse("the sign-in is being kept");
    }

    private void Run(string path)
    {
        JoinAnswers answers = _state.Answers;
        switch (path)
        {
            case "token accepted":
                this.Enter("kestrel");
                this.SignedIn();
                this.World(new WorldEntryOutcome(true, "entered"));
                break;
            case "token rejected":
                this.Enter("kestrel");
                this.Answered(AuthenticationStatus.InvalidCredentials);
                this.Log(answers.RememberedCleared(null));
                break;
            case "token refused":
                this.Enter("kestrel");
                this.Answered(AuthenticationStatus.ServerClosing);
                break;
            case "token thrown":
                this.Enter("kestrel");
                this.Log(answers.SignInFailed());
                break;
            case "token cancelled":
                this.Enter("kestrel");
                this.Log(answers.SignInCancelled());
                break;
            case "continue accepted":
                this.Continue();
                this.SignedIn();
                break;
            case "continue rejected":
                this.Continue();
                this.Answered(AuthenticationStatus.InvalidCredentials);
                this.Log(answers.RememberedCleared(null));
                this.Probed(ProfileAvailability.Registered);
                break;
            case "continue refused":
                this.Continue();
                this.Answered(AuthenticationStatus.ServerClosing);
                this.Probed(ProfileAvailability.Registered);
                break;
            case "continue thrown":
                this.Continue();
                this.Log(answers.SignInFailed());
                this.Probed(ProfileAvailability.Registered);
                break;
            case "continue cancelled":
                this.Continue();
                this.Log(answers.SignInCancelled());
                break;
            case "probe available":
                this.Enter();
                this.Probed(ProfileAvailability.Available);
                break;
            case "probe registered":
                this.Enter();
                this.Probed(ProfileAvailability.Registered);
                break;
            case "probe name taken":
                this.Enter();
                this.Probed(ProfileAvailability.NameTaken);
                break;
            case "probe protocol":
                this.Enter();
                this.Probed(ProfileAvailability.ProtocolMismatch);
                break;
            case "probe unreachable":
                this.Enter();
                this.Probed(ProfileAvailability.Registered, reachable: false);
                break;
            case "probe online":
                this.Enter();
                this.Probed(ProfileAvailability.Online);
                break;
            case "probe invalid name":
                this.Enter();
                this.Probed(ProfileAvailability.InvalidName);
                break;
            case "probe locked":
                this.Enter();
                this.Probed(ProfileAvailability.Locked);
                break;
            case "sign-in cancelled":
                this.SignIn(ProfileAvailability.Registered);
                this.Log(answers.SignInCancelled());
                break;
            case "registration refused":
                this.SignIn(ProfileAvailability.Available);
                this.Answered(AuthenticationStatus.PasswordLength);
                break;
            case "back during sign-out":
                this.Log(_state.Entered(_server, "kestrel", null, null, signOutRunning: true));
                this.Log(_state.Back());
                break;
            case "probe cancelled":
            case "probe thrown":
                this.Enter();
                this.Log(answers.ProfileFailed());
                break;
            case "sign-in refused":
                this.SignIn(ProfileAvailability.Registered);
                this.Answered(AuthenticationStatus.InvalidCredentials);
                break;
            case "sign-in thrown":
                this.SignIn(ProfileAvailability.Registered);
                this.Log(answers.SignInFailed());
                break;
            case "registration account exists":
                this.SignIn(ProfileAvailability.Available);
                this.Answered(AuthenticationStatus.AccountExists);
                break;
            case "sign-in account exists":
                this.SignIn(ProfileAvailability.Registered);
                this.Answered(AuthenticationStatus.AccountExists);
                break;
            case "remember on":
                this.SignIn(ProfileAvailability.Registered);
                this.SignedIn();
                this.Log(answers.RememberEnded());
                this.World(new WorldEntryOutcome(true, "entered"));
                break;
            case "remember off":
                this.SignIn(ProfileAvailability.Registered, remember: false);
                this.SignedIn();
                this.Log(answers.SignInForgotten());
                this.World(new WorldEntryOutcome(true, "entered"));
                break;
            case "forget":
            case "forget unwritable":
                this.Enter("magpie");
                this.Probed(ProfileAvailability.Registered);
                this.Log(_state.Forget());
                this.Log(answers.Forgot(path == "forget" ? null : "not removed"));
                break;
            case "world refused":
                this.EnterWorld(new WorldEntryOutcome(false, "world full"));
                break;
            case "world thrown":
                this.Enter("kestrel");
                this.SignedIn();
                this.Log(answers.WorldFailed());
                break;
            case "world name taken":
                this.EnterWorld(new WorldEntryOutcome(false, "taken", NameTaken: true));
                break;
            case "back login":
                this.Enter();
                this.Probed(ProfileAvailability.Registered);
                this.Log(_state.Back());
                break;
            case "back error":
                this.Enter();
                this.Probed(ProfileAvailability.Registered, reachable: false);
                this.Log(_state.Back());
                break;
            case "back name":
                this.Log(_state.Entered(_server, HeroProfile.DefaultName, null, null, signOutRunning: false));
                this.Log(_state.Back());
                break;
            case "back name from login":
                this.Enter();
                this.Probed(ProfileAvailability.Registered);
                this.Log(_state.ChangeName());
                this.Log(_state.Back());
                break;
            case "back during probe":
                this.Enter();
                this.Log(_state.Back());
                break;
            case "back during token":
                this.Enter("kestrel");
                this.Log(_state.Back());
                break;
            case "back during enter":
                this.Enter("kestrel");
                this.SignedIn();
                this.Log(_state.Back());
                break;
            case "back after a refused world":
                this.EnterWorld(new WorldEntryOutcome(false, "world full"));
                this.Log(_state.Back());
                break;
            case "sign-out running":
                this.Log(_state.Entered(_server, "kestrel", null, null, signOutRunning: true));
                this.Log(_state.SignOutEnded());
                this.Probed(ProfileAvailability.Registered);
                break;
            case "name saved":
                this.Log(_state.Entered(_server, HeroProfile.DefaultName, null, null, signOutRunning: false));
                ServerJoinEntry entry = new("wren", string.Empty, string.Empty, RememberMe: true);
                this.Log(_state.Submit(in entry));
                this.Log(_state.NameSaved("wren"));
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(path), path, "No such path.");
        }
    }

    // Arrives as "kestrel", with a sign-in remembered for the given account.
    private void Enter(string? remembered = null)
    {
        RememberedAccount? account = remembered is null
            ? null
            : new RememberedAccount(remembered, _server.Host, _server.Port, default, DateTimeOffset.MaxValue);
        this.Log(_state.Entered(_server, "kestrel", account, null, signOutRunning: false));
    }

    private void Continue()
    {
        this.Enter("magpie");
        this.Probed(ProfileAvailability.Available);
        this.Log(_state.ContinueAs());
    }

    private void Probed(ProfileAvailability availability, bool reachable = true)
    {
        ProfileStatusOutcome outcome = new(reachable, availability, "server says");
        this.Log(_state.Answers.ProfileAnswered(in outcome));
    }

    private void SignIn(ProfileAvailability card, bool remember = true)
    {
        this.Enter();
        this.Probed(card);
        this.Send("secret123", remember);
    }

    private void Send(string password, bool remember = true)
    {
        ServerJoinEntry entry = new(_state.Name, password, password, remember);
        this.Log(_state.Submit(in entry));
    }

    private void Answered(AuthenticationStatus status)
    {
        AuthenticationOutcome outcome = new(status);
        this.Log(_state.Answers.SignInAnswered(in outcome));
    }

    private void SignedIn() => this.Answered(AuthenticationStatus.SignedIn);

    private void World(WorldEntryOutcome outcome) => this.Log(_state.Answers.WorldAnswered(in outcome));

    private void EnterWorld(WorldEntryOutcome outcome)
    {
        this.Enter("kestrel");
        this.SignedIn();
        this.World(outcome);
    }

    private void Log(JoinRequest request) => _asked.Add(request switch
    {
        JoinRequest.Probe probe => $"Probe({probe.Name})",
        JoinRequest.Remember remember => $"Remember({remember.Name})",
        JoinRequest.EnterWorld enter => $"EnterWorld({enter.Name})",
        JoinRequest.SaveHeroName save => $"SaveHeroName({save.Name})",
        JoinRequest.ClearRemembered clear => $"ClearRemembered({clear.Account.Username})",
        JoinRequest.Forget forget => $"Forget({forget.Account.Username})",
        JoinRequest.ServerList list => $"ServerList({list.EndsSignIn}, {list.AfterRunning})",
        _ => request.GetType().Name,
    });
}
