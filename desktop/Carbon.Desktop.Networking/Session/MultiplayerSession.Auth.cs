// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Nalix.Abstractions.Primitives;
using Carbon.Contracts.Common;
using Carbon.Contracts.Identity.Characters;
using Carbon.Desktop.Abstractions.Identity;
using Carbon.Desktop.Networking.Identity;

namespace Carbon.Desktop.Networking.Session;

public sealed partial class MultiplayerSession
{
    /// <inheritdoc/>
    public Task<ProfileStatusOutcome> CheckProfileStatusAsync(string host, ushort tcpPort, string profileName, CancellationToken ct = default) =>
        _parts.Core.NameCheck.RunAsync(host, tcpPort, profileName, ct);

    /// <inheritdoc/>
    public Task<AuthenticationOutcome> LoginAsync(string host, ushort tcpPort, string username, string password, CancellationToken ct = default) =>
        _parts.Core.SignIn.RunAsync(host, tcpPort, new PasswordSignIn(username, password), ct);

    /// <inheritdoc/>
    public Task<AuthenticationOutcome> RegisterAsync(string host, ushort tcpPort, string username, string password, CancellationToken ct = default) =>
        _parts.Core.SignIn.RunAsync(host, tcpPort, new NewAccountSignIn(username, password), ct);

    /// <inheritdoc/>
    public Task<AuthenticationOutcome> LoginWithTokenAsync(string host, ushort tcpPort, Bytes32 token, CancellationToken ct = default) =>
        _parts.Core.SignIn.RunAsync(host, tcpPort, new TokenSignIn(token), ct);

    /// <inheritdoc/>
    public Task<RememberTokenGrant?> RequestRememberTokenAsync(CancellationToken ct = default) =>
        _parts.Core.Tokens.RequestRememberTokenAsync(ct);

    /// <inheritdoc/>
    public Task<PasswordChangeOutcome> ChangePasswordAsync(
        string currentPassword,
        string newPassword,
        string? rememberedUsername,
        CancellationToken ct = default) =>
        _parts.Core.Tokens.ChangePasswordAsync(currentPassword, newPassword, rememberedUsername, ct);

    /// <inheritdoc/>
    public Task RevokeRememberTokenAsync(string host, ushort tcpPort, Bytes32 token, CancellationToken ct = default) =>
        _parts.Core.Tokens.RevokeRememberTokenAsync(host, tcpPort, token, ct);

    /// <inheritdoc/>
    public Task<IReadOnlyList<CharacterRosterEntry>> ListCharactersAsync(CancellationToken ct = default) =>
        _parts.Core.Roster.ListCharactersAsync(ct);

    /// <inheritdoc/>
    public Task<CharacterCreationOutcome> CreateCharacterAsync(string characterName, CharacterLook look, CancellationToken ct = default) =>
        _parts.Core.Roster.CreateCharacterAsync(characterName, look, ct);

    /// <inheritdoc/>
    public Task<(bool Succeeded, string Message)> EnterWorldAsync(Guid characterId, CharacterLook? look = null, CancellationToken ct = default) =>
        _parts.Scene.Entry.EnterWorldAsync(characterId, look, ct);

    /// <inheritdoc/>
    public Task<OpStatus> LeaveHeroAsync(CancellationToken ct = default) => _parts.Core.Leaving.RunAsync(ct);

    /// <inheritdoc/>
    public async Task LogoutAsync(CancellationToken ct = default)
    {
        _parts.Core.Avatar.CharacterId = Guid.Empty;
        await _connection.SignOutAsync(
            () =>
            {
                _parts.Core.ClearWorldState();
                _parts.Core.Avatar.CharacterName = string.Empty;
            },
            ct).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public Task InitializeAsync(CancellationToken ct = default) => _automaticSignIn.RunAsync(ct);
}
