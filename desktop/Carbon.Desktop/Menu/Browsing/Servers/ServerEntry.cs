// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
using Carbon.Desktop.Abstractions.Configuration.Servers;

namespace Carbon.Desktop.Menu.Browsing.Servers;

/// <summary>What the Direct Connect, Add Server and Edit Server form is for, what it starts with and what it names.</summary>
internal sealed class ServerEntry
{
    private GameServer? _editing;

    /// <summary>Gets whether the form connects without saving, so it has no name.</summary>
    public bool IsDirect { get; private set; }

    /// <summary>Gets the key of the form's title.</summary>
    public string TitleKey { get; private set; } = "multiplayer.add";

    /// <summary>Gets the key of the word on the button that submits.</summary>
    public string ConfirmKey => this.IsDirect ? "multiplayer.connect" : "multiplayer.save";

    /// <summary>Gets the name the form starts with.</summary>
    public string Name { get; private set; } = string.Empty;

    /// <summary>Gets the address the form starts with.</summary>
    public string Address { get; private set; } = string.Empty;

    /// <summary>Starts Direct Connect with the address of <paramref name="chosen"/>.</summary>
    public void OpenDirect(GameServer chosen)
    {
        ArgumentNullException.ThrowIfNull(chosen);
        this.Open(isDirect: true, editing: null, "multiplayer.direct_connect", string.Empty, Text(chosen));
    }

    /// <summary>Starts Add Server with both fields empty.</summary>
    public void OpenAdd() => this.Open(isDirect: false, editing: null, "multiplayer.add", string.Empty, string.Empty);

    /// <summary>Starts Edit Server for <paramref name="server"/>.</summary>
    public void OpenEdit(GameServer server)
    {
        ArgumentNullException.ThrowIfNull(server);
        this.Open(isDirect: false, server, "multiplayer.edit", server.Name, Text(server));
    }

    /// <summary>
    /// Returns the server the form names, saving it when it is one to keep, or <see langword="null"/> when the address
    /// is not one. A list that cannot be written throws and changes nothing.
    /// </summary>
    public GameServer? Submit(ServerDirectory servers, string name, string address)
    {
        ArgumentNullException.ThrowIfNull(servers);
        ArgumentNullException.ThrowIfNull(name);
        if (!ServerAddress.TryParse(address, out ServerAddress parsed))
        {
            return null;
        }

        if (this.IsDirect)
        {
            return servers.Find(parsed.Host, parsed.Port) ?? new GameServer(ServerDirectory.CustomId, string.Empty, parsed.Host, parsed.Port);
        }

        string kept = name.Trim();
        if (kept.Length == 0)
        {
            kept = parsed.Host;
        }

        return _editing is { } target
            ? servers.UpdateUserServer(target, kept, parsed.Host, parsed.Port)
            : servers.AddUserServer(kept, parsed.Host, parsed.Port);
    }

    private static string Text(GameServer server) => $"{server.Host}:{server.Port.ToString(CultureInfo.InvariantCulture)}";

    private void Open(bool isDirect, GameServer? editing, string titleKey, string name, string address)
    {
        this.IsDirect = isDirect;
        _editing = editing;
        this.TitleKey = titleKey;
        this.Name = name;
        this.Address = address;
    }
}
