// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Core;
using Carbon.Primitives.Time;
using Microsoft.Extensions.Logging;

namespace Carbon.Application.World.Replication.Chunks;

/// <summary>
/// Reports the chunk requests refused for being out of reach (audit SA-10): one warning a minute at most, with the count
/// since the last one, so a flood of bad requests cannot flood the log. Call under the world lock.
/// </summary>
internal sealed class ChunkRefusalLog(ILogger logger, IWorldClock clock, ushort tickRate)
{
    private long _refused;
    private ulong _nextReportTick;

    /// <summary>Counts one refused request and reports the count when a report is due.</summary>
    public void NoteLocked(ulong connectionId, int chunkX, int chunkY)
    {
        _refused++;
        if (clock.CurrentTick < _nextReportTick || !logger.IsEnabled(LogLevel.Warning))
        {
            return;
        }

        logger.LogWarning(
            "Refused {Count} chunk requests outside the requester's reach since the last report; latest from connection {ConnectionId} for chunk ({ChunkX}, {ChunkY}).",
            _refused,
            connectionId,
            chunkX,
            chunkY);
        _refused = 0;
        _nextReportTick = clock.CurrentTick + SimulationTicks.Whole(60UL, tickRate);
    }
}
