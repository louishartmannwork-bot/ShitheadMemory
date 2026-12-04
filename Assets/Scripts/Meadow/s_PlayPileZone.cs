using System;
using System.Collections.Generic;
using UnityEngine;
using UCGS;

public class PlayPileZone : MonoBehaviour
{
    public static PlayPileZone Instance { get; private set; }

    public event Action<CardManager.CardRecord> OnCardPlayedToPile;

    private readonly List<CardManager.CardRecord> _discardOrder = new List<CardManager.CardRecord>();

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
    }
    private bool _isSubscribedToCardManager;

    private void OnEnable()
    {
        TrySubscribeToCardManager();
    }

    private void Start()
    {
        TrySubscribeToCardManager();
    }

    private void OnDisable()
    {
        if (_isSubscribedToCardManager && CardManager.Instance != null)
        {
            CardManager.Instance.OnCardMoved -= HandleCardMoved;
        }
        _isSubscribedToCardManager = false;
    }

    private void TrySubscribeToCardManager()
    {
        if (_isSubscribedToCardManager || CardManager.Instance == null) return;

        CardManager.Instance.OnCardMoved += HandleCardMoved;
        _isSubscribedToCardManager = true;
    }

    private void HandleCardMoved(CardManager.CardRecord record, CardLocation oldLoc, CardLocation newLoc)
    {
        Debug.Log($"[PlayPileZone] OnCardMoved: id={record?.cardId}, {oldLoc} -> {newLoc}, active={gameObject.activeInHierarchy}");
        if (record == null) return;

        if (newLoc == CardLocation.PlayPile)
        {
            _discardOrder.Remove(record);
            _discardOrder.Add(record);

            ReleaseCardWithPhysics(record.viewObject);
            OnCardPlayedToPile?.Invoke(record);
        }
        else if (oldLoc == CardLocation.PlayPile)
        {
            _discardOrder.Remove(record);
        }
    }

    private void ReleaseCardWithPhysics(GameObject cardObj)
    {
        if (cardObj == null) return;

        cardObj.transform.SetParent(null);

        Rigidbody rb = cardObj.GetComponent<Rigidbody>();
        if (rb != null)
        {
            rb.isKinematic = false;
            rb.useGravity = true;
            rb.WakeUp();
        }

        s_CardSettler settler = cardObj.GetComponent<s_CardSettler>();
        settler?.BeginSettling();
    }

    public Card GetTopCard()
    {
        for (int i = _discardOrder.Count - 1; i >= 0; i--)
        {
            if (_discardOrder[i].location == CardLocation.PlayPile)
            {
                return _discardOrder[i].data;
            }
        }
        return null;
    }

    public List<Card> GetDiscardCards()
    {
        List<Card> result = new List<Card>();
        for (int i = 0; i < _discardOrder.Count; i++)
        {
            if (_discardOrder[i].location == CardLocation.PlayPile && _discardOrder[i].data != null)
            {
                result.Add(_discardOrder[i].data);
            }
        }
        return result;
    }
}