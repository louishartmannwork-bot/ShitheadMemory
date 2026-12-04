using System.Collections.Generic;
using UnityEngine;

public class EnemyHandZone : MonoBehaviour
{
    public static EnemyHandZone Instance { get; private set; }

    [Header("Layout")]
    [SerializeField] private Transform enemyHandAnchor;
    [SerializeField] private float cardSpacing = 0.5f;
    [SerializeField] private float maxHandWidth = 4.0f;
    [SerializeField] private float baseHeightY = 0.8f;
    [SerializeField] private float baseZPos = 2.5f;
    [SerializeField] private float layerOffsetY = 0.015f;
    [SerializeField] private float smoothSpeed = 12f;

    [Header("Orientation")]
    [Tooltip("Tilt angle around X (try -75 or -90 if 75 tilts the wrong way).")]
    [SerializeField] private float baseXAngle = -75f;

    [Tooltip("Base Y yaw angle for the enemy hand.")]
    [SerializeField] private float baseYAngle = 0f;

    [Tooltip("Z-axis rotation offset applied when isFaceDown is false (matching PlayerHandZone).")]
    [SerializeField] private float faceUpOffsetZ = 180f;

    private Vector3 _defaultCardScale = Vector3.one;
    private CardManager _subscribedCardManager;
    private readonly HashSet<string> _managedCardIds = new HashSet<string>();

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
        EnsureCardManagerSubscription();
    }

    private void Start()
    {
        EnsureCardManagerSubscription();
    }

    private void Update()
    {
        if (_subscribedCardManager != CardManager.Instance)
        {
            EnsureCardManagerSubscription();
        }

        if (CardManager.Instance == null) return;

        List<CardManager.CardRecord> handCards = CardManager.Instance.GetCardsInLocation(CardLocation.EnemyHand);
        if (handCards == null || handCards.Count == 0) return;

        float spread = cardSpacing;
        if (handCards.Count > 1)
        {
            float totalWidth = (handCards.Count - 1) * cardSpacing;
            if (totalWidth > maxHandWidth)
            {
                spread = maxHandWidth / (handCards.Count - 1);
            }
        }

        float dt = Time.deltaTime * smoothSpeed;

        for (int i = 0; i < handCards.Count; i++)
        {
            CardManager.CardRecord record = handCards[i];
            if (record == null || record.viewObject == null) continue;

            GameObject cardObj = record.viewObject;
            float xPos = (i - (handCards.Count - 1) * 0.5f) * spread;
            float yPos = baseHeightY + (i * layerOffsetY);

            Vector3 targetPos = enemyHandAnchor != null
                ? enemyHandAnchor.position + enemyHandAnchor.TransformDirection(new Vector3(xPos, yPos, 0f))
                : new Vector3(xPos, yPos, baseZPos);

            float faceOffsetZ = record.isFaceDown ? 0f : faceUpOffsetZ;
            Quaternion baseRot = Quaternion.Euler(baseXAngle, baseYAngle, (xPos * 10f) + faceOffsetZ);
            Quaternion targetRot = enemyHandAnchor != null
                ? enemyHandAnchor.rotation * baseRot
                : baseRot;

            cardObj.transform.position = Vector3.Lerp(cardObj.transform.position, targetPos, dt);
            cardObj.transform.rotation = Quaternion.Slerp(cardObj.transform.rotation, targetRot, dt);
            cardObj.transform.localScale = Vector3.Lerp(cardObj.transform.localScale, _defaultCardScale, dt);
        }
    }

    private void OnDisable()
    {
        UnsubscribeCardManager();
    }

    private void EnsureCardManagerSubscription()
    {
        if (_subscribedCardManager == CardManager.Instance && _subscribedCardManager != null)
        {
            return;
        }

        UnsubscribeCardManager();

        if (CardManager.Instance != null)
        {
            _subscribedCardManager = CardManager.Instance;
            _subscribedCardManager.OnCardMoved += HandleCardMoved;
        }
    }

    private void UnsubscribeCardManager()
    {
        if (_subscribedCardManager != null)
        {
            _subscribedCardManager.OnCardMoved -= HandleCardMoved;
            _subscribedCardManager = null;
        }
    }

    private void HandleCardMoved(CardManager.CardRecord record, CardLocation oldLoc, CardLocation newLoc)
    {
        if (record == null) return;

        if (newLoc == CardLocation.EnemyHand)
        {
            _managedCardIds.Add(record.cardId);
            FreezeCardForHand(record.viewObject);
        }
        else if (oldLoc == CardLocation.EnemyHand)
        {
            _managedCardIds.Remove(record.cardId);
        }
    }

    private void FreezeCardForHand(GameObject cardObj)
    {
        if (cardObj == null) return;

        cardObj.transform.SetParent(null);

        s_CardSettler settler = cardObj.GetComponent<s_CardSettler>();
        settler?.CancelSettling();

        Rigidbody rb = cardObj.GetComponent<Rigidbody>();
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
    }

    public void SetDefaultCardScale(Vector3 scale)
    {
        _defaultCardScale = scale;
    }
}