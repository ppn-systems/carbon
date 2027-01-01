// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.IO;
using Carbon.App.Abstractions.Configuration.Launch;
using Carbon.Configuration.Ini;

namespace Carbon.App.Abstractions.Configuration.Servers;

/// <summary>
/// The servers the Server screen offers (ADR-037): the shipped <c>resources/client/servers.ini</c>, plus the endpoint the
/// client was started with when it is not listed (a developer server from <c>CARBON_SERVER_HOST</c> / <c>CARBON_TCP_PORT</c>).
/// </summary>
public sealed class ServerDirectory
{
    /// <summary>The id of a server that is not in <c>servers.ini</c>.</summary>
    public const string CustomId = "custom";

    /// <summary>File name of the shipped server list.</summary>
    public const string FileName = "servers.ini";

    private readonly List<GameServer> _servers;
    private readonly IUserServerStore? _userStore;

    private ServerDirectory(List<GameServer> servers, IUserServerStore? userStore = null)
    {
        _servers = servers;
        _userStore = userStore;
    }

    /// <summary>Gets the servers in display order (never empty).</summary>
    public IReadOnlyList<GameServer> Servers => _servers;

    /// <summary>
    /// Builds the directory from INI text: one <c>[server.&lt;id&gt;]</c> section per server with <c>name</c>, <c>host</c>
    /// and <c>port</c>. User-added servers are appended and the start endpoint is added only when no server matches it.
    /// </summary>
    /// <param name="document">Parsed <c>servers.ini</c>, or <see langword="null"/> when the file is missing.</param>
    /// <param name="startHost">Endpoint host the client was started with.</param>
    /// <param name="startPort">Endpoint port the client was started with.</param>
    /// <returns>The directory.</returns>
    /// <exception cref="FormatException">A listed server lacks a name, host or valid port.</exception>
    internal static ServerDirectory FromIni(IniDocument? document, string startHost, ushort startPort) =>
        FromIni(document, startHost, startPort, userServers: null, userStore: null);

    /// <summary>Builds the directory merging shipped <c>servers.ini</c> entries with optional user-added servers (ADR-064).</summary>
    public static ServerDirectory FromIni(
        IniDocument? document,
        string startHost,
        ushort startPort,
        IReadOnlyList<GameServer>? userServers,
        IUserServerStore? userStore = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(startHost);
        List<GameServer> servers = [];
        if (document is not null)
        {
            foreach (string section in document.Sections)
            {
                if (!section.StartsWith("server.", StringComparison.Ordinal))
                {
                    continue;
                }

                string id = section["server.".Length..];
                if (!document.TryGetValue(section + ".name", out string name) || name.Length == 0 ||
                    !document.TryGetValue(section + ".host", out string host) || host.Length == 0 ||
                    !document.TryGetValue(section + ".port", out string portText) ||
                    !ushort.TryParse(portText, NumberStyles.Integer, CultureInfo.InvariantCulture, out ushort port) || port == 0)
                {
                    throw new FormatException($"{FileName}: [{section}] needs name, host and a port 1-65535.");
                }

                servers.Add(new GameServer(id, name, host, port, IsUserAdded: false));
            }
        }

        if (userServers is not null)
        {
            for (int i = 0; i < userServers.Count; i++)
            {
                GameServer userServer = userServers[i] with { IsUserAdded = true };
                if (!servers.Exists(s => s.IsAt(userServer.Host, userServer.Port)))
                {
                    servers.Add(userServer);
                }
            }
        }

        if (!servers.Exists(s => s.IsAt(startHost, startPort)))
        {
            servers.Add(new GameServer(CustomId, string.Empty, startHost, startPort));
        }

        return new ServerDirectory(servers, userStore);
    }

    /// <summary>Loads the shipped list merged with <paramref name="userStore"/> for <paramref name="options"/>.</summary>
    [SuppressMessage("Performance", "CA1859:Use concrete types when possible for improved performance", Justification = "Public DIP interface boundary allowing non-file IUserServerStore implementations.")]
    public static ServerDirectory Load(ServerOptions options, IUserServerStore? userStore) =>
        Load(options, userStore, ResourcePathLocator.Machine());

