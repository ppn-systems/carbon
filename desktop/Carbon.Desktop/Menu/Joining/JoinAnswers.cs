// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Identity;
using Carbon.Desktop.Abstractions.Identity;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Ui.Menu.Forms;

namespace Carbon.Desktop.Menu.Joining;

/// <summary>What each answer of the server or the disk leads to while joining (ADR-075).</summary>
internal sealed class JoinAnswers
{
    private readonly JoinState _state;

    public JoinAnswers(JoinState state) => _state = state ?? throw new ArgumentNullException(nameof(state));

    private JoinDisplay Display => _state.Display;

    public JoinRequest ProfileAnswered(in ProfileStatusOutcome outcome)
    {
        _state.InFlight = JoinInFlight.Nothing;
        string? notice = _state.Refusal ?? _state.FileWarning;
        _state.Refusal = null;
        if (!outcome.Reachable || outcome.Availability == ProfileAvailability.ProtocolMismatch)
        {
            this.Display.ShowError(outcome.Message);
        }
        else if (outcome.Availability is ProfileAvailability.Available or ProfileAvailability.Registered)
        {
            this.Display.ShowSignIn(outcome.Availability == ProfileAvailability.Available, notice);
        }
        else
        {
            this.Display.ShowChangeName(_state.Name, canReturn: false, outcome.Message, isError: true);
        }

        return JoinRequest.None;
    }

    public JoinRequest ProfileFailed()
    {
        _state.InFlight = JoinInFlight.Nothing;
        _state.Refusal = null;
        this.Display.ShowError(GameText.Get("auth.server_unreachable"));
        return JoinRequest.None;
    }

    public JoinRequest SignInAnswered(in AuthenticationOutcome result) => result.Succeeded ? this.SignedIn() : this.Refused(in result);

    public JoinRequest SignInFailed()
    {
        JoinInFlight was = _state.InFlight;
        _ = this.SignInCancelled();
        return was switch
        {
            JoinInFlight.SavedToken => _state.Probe(),
            JoinInFlight.ContinueAs => this.ProbeAfterRefusal(GameText.Get("login.status.auth_error")),
            JoinInFlight.Nothing or JoinInFlight.SignOut or JoinInFlight.Probe or JoinInFlight.Password
                or JoinInFlight.Registration or JoinInFlight.Remember or JoinInFlight.WorldEntry or _ => JoinRequest.None,
        };
    }

    public JoinRequest SignInCancelled()
    {
        _state.InFlight = JoinInFlight.Nothing;
        this.Display.ShowFailure(GameText.Get("login.status.auth_error"));
        return JoinRequest.None;
    }

    /// <summary>A rejected token is not tried again on this visit, whether or not the file could be written.</summary>
    public JoinRequest RememberedCleared(string? fileWarning)
    {
        _state.FileWarning = fileWarning;
        _state.Remembered = null;
        return _state.InFlight == JoinInFlight.SavedToken
            ? _state.Probe()
            : this.ProbeAfterRefusal(GameText.Get("login.status.remembered_expired"));
    }

    /// <summary>The account was to be forgotten; <paramref name="notRemoved"/> says why it could not be.</summary>
    public JoinRequest Forgot(string? notRemoved)
    {
        if (notRemoved is not null)
        {
            // Still in the file, so still offered.
            this.Display.Say(notRemoved, isError: true);
            return JoinRequest.None;
        }

        _state.Remembered = null;
        this.Display.Say(GameText.Get("login.status.logged_out"), isError: false);
        return JoinRequest.None;
    }

    public JoinRequest SignInForgotten() => this.EnterWorld();

    public JoinRequest RememberEnded() => this.EnterWorld();

    public JoinRequest WorldAnswered(in WorldEntryOutcome outcome)
    {
        _state.InFlight = JoinInFlight.Nothing;
        if (outcome.Succeeded)
        {
            return new JoinRequest.World();
        }

        if (outcome.NameTaken)
        {
            this.ShowNameTaken();
        }
        else
        {
            this.Display.ShowError(outcome.Message);
        }

        return new JoinRequest.SignOut();
    }

    public JoinRequest WorldFailed()
    {
        _ = this.SignInCancelled();
        return new JoinRequest.SignOut();
    }

    private JoinRequest SignedIn()
    {
        _state.SignedIn = true;
        this.Display.ClearSecrets();

        // A password sign-in without "Remember me" ends the stored one, now that the password has proven right.
        if (_state.InFlight == JoinInFlight.Password && !_state.RememberChosen)
        {
            _state.Remembered = null;
            return new JoinRequest.ForgetSignIn(_state.Server);
        }

        if (_state.ByToken || !_state.RememberChosen)
        {
            return this.EnterWorld();
        }

        _state.InFlight = JoinInFlight.Remember;
        return new JoinRequest.Remember(_state.Server, _state.Name);
    }

    private JoinRequest Refused(in AuthenticationOutcome result)
    {
        if (_state.ByToken && _state.Remembered is { } rejected && result.CredentialsRejected)
        {
            return new JoinRequest.ClearRemembered(rejected);
        }

        if (_state.InFlight == JoinInFlight.ContinueAs)
        {
            return this.ProbeAfterRefusal(SignInWording.Of(in result));
        }

        _state.InFlight = JoinInFlight.Nothing;
        if (this.Display.Step == ServerJoinMode.Register && result.Status == AuthenticationStatus.AccountExists)
        {
            this.ShowNameTaken();
        }
        else
        {
            this.Display.ShowFailure(SignInWording.Of(in result));
        }

        return JoinRequest.None;
    }

    // "Continue as" changed the name, so the card for it (sign in or register) is asked of the server again.
    private JoinRequest ProbeAfterRefusal(string refusal)
    {
        _state.Refusal = refusal;
        return _state.Probe();
    }

    private void ShowNameTaken() => this.Display.ShowChangeName(
        _state.Name, canReturn: false, GameText.Format("server_join.error.name_taken", new TextArg("name", _state.Name)), isError: true);

    private JoinRequest EnterWorld()
    {
        this.Display.ShowWaiting(ServerJoinMode.EnteringWorld);
        _state.InFlight = JoinInFlight.WorldEntry;
        this.Display.Say(string.Empty, isError: false);
        return new JoinRequest.EnterWorld(_state.Name);
    }
}
