// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.App.Abstractions.World.Ports;
using Carbon.App.Hud.Character;
using Carbon.App.Hud.Common.Frames;
using Carbon.Progression.Skills;

namespace Carbon.App.Hud.Inventory.Bags;

/// <summary>Reads the state of each sign of the bag's title row from the world.</summary>
internal sealed class BagSigns
{
    private readonly List<SkillDefinition> _scratch = new(8);

    public BagSignState Of(IWorldCombatView combat, InventoryButton button)
    {
        ArgumentNullException.ThrowIfNull(combat);
        switch (button)
        {
            case InventoryButton.Potentials:
                return new BagSignState(true, PotentialHeader.PaysForSomething(combat));
            case InventoryButton.Skills:
                bool hasClassSkills = PlayerModalTabs.HasClassSkills(combat, _scratch);
                return new BagSignState(hasClassSkills, hasClassSkills && combat.Growth.TrainingSkillId != 0);
            case InventoryButton.QuickStack:
            case InventoryButton.Sort:
            case InventoryButton.Close:
            default:
                return new BagSignState(true, false);
        }
    }
}
