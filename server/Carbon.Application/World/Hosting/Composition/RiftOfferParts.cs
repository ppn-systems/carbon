// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Abstractions.World.Lifecycle;
using Carbon.Application.World.Arenas;
using Carbon.Application.World.Core.Spatial;
using Carbon.Application.World.Core.Time;
using Carbon.Application.World.Rift;
using Carbon.Application.World.Rift.Offers;
using Carbon.Application.World.Rift.Rewards;
using Carbon.Application.World.Rift.Runs;

namespace Carbon.Application.World.Hosting.Composition;

/// <summary>
/// Puts the offers of one rift world together, once the directory gives what comes from elsewhere (ADR-106).
/// </summary>
internal sealed class RiftOfferParts(WorldBlueprint built, RiftAdmission admission, RiftDraw draw, WorldTicks ticks)
{
    /// <param name="journeys">Says where a player is and takes them into the rift.</param>
    /// <param name="hub">The Rift Keeper and the players of Skyhaven.</param>
    /// <param name="hubWorldId">Skyhaven.</param>
    /// <param name="doors">A stopping server takes no new offer and sends nobody in.</param>
    public (RiftOfferService Requests, RiftOfferSteps Steps) Make(
        IWorldJourneys journeys, RiftKeeperDesk hub, string hubWorldId, ShutdownDoors doors)
    {
        RiftLedger ledger = built.Character.RiftLedger;
        RiftOffers offers = new();
        RiftAttendance attendance = new(journeys, hub, hubWorldId, built.Ground.Shared.PartyRoster);
        RiftTelling telling = new(built.Ground.Sinks.Rifts, built.Ground.Shared.Notices, ledger, built.Ground.Time, ticks);
        ArenaEntry entry = new(journeys, built.Dependencies.WorldId, WorldTransferPurpose.Rift, built.Ground.Logger);
        RiftSetOut setOut = new(offers, attendance, admission, entry, telling, built.Ground.Logger);
        RiftProgressLoads loads = new(ledger, built.Ground.Logger);
        RiftOpening opening = new(attendance, offers, admission, ledger, loads, draw, telling);
        RiftVerdicts verdicts = new(offers, attendance, telling, doors, ticks);
        RiftReplies replies = new(offers, attendance, ledger, telling, setOut, verdicts);
        return (
            new RiftOfferService(attendance, admission, hub, doors, loads, opening, replies),
            new RiftOfferSteps(offers, attendance, telling, setOut, verdicts));
    }
}
