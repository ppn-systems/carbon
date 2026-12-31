// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Abstractions.Chat;
using Carbon.Contracts.Social.Notices;
using Microsoft.Extensions.Logging;

namespace Carbon.Application.Chat.Notices;

/// <summary>Hands an Accept/Decline answer to the feature that made the offer (ADR-058).</summary>
public sealed class OfferAnswers : IOfferAnswers
{
    private readonly ChatOffers _offers;
    private readonly SystemNotices _notices;
    private readonly ILogger _logger;

    internal OfferAnswers(ChatOffers offers, SystemNotices notices, ILogger logger)
    {
        _offers = offers;
        _notices = notices;
        _logger = logger;
    }

    /// <inheritdoc/>
    public void Answer(ulong connectionId, uint noticeId, bool accept)
    {
        if (!_offers.TryTake(connectionId, noticeId, out ChatOffer? offer))
        {
            _notices.Notify(connectionId, SystemNoticeKind.OfferExpired);
            return;
        }

        try
        {
            offer.OnAnswer(accept);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            if (_logger.IsEnabled(LogLevel.Warning))
            {
                _logger.LogWarning(ex, "System notice answer handler failed ({Kind}).", offer.Kind);
            }
        }
    }
}
