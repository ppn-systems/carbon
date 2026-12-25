// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.Identity;
using Carbon.Desktop.Abstractions.Localization;

namespace Carbon.Desktop.Menu;

/// <summary>The words for a sign-in or a character creation that did not go through, in the player's language.</summary>
internal static class SignInWording
{
    public static string Of(in AuthenticationOutcome outcome) => outcome.Status switch
    {
        AuthenticationStatus.SignedIn => GameText.Get("auth.signed_in"),
        AuthenticationStatus.Registered => GameText.Get("auth.registered"),
        AuthenticationStatus.InvalidEndpoint => GameText.Get("auth.invalid_endpoint"),
        AuthenticationStatus.CredentialsRequired => GameText.Get("auth.credentials_required"),
        AuthenticationStatus.UsernameLength => GameText.Get("auth.username_length"),
        AuthenticationStatus.PasswordLength => GameText.Get("auth.password_length"),
        AuthenticationStatus.InvalidCredentials => GameText.Get("auth.invalid_credentials"),
        AuthenticationStatus.AccountExists => GameText.Get("auth.username_exists"),
        AuthenticationStatus.Locked => GameText.Get("auth.locked"),
        AuthenticationStatus.InvalidFormat => GameText.Get("auth.invalid_format"),
        AuthenticationStatus.VersionMismatch => GameText.Get("auth.version_mismatch"),
        AuthenticationStatus.ServerClosing => GameText.Get("auth.server_closing"),
        AuthenticationStatus.Unreachable => GameText.Get("auth.server_unreachable"),
        AuthenticationStatus.TooFast => GameText.Get("net.rate_limited"),
        AuthenticationStatus.ServerBusy when outcome.RetryAfter > TimeSpan.Zero =>
            GameText.Format("net.server_busy_wait", new TextArg("seconds", (int)Math.Ceiling(outcome.RetryAfter.TotalSeconds))),
        AuthenticationStatus.ServerBusy => GameText.Get("net.server_busy"),
        AuthenticationStatus.Refused or _ => GameText.Format("auth.error_status", new TextArg("status", outcome.Reason)),
    };

    public static string Of(in CharacterCreationOutcome outcome, string characterName) => outcome.Status switch
    {
        CharacterCreationStatus.Created => GameText.Format("auth.character_created", new TextArg("name", characterName)),
        CharacterCreationStatus.NameLength => GameText.Get("auth.name_length"),
        CharacterCreationStatus.InvalidName => GameText.Get("auth.invalid_name"),
        CharacterCreationStatus.NameTaken => GameText.Get("auth.name_taken"),
        CharacterCreationStatus.TooFast => GameText.Get("net.rate_limited"),
        CharacterCreationStatus.NoAnswer => GameText.Get("auth.no_answer"),
        CharacterCreationStatus.Refused or _ => GameText.Format("auth.create_failed", new TextArg("status", outcome.Reason)),
    };
}