    /// <summary>Loads the shipped list found in <paramref name="resources"/>, merged with <paramref name="userStore"/>.</summary>
    [SuppressMessage("Performance", "CA1859:Use concrete types when possible for improved performance", Justification = "Public DIP interface boundary allowing non-file IUserServerStore implementations.")]
    public static ServerDirectory Load(ServerOptions options, IUserServerStore? userStore, ResourceRoots resources)
    {
        ArgumentNullException.ThrowIfNull(resources);
        ArgumentNullException.ThrowIfNull(options);
        IReadOnlyList<GameServer> userServers = userStore?.Load() ?? [];
        string? path = resources.TryFindFile("client", FileName);
        try
        {
            IniDocument? doc = path is null ? null : IniDocument.Load(path);
            return FromIni(doc, options.ServerHost, options.ServerTcpPort, userServers, userStore);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or IniFormatException or FormatException)
        {
            Console.Error.WriteLine($"[Servers] Ignoring server list: {ex.Message}");
            return FromIni(null, options.ServerHost, options.ServerTcpPort, userServers, userStore);
        }
    }

    /// <summary>Adds a player-configured server and persists it to the user store (ADR-064).</summary>
    public GameServer AddUserServer(string name, string host, ushort port)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentException.ThrowIfNullOrWhiteSpace(host);
        ArgumentOutOfRangeException.ThrowIfZero(port);

        string id = $"user_{Guid.NewGuid():N}"[..16];
        GameServer added = new(id, name.Trim(), host.Trim(), port, IsUserAdded: true);
        _servers.Add(added);
        this.PersistOrRestore(() => _ = _servers.Remove(added));
        return added;
    }

    /// <summary>Updates an existing user-added server and persists changes.</summary>
    public GameServer UpdateUserServer(GameServer existing, string name, string host, ushort port)
    {
        ArgumentNullException.ThrowIfNull(existing);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentException.ThrowIfNullOrWhiteSpace(host);
        ArgumentOutOfRangeException.ThrowIfZero(port);

        int index = _servers.IndexOf(existing);
        if (index < 0 || !existing.IsUserAdded)
        {
            throw new InvalidOperationException("Only user-added servers can be edited.");
        }

        GameServer updated = existing with { Name = name.Trim(), Host = host.Trim(), Port = port, IsUserAdded = true };
        _servers[index] = updated;
        this.PersistOrRestore(() => _servers[index] = existing);
        return updated;
    }

    /// <summary>Removes a user-added server and persists changes.</summary>
    public bool RemoveUserServer(GameServer server)
    {
        ArgumentNullException.ThrowIfNull(server);
        if (!server.IsUserAdded)
        {
            return false;
        }

        int index = _servers.IndexOf(server);
        if (index < 0)
        {
            return false;
        }

        _servers.RemoveAt(index);
        this.PersistOrRestore(() => _servers.Insert(index, server));
        return true;
    }

    /// <summary>Returns the listed server at an endpoint, or <see langword="null"/>.</summary>
    /// <param name="host">Host.</param>
    /// <param name="port">Port.</param>
    /// <returns>The server, or <see langword="null"/>.</returns>
    public GameServer? Find(string host, ushort port) => _servers.Find(s => s.IsAt(host, port));

    /// <summary>Gets whether the player's own list was there but could not be read, so none of it is listed.</summary>
    public bool IsUserListUnreadable => _userStore?.LoadFailed == true;

    // A list that could not be written keeps showing what is in the file.
    private void PersistOrRestore(Action restore)
    {
        try
        {
            this.PersistUserServers();
        }
        catch
        {
            restore();
            throw;
        }
    }

    private void PersistUserServers()
    {
        if (_userStore is null)
        {
            return;
        }

        List<GameServer> userServers = [];
        for (int i = 0; i < _servers.Count; i++)
        {
            if (_servers[i].IsUserAdded)
            {
                userServers.Add(_servers[i]);
            }
        }

        _userStore.Save(userServers);
    }
}
