using System;
using UnityEngine;
using UCGS;

public class RuleManager : MonoBehaviour
{
    public static RuleManager Instance { get; private set; }

    public event Action<CardManager.CardRecord, Card> OnValidPlay;
    public event Action<CardManager.CardRecord, Card, string> OnInvalidPlay;

    private PlayPileZone _subscribedPile;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
    }

    private void OnEnable()
    {
        EnsureSubscribed();
    }

    private void Start()
    {
        EnsureSubscribed();
    }

    private void Update()
    {
        if (_subscribedPile != PlayPileZone.Instance)
        {
            EnsureSubscribed();
        }
    }

    private void OnDisable()
    {
        Unsubscribe();
    }

    private void EnsureSubscribed()
    {
        if (_subscribedPile == PlayPileZone.Instance && _subscribedPile != null)
        {
            return;
        }

        Unsubscribe();

        if (PlayPileZone.Instance != null)
        {
            _subscribedPile = PlayPileZone.Instance;
            _subscribedPile.OnCardPlayedToPile += HandleCardPlayedToPile;
        }
    }

    private void Unsubscribe()
    {
        if (_subscribedPile != null)
        {
            _subscribedPile.OnCardPlayedToPile -= HandleCardPlayedToPile;
            _subscribedPile = null;
        }
    }

    private void HandleCardPlayedToPile(CardManager.CardRecord playedRecord)
    {
        if (playedRecord == null || playedRecord.data == null) return;

        Card previousTopCard = GetPreviousTopCard(playedRecord);

        if (IsMoveValid(playedRecord.data, previousTopCard, out string reason))
        {
            Debug.Log($"[RuleManager] Move legal: {playedRecord.cardId} ({playedRecord.data.value} of {playedRecord.data.suit})");
            OnValidPlay?.Invoke(playedRecord, previousTopCard);
        }
        else
        {
            Debug.Log($"[RuleManager] Move illegal ({playedRecord.cardId}): {reason}");
            OnInvalidPlay?.Invoke(playedRecord, previousTopCard, reason);
        }
    }

    public bool IsMoveValid(Card playedCard, Card topCard, out string invalidReason)
    {
        invalidReason = string.Empty;

        if (playedCard == null)
        {
            invalidReason = "Missing card data.";
            return false;
        }

        if (topCard == null)
        {
            return true;
        }

        int playedRank = (int)playedCard.value;
        int topRank = (int)topCard.value;

        if (playedRank >= topRank)
        {
            invalidReason = $"Must play lower than {topCard.value} ({topRank}) of {topCard.suit}, got {playedCard.value} ({playedRank}) of {playedCard.suit}.";
            return false;
        }

        return true;
    }

    private Card GetPreviousTopCard(CardManager.CardRecord currentRecord)
    {
        if (PlayPileZone.Instance == null) return null;

        var discardCards = PlayPileZone.Instance.GetDiscardCards();
        for (int i = discardCards.Count - 1; i >= 0; i--)
        {
            Card candidate = discardCards[i];
            if (candidate != null && candidate != currentRecord.data)
            {
                return candidate;
            }
        }

        return null;
    }
}