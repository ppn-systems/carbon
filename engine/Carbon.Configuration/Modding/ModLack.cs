// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;

namespace Carbon.Configuration.Modding;

/// <summary>A pack that lacks a dependency.</summary>
/// <param name="Id">The pack's id.</param>
/// <param name="Cause">The first dependency that was missing when the pack dropped out.</param>
/// <param name="Missing">Every dependency missing once nothing more drops out, in the order the pack names them.</param>
public sealed record ModLack(string Id, string Cause, IReadOnlyList<string> Missing);
