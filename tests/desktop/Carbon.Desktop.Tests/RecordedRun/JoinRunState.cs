// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Numerics;
using System.Text;
using Carbon.Desktop.Abstractions.Events;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Networking.Session;

namespace Carbon.Desktop.Tests.RecordedRun;

/// <summary>
/// Everything a parting may forget, filled before a step and written down after it: what of the list of prompt 326 is
/// still kept, and every session of <see cref="CharacterChangeTests"/>. It reads by reflection, so it is the one place of
/// the run that knows where each thing is kept.
/// </summary>
internal sealed class JoinRunState(MultiplayerSession session, JoinRunFeatures features)
{
    private const long ChunkKey = 987_654L;
    private const ushort WaitingSkill = 7;

    private readonly Dictionary<string, object?> _fresh =
        CharacterChangeTests.s_holdings.ToDictionary(static h => h.Key, h => h.Value.Read(session), StringComparer.Ordinal);

    private readonly Dictionary<string, object?> _filled = new(StringComparer.Ordinal);
    private int _generation;

    /// <summary>Fills everything.</summary>
    public void Fill()
    {
        foreach ((string name, CharacterChangeTests.Holding holding) in CharacterChangeTests.s_holdings)
        {
            holding.Fill(session);
            _filled[name] = holding.Read(session);
        }

        JoinRunPushes.Fill(features);
        session.SetLockedTarget(JoinRunPushes.Other);

        SessionFeedback feedback = session.Feedback;
        feedback.Combat.Add(new CombatFeedbackEvent(Vector2.One, 4f, IsCritical: false, IsHeal: false));
        feedback.StrikeImpacts.Add(default);
        feedback.PropImpacts.Add(default);
        feedback.ItemBreaks.Add(default);
        feedback.Vfx.Add(default);
        feedback.Notify(HudNotice.Info("filled"));

        object fetch = JoinRunFeatures.Field(session, "_chunkFetch");
        Call(JoinRunFeatures.Field(fetch, "Requests"), "Received", ChunkKey, 7U);
        session.ReplicatedWorld.Changed.AddWhole(900, 900);
        object movement = JoinRunFeatures.Field(session, "_movement");
        Call(JoinRunFeatures.Field(JoinRunFeatures.Field(movement, "_replay"), "Reconciler"), "RecordPredictedTick", Activator.CreateInstance<Carbon.Prediction.Reconciliation.PredictedTickRecord>());
        Call(JoinRunFeatures.Field(session, "_correction"), "Set", 3U, new Vector2(5f, 5f), Vector2.Zero);
        object chest = JoinRunFeatures.Field(session, "_chest");
        System.Reflection.FieldInfo watching = chest.GetType().GetField("_watching", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
        watching.SetValue(chest, Enum.ToObject(watching.FieldType, 1));
        _generation = session.ReplicatedWorld.Generation;
    }

    /// <summary>Writes down what is kept.</summary>
    public void Write(StringBuilder text, string step)
    {
        _ = text.Append("== ").Append(step).Append('\n');
        object world = session.ReplicatedWorld;
        object entities = JoinRunFeatures.Field(world, "Entities");
        object target = JoinRunFeatures.Field(entities, "Target");
        this.Line(text, "figures", JoinRunFeatures.Field(entities, "Count"),
            "deaths", JoinRunFeatures.Field(JoinRunFeatures.Field(entities, "_dying"), "_count"),
            "target", JoinRunFeatures.Field(target, "NetworkId"));
        object local = JoinRunFeatures.Field(session, "_local");
        this.Line(text, "purse", $"{session.LocalPlayerGold}/{session.LocalPlayerDiamonds}",
            "walletNumber", JoinRunFeatures.Field(JoinRunFeatures.Field(local, "Purse"), "WalletSequence"),
            "needs", $"{Number(session.Needs.Food)}/{Number(session.Needs.Rest)}");
        this.Line(text, "health", Number(session.LocalPlayerHealth), "power", session.LocalPlayerPower,
            "wait", Number(session.Waits.Cooldown(WaitingSkill)), "lock", Number(session.Waits.LockRemaining));
        object fetch = JoinRunFeatures.Field(session, "_chunkFetch");
        object movement = JoinRunFeatures.Field(session, "_movement");
        this.Line(text, "generation", session.ReplicatedWorld.Generation - _generation,
            "chunkRequests", Call(JoinRunFeatures.Field(fetch, "Requests"), "KnownRevision", ChunkKey),
            "changedChunk", session.ReplicatedWorld.Changed.Whole.Contains((900, 900)),
            "predicted", JoinRunFeatures.Field(JoinRunFeatures.Field(JoinRunFeatures.Field(movement, "_replay"), "Reconciler"), "BufferedTickCount"),
            "correction", JoinRunFeatures.Field(JoinRunFeatures.Field(session, "_correction"), "IsPending"));
        SessionFeedback feedback = session.Feedback;
        this.Line(text, "numbers", feedback.Combat.Count, "impacts", feedback.StrikeImpacts.Count + feedback.PropImpacts.Count,
            "broken", feedback.ItemBreaks.Count, "sheets", feedback.Vfx.Count);
        this.Line(text, "notices", string.Join(" | ", feedback.Notices.Select(static n => n.Text)));
        this.Line(text, "bag", session.GetInventorySlot(0).ItemId,
            "world", $"{session.WorldId}/{session.GeneratorKind}", "ready", session.IsReady,
            "chestWatch", JoinRunFeatures.Field(JoinRunFeatures.Field(session, "_chest"), "_watching"));

        List<string> gone = [];
        List<string> changed = [];
        foreach ((string name, CharacterChangeTests.Holding holding) in CharacterChangeTests.s_holdings)
        {
            object? now = holding.Read(session);
            if (!Equals(now, _filled.GetValueOrDefault(name)))
            {
                (Equals(now, _fresh[name]) ? gone : changed).Add(name);
            }
        }

        this.Line(text, "forgotten", string.Join(' ', gone));
        this.Line(text, "changed", string.Join(' ', changed));
    }

    private void Line(StringBuilder text, params object?[] pairs)
    {
        if (pairs.Length == 2)
        {
            _ = text.Append(pairs[0]).Append(' ').Append(pairs[1]).Append('\n');
            return;
        }

        for (int i = 0; i < pairs.Length; i += 2)
        {
            _ = text.Append(i == 0 ? string.Empty : " ").Append(pairs[i]).Append(' ').Append(Convert.ToString(pairs[i + 1], CultureInfo.InvariantCulture));
        }

        _ = text.Append('\n');
    }

    private static string Number(float value) => Math.Round(value, 2).ToString("0.##", CultureInfo.InvariantCulture);

    private static object? Call(object target, string method, params object[] arguments) => target.GetType()
        .GetMethod(method, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic)!
        .Invoke(target, arguments);
}
