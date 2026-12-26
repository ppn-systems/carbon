// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Abstractions.Configuration.Launch;

/// <summary>The server to reach and the sign-in (ADR-014, ADR-037).</summary>
public sealed record ServerOptions
{
    /// <summary>Gets the remote dedicated server host or IP address.</summary>
    public string ServerHost { get; init; } = "127.0.0.1";

    /// <summary>Gets the remote dedicated server TCP port.</summary>
    public ushort ServerTcpPort { get; init; } = 57207;

    /// <summary>Gets the optional pinned X25519 server public key hex string.</summary>
    public string? ServerPublicKeyHex { get; init; }

    /// <summary>Gets a value indicating whether to skip interactive menus and sign in automatically using configured credentials.</summary>
    public bool AutoLogin { get; init; }

    /// <summary>Gets the account username used in online multiplayer mode.</summary>
    public string Username { get; init; } = "adventurer";

    /// <summary>Gets the account password used in online multiplayer mode.</summary>
    public string Password { get; init; } = "carbon123";

    /// <summary>Gets the preferred character display name when creating a starter character.</summary>
    public string CharacterName { get; init; } = "hero";

    /// <summary>
    /// Gets the body type code (<c>races.json</c>, e.g. <c>female</c>) an auto-login starter character is created with
    /// (<c>CARBON_CHARACTER_BODY</c>, screenshot capture); <see langword="null"/> keeps the race's first body (ADR-042).
    /// </summary>
    public string? CharacterBodyCode { get; init; }

    /// <summary>Gets <c>user@host:port</c>. Never the password: what is printed may reach a log.</summary>
    public override string ToString() => $"{this.Username}@{this.ServerHost}:{this.ServerTcpPort}";
}
