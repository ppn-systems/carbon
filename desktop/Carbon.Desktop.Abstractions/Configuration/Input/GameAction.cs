// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Abstractions.Configuration.Input;

/// <summary>
/// Every player action whose key can be changed. Escape (menu), Enter (confirm) and the arrow keys are fixed and are
/// not listed. The order is the order of the Controls page.
/// </summary>
public enum GameAction
{
    /// <summary>Walks up.</summary>
    MoveUp,

    /// <summary>Walks down.</summary>
    MoveDown,

    /// <summary>Walks left.</summary>
    MoveLeft,

    /// <summary>Walks right.</summary>
    MoveRight,

    /// <summary>Sprints while held.</summary>
    Sprint,

    /// <summary>Jumps.</summary>
    Jump,

    /// <summary>Strikes at the pointer.</summary>
    Attack,

    /// <summary>Locks the next hostile target.</summary>
    LockTarget,

    /// <summary>Uses what the prompt names.</summary>
    Interact,

    /// <summary>Harvests.</summary>
    Harvest,

    /// <summary>Opens or closes a door.</summary>
    Door,

    /// <summary>Drops the held item.</summary>
    Drop,

    /// <summary>Lies down or gets up.</summary>
    Rest,

    /// <summary>Opens the command line.</summary>
    Chat,

    /// <summary>Points at a tile for the party: held with a click, or pressed when it is a mouse button.</summary>
    Ping,

    /// <summary>Opens the bag.</summary>
    Inventory,

    /// <summary>Opens crafting.</summary>
    Craft,

    /// <summary>Opens the forge.</summary>
    Forge,

    /// <summary>Opens repair.</summary>
    Repair,

    /// <summary>Opens the build palette.</summary>
    Build,

    /// <summary>Rotates the blueprint.</summary>
    Rotate,

    /// <summary>Demolishes or cancels a structure.</summary>
    Demolish,

    /// <summary>Opens the social panel.</summary>
    Social,

    /// <summary>Opens the world map.</summary>
    Map,

    /// <summary>Opens the codex.</summary>
    Codex,

    /// <summary>Opens the quest book.</summary>
    Quests,

    /// <summary>Opens the pet window.</summary>
    Pets,

    /// <summary>Hides or shows the HUD.</summary>
    HideHud,

    /// <summary>Saves a screenshot.</summary>
    Screenshot,

    /// <summary>Switches between a window and the last full screen mode. Alt+Enter does so too, and stays fixed.</summary>
    Fullscreen,

    /// <summary>Selects hotbar slot 1.</summary>
    Hotbar1,

    /// <summary>Selects hotbar slot 2.</summary>
    Hotbar2,

    /// <summary>Selects hotbar slot 3.</summary>
    Hotbar3,

    /// <summary>Selects hotbar slot 4.</summary>
    Hotbar4,

    /// <summary>Selects hotbar slot 5.</summary>
    Hotbar5,

    /// <summary>Selects hotbar slot 6.</summary>
    Hotbar6,

    /// <summary>Selects hotbar slot 7.</summary>
    Hotbar7,

    /// <summary>Selects hotbar slot 8.</summary>
    Hotbar8,

    /// <summary>Selects hotbar slot 9.</summary>
    Hotbar9,

    /// <summary>Casts the skill in slot 1.</summary>
    Skill1,

    /// <summary>Casts the skill in slot 2.</summary>
    Skill2,

    /// <summary>Casts the skill in slot 3.</summary>
    Skill3,

    /// <summary>Casts the skill in slot 4.</summary>
    Skill4,

    /// <summary>Casts the skill in slot 5.</summary>
    Skill5,

    /// <summary>Casts the skill in slot 6.</summary>
    Skill6,

    /// <summary>Casts the skill in slot 7.</summary>
    Skill7,

    /// <summary>Casts the skill in slot 8.</summary>
    Skill8,

    /// <summary>Casts the skill in slot 9.</summary>
    Skill9,
}
