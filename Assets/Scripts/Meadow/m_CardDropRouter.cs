using UnityEngine;

public class CardDropRouter : MonoBehaviour
{
    [Header("Drop Zones")]
    [Tooltip("Trigger or bounds collider defining the player's hand area.")]
    [SerializeField] private Collider playerHandBounds;

    [Tooltip("Fallback Z threshold if no hand collider is assigned (z < threshold = hand).")]
    [SerializeField] private float handMaxZ = -0.8f;

    [Tooltip("Center of the discard pile and radius for dropping onto it.")]
    [SerializeField] private Transform discardPileCenter;
    [SerializeField] private float discardDropRadius = 1.5f;

    private void OnEnable()
    {
        DraggableCard.OnAnyDragEnded += HandleCardReleased;
    }

    private void OnDisable()
    {
        DraggableCard.OnAnyDragEnded -= HandleCardReleased;
    }

    private void HandleCardReleased(DraggableCard card)
    {
        if (card == null || CardManager.Instance == null) return;

        Vector3 pos = card.transform.position;
        bool inHand = IsInsideHandZone(pos);
        bool onDiscard = IsOverDiscardPile(pos);

        if (inHand)
        {
            CardManager.Instance.MoveCard(card.CardId, CardLocation.PlayerHand);
            return;
        }

        if (onDiscard)
        {
            DropToTablePhysics(card, CardLocation.PlayPile);
            return;
        }

        DropToTablePhysics(card, CardLocation.Table);
    }

    private bool IsInsideHandZone(Vector3 worldPos)
    {
        if (playerHandBounds != null)
        {
            Bounds b = playerHandBounds.bounds;
            b.Expand(new Vector3(0.1f, 1.5f, 0.1f)); // Generous vertical tolerance while dragging at dragHeight
            return b.Contains(worldPos);
        }

        return worldPos.z < handMaxZ;
    }

    private bool IsOverDiscardPile(Vector3 worldPos)
    {
        if (discardPileCenter == null) return false;

        Vector2 cardXZ = new Vector2(worldPos.x, worldPos.z);
        Vector2 pileXZ = new Vector2(discardPileCenter.position.x, discardPileCenter.position.z);
        return Vector2.Distance(cardXZ, pileXZ) <= discardDropRadius;
    }

    private void DropToTablePhysics(DraggableCard card, CardLocation targetLocation)
    {
        if (CardManager.Instance != null && !string.IsNullOrEmpty(card.CardId))
        {
            CardManager.Instance.MoveCard(card.CardId, targetLocation);
        }

        Rigidbody rb = card.GetComponent<Rigidbody>();
        if (rb != null)
        {
            rb.isKinematic = false;
            rb.useGravity = true;
            rb.WakeUp();
        }

        s_CardSettler settler = card.GetComponent<s_CardSettler>();
        if (settler != null)
        {
            settler.BeginSettling();
        }
    }
}
