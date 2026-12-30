// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.World.Construction;
using Carbon.Desktop.Networking.Core;
using Carbon.Desktop.Networking.World;
using Carbon.Desktop.Networking.World.Building;
using Carbon.Desktop.Networking.World.Chunks;
using Carbon.Desktop.Networking.World.Lifecycle;
using Carbon.Maps.Streaming;

namespace Carbon.Desktop.Networking.Session;

/// <summary>The news of the world inbox that the drain does not apply itself, each given to the class that takes it.</summary>
/// <param name="arrival">Rebuilds the world after a reconnect.</param>
/// <param name="journey">Moves the hero to another zone.</param>
/// <param name="news">Takes what others changed on the map.</param>
/// <param name="construction">Keeps the building sites.</param>
/// <param name="fetch">Takes the answer to a structure push.</param>
internal sealed class SessionInbox(
    WorldArrival arrival, WorldJourney journey, MapNews news, ConstructionSession construction, ChunkDeltaFetch fetch) : IWorldInboxSink
{
    private readonly WorldArrival _arrival = arrival ?? throw new ArgumentNullException(nameof(arrival));
    private readonly WorldJourney _journey = journey ?? throw new ArgumentNullException(nameof(journey));
    private readonly MapNews _news = news ?? throw new ArgumentNullException(nameof(news));
    private readonly ConstructionSession _construction = construction ?? throw new ArgumentNullException(nameof(construction));
    private readonly ChunkDeltaFetch _fetch = fetch ?? throw new ArgumentNullException(nameof(fetch));

    public void RebuildWorldForRejoin(in WorldInboxEvent evt) => _arrival.RebuildWorldForRejoin(in evt);

    public void OnChunkDeltaImportedLocked(ChunkDelta delta) => _construction.OnChunkDeltaImportedLocked(delta);

    public void ImportRefreshedChunkLocked(ChunkDelta delta)
    {
        _fetch.ImportRefreshedLocked(delta);
        _construction.OnChunkDeltaImportedLocked(delta);
    }

    public void ApplyMapPropChanged(in WorldInboxEvent evt) => _news.ApplyMapPropChanged(in evt);

    public void ApplyMapStructureChanged(in WorldInboxEvent evt) => _news.ApplyMapStructureChanged(in evt);

    public void ApplyConstructionMarker(ConstructionMarker marker)
    {
        // ADR-192: a floor laid under a piece changes no tile type, so the end of its site asks the chunk again.
        if (_construction.ApplyConstructionMarker(marker))
        {
            _news.RefetchTile(marker.AnchorX, marker.AnchorY);
        }
    }

    public void ApplyZoneTransfer(in WorldInboxEvent evt) => _journey.ApplyZoneTransfer(in evt);
}
