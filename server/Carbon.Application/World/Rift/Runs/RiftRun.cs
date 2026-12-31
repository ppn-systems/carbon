// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Contracts.Adventures.Rifts;
using Carbon.Items.Rift;
using Carbon.Primitives.Time;

namespace Carbon.Application.World.Rift.Runs;

/// <summary>One run in one zone. Never stored: a restart ends it (ADR-106 D9). Touched only under the rift world's lock.</summary>
internal sealed class RiftRun(RiftGroup group, int zone, int tier, RiftModifier first, RiftModifier second, RiftMember[] members)
{
    public RiftGroup Group { get; } = group;

    public int Zone { get; } = zone;

    public int Tier { get; } = tier;

    public RiftModifier First { get; } = first;

    public RiftModifier Second { get; } = second;

    public RiftMember[] Members { get; } = members;

    /// <summary>Whether everyone has been brought in and the clock runs.</summary>
    public bool IsStarted { get; private set; }

    public RiftStage Stage { get; private set; }

    private ulong _stageDueTick;
    private ulong _ticksPerSecond;

    /// <summary>Set when the party lapsed with an absent member's seat: the run no longer depends on it (ADR-106 D7).</summary>
    public bool OutlivedParty { get; set; }

    /// <summary>Room the members belong in, from 0.</summary>
    public int Room { get; private set; }

    /// <summary>Room the status names, from 0: the cleared one until the next one's monsters stand, so room and count belong together.</summary>
    public int NamedRoom => this.Stage == RiftStage.Moving && this.Room > 0 ? this.Room - 1 : this.Room;

    public ulong DeadlineTick { get; private set; }

    public int MonstersLeft { get; set; }

    /// <summary>Places where a volatile monster died since the last step.</summary>
    public Vector2[] Blasts { get; } = new Vector2[32];

    public int BlastCount { get; set; }

    /// <summary>Starts the clock; the first room's monsters are due at once.</summary>
    public void Begin(ulong tick, int runSeconds, ulong ticksPerSecond)
    {
        this.IsStarted = true;
        _ticksPerSecond = ticksPerSecond;
        _stageDueTick = tick;
        this.Stage = RiftStage.Moving;
        this.DeadlineTick = tick + SimulationTicks.Whole((ulong)runSeconds, ticksPerSecond);
    }

    /// <summary>Gets the clock's time left, which stands still while the last blow or the farewell is watched.</summary>
    public ulong TicksLeft(ulong tick)
    {
        ulong from = this.Stage is RiftStage.LastBlow or RiftStage.Farewell ? _stageDueTick : tick;
        return this.DeadlineTick > from ? this.DeadlineTick - from : 0UL;
    }

    public bool IsTimedOut(ulong tick) => this.Stage != RiftStage.Farewell && tick >= this.DeadlineTick;

    /// <summary>Takes time off the clock; what is not there ends the run on the next step.</summary>
    public void Penalize(ulong ticks, ulong tick) => this.DeadlineTick = this.TicksLeft(tick) > ticks ? this.DeadlineTick - ticks : tick;

    /// <summary>Moves the run on to where it stands on this tick, and says what the world has to do.</summary>
    /// <param name="tick">The current tick.</param>
    /// <param name="anyPresent">A room is neither opened nor found cleared while no member is there.</param>
    public RiftDue Advance(ulong tick, bool anyPresent)
    {
        switch (this.Stage)
        {
            case RiftStage.Moving when tick >= _stageDueTick && anyPresent:
                this.Stage = RiftStage.Fighting;
                return RiftDue.OpenRoom;
            case RiftStage.Fighting when this.MonstersLeft == 0 && anyPresent:
                if (this.Room + 1 >= RiftRules.Rooms)
                {
                    this.Pause(RiftStage.Farewell, tick, RiftRules.FarewellSeconds);
                    return RiftDue.Settle;
                }

                this.Pause(RiftStage.LastBlow, tick, RiftRules.LastBlowSeconds);
                return RiftDue.Nothing;
            case RiftStage.LastBlow when tick >= _stageDueTick:
                this.Room++;
                this.Stage = RiftStage.Moving;
                _stageDueTick = tick + SimulationTicks.Whole(RiftRules.BreakSeconds, _ticksPerSecond);
                return RiftDue.Nothing;
            case RiftStage.Farewell when tick >= _stageDueTick:
                return RiftDue.SendHome;
            case RiftStage.Moving:
            case RiftStage.Fighting:
            case RiftStage.LastBlow:
            case RiftStage.Farewell:
            default:
                return RiftDue.Nothing;
        }
    }

    // The deadline moves with the pause, so the clock shows what it showed at the kill and no run gets shorter.
    private void Pause(RiftStage stage, ulong tick, int seconds)
    {
        ulong length = SimulationTicks.Whole((ulong)seconds, _ticksPerSecond);
        this.Stage = stage;
        _stageDueTick = tick + length;
        this.DeadlineTick += length;
    }

    public bool Has(RiftModifier modifier) => this.First == modifier || this.Second == modifier;

    public int ActiveCount
    {
        get
        {
            int count = 0;
            for (int i = 0; i < this.Members.Length; i++)
            {
                count += this.Members[i].IsGone ? 0 : 1;
            }

            return count;
        }
    }
}
