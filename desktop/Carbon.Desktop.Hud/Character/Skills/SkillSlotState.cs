// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Hud.Character.Skills;

/// <summary>What keeps the skill of a slot from being cast now.</summary>
internal enum SkillSlotState : byte
{
    Ready = 0,
    Waiting = 1,
    Locked = 2,
    LacksMana = 3,
    LacksStamina = 4,
}
