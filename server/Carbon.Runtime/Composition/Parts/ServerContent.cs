// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.Chat;
using Carbon.Configuration.Modding.Scripting;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Worlds;
using Carbon.Progression.Achievements;
using Carbon.Runtime.Configuration;
using Nalix.Rbac.Roles;

namespace Carbon.Runtime.Composition.Parts;

/// <summary>Everything the operator's config folder and mods say, read and checked.</summary>
internal sealed record ServerContent
{
    public required GameConfigStore Config { get; init; }

    public required ServerGameConfig Game { get; init; }

    public required StructureCatalog Structures { get; init; }

    public required WorldTemplateCatalog Worlds { get; init; }

    public required ChatRules ChatRules { get; init; }

    public required RbacCatalog Roles { get; init; }

    public required AchievementCatalog Achievements { get; init; }

    public required ScriptRuntime Scripts { get; init; }
}
