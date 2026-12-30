// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using Carbon.Desktop.Abstractions.Configuration.Servers;
using Carbon.Desktop.Abstractions.Discovery;
using Carbon.Desktop.Ui.Menu.Server;

namespace Carbon.Desktop.Menu.Browsing.Servers;

/// <summary>
/// The server list as the player uses it: which server is chosen, what may be done with it, what each server answers,
/// and what deleting one or submitting the form leads to.
/// </summary>
internal sealed class ServerBrowser(ServerDirectory servers, PlayTarget target, IServerProbe probe, ILanWorldWatch? nearby = null) : IDisposable
{
    private readonly ServerChecks _checks = new(probe);
    private readonly ServerRows _rows = new(servers);

    /// <summary>Gets the listed servers, shipped ones first.</summary>
    public IReadOnlyList<GameServer> Servers => servers.Servers;

    /// <summary>
    /// Gets the rows of the screen: the listed servers, then what was heard nearby, as of the last <see cref="TakeRows"/>.
    /// </summary>
    public ServerRows Rows => _rows;

    /// <summary>Gets the server the player chose; it need not be listed.</summary>
    public GameServer Selected => target.SelectedServer;

    /// <summary>Gets the place of the chosen server in the list, or -1.</summary>
    public int SelectedIndex => this.IndexOf(target.SelectedServer);

    /// <summary>Gets whether the player's own list was there but could not be read.</summary>
    public bool IsUserListUnreadable => servers.IsUserListUnreadable;

    /// <summary>Gets a number that changes whenever the list changes.</summary>
    public int Version { get; private set; }

    /// <summary>Gets what server <paramref name="index"/> has answered since the last check.</summary>
    public ServerStatus StatusOf(int index) => _checks[index];

    /// <summary>Gets the place of <paramref name="server"/> in the list, or -1.</summary>
    public int IndexOf(GameServer server)
    {
        for (int i = 0; i < this.Servers.Count; i++)
        {
            if (this.Servers[i] == server)
            {
                return i;
            }
        }

        return -1;
    }

    /// <summary>Chooses server <paramref name="server"/>.</summary>
    public void Select(GameServer server) => target.SelectedServer = server;

    /// <summary>Gets the server the buttons act on: the focused row's, or the chosen one when no row is focused.</summary>
    public GameServer Active(int focusedRow)
    {
        IReadOnlyList<ServerRow> rows = this.Rows.All;
        return focusedRow >= 0 && focusedRow < rows.Count && rows[focusedRow].Server is { } server ? server : target.SelectedServer;
    }

    /// <summary>
    /// Gets whether <paramref name="server"/> may be joined: all but a world nearby that speaks another version
    /// (ADR-203 D11).
    /// </summary>
    public bool MayJoin(GameServer server)
    {
        ServerRows rows = this.Rows;
        int row = rows.IndexOf(server);
        return row < 0 || !rows.All[row].IsOtherVersion;
    }

    /// <summary>Gets whether <paramref name="server"/> may be edited or deleted: only the player's own may.</summary>
    public static bool MayChange(GameServer server) => server.IsUserAdded;

    /// <summary>Takes the rows anew; whoever sizes a view by them asks for this, and everything else reads them.</summary>
    public void TakeRows() => _rows.Refresh(this.Version, nearby?.Collect(), nearby?.IsDeaf == true);

    /// <summary>Probes every listed server again.</summary>
    public void Check() => _checks.Start(this.Servers);

    /// <summary>Takes the answers that have arrived.</summary>
    public void Collect() => _checks.Collect();

    /// <summary>Stops the running probes; what has answered stays.</summary>
    public void StopChecking() => _checks.Cancel();

    /// <summary>
    /// Deletes <paramref name="server"/>, moving the choice off it, and returns the status that follows, or
    /// <see langword="null"/> when nothing was there to delete.
    /// </summary>
    public MenuStatus? Delete(GameServer server)
    {
        try
        {
            if (!servers.RemoveUserServer(server))
            {
                return null;
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return SaveFailed(ex);
        }

        if (target.SelectedServer == server && servers.Servers.Count > 0)
        {
            target.SelectedServer = servers.Servers[0];
        }

        this.Listed();
        return MenuStatus.None;
    }

    /// <summary>Saves or names the server of <paramref name="entry"/>, chooses it and says where that leads.</summary>
    public (ServerSubmit Result, MenuStatus Status) Submit(ServerEntry entry, string name, string address)
    {
        ArgumentNullException.ThrowIfNull(entry);
        GameServer? server;
        try
        {
            server = entry.Submit(servers, name, address);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return (ServerSubmit.Refused, SaveFailed(ex));
        }

        if (server is null)
        {
            return (ServerSubmit.Refused, MenuStatus.Failed("login.error.invalid_gateway"));
        }

        target.SelectedServer = server;
        if (entry.IsDirect)
        {
            return (ServerSubmit.Join, MenuStatus.None);
        }

        this.Listed();
        return (ServerSubmit.Saved, MenuStatus.None);
    }

    /// <inheritdoc/>
    public void Dispose() => _checks.Dispose();

    private static MenuStatus SaveFailed(Exception ex)
    {
        Console.Error.WriteLine($"[Servers] Could not write the server list: {ex.Message}");
        return MenuStatus.Failed("multiplayer.status.save_failed");
    }

    private void Listed()
    {
        this.Version++;
        this.Check();
    }
}
