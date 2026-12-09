// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Maps.Props;
using Carbon.Items.Catalog.Tools;

namespace Carbon.Application.World.Props;

/// <summary>The result of one tool strike on a prop.</summary>
/// <param name="Damaged">Whether the prop took the hit (false: blocked, e.g. tool tier too low).</param>
/// <param name="Prop">The prop after the strike (the untouched prop when not damaged).</param>
/// <param name="Revision">The chunk's delta revision after the strike.</param>
/// <param name="Evaluation">How the tool fared against the prop.</param>
internal readonly record struct PropStrikeOutcome(bool Damaged, MapProp Prop, uint Revision, PropStrikeEvaluation Evaluation);
