// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Contracts.Identity.Characters;
using Carbon.Contracts.Identity.Profiles;
using Carbon.Desktop.Abstractions.Identity;
using Carbon.Desktop.Scenes;
using Carbon.Desktop.Ui.Menu.Forms;
using Carbon.Graphics.Windowing.Input;
using Carbon.Testing;
using FluentAssertions;
using Nalix.Abstractions.Primitives;
using NSubstitute;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>
/// Every way through joining (ADR-075) with what it asks of the server, what the account file holds, what the status line
/// says and where the player ends up.
/// </summary>
[Collection("GameText")]
public sealed partial class JoinPathTests : JoinTestsStage
{
    private static readonly Guid s_hero = new("11111111-2222-3333-4444-555555555555");

    private void HeroExists(bool enters = true)
    {
        this.Session.ListCharactersAsync(Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<CharacterRosterEntry>>([new CharacterRosterEntry(s_hero, "kestrel", 1, 1, 0f, 0f)]));
        this.Session.EnterWorldAsync(s_hero, Arg.Any<CharacterLook?>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult((enters, enters ? "entered" : "world full")));
    }

    private void Grant(RememberTokenGrant? grant = null) =>
        this.Session.RequestRememberTokenAsync(Arg.Any<CancellationToken>()).Returns(Task.FromResult(grant));

    private static RememberTokenGrant Token(byte mark)
    {
        byte[] bytes = new byte[32];
        bytes[0] = mark;
        return new RememberTokenGrant(new Bytes32(bytes), ManualClock.DefaultStart.AddDays(30));
    }

    private void TokenAnswers(Bytes32 token, Task<AuthenticationOutcome> answer) =>
        this.Session.LoginWithTokenAsync(Host, Port, token, Arg.Any<CancellationToken>()).Returns(answer);

    private void LoginAnswers(Task<AuthenticationOutcome> answer) =>
        this.Session.LoginAsync(Host, Port, "kestrel", "secret123", Arg.Any<CancellationToken>()).Returns(answer);

    private void RegisterAnswers(Task<AuthenticationOutcome> answer) =>
        this.Session.RegisterAsync(Host, Port, "kestrel", "secret123", Arg.Any<CancellationToken>()).Returns(answer);

    private static Task<AuthenticationOutcome> Lost() => Task.FromException<AuthenticationOutcome>(new InvalidOperationException("link lost"));

    private static Task<AuthenticationOutcome> Cancelled() => Task.FromCanceled<AuthenticationOutcome>(new CancellationToken(canceled: true));

    private static Task<AuthenticationOutcome> Signed() => Answer(AuthenticationStatus.SignedIn);

    private ServerJoinScene EnterAndSettle()
    {
        ServerJoinScene scene = this.Enter();
        this.Settle(scene);
        return scene;
    }

    private void Submit(ServerJoinScene scene, string password = "secret123")
    {
        this.Settle(scene);
        Type(scene, password);
        this.Click(scene, scene.PrimaryButtonBounds);
        this.Settle(scene);
    }

    private string Password(ProfileAvailability card, Task<AuthenticationOutcome> answer, bool remember = true)
    {
        this.Probe("kestrel", card);
        if (card == ProfileAvailability.Available)
        {
            this.RegisterAnswers(answer);
        }
        else
        {
            this.LoginAnswers(answer);
        }

        ServerJoinScene scene = this.EnterAndSettle();
        if (!remember)
        {
            this.TabTo(scene, ServerJoinFocus.RememberMe);
            this.Press(scene, Key.Space);
        }

        this.Submit(scene);
        return this.Outcome(scene);
    }

    private string Remembered(bool token, Task<AuthenticationOutcome> answer)
    {
        Bytes32 kestrel = this.Remember("kestrel");
        _ = token;
        this.HeroExists();
        this.TokenAnswers(kestrel, answer);
        this.Probe("kestrel", ProfileAvailability.Registered);
        return this.Outcome(this.EnterAndSettle());
    }

    private string ContinueAs(Task<AuthenticationOutcome> answer)
    {
        Bytes32 magpie = this.Remember("magpie");
        this.HeroExists();
        this.TokenAnswers(magpie, answer);
        this.Probe("kestrel", ProfileAvailability.Available);
        this.Probe("magpie", ProfileAvailability.Registered);
        ServerJoinScene scene = this.EnterAndSettle();
        this.TabTo(scene, ServerJoinFocus.Continue);
        this.Press(scene, Key.Enter);
        this.Settle(scene);
        return this.Outcome(scene);
    }

