// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Hud.Character;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Progression.Skills;

namespace Carbon.Desktop.Hud.Inventory.Bags;

/// <summary>Reads the state of each sign of the bag's title row from the world.</summary>
internal sealed class BagSigns
{
    private readonly List<SkillDefinition> _scratch = new(8);

    public BagSignState Of(IWorldCombatView world, InventoryButton button)
    {
        ArgumentNullException.ThrowIfNull(world);
        switch (button)
        {
            case InventoryButton.Potentials:
                return new BagSignState(true, PotentialHeader.PaysForSomething(world));
            case InventoryButton.Skills:
                bool hasClassSkills = PlayerModalTabs.HasClassSkills(world, _scratch);
                return new BagSignState(hasClassSkills, hasClassSkills && world.Growth.TrainingSkillId != 0);
            case InventoryButton.QuickStack:
            case InventoryButton.Sort:
            case InventoryButton.Close:
            default:
                return new BagSignState(true, false);
        }
    }
}
