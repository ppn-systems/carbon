// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Abstractions.World.Sources;

/// <summary>One place or monster a material comes from.</summary>
/// <param name="Kind">What kind of source.</param>
/// <param name="Id">The config id of the source (see <see cref="ItemSourceKind"/>).</param>
/// <param name="NameKey">The locale key naming it.</param>
public readonly record struct ItemSource(ItemSourceKind Kind, string Id, string NameKey);