    private string Forget(bool unwritable, bool clicked)
    {
        _ = this.Remember("magpie");
        this.Probe("kestrel", ProfileAvailability.Registered);
        ServerJoinScene scene = this.EnterAndSettle();
        this.Accounts.FailsToWrite = unwritable;
        this.TabTo(scene, ServerJoinFocus.Forget);
        this.Press(scene, clicked ? Key.Enter : Key.Space);
        this.Settle(scene);
        return $"{this.Outcome(scene)} {scene.Focus}";
    }

    private string Probed(ProfileAvailability availability, bool reachable = true)
    {
        this.Probe("kestrel", availability, "server says", reachable);
        return this.Outcome(this.EnterAndSettle());
    }

    private string ProbeFails(Task<ProfileStatusOutcome> answer)
    {
        this.Session.CheckProfileStatusAsync(Host, Port, "kestrel", Arg.Any<CancellationToken>()).Returns(answer);
        return this.Outcome(this.EnterAndSettle());
    }

    private string WorldFails(Action arrange)
    {
        this.Probe("kestrel", ProfileAvailability.Registered);
        this.LoginAnswers(Signed());
        this.Grant();
        arrange();
        ServerJoinScene scene = this.EnterAndSettle();
        this.Submit(scene);
        return this.Outcome(scene);
    }

    private void Leave(ServerJoinScene scene, bool escape)
    {
        if (escape)
        {
            this.Press(scene, Key.Escape);
        }
        else
        {
            this.Click(scene, scene.BackButtonBounds);
        }
    }

    // Back in one step of the card with nothing in flight.
    private string Back(string step, bool escape)
    {
        ServerJoinScene scene;
        switch (step)
        {
            case "register":
                this.Probe("kestrel", ProfileAvailability.Available);
                scene = this.EnterAndSettle();
                break;
            case "login":
                this.Probe("kestrel", ProfileAvailability.Registered);
                scene = this.EnterAndSettle();
                break;
            case "error":
                this.Probe("kestrel", ProfileAvailability.Locked, "down", reachable: false);
                scene = this.EnterAndSettle();
                break;
            case "name":
                this.SaveName(Carbon.Desktop.Abstractions.Configuration.Profiles.HeroProfile.DefaultName);
                scene = this.EnterAndSettle();
                break;
            case "name-from-login":
                this.Probe("kestrel", ProfileAvailability.Registered);
                scene = this.EnterAndSettle();
                this.TabTo(scene, ServerJoinFocus.ChangeName);
                this.Press(scene, Key.Enter);
                this.Settle(scene);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(step), step, null);
        }

