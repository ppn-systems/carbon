// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Abstractions.Permissions;

/// <summary>
/// Canonical RBAC permission node constants checked by built-in slash commands and command-tree filtering (ADR-065).
/// </summary>
public static class CommandPermissions
{
    /// <summary>Permission node for <c>/help</c>.</summary>
    public const string Help = "command.help";

    /// <summary>Permission node for <c>/list</c>.</summary>
    public const string List = "command.list";

    /// <summary>Permission node for <c>/say</c>.</summary>
    public const string Say = "command.say";

    /// <summary>Permission node for <c>/seed</c>.</summary>
    public const string Seed = "command.seed";

    /// <summary>Permission node for <c>/pos</c>.</summary>
    public const string Pos = "command.pos";

    /// <summary>Permission node for <c>/time query</c>.</summary>
    public const string TimeQuery = "command.time.query";

    /// <summary>Permission node for <c>/mods</c> (ADR-069).</summary>
    public const string Mods = "command.mods";

    /// <summary>Permission node for <c>/bounty</c> (ADR-077).</summary>
    public const string Bounty = "command.bounty";

    /// <summary>Permission node for <c>/report</c>.</summary>
    public const string Report = "command.report";

    /// <summary>Permission node for <c>/time set</c>.</summary>
    public const string TimeSet = "command.time.set";

    /// <summary>Permission node for <c>/time add</c>.</summary>
    public const string TimeAdd = "command.time.add";

    /// <summary>Permission node for <c>/time freeze</c>.</summary>
    public const string TimeFreeze = "command.time.freeze";

    /// <summary>Permission node for <c>/weather</c>.</summary>
    public const string Weather = "command.weather";

    /// <summary>Permission node for <c>/mute</c>.</summary>
    public const string Mute = "command.mute";

    /// <summary>Permission node for <c>/unmute</c>.</summary>
    public const string Unmute = "command.unmute";

    /// <summary>Permission node for <c>/kick</c>.</summary>
    public const string Kick = "command.kick";

    /// <summary>Permission node for <c>/ban</c>.</summary>
    public const string Ban = "command.ban";

    /// <summary>Permission node for <c>/unban</c>.</summary>
    public const string Unban = "command.unban";

    /// <summary>Permission node for <c>/role</c>.</summary>
    public const string Role = "command.role";

    /// <summary>Permission node for <c>/op</c>.</summary>
    public const string Op = "command.op";

    /// <summary>Permission node for <c>/deop</c>.</summary>
    public const string Deop = "command.deop";

    /// <summary>Permission node for <c>/reload</c>.</summary>
    public const string Reload = "command.reload";

    /// <summary>Permission node for <c>/save</c>.</summary>
    public const string Save = "command.save";

    /// <summary>Permission node for <c>/stop</c>.</summary>
    public const string Stop = "command.stop";

    /// <summary>Permission node for <c>/status</c>.</summary>
    public const string Status = "command.status";

    /// <summary>Permission node for <c>/backup</c>.</summary>
    public const string Backup = "command.backup";

    /// <summary>Permission node for <c>/locate</c>.</summary>
    public const string Locate = "command.locate";

    /// <summary>Permission node for <c>/tp</c>.</summary>
    public const string Tp = "command.tp";

    /// <summary>Permission node for <c>/spawn</c>.</summary>
    public const string Spawn = "command.spawn";

    /// <summary>Permission node for <c>/zone</c>.</summary>
    public const string Zone = "command.zone";

    /// <summary>Permission node for <c>/give</c>.</summary>
    public const string Give = "command.give";

    /// <summary>Permission node for <c>/clear</c>.</summary>
    public const string Clear = "command.clear";

    /// <summary>Permission node for <c>/gold</c>.</summary>
    public const string Gold = "command.gold";

    /// <summary>Permission node for <c>/diamond</c>.</summary>
    public const string Diamond = "command.diamond";

    /// <summary>Permission node for <c>/repair</c>.</summary>
    public const string Repair = "command.repair";

    /// <summary>Permission node for <c>/enchant</c>.</summary>
    public const string Enchant = "command.enchant";

    /// <summary>Permission node for <c>/xp</c>.</summary>
    public const string Xp = "command.xp";

    /// <summary>Permission node for <c>/level</c>.</summary>
    public const string Level = "command.level";

    /// <summary>Permission node for <c>/summon</c>.</summary>
    public const string Summon = "command.summon";

    /// <summary>Permission node for <c>/kill</c>.</summary>
    public const string Kill = "command.kill";

    /// <summary>Permission node for <c>/heal</c>.</summary>
    public const string Heal = "command.heal";

    /// <summary>Permission node for <c>/feed</c>.</summary>
    public const string Feed = "command.feed";

    /// <summary>Permission node for <c>/effect</c>.</summary>
    public const string Effect = "command.effect";

    /// <summary>Permission node for <c>/god</c>.</summary>
    public const string God = "command.god";

    /// <summary>Permission node for <c>/gamemode</c> (<c>/gm</c>, ADR-078).</summary>
    public const string GameMode = "command.gamemode";
}
