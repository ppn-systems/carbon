// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Common.Sidecar;

namespace Carbon.Hosting.Lifecycle.Singleplayer;

/// <summary>What the local world the control channel speaks for was made with.</summary>
/// <param name="DefaultGameMode">The mode of the world (ADR-078).</param>
/// <param name="CheatsNever">Whether the world is one life, which never has cheats (ADR-202).</param>
internal readonly record struct SidecarWorldTerms(GameMode DefaultGameMode, bool CheatsNever = false);
