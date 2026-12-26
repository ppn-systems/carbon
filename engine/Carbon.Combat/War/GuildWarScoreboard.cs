// Copyright (c) 2026 PPN Systems. All rights reserved.


using Carbon.Primitives.Time;

namespace Carbon.Combat.War;

/// <summary>
/// Score and flags of one guild war (ADR-097 D4). Sides are 0 and 1; a flag owner of -1 is nobody. Allocation-free after
/// construction.
/// </summary>
public sealed class GuildWarScoreboard
{
    /// <summary>Number of flags.</summary>
    public const int FlagCount = 3;

    private readonly int[] _scores = new int[2];
    private readonly int[] _owners = [-1, -1, -1];
    private readonly int[] _takers = [-1, -1, -1];
    private readonly ulong[] _progress = new ulong[FlagCount];
    private ulong _sincePoints;

    /// <summary>Gets the score of a side.</summary>
    public int Score(int side) => _scores[side];

    /// <summary>Gets the side holding a flag, or -1.</summary>
    public int Owner(int flag) => _owners[flag];

    /// <summary>Gets whether a side reached the winning score.</summary>
    public bool IsDecided => _scores[0] >= GuildWarRules.TargetScore || _scores[1] >= GuildWarRules.TargetScore;

    /// <summary>Gets the side ahead on score, or -1 on a tie.</summary>
    public int Leader => _scores[0] > _scores[1] ? 0 : _scores[1] > _scores[0] ? 1 : -1;

    /// <summary>Gives a side the points of bringing an enemy down.</summary>
    public void AddDown(int side) => _scores[side] += GuildWarRules.DownPoints;

    /// <summary>
    /// Advances one tick of one flag: a side standing there alone for <see cref="GuildWarRules.CaptureSeconds"/> takes it;
    /// an empty or contested flag keeps its owner and loses the progress.
    /// </summary>
    /// <returns><see langword="true"/> when the owner changed.</returns>
    public bool StepFlag(int flag, int firstStanding, int secondStanding, ushort tickRate)
    {
        int alone = firstStanding > 0 && secondStanding == 0 ? 0 : secondStanding > 0 && firstStanding == 0 ? 1 : -1;
        if (alone < 0 || alone == _owners[flag])
        {
            _takers[flag] = -1;
            _progress[flag] = 0UL;
            return false;
        }

        if (_takers[flag] != alone)
        {
            _takers[flag] = alone;
            _progress[flag] = 0UL;
        }

        if (++_progress[flag] < SimulationTicks.Whole(GuildWarRules.CaptureSeconds, tickRate))
        {
            return false;
        }

        _owners[flag] = alone;
        _takers[flag] = -1;
        _progress[flag] = 0UL;
        return true;
    }

    /// <summary>Advances the flag point clock one tick: every 5 seconds each held flag gives its owner a point.</summary>
    public void StepPoints(ushort tickRate)
    {
        if (++_sincePoints < SimulationTicks.Whole(GuildWarRules.FlagPointSeconds, tickRate))
        {
            return;
        }

        _sincePoints = 0UL;
        for (int flag = 0; flag < FlagCount; flag++)
        {
            if (_owners[flag] >= 0)
            {
                _scores[_owners[flag]]++;
            }
        }
    }
}
