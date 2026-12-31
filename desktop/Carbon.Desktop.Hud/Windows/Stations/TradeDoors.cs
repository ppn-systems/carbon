// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Hud.Common.Toasts;

namespace Carbon.Desktop.Hud.Windows.Stations;

/// <summary>Where the trader window leads: the windows it hands over to and where it says what happened.</summary>
/// <param name="Toasts">The toast feed.</param>
/// <param name="Repair">The repair window.</param>
/// <param name="SkillMaster">The Skill Master window.</param>
/// <param name="Forge">The forge window.</param>
internal readonly record struct TradeDoors(ToastFeedWidget Toasts, RepairWindow Repair, SkillMasterWindow SkillMaster, ForgeWindow Forge);
