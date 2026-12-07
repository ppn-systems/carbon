// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Abstractions.Identity;

/// <summary>Keeps the "Remember me" account on this device (ADR-037, ADR-064 per-server extension).</summary>
public interface IRememberedAccountStore
{
    /// <summary>Returns the most recently remembered account, or <see langword="null"/> when none is kept or unreadable.</summary>
    /// <returns>The account, or <see langword="null"/>.</returns>
    RememberedAccount? Load();

    /// <summary>Returns the remembered account for a specific server endpoint, or <see langword="null"/> if none exists.</summary>
    RememberedAccount? LoadForServer(string serverHost, ushort serverPort) =>
        this.Load() is { } account &&
        account.ServerPort == serverPort &&
        string.Equals(account.ServerHost, serverHost, System.StringComparison.OrdinalIgnoreCase)
            ? account
            : null;

    /// <summary>Remembers <paramref name="account"/> for its server endpoint, keeping tokens for other servers intact.</summary>
    /// <param name="account">The account to keep.</param>
    void Save(RememberedAccount account);

    /// <summary>Forgets all remembered accounts and deletes the store file.</summary>
    void Clear();

    /// <summary>Forgets only the remembered account for <paramref name="serverHost"/>:<paramref name="serverPort"/>.</summary>
    void Clear(string serverHost, ushort serverPort)
    {
        if (this.LoadForServer(serverHost, serverPort) is not null)
        {
            this.Clear();
        }
    }
}
