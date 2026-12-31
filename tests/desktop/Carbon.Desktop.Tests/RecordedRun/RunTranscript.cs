// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections;
using System.Globalization;
using System.Numerics;
using System.Reflection;
using System.Text;
using Carbon.Desktop.Abstractions.World.Activities;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Networking.Session;

namespace Carbon.Desktop.Tests.RecordedRun;

/// <summary>
/// What can be seen of the session after a step of the recorded run, as text. A value that is its type's default is left
/// out, and numbers are cut to three places so that the text is the same on every machine.
/// </summary>
internal sealed class RunTranscript(MultiplayerSession session)
{
    private readonly StringBuilder _text = new();

    public override string ToString() => _text.ToString();

    public void Write(string step)
    {
        _ = _text.Append("== ").Append(step).Append('\n');
        foreach (RemoteEntityView view in session.RemoteEntities)
        {
            this.Line("view", view);
        }

        DyingMonsterView[] dying = new DyingMonsterView[40];
        int count = session.CopyDyingMonstersTo(dying);
        for (int i = 0; i < count; i++)
        {
            _ = _text.Append("dying ").Append(dying[i].Entity.NetworkId).Append(' ');
            this.Value(dying[i].ElapsedSeconds);
            _ = _text.Append(" x ");
            this.Value(dying[i].Entity.Position);
            _ = _text.Append('\n');
        }

        _ = _text.Append("target ").Append(session.LockedTargetNetworkId).Append(" hp ");
        this.Value(session.LocalPlayerHealth);
        _ = _text.Append('/');
        this.Value(session.LocalPlayerMaxHealth);
        _ = _text.Append(" flash ");
        this.Value(session.Pose.HitFlashTimer);
        _ = _text.Append(" vignette ");
        this.Value(session.Pose.VignetteTimer);
        _ = _text.Append('\n');

        this.Drain("vfx", session.Feedback.Vfx);
        this.Drain("impact", session.Feedback.StrikeImpacts);
        this.Drain("number", session.Feedback.Combat);
        this.Drain("notice", session.Feedback.Notices);

        FireworkView[] fireworks = new FireworkView[8];
        int shown = session.Season.CopyFireworks(fireworks);
        for (int i = 0; i < shown; i++)
        {
            _ = _text.Append("firework ").Append(fireworks[i].Kind).Append(' ');
            this.Value(fireworks[i].Position);
            _ = _text.Append('\n');
        }
    }

    private void Drain(string name, IList queued)
    {
        foreach (object? entry in queued)
        {
            this.Line(name, entry);
        }

        queued.Clear();
    }

    private void Line(string name, object? value)
    {
        _ = _text.Append(name).Append(' ');
        this.Value(value);
        _ = _text.Append('\n');
    }

    private void Value(object? value)
    {
        switch (value)
        {
            case null:
                _ = _text.Append('-');
                break;
            case float number:
                _ = _text.Append(Math.Round(number, 3).ToString("0.###", CultureInfo.InvariantCulture));
                break;
            case double number:
                _ = _text.Append(Math.Round(number, 3).ToString("0.###", CultureInfo.InvariantCulture));
                break;
            case Vector2 vector:
                _ = _text.Append('(');
                this.Value(vector.X);
                _ = _text.Append(' ');
                this.Value(vector.Y);
                _ = _text.Append(')');
                break;
            case string or bool or Enum or byte or sbyte or short or ushort or int or uint or long or ulong:
                _ = _text.Append(Convert.ToString(value, CultureInfo.InvariantCulture));
                break;
            default:
                this.Members(value);
                break;
        }
    }

    private void Members(object value)
    {
        _ = _text.Append('{');
        foreach (PropertyInfo property in value.GetType().GetProperties(BindingFlags.Instance | BindingFlags.Public))
        {
            object? member = property.GetValue(value);
            if (member is null || property.GetIndexParameters().Length > 0 ||
                (property.PropertyType.IsValueType && member.Equals(Activator.CreateInstance(property.PropertyType))))
            {
                continue;
            }

            _ = _text.Append(property.Name).Append('=');
            this.Value(member);
            _ = _text.Append(' ');
        }

        _ = _text.Append('}');
    }
}
