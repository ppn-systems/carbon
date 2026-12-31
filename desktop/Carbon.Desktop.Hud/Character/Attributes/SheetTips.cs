// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Entities.Growth;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Hud.Common;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Progression.Characters;
using Carbon.Progression.Config;

namespace Carbon.Desktop.Hud.Character.Attributes;

/// <summary>
/// What a part of the sheet says when the pointer or the keyboard rests on it. Every number is the synced rules' and the
/// hero's; the line is written again only when one of them changes.
/// </summary>
internal sealed class SheetTips
{
    private readonly PotentialHeader _potential;
    private readonly CachedLabel<Key> _text = new();
    private readonly Func<Key, string> _write;
    private readonly PowerWayTip _way = new();

    public SheetTips(PotentialHeader potential)
    {
        _potential = potential;
        _write = key => Write(in key, _way);
    }

    /// <summary>Gets what <paramref name="mouse"/> rests on.</summary>
    public SheetTipTarget At(BitmapFont font, IWorldCombatView combat, in CharacterSheetLayout layout, Vector2? mouse)
    {
        if (mouse is not { } at || combat.Progression?.Current is null)
        {
            return default;
        }

        SheetTipTarget target = this.Find(font, combat, in layout, at);
        return target.Kind == SheetTipKind.None ? default : target with { Anchor = Beside(in layout, target.Anchor) };
    }

    // A tip hangs beside the window, level with what it speaks of, so that it covers none of the values it explains.
    private static RectangleF Beside(in CharacterSheetLayout layout, in RectangleF part) =>
        new(layout.Window.Ox, part.Y, layout.Window.PanelW, part.Height);

    private SheetTipTarget Find(BitmapFont font, IWorldCombatView combat, in CharacterSheetLayout layout, Vector2 at)
    {
        for (int i = 0; i < SheetValues.All.Length; i++)
        {
            RectangleF row = layout.ValueRow(i);
            if (row.Contains(at))
            {
                return new SheetTipTarget(SheetTipKind.Value, i, row);
            }
        }

        for (int i = 0; i < CharacterStatsPreview.Attributes.Length; i++)
        {
            RectangleF row = layout.AttributeRow(i);
            if (row.Contains(at))
            {
                return new SheetTipTarget(SheetTipKind.Attribute, i, row);
            }
        }

        RectangleF number = _potential.Number(font, combat, in layout);
        if (number.Contains(at))
        {
            return new SheetTipTarget(SheetTipKind.Potential, 0, number);
        }

        RectangleF gauge = layout.Gauge;
        RectangleF way = new(layout.Well.X, gauge.Y - 4f, gauge.Right - layout.Well.X, gauge.Height + 8f);
        return way.Contains(at) ? new SheetTipTarget(SheetTipKind.Power, 0, way) : default;
    }

    /// <summary>Gets the tip of <paramref name="target"/>; empty when there is none.</summary>
    public string Text(IWorldCombatView combat, CharacterStatsPreview preview, in SheetTipTarget target)
    {
        ArgumentNullException.ThrowIfNull(preview);
        if (target.Kind == SheetTipKind.None || preview.Config is not { } config)
        {
            return string.Empty;
        }

        uint points = target.Kind == SheetTipKind.Attribute ? combat.Growth.GetAttributePoints(CharacterStatsPreview.Attributes[target.Index]) : 0U;
        Key key = new(
            target.Kind, target.Index, preview.Current, preview.Level, config, points, combat.LocalPlayerPotential, combat.LocalPlayerPower, GameText.Current.Version);
        return _text.Get(key, _write);
    }

    private static string Write(in Key k, PowerWayTip way) => k.Kind switch
    {
        SheetTipKind.Value => SheetValues.All[k.Index].Tip(new SheetReading(k.Stats, k.Config, k.Level)),
        SheetTipKind.Attribute => Attribute(in k),
        SheetTipKind.Potential => GameText.Format("character.potential_exact", new TextArg("tn", k.Potential)),
        SheetTipKind.Power => way.Text(k.Power, k.Config),
        SheetTipKind.None or _ => string.Empty,
    };

    // What one point gives, what the spent ones gave, and the realm that lets the attribute go further.
    private static string Attribute(in Key k)
    {
        PrimaryAttributeId attribute = CharacterStatsPreview.Attributes[k.Index];
        if (k.Config.Attributes.Get(attribute) is not { } block)
        {
            return StatText.NameOf(attribute);
        }

        string text = GameText.Format("stat.tip_point", new TextArg("gain", StatText.Gain(block)));
        text += "\n" + (k.Points == 0U
            ? GameText.Get("stat.tip_spent_none")
            : GameText.Format("stat.tip_spent", new TextArg("points", k.Points), new TextArg("gain", StatText.Gain(block, k.Points))));
        AttributeSteps steps = k.Config.AttributeSteps;
        uint max = steps.GetEffectiveMaxSteps(attribute, k.Power);

        // Asked as if every step were taken, so it names the next realm while some are still free.
        if (max == 0U || steps.ResolveRequiredRealmForMoreSteps(attribute, max, k.Power) is not { } realm)
        {
            return text;
        }

        uint further = steps.GetEffectiveMaxSteps(attribute, realm.MinPower);
        return text + "\n" + GameText.Format(
            further == 0U ? "stat.tip_realm_unlimited" : "stat.tip_realm",
            new TextArg("realm", GameText.PowerRealmName(realm.Code)),
            new TextArg("sm", realm.MinPower),
            new TextArg("max", further));
    }

    private readonly record struct Key(
        SheetTipKind Kind,
        int Index,
        DerivedCharacterStats Stats,
        int Level,
        ProgressionConfig Config,
        uint Points,
        ulong Potential,
        ulong Power,
        int Version);
}
