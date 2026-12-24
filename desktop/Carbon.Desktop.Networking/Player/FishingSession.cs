// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Contracts.Common;
using Carbon.Contracts.Items;
using Carbon.Contracts.Items.S2C;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Networking.Session;
using Carbon.Maps.Hydrology;
using Carbon.Maps.Streaming;

namespace Carbon.Desktop.Networking.Player;

/// <summary>
/// The client side of fishing (ADR-083): one action casts at the pointed water tile or reels the line in, and the view
/// follows the server's pushes. A refusal and a line that came back empty are reported as a locale key; a catch is said by
/// the gain itself. The client decides nothing about the catch.
/// </summary>
/// <param name="sendCast">Sends a cast and returns the server's answer.</param>
/// <param name="sendReel">Sends a reel and returns the server's answer.</param>
/// <param name="refused">Shows the notice for a locale key.</param>
internal sealed class FishingSession(Func<int, int, Task<OpStatus>> sendCast, Func<Task<OpStatus>> sendReel, Action<string> refused)
{
    private const string OutOfReachKey = "fishing.out_of_reach";
    private const string RefusedKey = "fishing.refused";
    private const string MissedKey = "fishing.missed";
    private const string CancelledKey = "fishing.cancelled";

    private readonly Func<int, int, Task<OpStatus>> _sendCast = sendCast ?? throw new ArgumentNullException(nameof(sendCast));
    private readonly Func<Task<OpStatus>> _sendReel = sendReel ?? throw new ArgumentNullException(nameof(sendReel));
    private readonly Action<string> _refused = refused ?? throw new ArgumentNullException(nameof(refused));
    private readonly Lock _gate = new();
    private FishingView _view;

    /// <summary>Gets the line in the water; none when no cast runs.</summary>
    public FishingView View
    {
        get
        {
            lock (_gate)
            {
                return _view;
            }
        }
    }

    /// <summary>
    /// The primary action with a rod in hand: reels a line that is out, else casts at <paramref name="aim"/> when it
    /// points at water.
    /// </summary>
    /// <returns><see langword="false"/> when there is nothing to fish, so the action stays an ordinary swing.</returns>
    public bool TryAct(Vector2 aim, ChunkWorld2D world)
    {
        ArgumentNullException.ThrowIfNull(world);
        if (this.View.IsActive)
        {
            _ = this.ReportAsync(_sendReel());
            return true;
        }

        float tileSize = world.TileSize;
        int tileX = (int)MathF.Floor(aim.X / tileSize);
        int tileY = (int)MathF.Floor(aim.Y / tileSize);
        if (world.GetWaterTierAt(new Vector2((tileX + 0.5f) * tileSize, (tileY + 0.5f) * tileSize)) == WaterDepthTier.Dry)
        {
            return false;
        }

        _ = this.ReportAsync(_sendCast(tileX, tileY));
        return true;
    }

    /// <summary>Follows the server's push about the own cast.</summary>
    public void OnStatus(FishingStatus packet)
    {
        ArgumentNullException.ThrowIfNull(packet);
        FishingView next = new(packet.Phase, packet.TileX, packet.TileY);
        bool wasOut;
        lock (_gate)
        {
            wasOut = _view.IsActive;
            _view = next.IsActive ? next : default;
        }

        string? ended = packet.Phase switch
        {
            FishingPhase.Missed => MissedKey,
            FishingPhase.Cancelled => CancelledKey,
            FishingPhase.None or FishingPhase.Waiting or FishingPhase.Bite or FishingPhase.Caught or _ => null,
        };
        if (wasOut && ended is not null)
        {
            _refused(ended);
        }
    }

    /// <summary>Forgets the line: the world it was cast in is gone.</summary>
    public void Reset()
    {
        lock (_gate)
        {
            _view = default;
        }
    }

    // A second click while the first is in flight (Conflict) and a reel of a line that just ended (NotFound) say nothing.
    private async Task ReportAsync(Task<OpStatus> sent)
    {
        string? key = await sent.ConfigureAwait(false) switch
        {
            OpStatus.Ok or OpStatus.Conflict or OpStatus.NotFound => null,
            OpStatus.OutOfRange => OutOfReachKey,
            OpStatus.RateLimited => RequestRejections.TooFastKey,
            OpStatus.Forbidden or OpStatus.Invalid or OpStatus.EnhancementFailed or OpStatus.InventoryFull or _ => RefusedKey,
        };
        if (key is not null)
        {
            _refused(key);
        }
    }
}
