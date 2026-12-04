using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(Collider))]
public class PlayerHandZone : MonoBehaviour
{
    public static PlayerHandZone Instance { get; private set; }

    [Header("Hand Layout")]
    [Tooltip("Spacing between cards held in the player's hand.")]
    [SerializeField] private float cardSpacing = 0.35f;

    [Tooltip("Height above the hand zone anchor where held cards sit.")]
    [SerializeField] private float handHeightOffset = 0.05f;

    [Tooltip("How fast cards lerp into their hand slots.")]
    [SerializeField] private float arrangeSpeed = 12f;

    private readonly HashSet<DraggableCard> _overlappingCards = new HashSet<DraggableCard>();
    private readonly List<DraggableCard> _handCards = new List<DraggableCard>();

    private Vector3 _defaultCardScale = Vector3.one;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;

        Collider col = GetComponent<Collider>();
        col.isTrigger = true;
    }

    private void Start()
    {
        if (CardManager.Instance != null)
        {
            CardManager.Instance.OnCardMoved -= HandleCardMoved;
            CardManager.Instance.OnCardMoved += HandleCardMoved;
        }
    }

    private void OnEnable()
    {
        if (CardManager.Instance != null)
        {
            CardManager.Instance.OnCardMoved += HandleCardMoved;
        }
    }

    private void OnDisable()
    {
        if (CardManager.Instance != null)
        {
            CardManager.Instance.OnCardMoved -= HandleCardMoved;
        }
    }

    private void HandleCardMoved(CardManager.CardRecord record, CardLocation oldLoc, CardLocation newLoc)
    {
        if (record == null || record.viewObject == null) return;

        DraggableCard draggable = record.viewObject.GetComponent<DraggableCard>();

        if (oldLoc == CardLocation.PlayerHand && newLoc != CardLocation.PlayerHand)
        {
            RemoveCardFromHand(draggable);
        }

        if (newLoc == CardLocation.PlayerHand)
        {
            AddCardToHand(draggable);
        }
    }

    private void Update()
    {
        ArrangeHandCards();
    }

    private string _hoveredCardId;

    public void SetHoveredCard(string cardId)
    {
        _hoveredCardId = cardId;
    }

    public void ClearHoveredCard(string cardId)
    {
        if (_hoveredCardId == cardId)
        {
            _hoveredCardId = null;
        }
    }

    public bool IsCardOverHand(DraggableCard card)
    {
        if (card == null) return false;
        if (_overlappingCards.Contains(card)) return true;

        Collider zoneCol = GetComponent<Collider>();
        if (zoneCol != null)
        {
            Bounds expandedBounds = zoneCol.bounds;
            expandedBounds.Expand(new Vector3(0.05f, 0.25f, 0.05f));
            return expandedBounds.Contains(card.transform.position);
        }

        return false;
    }

    public void AddCardToHand(DraggableCard card)
    {
        if (card == null) return;

        if (!_handCards.Contains(card))
        {
            _handCards.Add(card);
        }

        Rigidbody rb = card.GetComponent<Rigidbody>();
        if (rb != null)
        {
            if (!rb.isKinematic)
            {
                rb.linearVelocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
            }

            rb.isKinematic = true;
            rb.useGravity = false;
        }

        s_CardSettler settler = card.GetComponent<s_CardSettler>();
        if (settler != null)
        {
            settler.CancelSettling();
        }
    }

    public void RemoveCardFromHand(DraggableCard card)
    {
        if (card == null) return;
        _handCards.Remove(card);
    }

    private void ArrangeHandCards()
    {
        for (int i = _handCards.Count - 1; i >= 0; i--)
        {
            DraggableCard c = _handCards[i];
            if (c == null || c.IsDragging) continue;

            if (CardManager.Instance != null &&
                CardManager.Instance.TryGetLocation(c.CardId, out CardLocation loc) &&
                loc != CardLocation.PlayerHand)
            {
                _handCards.RemoveAt(i);
            }
        }

        int count = _handCards.Count;
        if (count == 0) return;

        float totalWidth = (count - 1) * cardSpacing;
        float startX = -totalWidth * 0.5f;

        for (int i = 0; i < count; i++)
        {
            DraggableCard card = _handCards[i];
            if (card == null || card.IsDragging) continue;

            Vector3 localSlotPos = new Vector3(
                startX + i * cardSpacing,
                handHeightOffset,
                0f
            );

            Vector3 worldTargetPos = transform.TransformPoint(localSlotPos);

            bool isFaceDown = CardManager.Instance != null &&
                              !string.IsNullOrEmpty(card.CardId) &&
                              CardManager.Instance.IsFaceDown(card.CardId);

            Quaternion faceOffset = isFaceDown ? Quaternion.identity : Quaternion.Euler(180f, 0f, 0f);
            Quaternion worldTargetRot = transform.rotation * faceOffset;

            CardAnimator anim = card.GetComponent<CardAnimator>();
            bool isFlipping = anim != null && anim.IsFlipping;

            card.transform.position = Vector3.Lerp(
                card.transform.position,
                worldTargetPos,
                Time.deltaTime * arrangeSpeed
            );

            if (!isFlipping)
            {
                card.transform.rotation = Quaternion.Slerp(
                    card.transform.rotation,
                    worldTargetRot,
                    Time.deltaTime * arrangeSpeed
                );
            }
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        DraggableCard card = other.GetComponentInParent<DraggableCard>();
        if (card != null)
        {
            _overlappingCards.Add(card);
        }
    }

    private void OnTriggerExit(Collider other)
    {
        DraggableCard card = other.GetComponentInParent<DraggableCard>();
        if (card != null)
        {
            _overlappingCards.Remove(card);
        }
    }
    public void SetDefaultCardScale(Vector3 scale)
    {
        _defaultCardScale = scale;
    }
}
