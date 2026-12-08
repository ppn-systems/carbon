// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Configuration.Modding;

/// <summary>Compiled slash command entry registered by a mod script (ADR-069).</summary>
public sealed record ModScriptCommandRegistration(
    string ModId,
    string Command,
    string Description,
    string RequiredPermission);
