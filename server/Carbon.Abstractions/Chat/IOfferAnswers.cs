// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Abstractions.Chat;

/// <summary>A player's answers to system notice offers (ADR-058). Thread-safe.</summary>
public interface IOfferAnswers
{
    /// <summary>Hands an Accept/Decline answer to the feature that made the offer.</summary>
    /// <param name="connectionId">The answering player's connection.</param>
    /// <param name="noticeId">The offer's id.</param>
    /// <param name="accept"><see langword="true"/> for Accept.</param>
    void Answer(ulong connectionId, uint noticeId, bool accept);
}
