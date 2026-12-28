// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Identity;
using Carbon.Desktop.Abstractions.Localization;

namespace Carbon.Desktop.Menu;

/// <summary>The words for a sign-in or a character creation that did not go through, in the player's language.</summary>
internal static class SignInWording
{
    public static string Of(in AuthenticationOutcome outcome) => outcome.Status switch
    {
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
        AuthenticationStatus.WorldFull => GameText.Get("auth.world_full"),
        AuthenticationStatus.Unreachable => GameText.Get("auth.server_unreachable"),
        AuthenticationStatus.TooFast => RefusalWording.RefusedRequest(tooFast: true, outcome.Reason),
        AuthenticationStatus.ServerBusy => RefusalWording.ServerBusy(outcome.RetryAfter),
        AuthenticationStatus.Refused or AuthenticationStatus.SignedIn or AuthenticationStatus.Registered or _ => RefusalWording.RefusedRequest(tooFast: false, outcome.Reason),
    };

    public static string Of(in CharacterCreationOutcome outcome) => outcome.Status switch
    {
        CharacterCreationStatus.NameLength => GameText.Get("auth.name_length"),
        CharacterCreationStatus.InvalidName => GameText.Get("auth.invalid_name"),
        CharacterCreationStatus.NameTaken => GameText.Get("auth.name_taken"),
        CharacterCreationStatus.TooFast => GameText.Get("net.rate_limited"),
        CharacterCreationStatus.NoAnswer => GameText.Get("auth.no_answer"),
        CharacterCreationStatus.Refused or CharacterCreationStatus.Created or _ => GameText.Format("auth.create_failed", new TextArg("status", outcome.Reason)),
    };
}
