using System.Collections.Generic;
using UnityEngine;
using UCGS;

public class PenaltyPileZone : MonoBehaviour
{
    [SerializeField] private bool isPlayer1Penalty = true;
    [SerializeField] private Transform penaltyAnchor;
    [SerializeField] private float heightStep = 0.02f;

    private CardLocation TrackedLocation => isPlayer1Penalty ? CardLocation.PlayerPile : CardLocation.EnemyPile;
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
        if (newLoc == TrackedLocation && record.viewObject != null)
        {
            Transform anchor = penaltyAnchor != null ? penaltyAnchor : transform;
            int index = CardManager.Instance.GetCountInLocation(TrackedLocation);

            record.viewObject.transform.SetParent(anchor);
            record.viewObject.transform.position = anchor.position + new Vector3(
                Random.Range(-0.015f, 0.015f),
                index * heightStep,
                Random.Range(-0.015f, 0.015f)
            );
            record.viewObject.transform.rotation = anchor.rotation * Quaternion.Euler(180f, 0f, 0f);

            Rigidbody rb = record.viewObject.GetComponent<Rigidbody>();
            if (rb != null)
            {
                rb.isKinematic = true;
                rb.useGravity = false;
            }
        }
    }

    public List<Card> GetPenaltyCards()
    {
        List<Card> result = new List<Card>();
        if (CardManager.Instance == null) return result;

        foreach (CardManager.CardRecord record in CardManager.Instance.GetCardsInLocation(TrackedLocation))
        {
            if (record.data != null) result.Add(record.data);
        }
        return result;
    }

    public bool TryDrawTopPenaltyCard(CardLocation destination, out CardManager.CardRecord drawn)
    {
        drawn = null;
        if (CardManager.Instance == null) return false;

        List<CardManager.CardRecord> pile = CardManager.Instance.GetCardsInLocation(TrackedLocation);
        if (pile.Count == 0) return false;

        drawn = pile[pile.Count - 1];
        drawn.viewObject.transform.SetParent(null);
        return CardManager.Instance.MoveCard(drawn.cardId, destination);
    }
}