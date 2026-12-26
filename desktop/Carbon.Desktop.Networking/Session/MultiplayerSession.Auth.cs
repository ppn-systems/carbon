// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Nalix.Abstractions.Primitives;
using Carbon.Contracts.Identity;
using Carbon.Desktop.Abstractions.Identity;
using Carbon.Desktop.Networking.Identity;

namespace Carbon.Desktop.Networking.Session;

public sealed partial class MultiplayerSession
{
    /// <inheritdoc/>
    public Task<ProfileStatusOutcome> CheckProfileStatusAsync(string host, ushort tcpPort, string profileName, CancellationToken ct = default) =>
        _nameCheck.RunAsync(host, tcpPort, profileName, ct);

    /// <inheritdoc/>
    public Task<AuthenticationOutcome> LoginAsync(string host, ushort tcpPort, string username, string password, CancellationToken ct = default) =>
        _signInAttempt.RunAsync(host, tcpPort, new PasswordSignIn(username, password), ct);

    /// <inheritdoc/>
    public Task<AuthenticationOutcome> RegisterAsync(string host, ushort tcpPort, string username, string password, CancellationToken ct = default) =>
        _signInAttempt.RunAsync(host, tcpPort, new NewAccountSignIn(username, password), ct);

    /// <inheritdoc/>
    public Task<AuthenticationOutcome> LoginWithTokenAsync(string host, ushort tcpPort, Bytes32 token, CancellationToken ct = default) =>
        _signInAttempt.RunAsync(host, tcpPort, new TokenSignIn(token), ct);

    /// <inheritdoc/>
    public Task<RememberTokenGrant?> RequestRememberTokenAsync(CancellationToken ct = default) =>
        _tokens.RequestRememberTokenAsync(ct);

    /// <inheritdoc/>
    public Task<PasswordChangeOutcome> ChangePasswordAsync(
        string currentPassword,
        string newPassword,
        string? rememberedUsername,
        CancellationToken ct = default) =>
        _tokens.ChangePasswordAsync(currentPassword, newPassword, rememberedUsername, ct);

    /// <inheritdoc/>
    public Task RevokeRememberTokenAsync(string host, ushort tcpPort, Bytes32 token, CancellationToken ct = default) =>
        _tokens.RevokeRememberTokenAsync(host, tcpPort, token, ct);

    /// <inheritdoc/>
    public Task<IReadOnlyList<CharacterRosterEntry>> ListCharactersAsync(CancellationToken ct = default) =>
        _roster.ListCharactersAsync(ct);

    /// <inheritdoc/>
    public Task<CharacterCreationOutcome> CreateCharacterAsync(string characterName, CharacterLook look, CancellationToken ct = default) =>
        _roster.CreateCharacterAsync(characterName, look, ct);

    /// <inheritdoc/>
    public Task<(bool Succeeded, string Message)> EnterWorldAsync(Guid characterId, CharacterLook? look = null, CancellationToken ct = default) =>
        _entry.EnterWorldAsync(characterId, look, ct);

    /// <inheritdoc/>
    public async Task LogoutAsync(CancellationToken ct = default)
    {
        _avatar.CharacterId = Guid.Empty;
        await _connection.SignOutAsync(
            () =>
            {
                this.ClearWorldState();
                _avatar.CharacterName = string.Empty;
            },
            ct).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async Task InitializeAsync(CancellationToken ct = default)
    {
        AuthenticationOutcome loginOutcome = await this.LoginAsync(
            _options.ServerHost,
            _options.ServerTcpPort,
            _options.Username,
            _options.Password,
            ct).ConfigureAwait(false);

        if (!loginOutcome.Succeeded)
        {
            AuthenticationOutcome regOutcome = await this.RegisterAsync(
                _options.ServerHost,
                _options.ServerTcpPort,
                _options.Username,
                _options.Password,
                ct).ConfigureAwait(false);

            if (!regOutcome.Succeeded)
            {
                throw new InvalidOperationException($"Auto authentication failed: {loginOutcome.Status} {loginOutcome.Reason} / {regOutcome.Status} {regOutcome.Reason}");
            }
        }

        IReadOnlyList<CharacterRosterEntry> roster = await this.ListCharactersAsync(ct).ConfigureAwait(false);
        Guid selectedCharacterId;
        if (roster.Count > 0)
        {
            selectedCharacterId = roster[0].CharacterId;
        }
        else
        {
            // The starter look is the creator's default from the server's races.json (ADR-042).
            _ = _gameData.Races.Apply(await this.WaitForGameConfigAsync(ct).ConfigureAwait(false));
            CharacterLook starterLook = CharacterRoster.StarterLook(_gameData.Races.Current, _options.CharacterBodyCode);
            CharacterCreationOutcome created = await this.CreateCharacterAsync(_options.CharacterName, starterLook, ct: ct).ConfigureAwait(false);
            if (!created.Succeeded)
            {
                throw new InvalidOperationException($"Failed to create starter character: {created.Status} {created.Reason}");
            }

            IReadOnlyList<CharacterRosterEntry> updated = await this.ListCharactersAsync(ct).ConfigureAwait(false);
            if (updated.Count == 0)
            {
                throw new InvalidOperationException("Character list remained empty after creation.");
            }

            selectedCharacterId = updated[0].CharacterId;
        }

        (bool entered, string enterMsg) = await this.EnterWorldAsync(selectedCharacterId, ct: ct).ConfigureAwait(false);
        if (!entered)
        {
            throw new InvalidOperationException(enterMsg);
        }
    }
}
