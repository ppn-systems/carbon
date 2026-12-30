// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using Carbon.Application.World.Core.Text;
using Carbon.Application.World.War.Arena;
using Carbon.Application.World.War.Diplomacy;
using Carbon.Combat.War;
using Carbon.Contracts.Social.Notices;

namespace Carbon.Application.World.War;

/// <summary>
/// What leaves the war world after its tick: offers through the chat, lists to check for who is free, and moves between
/// worlds. Runs outside the world lock and takes it only to hand work over.
/// </summary>
/// <param name="gate">The war world's lock.</param>
/// <param name="war">The wars.</param>
/// <param name="mover">Moves players between worlds.</param>
/// <param name="notices">Raises the lines, when the server has chat.</param>
internal sealed class GuildWarDispatch(Lock gate, GuildWarService war, GuildWarMover mover, NoticeBoard notices)
{
    private readonly List<GuildWarMove> _moves = new(32);

    /// <summary>Sends out what the last tick queued.</summary>
    public void Run()
    {
        while (war.Offers.TryTake(out GuildWarOffers.Offer offer))
        {
            this.Raise(offer);
        }

        while (war.Muster.TryTakeRollCall(out GuildWarMuster.RollCall? call))
        {
            war.Muster.Check(call);
            lock (gate)
            {
                war.Muster.AnswerLocked(call);
            }
        }

        lock (gate)
        {
            war.Departures.TakeMovesLocked(_moves);
        }

        for (int i = 0; i < _moves.Count; i++)
        {
            _ = mover.RunAsync(_moves[i]);
        }

        _moves.Clear();
    }

    // Its own method: the answer's closure must not be built on the ticks that raise nothing.
    private void Raise(GuildWarOffers.Offer offer)
    {
        ulong target = offer.ConnectionId;
        GuildWarAction action = offer.OnAccept;
        string challengerTag = offer.ChallengerTag;
        _ = notices.Service?.Offer(
            target,
            offer.Kind,
            TimeSpan.FromSeconds(offer.Kind == SystemNoticeKind.GuildWarChallenge ? GuildWarRules.ChallengeSeconds : GuildWarRules.SignUpSeconds),
            accept =>
            {
                // Declining a sign-up is simply not signing up.
                if (accept || action == GuildWarAction.Accept)
                {
                    _ = war.Inbox.SubmitAsync(target, accept ? action : GuildWarAction.Decline, accept ? string.Empty : challengerTag).AsTask();
                }
            },
            offer.GuildName);
    }
}
