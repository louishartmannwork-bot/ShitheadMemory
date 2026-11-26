using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using ShitheadMemory;

public class PenaltyButton_3D : MonoBehaviour
{
    [Header("Ownership")]
    public bool isPlayer1Button = true;

    [Header("Button Press Motion")]
    [SerializeField] private Vector3 pressedLocalOffset = new Vector3(0f, -0.04f, 0f);
    [SerializeField] private float pressDuration = 0.08f;
    [SerializeField] private float releaseDuration = 0.14f;

    private Vector3 unpressedLocalPos;
    private Coroutine pressRoutine;
    private bool isAnimatingPress = false;

    private void Awake()
    {
        unpressedLocalPos = transform.localPosition;
    }

    public void OnPenaltyButtonClicked()
    {
        if (GameManager.Instance != null && !GameManager.Instance.IsInCardGamePhase) return;
        if (!isPlayer1Button) return;

        PlayButtonPress();
        TryTriggerPenalty();
    }

    private void OnMouseEnter()
    {
        if (GameManager.Instance != null && !GameManager.Instance.IsInCardGamePhase) return;
        if (TurnManager_3D.Instance != null && TurnManager_3D.Instance.IsPlayerTurn())
        {
            PlayerHandCursor_3D.Instance?.NotifyHoverEnter();
        }
    }

    private void OnMouseExit()
    {
        PlayerHandCursor_3D.Instance?.NotifyHoverExit();
    }

    private void TryTriggerPenalty()
    {
        if (RuleManager_3D.Instance == null) return;

        if (TurnManager_3D.Instance != null && !TurnManager_3D.Instance.IsPlayerTurn())
        {
            Debug.Log("Du bist gerade nicht am Zug!");
            return;
        }

        bool isDeckEmpty = RuleManager_3D.Instance.deckManager != null && !RuleManager_3D.Instance.deckManager.HasCards();
        bool hasPenaltyCards = RuleManager_3D.Instance.player1PenaltyPile.Count > 0;

        HandManager_3D handManager = HandManager_3D.Instance != null ? HandManager_3D.Instance : Object.FindAnyObjectByType<HandManager_3D>();
        int handCount = handManager != null ? handManager.GetPlayerHandCardData().Count : 0;
        List<Card> playerHand = handManager != null ? handManager.GetPlayerHandCardData() : new List<Card>();

        if (handCount < 3)
        {
            if (isDeckEmpty && !hasPenaltyCards)
            {
                List<Card> stuckLegalMoves = RuleManager_3D.Instance.GetLegalMoves(playerHand);
                if (stuckLegalMoves.Count == 0)
                {
                    RuleManager_3D.Instance.TriggerPenaltyClickAction();
                }
                else
                {
                    OpponentDialogueManager_3D.Instance?.ShowComplaint("Du hast noch gültige Karten auf der Hand!");
                }
                return;
            }
            else
            {
                OpponentDialogueManager_3D.Instance?.ShowComplaint("Zieh erst deine Karten nach!");
                return;
            }
        }

        if (handCount >= 3)
        {
            RuleManager_3D.Instance.TriggerPenaltyClickAction();
        }
    }

    public void PlayButtonPress()
    {
        if (isAnimatingPress) return;

        if (pressRoutine != null)
        {
            StopCoroutine(pressRoutine);
        }
        pressRoutine = StartCoroutine(PressAndReleaseRoutine());
    }

    private IEnumerator PressAndReleaseRoutine()
    {
        isAnimatingPress = true;
        Vector3 targetPos = unpressedLocalPos + pressedLocalOffset;

        float elapsed = 0f;
        while (elapsed < pressDuration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / pressDuration);
            float eased = 1f - Mathf.Pow(1f - t, 2f);
            transform.localPosition = Vector3.Lerp(unpressedLocalPos, targetPos, eased);
            yield return null;
        }
        transform.localPosition = targetPos;

        elapsed = 0f;
        while (elapsed < releaseDuration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / releaseDuration);
            float eased = 1f - Mathf.Pow(1f - t, 2f);
            transform.localPosition = Vector3.Lerp(targetPos, unpressedLocalPos, eased);
            yield return null;
        }

        transform.localPosition = unpressedLocalPos;
        isAnimatingPress = false;
        pressRoutine = null;
    }
}
