// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.Chat;
using Carbon.Application.Permissions;
using Carbon.Configuration.Modding.Scripting;
using Carbon.Host.Configuration;
using Carbon.Infrastructure.Config;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Worlds;
using Carbon.Progression.Achievements;

namespace Carbon.Host.Composition;

/// <summary>Everything the operator's config folder and mods say, read and checked.</summary>
internal sealed record HostContent
{
    public required GameConfigStore Config { get; init; }

    public required ServerGameConfig Game { get; init; }

    public required StructureCatalog Structures { get; init; }

    public required WorldTemplateCatalog Worlds { get; init; }

    public required ChatRules ChatRules { get; init; }

    public required RoleCatalog Roles { get; init; }

    public required AchievementCatalog Achievements { get; init; }

    public required ScriptRuntime Scripts { get; init; }
}
