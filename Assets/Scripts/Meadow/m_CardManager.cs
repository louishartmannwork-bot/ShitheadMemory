using System;
using System.Collections;
using System.Collections.Generic;
using UCGS;
using UnityEngine;

public enum CardLocation
{
    Deck,
    PlayPile,
    Burned,
    PlayerHand,
    EnemyHand,
    PlayerPile,
    EnemyPile,
    Dragged,
    Table
}

public class CardManager : MonoBehaviour
{
    public static CardManager Instance { get; private set; }

    [Serializable]
    public class CardRecord
    {
        public string cardId;
        public Card data;
        public GameObject viewObject;
        public CardLocation location;
        public CardLocation previousLocation;
        public bool isFaceDown = true;
    }

    public event Action<CardRecord, CardLocation, CardLocation> OnCardMoved;

    [SerializeField] private List<CardRecord> allCards = new List<CardRecord>();
    private readonly Dictionary<string, CardRecord> _byId = new Dictionary<string, CardRecord>();
    private readonly Dictionary<GameObject, CardRecord> _byObject = new Dictionary<GameObject, CardRecord>();
    private readonly List<string> _deckOrder = new List<string>();

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
    }

    public void ClearAllCards()
    {
        foreach (CardRecord record in allCards)
        {
            if (record.viewObject != null)
            {
                Destroy(record.viewObject);
            }
        }
        allCards.Clear();
        _byId.Clear();
        _byObject.Clear();
        _deckOrder.Clear();
    }

    public void RegisterCard(string cardId, Card data, GameObject viewObject, CardLocation startLocation)
    {
        if (string.IsNullOrEmpty(cardId) || viewObject == null || _byId.ContainsKey(cardId)) return;

        CardRecord record = new CardRecord
        {
            cardId = cardId,
            data = data,
            viewObject = viewObject,
            location = startLocation,
            previousLocation = startLocation
        };

        allCards.Add(record);
        _byId[cardId] = record;
        _byObject[viewObject] = record;

        if (startLocation == CardLocation.Deck)
        {
            _deckOrder.Add(cardId);
        }

        DraggableCard draggable = viewObject.GetComponent<DraggableCard>();
        if (draggable != null)
        {
            draggable.SetCardId(cardId);
        }
    }

    public bool TryGetRecord(string cardId, out CardRecord record) => _byId.TryGetValue(cardId, out record);
    public bool TryGetRecord(GameObject cardObj, out CardRecord record) => _byObject.TryGetValue(cardObj, out record);

    public void SetFaceDown(string cardId, bool faceDown)
    {
        if (_byId.TryGetValue(cardId, out CardRecord record))
        {
            record.isFaceDown = faceDown;
        }
    }

    public bool IsFaceDown(string cardId)
    {
        return _byId.TryGetValue(cardId, out CardRecord record) && record.isFaceDown;
    }

    public bool TryGetLocation(string cardId, out CardLocation location)
    {
        if (_byId.TryGetValue(cardId, out CardRecord record))
        {
            location = record.location;
            return true;
        }
        location = default;
        return false;
    }

    public bool MoveCard(string cardId, CardLocation newLocation)
    {
        if (!_byId.TryGetValue(cardId, out CardRecord record)) return false;

        CardLocation oldLocation = record.location;
        if (oldLocation == newLocation) return false;

        if (oldLocation == CardLocation.Deck)
        {
            _deckOrder.Remove(cardId);
        }

        record.previousLocation = oldLocation;
        record.location = newLocation;

        if (newLocation == CardLocation.Deck && !_deckOrder.Contains(cardId))
        {
            _deckOrder.Add(cardId);
        }

        OnCardMoved?.Invoke(record, oldLocation, newLocation);
        return true;
    }

    public bool TryDrawTopDeckCard(CardLocation destination, out CardRecord drawnRecord)
    {
        drawnRecord = null;

        while (_deckOrder.Count > 0)
        {
            string topId = _deckOrder[0];
            _deckOrder.RemoveAt(0);

            if (_byId.TryGetValue(topId, out CardRecord record) &&
                record.location == CardLocation.Deck &&
                record.viewObject != null)
            {
                drawnRecord = record;
                MoveCard(topId, destination);
                return true;
            }
        }

        return false;
    }

    public bool HasDeckCards()
    {
        for (int i = 0; i < _deckOrder.Count; i++)
        {
            if (_byId.TryGetValue(_deckOrder[i], out CardRecord record) &&
                record.location == CardLocation.Deck &&
                record.viewObject != null)
            {
                return true;
            }
        }
        return false;
    }

    public List<CardRecord> GetCardsInLocation(CardLocation targetLocation)
    {
        List<CardRecord> list = new List<CardRecord>();
        for (int i = 0; i < allCards.Count; i++)
        {
            CardRecord r = allCards[i];
            if (r.viewObject != null && r.location == targetLocation)
            {
                list.Add(r);
            }
        }
        return list;
    }

    public int GetCountInLocation(CardLocation targetLocation)
    {
        int count = 0;
        for (int i = 0; i < allCards.Count; i++)
        {
            CardRecord r = allCards[i];
            if (r.viewObject != null && r.location == targetLocation)
            {
                count++;
            }
        }
        return count;
    }

    private void OnEnable()
    {
        OnCardMoved += HandleCardFaceStateOnMove;
    }

    private void OnDisable()
    {
        OnCardMoved -= HandleCardFaceStateOnMove;
    }

    private void HandleCardFaceStateOnMove(CardRecord record, CardLocation oldLoc, CardLocation newLoc)
    {
        if (record == null || record.viewObject == null) return;

        bool enteringHand = (newLoc == CardLocation.PlayerHand || newLoc == CardLocation.EnemyHand)
                         && oldLoc != CardLocation.PlayerHand
                         && oldLoc != CardLocation.EnemyHand;

        if (!enteringHand || !record.isFaceDown) return;

        CardAnimator animator = record.viewObject.GetComponent<CardAnimator>();
        if (animator != null)
        {
            animator.FlipToFaceUp(record.cardId);
        }
        else
        {
            SetFaceDown(record.cardId, false);
        }
    }
}