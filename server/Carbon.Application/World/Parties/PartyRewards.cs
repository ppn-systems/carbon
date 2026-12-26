// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Players;
using Carbon.Application.World.Progression;
using Carbon.Progression.Rewards;

namespace Carbon.Application.World.Parties;

/// <summary>What a party changes in this world (ADR-101 D3 to D7): the split of a kill's power among the members.</summary>
internal sealed class PartyRewards
{
    private readonly CharacterProgressionService _progression;
    private readonly PowerAwardService _power;

    public PartyRewards(
        CharacterProgressionService progression,
        PowerAwardService power)
    {
        _progression = progression;
        _power = power;
    }

    /// <summary>Splits <paramref name="basePoints"/> of a monster's pool between the members (ADR-101 D4).</summary>
    public void GrantPartyRewardLocked(PartyShare share, ulong basePoints, ushort monsterLevel)
    {
        if (basePoints == 0UL)
        {
            return;
        }

        ulong units = PartyRewardSplit.ShareUnits(basePoints, share.Count);
        for (int i = 0; i < share.Count; i++)
        {
            PlayerState member = share[i];
            double carry = member.PartyRewardCarry;
            ulong reward = PartyRewardSplit.Pay(
                _progression.Config.KillReward,
                units,
                monsterLevel,
                _progression.Config.StagePower.GetEquivalentStage(member.Power),
                ref carry);
            member.PartyRewardCarry = carry;
            _power.Grant(member, reward);
        }
    }
}