        this.Leave(scene, escape);
        this.Settle(scene);
        return this.Outcome(scene);
    }

    // Back while a request is out: what is done with the sign-in once the request has stopped.
    private string BackDuring(string request, bool escape)
    {
        TaskCompletionSource<ProfileStatusOutcome> probe = new();
        TaskCompletionSource<AuthenticationOutcome> auth = new();
        TaskCompletionSource<RememberTokenGrant?> remember = new();
        TaskCompletionSource<(bool, string)> entering = new();
        TaskCompletionSource leaving = new();
        ServerJoinScene scene;
        Action finish;
        switch (request)
        {
            case "probe":
                this.Session.CheckProfileStatusAsync(Host, Port, "kestrel", Arg.Any<CancellationToken>()).Returns(probe.Task);
                scene = this.Enter();
                this.Frame(scene);
                finish = () => probe.SetResult(new ProfileStatusOutcome(true, ProfileAvailability.Available));
                break;
            case "token":
                this.TokenAnswers(this.Remember("kestrel"), auth.Task);
                scene = this.Enter();
                this.Frame(scene);
                finish = () => auth.SetResult(new AuthenticationOutcome(AuthenticationStatus.SignedIn));
                break;
            case "password":
                this.HeroExists();
                this.Probe("kestrel", ProfileAvailability.Registered);
                this.LoginAnswers(auth.Task);
                scene = this.EnterAndSettle();
                this.Submit(scene);
                finish = () => auth.SetResult(new AuthenticationOutcome(AuthenticationStatus.SignedIn));
                break;
            case "remember":
                this.HeroExists();
                this.Probe("kestrel", ProfileAvailability.Registered);
                this.LoginAnswers(Signed());
                this.Session.RequestRememberTokenAsync(Arg.Any<CancellationToken>()).Returns(remember.Task);
                scene = this.EnterAndSettle();
                this.Submit(scene);
                finish = () => remember.SetResult(null);
                break;
            case "enter":
                this.TokenAnswers(this.Remember("kestrel"), Signed());
                this.HeroExists();
                this.Session.EnterWorldAsync(s_hero, Arg.Any<CharacterLook?>(), Arg.Any<CancellationToken>()).Returns(entering.Task);
                scene = this.Enter();
                this.Settle(scene);
                finish = () => entering.SetResult((true, "entered"));
                break;
            case "signout":
                this.Flow.Entrance.EndSignIn(leaving.Task);
                scene = this.Enter();
                this.Frame(scene);
                finish = leaving.SetResult;
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(request), request, null);
        }

        this.Leave(scene, escape);
        finish();
        this.Drain(scene);
        return this.Outcome(scene);
    }

    // What a request brings about runs off the test's thread, so each frame waits for it first.
    private void Drain(ServerJoinScene scene)
    {
        for (int i = 0; i < 6; i++)
        {
            Task.WaitAny([this.Flow.Entrance.Leaving], TimeSpan.FromSeconds(30)).Should().Be(0);
            Task.WaitAny([scene.PendingTask], TimeSpan.FromSeconds(30)).Should().Be(0);
            this.Frame(scene);
        }
    }

    private string SignOutEnds()
    {
        TaskCompletionSource leaving = new();
        this.Probe("kestrel", ProfileAvailability.Registered);
        this.Flow.Entrance.EndSignIn(leaving.Task);
        ServerJoinScene scene = this.Enter();
        this.Frame(scene);
        string before = this.Outcome(scene);
        leaving.SetResult();
        this.Drain(scene);
        return $"{before} then {this.Outcome(scene)}";
    }

    [Theory]
    [InlineData("token accepted",
        "LoginWithToken() ListCharacters() EnterWorld() | kestrel#7 | - | WorldGameplayScene")]
    [InlineData("token rejected",
        "LoginWithToken() CheckProfileStatus(kestrel) | - | - | Login")]
    [InlineData("token refused",
        "LoginWithToken() | kestrel#7 | auth.server_closing | Error")]
    [InlineData("token thrown",
        "LoginWithToken() CheckProfileStatus(kestrel) | kestrel#7 | - | Login")]
    [InlineData("token cancelled",
        "LoginWithToken() | kestrel#7 | login.status.auth_error | Error")]
    [InlineData("continue accepted",
        "CheckProfileStatus(kestrel) LoginWithToken() ListCharacters() EnterWorld() | magpie#7 | - | WorldGameplayScene")]
    [InlineData("continue rejected",
        "CheckProfileStatus(kestrel) LoginWithToken() CheckProfileStatus(magpie) | - | login.status.remembered_expired | Login")]
    [InlineData("continue refused",
        "CheckProfileStatus(kestrel) LoginWithToken() CheckProfileStatus(magpie) | magpie#7 | auth.error_status no entry | Login")]
    [InlineData("continue thrown",
        "CheckProfileStatus(kestrel) LoginWithToken() CheckProfileStatus(magpie) | magpie#7 | login.status.auth_error | Login")]
    [InlineData("continue cancelled",
        "CheckProfileStatus(kestrel) LoginWithToken() | magpie#7 | login.status.auth_error | Register")]
    [InlineData("probe available",
        "CheckProfileStatus(kestrel) | - | - | Register")]
    [InlineData("probe registered",
        "CheckProfileStatus(kestrel) | - | - | Login")]
    [InlineData("probe online",
        "CheckProfileStatus(kestrel) | - | server says | ChangeName")]
    [InlineData("probe name taken",
        "CheckProfileStatus(kestrel) | - | server says | ChangeName")]
    [InlineData("probe invalid name",
        "CheckProfileStatus(kestrel) | - | server says | ChangeName")]
    [InlineData("probe locked",
        "CheckProfileStatus(kestrel) | - | server says | ChangeName")]
    [InlineData("probe protocol",
        "CheckProfileStatus(kestrel) | - | server says | Error")]
    [InlineData("probe unreachable",
        "CheckProfileStatus(kestrel) | - | server says | Error")]
    [InlineData("probe thrown",
        "CheckProfileStatus(kestrel) | - | auth.server_unreachable | Error")]
    [InlineData("probe cancelled",
        "CheckProfileStatus(kestrel) | - | auth.server_unreachable | Error")]
    [InlineData("sign-in refused",
        "CheckProfileStatus(kestrel) Login(kestrel,secret123) | - | auth.invalid_credentials | Login")]
    [InlineData("sign-in thrown",
        "CheckProfileStatus(kestrel) Login(kestrel,secret123) | - | login.status.auth_error | Login")]
    [InlineData("sign-in cancelled",
        "CheckProfileStatus(kestrel) Login(kestrel,secret123) | - | login.status.auth_error | Login")]
    [InlineData("registration refused",
        "CheckProfileStatus(kestrel) Register(kestrel,secret123) | - | auth.password_length | Register")]
    [InlineData("registration account exists",
        "CheckProfileStatus(kestrel) Register(kestrel,secret123) | - | server_join.error.name_taken kestrel | ChangeName")]
    [InlineData("sign-in account exists",
        "CheckProfileStatus(kestrel) Login(kestrel,secret123) | - | auth.username_exists | Login")]
    [InlineData("remember on",
        "CheckProfileStatus(kestrel) Login(kestrel,secret123) RequestRememberToken() ListCharacters() EnterWorld() | kestrel#9 | "
        + "- | WorldGameplayScene")]
    [InlineData("remember off",
        "CheckProfileStatus(kestrel) Login(kestrel,secret123) RevokeRememberToken() ListCharacters() EnterWorld() | - | - | "
        + "WorldGameplayScene")]
    [InlineData("remember no grant",
        "CheckProfileStatus(kestrel) Login(kestrel,secret123) RequestRememberToken() ListCharacters() EnterWorld() | magpie#3 | "
        + "- | WorldGameplayScene")]
    [InlineData("remember thrown",
        "CheckProfileStatus(kestrel) Login(kestrel,secret123) RequestRememberToken() ListCharacters() EnterWorld() | magpie#3 | "
        + "- | WorldGameplayScene")]
    [InlineData("remember unwritable",
        "CheckProfileStatus(kestrel) Login(kestrel,secret123) RequestRememberToken() ListCharacters() EnterWorld() | magpie#3 | "
        + "- | WorldGameplayScene")]
    [InlineData("forget",
        "CheckProfileStatus(kestrel) RevokeRememberToken() | - | login.status.logged_out | Login Password")]
    [InlineData("forget unwritable",
        "CheckProfileStatus(kestrel) RevokeRememberToken() | magpie#7 | login.status.account_not_removed | Login Password")]
    [InlineData("world refused",
        "CheckProfileStatus(kestrel) Login(kestrel,secret123) RequestRememberToken() ListCharacters() EnterWorld() Logout() | - "
        + "| world full | Error")]
    [InlineData("world thrown",
        "CheckProfileStatus(kestrel) Login(kestrel,secret123) RequestRememberToken() ListCharacters() Logout() | - | "
        + "login.status.auth_error | Error")]
    [InlineData("world cancelled",
        "CheckProfileStatus(kestrel) Login(kestrel,secret123) RequestRememberToken() ListCharacters() Logout() | - | "
        + "login.status.auth_error | Error")]
    [InlineData("world name taken",
        "CheckProfileStatus(kestrel) Login(kestrel,secret123) RequestRememberToken() ListCharacters() CreateCharacter(kestrel) "
        + "Logout() | - | server_join.error.name_taken kestrel | ChangeName")]
    [InlineData("back register",
        "CheckProfileStatus(kestrel) | - | - | ServerSelectScene")]
    [InlineData("escape register",
        "CheckProfileStatus(kestrel) | - | - | ServerSelectScene")]
    [InlineData("back login",
        "CheckProfileStatus(kestrel) | - | - | ServerSelectScene")]
    [InlineData("escape login",
        "CheckProfileStatus(kestrel) | - | - | ServerSelectScene")]
    [InlineData("back error",
        "CheckProfileStatus(kestrel) | - | down | ServerSelectScene")]
    [InlineData("escape error",
        "CheckProfileStatus(kestrel) | - | down | ServerSelectScene")]
    [InlineData("back name",
        " | - | server_join.choose_name | ServerSelectScene")]
    [InlineData("escape name",
        " | - | server_join.choose_name | ServerSelectScene")]
    [InlineData("back name from login",
        "CheckProfileStatus(kestrel) | - | - | Login")]
    [InlineData("escape name from login",
        "CheckProfileStatus(kestrel) | - | - | Login")]
    [InlineData("back during probe",
        "CheckProfileStatus(kestrel) | - | - | ServerSelectScene")]
    [InlineData("escape during probe",
        "CheckProfileStatus(kestrel) | - | - | ServerSelectScene")]
    [InlineData("back during token",
        "LoginWithToken() Logout() | kestrel#7 | login.status.continuing kestrel | ServerSelectScene")]
    [InlineData("escape during token",
        "LoginWithToken() Logout() | kestrel#7 | login.status.continuing kestrel | ServerSelectScene")]
    [InlineData("back during password",
        "CheckProfileStatus(kestrel) Login(kestrel,secret123) RequestRememberToken() ListCharacters() EnterWorld() | - | - | "
        + "WorldGameplayScene")]
    [InlineData("escape during password",
        "CheckProfileStatus(kestrel) Login(kestrel,secret123) RequestRememberToken() ListCharacters() EnterWorld() | - | - | "
        + "WorldGameplayScene")]
    [InlineData("back during remember",
        "CheckProfileStatus(kestrel) Login(kestrel,secret123) RequestRememberToken() ListCharacters() EnterWorld() | - | - | "
        + "WorldGameplayScene")]
    [InlineData("escape during remember",
        "CheckProfileStatus(kestrel) Login(kestrel,secret123) RequestRememberToken() ListCharacters() EnterWorld() | - | - | "
        + "WorldGameplayScene")]
    [InlineData("back during enter",
        "LoginWithToken() ListCharacters() EnterWorld() Logout() | kestrel#7 | - | ServerSelectScene")]
    [InlineData("escape during enter",
        "LoginWithToken() ListCharacters() EnterWorld() Logout() | kestrel#7 | - | ServerSelectScene")]
    [InlineData("back during sign-out",
        "Logout() | - | - | ServerSelectScene")]
    [InlineData("escape during sign-out",
        "Logout() | - | - | ServerSelectScene")]
    [InlineData("sign-out running",
        " | - | - | Connecting then Logout() CheckProfileStatus(kestrel) | - | - | Login")]
    public void Join_Path_AsksSaysAndEndsAsBefore(string path, string expected) => this.Run(path).Should().Be(expected);

    private string Run(string path) => path switch
    {
        "token accepted" => this.Remembered(true, Signed()),
        "token rejected" => this.Remembered(true, Answer(AuthenticationStatus.InvalidCredentials)),
        "token refused" => this.Remembered(true, Answer(AuthenticationStatus.ServerClosing)),
        "token thrown" => this.Remembered(true, Lost()),
        "token cancelled" => this.Remembered(true, Cancelled()),
        "continue accepted" => this.ContinueAs(Signed()),
        "continue rejected" => this.ContinueAs(Answer(AuthenticationStatus.InvalidCredentials)),
        "continue refused" => this.ContinueAs(Answer(AuthenticationStatus.Refused, "no entry")),
        "continue thrown" => this.ContinueAs(Lost()),
        "continue cancelled" => this.ContinueAs(Cancelled()),
        "probe available" => this.Probed(ProfileAvailability.Available),
        "probe registered" => this.Probed(ProfileAvailability.Registered),
        "probe online" => this.Probed(ProfileAvailability.Online),
        "probe name taken" => this.Probed(ProfileAvailability.NameTaken),
        "probe invalid name" => this.Probed(ProfileAvailability.InvalidName),
        "probe locked" => this.Probed(ProfileAvailability.Locked),
        "probe protocol" => this.Probed(ProfileAvailability.ProtocolMismatch),
        "probe unreachable" => this.Probed(ProfileAvailability.Locked, reachable: false),
        "probe thrown" => this.ProbeFails(Task.FromException<ProfileStatusOutcome>(new InvalidOperationException("boom"))),
        "probe cancelled" => this.ProbeFails(Task.FromCanceled<ProfileStatusOutcome>(new CancellationToken(canceled: true))),
        "sign-in refused" => this.Password(ProfileAvailability.Registered, Answer(AuthenticationStatus.InvalidCredentials)),
        "sign-in thrown" => this.Password(ProfileAvailability.Registered, Lost()),
        "sign-in cancelled" => this.Password(ProfileAvailability.Registered, Cancelled()),
        "registration refused" => this.Password(ProfileAvailability.Available, Answer(AuthenticationStatus.PasswordLength)),
        "registration account exists" => this.Password(ProfileAvailability.Available, Answer(AuthenticationStatus.AccountExists)),
        "sign-in account exists" => this.Password(ProfileAvailability.Registered, Answer(AuthenticationStatus.AccountExists)),
        "remember on" => this.RememberPath(() => this.Grant(Token(9)), remember: true),
        "remember off" => this.RememberPath(() => this.Grant(Token(9)), remember: false),
        "remember no grant" => this.RememberPath(() => this.Grant(), remember: true),
        "remember thrown" => this.RememberPath(
            () => this.Session.RequestRememberTokenAsync(Arg.Any<CancellationToken>())
                .Returns(Task.FromException<RememberTokenGrant?>(new InvalidOperationException("boom"))),
            remember: true),
        "remember unwritable" => this.RememberPath(() => { this.Grant(Token(9)); this.Accounts.FailsToWrite = true; }, remember: true),
        "forget" => this.Forget(unwritable: false, clicked: true),
        "forget unwritable" => this.Forget(unwritable: true, clicked: false),
        "world refused" => this.WorldFails(() => this.HeroExists(enters: false)),
        "world thrown" => this.WorldFails(() => this.Session.ListCharactersAsync(Arg.Any<CancellationToken>())
            .Returns(Task.FromException<IReadOnlyList<CharacterRosterEntry>>(new InvalidOperationException("boom")))),
        "world cancelled" => this.WorldFails(() => this.Session.ListCharactersAsync(Arg.Any<CancellationToken>())
            .Returns(Task.FromCanceled<IReadOnlyList<CharacterRosterEntry>>(new CancellationToken(canceled: true)))),
        "world name taken" => this.WorldFails(() =>
        {
            this.Session.ListCharactersAsync(Arg.Any<CancellationToken>()).Returns(Task.FromResult<IReadOnlyList<CharacterRosterEntry>>([]));
            this.Session.CreateCharacterAsync("kestrel", Arg.Any<CharacterLook>(), Arg.Any<CancellationToken>())
                .Returns(Task.FromResult(new CharacterCreationOutcome(CharacterCreationStatus.NameTaken)));
        }),
        "back register" => this.Back("register", escape: false),
        "escape register" => this.Back("register", escape: true),
        "back login" => this.Back("login", escape: false),
        "escape login" => this.Back("login", escape: true),
        "back error" => this.Back("error", escape: false),
        "escape error" => this.Back("error", escape: true),
        "back name" => this.Back("name", escape: false),
        "escape name" => this.Back("name", escape: true),
        "back name from login" => this.Back("name-from-login", escape: false),
        "escape name from login" => this.Back("name-from-login", escape: true),
        "back during probe" => this.BackDuring("probe", escape: false),
        "escape during probe" => this.BackDuring("probe", escape: true),
        "back during token" => this.BackDuring("token", escape: false),
        "escape during token" => this.BackDuring("token", escape: true),
        "back during password" => this.BackDuring("password", escape: false),
        "escape during password" => this.BackDuring("password", escape: true),
        "back during remember" => this.BackDuring("remember", escape: false),
        "escape during remember" => this.BackDuring("remember", escape: true),
        "back during enter" => this.BackDuring("enter", escape: false),
        "escape during enter" => this.BackDuring("enter", escape: true),
        "back during sign-out" => this.BackDuring("signout", escape: false),
        "escape during sign-out" => this.BackDuring("signout", escape: true),
        "sign-out running" => this.SignOutEnds(),
        _ => throw new ArgumentOutOfRangeException(nameof(path), path, null),
    };

    private string RememberPath(Action arrange, bool remember)
    {
        _ = this.Remember("magpie", mark: 3);
        arrange();
        this.HeroExists();
        return this.Password(ProfileAvailability.Registered, Signed(), remember);
    }
}
