// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Desktop.Abstractions.Configuration.Servers;
using Carbon.Desktop.Abstractions.Discovery;
using Carbon.Desktop.Abstractions.Localization;

namespace Carbon.Desktop.Menu.Browsing.Servers;

/// <summary>
/// The rows of the server screen (ADR-203 D11): the listed servers, then the group of the worlds heard on the local
/// network. Where nothing can be heard of, there is no group. The rows are a picture taken by <see cref="Refresh"/>: it
/// holds until the next one, whatever is heard meanwhile.
/// </summary>
/// <param name="servers">The listed servers.</param>
internal sealed class ServerRows(ServerDirectory servers)
{
    /// <summary>The id of the server that stands for a world heard nearby; it is never saved.</summary>
    public const string NearbyId = "nearby";

    private readonly List<ServerRow> _rows = [];
    private IReadOnlyList<LanWorld>? _heard;
    private int _listed = -1;

    /// <summary>Gets the rows, as of the last <see cref="Refresh"/>.</summary>
    public IReadOnlyList<ServerRow> All => _rows;

    /// <summary>Gets a number that changes when a row comes, goes or says something else.</summary>
    public int Version { get; private set; }

    /// <summary>Gets whether the screen has a group of worlds nearby at all.</summary>
    public bool HasGroup => _heard is not null;

    /// <summary>Gets whether this machine could not be made to listen.</summary>
    public bool IsDeaf { get; private set; }

    /// <summary>
    /// Takes the worlds <paramref name="heard"/>, <see langword="null"/> for none to hear of, and the saved list as of
    /// <paramref name="listed"/>, the browser's count of its changes. Nothing is built while neither has changed, so it may
    /// be called every frame.
    /// </summary>
    public void Refresh(int listed, IReadOnlyList<LanWorld>? heard, bool deaf)
    {
        this.IsDeaf = deaf;
        if (listed == _listed && ReferenceEquals(heard, _heard))
        {
            return;
        }

        _listed = listed;
        _heard = heard;
        _rows.Clear();
        for (int i = 0; i < servers.Servers.Count; i++)
        {
            _rows.Add(new ServerRow(ServerRowKind.Server, servers.Servers[i]));
        }

        if (heard is not null)
        {
            _rows.Add(new ServerRow(ServerRowKind.NearbyHeading));
            for (int i = 0; i < heard.Count; i++)
            {
                _rows.Add(new ServerRow(ServerRowKind.NearbyWorld, AsServer(heard[i]), heard[i]));
            }

            if (heard.Count == 0)
            {
                _rows.Add(new ServerRow(ServerRowKind.NearbyNone));
            }
        }

        this.Version++;
    }

    /// <summary>Gets the row of <paramref name="server"/>, or -1. A world nearby is known by where it is.</summary>
    public int IndexOf(GameServer server)
    {
        for (int i = 0; i < _rows.Count; i++)
        {
            if (_rows[i] is { Server: { } own } && (own == server || (server.Id == NearbyId && own.Id == NearbyId && own.IsAt(server.Host, server.Port))))
            {
                return i;
            }
        }

        return -1;
    }

    private static GameServer AsServer(LanWorld world) =>
        new(NearbyId, world.Name.Length > 0 ? world.Name : GameText.Get("multiplayer.lan_unnamed"), world.Host, world.Port);
}
