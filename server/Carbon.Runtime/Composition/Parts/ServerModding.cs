// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Abstractions.Modding;
using Carbon.Abstractions.World;
using Carbon.Application.Modding;
using Carbon.Configuration.Modding.Scripting;
using Carbon.Configuration.Modding.Scripting.Ports;

namespace Carbon.Runtime.Composition.Parts;

/// <summary>
/// Bundled community modding collaborators wired at <c>Carbon.Host</c> startup (ADR-069, ADR-071).
/// </summary>
internal sealed record ServerModding(
    IModCatalog ModCatalog,
    ReloadableScriptRuntime Scripts,
    IScriptContext Context,
    ModScriptRolls Rolls,
    IWorldLifecycleObserver LifecycleObserver);
