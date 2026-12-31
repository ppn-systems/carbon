// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Hud.Social.Invitations;

/// <summary>
/// The places of the invitation cards above the minimap: at most <see cref="Capacity"/> of them, in the order they came.
/// Both the drawing and the click ask it, so a click meets the card that is drawn. A card that leaves keeps its place
/// while it fades, and takes no click.
/// </summary>
internal sealed class InvitationStack
{
    public const int Capacity = 3;
    public const float EnterSeconds = 0.19f;
    public const float LeaveSeconds = 0.13f;

    private const float SlideUnits = 28f;
    private const int OfferLimit = 8;

    private readonly Invitation[] _offered = new Invitation[OfferLimit];
    private readonly Card[] _cards = new Card[Capacity];
    private readonly Card[] _next = new Card[Capacity];
    private int _offeredCount;

    /// <summary>Gets how many places are taken.</summary>
    public int Count { get; private set; }

    /// <summary>Gets how far the cards push the right-hand column down.</summary>
    public float ColumnInset => this.Count * InvitationLayout.Step;

    public Invitation this[int index] => _cards[index].Invitation;

    /// <summary>Gets whether the card at <paramref name="index"/> is on its way out.</summary>
    public bool IsLeaving(int index) => _cards[index].Leaving > 0f;

    /// <summary>Takes one invitation that waits in this frame.</summary>
    public void Offer(in Invitation invitation)
    {
        if (_offeredCount < OfferLimit)
        {
            _offered[_offeredCount++] = invitation;
        }
    }

    /// <summary>Puts what was offered into its places and moves the cards on by <paramref name="dt"/> seconds.</summary>
    public void Arrange(float dt)
    {
        int count = 0;

        // The cards that stay, or fade out where they are.
        for (int i = 0; i < this.Count; i++)
        {
            Card card = _cards[i];
            int at = this.IndexOfOffered(card.Invitation.Kind, card.Invitation.Key);
            if (at >= 0)
            {
                _next[count++] = new Card(_offered[at], MathF.Min(EnterSeconds, card.Age + dt), 0f);
                this.RemoveOffered(at);
            }
            else if (card.Leaving + dt < LeaveSeconds)
            {
                _next[count++] = card with { Leaving = card.Leaving + MathF.Max(dt, 0.0001f) };
            }
        }

        // The new ones take the places left, oldest first.
        while (count < Capacity && _offeredCount > 0)
        {
            int oldest = 0;
            for (int i = 1; i < _offeredCount; i++)
            {
                if (_offered[i].ArrivedAt < _offered[oldest].ArrivedAt)
                {
                    oldest = i;
                }
            }

            _next[count++] = new Card(_offered[oldest], 0f, 0f);
            this.RemoveOffered(oldest);
        }

        Sort(_next.AsSpan(0, count));
        _next.AsSpan(0, count).CopyTo(_cards);
        this.Count = count;
        _offeredCount = 0;
    }

    /// <summary>Forgets every card at once.</summary>
    public void Clear()
    {
        this.Count = 0;
        _offeredCount = 0;
    }

    /// <summary>Gets how much of the card at <paramref name="index"/> shows, 0 to 1.</summary>
    public float Opacity(int index)
    {
        Card card = _cards[index];
        return card.Leaving > 0f
            ? 1f - UiMotion.EaseInCubic(card.Leaving / LeaveSeconds)
            : Math.Clamp(card.Age / EnterSeconds, 0f, 1f);
    }

    /// <summary>Gets where the card at <paramref name="index"/> is drawn: its place, moved while it enters or leaves.</summary>
    public RectangleF DrawRect(int viewportWidth, int index, bool reduceMotion)
    {
        RectangleF place = InvitationLayout.Card(viewportWidth, index);
        if (reduceMotion)
        {
            return place;
        }

        Card card = _cards[index];
        float shift = card.Leaving > 0f
            ? UiMotion.EaseInCubic(card.Leaving / LeaveSeconds)
            : 1f - UiMotion.EaseOutBack(card.Age / EnterSeconds);
        return new RectangleF(place.X + MathF.Round(shift * SlideUnits), place.Y, place.Width, place.Height);
    }

    /// <summary>Finds the card and button under <paramref name="point"/> (canvas units).</summary>
    public InvitationHit HitTest(Vector2 point, int viewportWidth, out Invitation invitation)
    {
        for (int i = 0; i < this.Count; i++)
        {
            RectangleF card = InvitationLayout.Card(viewportWidth, i);
            if (_cards[i].Leaving > 0f || !card.Contains(point))
            {
                continue;
            }

            invitation = _cards[i].Invitation;
            if (InvitationLayout.Dismiss(in card).Contains(point))
            {
                return InvitationHit.Dismiss;
            }

            return !invitation.IsOwn && InvitationLayout.Accept(in card).Contains(point) ? InvitationHit.Accept : InvitationHit.Card;
        }

        invitation = default;
        return InvitationHit.None;
    }

    private static void Sort(Span<Card> cards)
    {
        for (int i = 1; i < cards.Length; i++)
        {
            Card card = cards[i];
            int j = i - 1;
            while (j >= 0 && cards[j].Invitation.ArrivedAt > card.Invitation.ArrivedAt)
            {
                cards[j + 1] = cards[j];
                j--;
            }

            cards[j + 1] = card;
        }
    }

    private int IndexOfOffered(InvitationKind kind, ulong key)
    {
        for (int i = 0; i < _offeredCount; i++)
        {
            if (_offered[i].Kind == kind && _offered[i].Key == key)
            {
                return i;
            }
        }

        return -1;
    }

    private void RemoveOffered(int index) => _offered[index] = _offered[--_offeredCount];

    private readonly record struct Card(Invitation Invitation, float Age, float Leaving);
}
