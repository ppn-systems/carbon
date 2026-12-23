// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Abstractions.Achievements;
using Carbon.Application.Achievements;
using Carbon.Contracts.Social;

namespace Carbon.Application.World;

/// <summary>The one achievement ledger of every world (ADR-108).</summary>
public sealed partial class WorldDirectory : IAchievementService
{
    private AchievementLedger? _achievements;

    /// <summary>Gets or sets the ledger; every world counts into it and the flush saves it.</summary>
    public AchievementLedger? Achievements
    {
        get => _achievements;
        set
        {
            _achievements = value;
            for (int i = 0; i < _worldList.Count; i++)
            {
                _worldList[i].Achievements = value;
            }
        }
    }

    /// <inheritdoc/>
    public void Handle(ulong connectionId, AchievementAction action, string titleId) => _achievements?.Handle(connectionId, action, titleId);
}
