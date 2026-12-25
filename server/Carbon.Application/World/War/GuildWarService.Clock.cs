// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Combat.War;
using Carbon.Contracts.Social;

namespace Carbon.Application.World.War;

/// <content>The clocks: phases, flags, respawns, the result and the statuses.</content>
internal sealed partial class GuildWarService
{
    /// <summary>Runs every war one tick. Call under the world lock. Allocation-free while wars are fought.</summary>
    public void TickLocked()
    {
        if (_matches.Count == 0)
        {
            return;
        }

        ulong now = _clock.CurrentTick;
        bool second = now % _tickRate == 0UL;
        for (int i = _matches.Count - 1; i >= 0; i--)
        {
            GuildWarMatch match = _matches[i];
            GuildWar war = match.War;
            if (second && (!_roster.TryGetGuild(war.GuildId(0), out _) || !_roster.TryGetGuild(war.GuildId(1), out _)) && war.Cancel(now))
            {
                _ending.Conclude(match);
            }

            if (second && war.Phase is GuildWarPhase.Deploying or GuildWarPhase.Fighting)
            {
                _fighters.EjectFormerMembers(match);
            }

            switch (war.Phase)
            {
                case GuildWarPhase.Challenged:
                    if (war.Expire(now))
                    {
                        _ending.Conclude(match);
                        this.CoolDown(match);
                    }

                    break;
                case GuildWarPhase.SignUp:
                    if (war.Muster(now))
                    {
                        _muster.Close(match);
                    }

                    break;
                case GuildWarPhase.Deploying:
                    _kickoff.Start(match);
                    break;
                case GuildWarPhase.Fighting:
                    _battle.Fight(match);
                    break;
                case GuildWarPhase.Ended:
                    _wayHome.Clear(match);
                    continue;
                case GuildWarPhase.None:
                default:
                    break;
            }

            _wayHome.AskAgain(match);
            if (second && war.Phase != GuildWarPhase.Ended)
            {
                _telling.Send(match);
            }
        }
    }
}
