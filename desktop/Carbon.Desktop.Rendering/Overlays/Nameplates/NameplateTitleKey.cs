// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Entities.Presence;

namespace Carbon.Desktop.Rendering.Overlays.Nameplates;

/// <summary>What the strings of one plate are made of; they are rebuilt only when this changes.</summary>
internal readonly record struct NameplateTitleKey(
    EntityKind Kind,
    string Name,
    string GuildTag,
    string TitleId,
    string RealmCode,
    ushort Level,
    bool NearForge,
    bool ShowRealm,
    int LocaleVersion);
