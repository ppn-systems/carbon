// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Contracts.Identity.Characters;
using Carbon.Desktop.Abstractions.Configuration.Launch;
using Carbon.Desktop.Abstractions.Identity;
using Carbon.Desktop.Networking.Configuration;
using Carbon.Desktop.Networking.Identity;
using Carbon.Desktop.Networking.World.Lifecycle;

namespace Carbon.Desktop.Networking.Session;

/// <summary>
/// The sign-in nobody types: signs the configured account in, or registers it, makes its starter hero when it has
/// none, and enters the world with the first one.
/// </summary>
/// <param name="server">The account, the server and the hero to make.</param>
/// <param name="attempt">Signs in and registers.</param>
/// <param name="roster">The account's heroes.</param>
/// <param name="gameData">The synced config, for the starter look.</param>
/// <param name="entry">The way into the world.</param>
internal sealed class AutomaticSignIn(
    ServerOptions server, SignInAttempt attempt, CharacterRoster roster, GameConfigSession gameData, WorldEntry entry)
{
    private readonly ServerOptions _server = server ?? throw new ArgumentNullException(nameof(server));
    private readonly SignInAttempt _attempt = attempt ?? throw new ArgumentNullException(nameof(attempt));
    private readonly CharacterRoster _roster = roster ?? throw new ArgumentNullException(nameof(roster));
    private readonly GameConfigSession _gameData = gameData ?? throw new ArgumentNullException(nameof(gameData));
    private readonly WorldEntry _entry = entry ?? throw new ArgumentNullException(nameof(entry));

    /// <summary>Runs it through; throws when a step is refused.</summary>
    public async Task RunAsync(CancellationToken ct)
    {
        AuthenticationOutcome loginOutcome = await this.SignInAsync(new PasswordSignIn(_server.Username, _server.Password), ct).ConfigureAwait(false);
        if (!loginOutcome.Succeeded)
        {
            AuthenticationOutcome regOutcome = await this.SignInAsync(new NewAccountSignIn(_server.Username, _server.Password), ct).ConfigureAwait(false);
            if (!regOutcome.Succeeded)
            {
                throw new InvalidOperationException($"Auto authentication failed: {loginOutcome.Status} {loginOutcome.Reason} / {regOutcome.Status} {regOutcome.Reason}");
            }
        }

        IReadOnlyList<CharacterRosterEntry> roster = await _roster.ListCharactersAsync(ct).ConfigureAwait(false);
        Guid selected = roster.Count > 0 ? roster[0].CharacterId : await this.MakeStarterAsync(ct).ConfigureAwait(false);

        (bool entered, string enterMsg) = await _entry.EnterWorldAsync(selected, ct: ct).ConfigureAwait(false);
        if (!entered)
        {
            throw new InvalidOperationException(enterMsg);
        }
    }

    private Task<AuthenticationOutcome> SignInAsync(SignInWay way, CancellationToken ct) =>
        _attempt.RunAsync(_server.ServerHost, _server.ServerTcpPort, way, ct);

    private async Task<Guid> MakeStarterAsync(CancellationToken ct)
    {
        // The starter look is the creator's default from the server's races.json (ADR-042).
        _ = _gameData.Races.Apply(await _gameData.Config.WaitForGameConfigAsync(ct).ConfigureAwait(false));
        CharacterLook starterLook = CharacterRoster.StarterLook(_gameData.Races.Current, _server.CharacterBodyCode);
        CharacterCreationOutcome created = await _roster.CreateCharacterAsync(_server.CharacterName, starterLook, ct).ConfigureAwait(false);
        if (!created.Succeeded)
        {
            throw new InvalidOperationException($"Failed to create starter character: {created.Status} {created.Reason}");
        }

        IReadOnlyList<CharacterRosterEntry> updated = await _roster.ListCharactersAsync(ct).ConfigureAwait(false);
        return updated.Count == 0
            ? throw new InvalidOperationException("Character list remained empty after creation.")
            : updated[0].CharacterId;
    }
}
