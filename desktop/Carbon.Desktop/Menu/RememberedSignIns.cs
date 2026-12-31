// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Threading.Tasks;
using Carbon.Contracts.Identity.Passwords;
using Carbon.Desktop.Abstractions.Configuration.Servers;
using Carbon.Desktop.Abstractions.Identity;
using Carbon.Desktop.Abstractions.Localization;

namespace Carbon.Desktop.Menu;

/// <summary>The sign-ins remembered per server: keeping, replacing, forgetting and signing out.</summary>
internal sealed class RememberedSignIns
{
    private readonly IAuthenticationGateway _authentication;
    private readonly IRememberedAccountStore _accounts;
    private readonly PlayTarget _target;
    private readonly MenuNotice _notice;

    public RememberedSignIns(IAuthenticationGateway authentication, IRememberedAccountStore accounts, PlayTarget target, MenuNotice notice)
    {
        _authentication = authentication ?? throw new ArgumentNullException(nameof(authentication));
        _accounts = accounts ?? throw new ArgumentNullException(nameof(accounts));
        _target = target ?? throw new ArgumentNullException(nameof(target));
        _notice = notice ?? throw new ArgumentNullException(nameof(notice));
    }

    /// <summary>
    /// After a password sign-in with "Remember me": asks the server for a token and keeps it keyed per server.
    /// The password is not a parameter: it can never reach the store.
    /// </summary>
    /// <returns>Whether the account is now remembered.</returns>
    public async Task<bool> RememberAsync(string username, GameServer server)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(username);
        ArgumentNullException.ThrowIfNull(server);
        RememberTokenGrant? grant = await _authentication.RequestRememberTokenAsync().ConfigureAwait(false);
        if (grant is null)
        {
            return false;
        }

        return await this.SaveRememberedAsync(new RememberedAccount(username, server.Host, server.Port, grant.Token, grant.ExpiresAtUtc))
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Changes the password, or with an empty new one only signs out other devices, and replaces this server's remembered
    /// sign-in, whose token the server revoked (ADR-127).
    /// </summary>
    /// <returns>The server's answer, or <see langword="null"/> when none came.</returns>
    public async Task<PasswordChangeCode?> ChangePasswordAsync(string currentPassword, string newPassword)
    {
        GameServer server = _target.SelectedServer;
        RememberedAccount? remembered = _accounts.LoadForServer(server.Host, server.Port);
        PasswordChangeOutcome outcome = await _authentication.ChangePasswordAsync(currentPassword, newPassword, remembered?.Username).ConfigureAwait(false);
        if (remembered is not null && outcome.Grant is { } grant)
        {
            _ = await this.SaveRememberedAsync(remembered with { Token = grant.Token, ExpiresAtUtc = grant.ExpiresAtUtc }).ConfigureAwait(false);
        }

        return outcome.Code;
    }

    // A store that cannot be written costs the remembered sign-in, not the signed-in session.
    private async Task<bool> SaveRememberedAsync(RememberedAccount account)
    {
        try
        {
            _accounts.Save(account);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            await Console.Error.WriteLineAsync($"[Account] Could not remember the sign-in: {ex.Message}").ConfigureAwait(false);
            _notice.Tell(GameText.Get("login.status.account_not_saved"));
            return false;
        }
    }

    /// <summary>Forgets a remembered account for its server: deletes the local copy now, then revokes its token on the server.</summary>
    public Task ForgetAsync(RememberedAccount? account)
    {
        _ = this.TryClearRemembered(account);
        return account is null
            ? Task.CompletedTask
            : _authentication.RevokeRememberTokenAsync(account.ServerHost, account.ServerPort, account.Token);
    }

    /// <summary>
    /// Forgets whatever is remembered for <paramref name="server"/>. The file is cleared even when nothing can be read
    /// from it, so a sign-in that stays on the disk is always said.
    /// </summary>
    public Task ForgetSignInAsync(GameServer server)
    {
        ArgumentNullException.ThrowIfNull(server);
        if (_accounts.LoadForServer(server.Host, server.Port) is { } remembered)
        {
            return this.ForgetAsync(remembered);
        }

        _ = this.TryClear(() => _accounts.Clear(server.Host, server.Port));
        return Task.CompletedTask;
    }

    /// <summary>Deletes the local copy of a remembered sign-in, or of all of them; says so when the file cannot be written.</summary>
    /// <returns>Whether it is gone.</returns>
    public bool TryClearRemembered(RememberedAccount? account) => this.TryClear(account is null
        ? _accounts.Clear
        : () => _accounts.Clear(account.ServerHost, account.ServerPort));

    private bool TryClear(Action clear)
    {
        try
        {
            clear();
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Console.Error.WriteLine($"[Account] Could not forget the sign-in: {ex.Message}");
            _notice.Tell(GameText.Get("login.status.account_not_removed"));
            return false;
        }
    }

    /// <summary>Logs out of the session and forgets the remembered account for the active server.</summary>
    /// <param name="returnToTitle">The way back from a local world, which has no account to forget.</param>
    public async Task SignOutAsync(Func<Task> returnToTitle)
    {
        ArgumentNullException.ThrowIfNull(returnToTitle);
        if (_target.IsOwnWorld)
        {
            await returnToTitle().ConfigureAwait(false);
            return;
        }

        GameServer server = _target.SelectedServer;
        await _authentication.LogoutAsync().ConfigureAwait(false);
        await this.ForgetSignInAsync(server).ConfigureAwait(false);
    }
}
