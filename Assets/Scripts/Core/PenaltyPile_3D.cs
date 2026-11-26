using ShitheadMemory;
using UnityEngine;

public class PenaltyPile_3D : MonoBehaviour
{
    [Header("Player Assignment")]
    public bool isPlayer1Pile = true;

    public void OnPenaltyPileClicked()
    {
        if (GameManager.Instance != null && !GameManager.Instance.IsInCardGamePhase) return;
        TryDrawFromPenalty();
    }

    private void OnMouseEnter()
    {
        if (GameManager.Instance != null && !GameManager.Instance.IsInCardGamePhase) return;

        if (isPlayer1Pile && RuleManager_3D.Instance != null && HandManager_3D.Instance != null)
        {
            bool isDeckEmpty = RuleManager_3D.Instance.deckManager != null && !RuleManager_3D.Instance.deckManager.HasCards();
            bool hasPenaltyCards = RuleManager_3D.Instance.player1PenaltyPile.Count > 0;
            int handCount = HandManager_3D.Instance.GetPlayerHandCardData().Count;

            if (isDeckEmpty && hasPenaltyCards && handCount < 3)
            {
                PlayerHandCursor_3D.Instance?.NotifyHoverEnter();
            }
        }
    }

    private void OnMouseExit()
    {
        PlayerHandCursor_3D.Instance?.NotifyHoverExit();
    }

    private void TryDrawFromPenalty()
    {
        if (RuleManager_3D.Instance == null) return;

        if (!isPlayer1Pile)
        {
            Debug.Log("Du kannst den Strafstapel des Gegners nicht anklicken!");
            return;
        }

        if (TurnManager_3D.Instance != null && !TurnManager_3D.Instance.IsPlayerTurn())
        {
            Debug.Log("Du bist gerade nicht am Zug!");
            return;
        }

        bool isDeckEmpty = RuleManager_3D.Instance.deckManager != null && !RuleManager_3D.Instance.deckManager.HasCards();
        bool hasPenaltyCards = RuleManager_3D.Instance.player1PenaltyPile.Count > 0;

        HandManager_3D handManager = HandManager_3D.Instance != null ? HandManager_3D.Instance : Object.FindAnyObjectByType<HandManager_3D>();
        int handCount = handManager != null ? handManager.GetPlayerHandCardData().Count : 0;

        if (handCount < 3 && isDeckEmpty && hasPenaltyCards)
        {
            handManager?.TryDrawCardOrFromPenalty();
        }
        else if (!isDeckEmpty)
        {
            Debug.Log("Bitte ziehe vom Hauptstapel nach! (Hand hat weniger als 3 Karten)");
        }
    }
}