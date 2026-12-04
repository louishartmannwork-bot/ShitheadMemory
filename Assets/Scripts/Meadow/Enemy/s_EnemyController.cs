using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UCGS;

public class s_EnemyController : MonoBehaviour
{
    public static s_EnemyController Instance { get; private set; }

    [Header("Locations & Hand")]
    [SerializeField] private CardLocation enemyHandLocation = CardLocation.EnemyHand;
    [SerializeField] private int targetHandSize = 3;

    [Header("Opening Deal")]
    [SerializeField] private bool drawOpeningHandOnStart = true;

    [Header("Timing")]
    [SerializeField] private float drawStepDelay = 0.2f;
    [SerializeField] private float thinkDelay = 0.75f;
    [SerializeField] private float playLerpDuration = 0.25f;

    [Header("Visual Placement")]
    [Tooltip("Optional world point above PlayPile where enemy cards drop from.")]
    [SerializeField] private Transform playDropOrigin;

    private TurnManager _subscribedTurns;
    private Coroutine _turnRoutine;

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
        EnsureTurnSubscription();
    }

    private void Start()
    {
        EnsureTurnSubscription();

        if (drawOpeningHandOnStart)
        {
            if (_turnRoutine != null)
            {
                StopCoroutine(_turnRoutine);
            }
            _turnRoutine = StartCoroutine(ExecuteOpeningDraw());
        }
    }

    private void Update()
    {
        if (_subscribedTurns != TurnManager.Instance)
        {
            EnsureTurnSubscription();
        }
    }

    private void OnDisable()
    {
        UnsubscribeFromTurns();

        if (_turnRoutine != null)
        {
            StopCoroutine(_turnRoutine);
            _turnRoutine = null;
        }
    }

    private void EnsureTurnSubscription()
    {
        if (_subscribedTurns == TurnManager.Instance && _subscribedTurns != null)
        {
            return;
        }

        UnsubscribeFromTurns();

        if (TurnManager.Instance != null)
        {
            _subscribedTurns = TurnManager.Instance;
            _subscribedTurns.OnTurnPhaseChanged += HandleTurnPhaseChanged;
        }
    }

    private void UnsubscribeFromTurns()
    {
        if (_subscribedTurns != null)
        {
            _subscribedTurns.OnTurnPhaseChanged -= HandleTurnPhaseChanged;
            _subscribedTurns = null;
        }
    }

    private IEnumerator ExecuteOpeningDraw()
    {
        // Wait one frame so CardManager / TurnManager / deck setup have initialized
        yield return null;

        if (CardManager.Instance != null)
        {
            yield return StartCoroutine(DrawUpToHandLimit());
        }

        if (TurnManager.Instance != null)
        {
            TurnManager.Instance.BeginPlayerDrawPhaseAfterOpening();
        }

        _turnRoutine = null;
    }

    private void HandleTurnPhaseChanged(TurnPhase phase)
    {
        if (_turnRoutine != null)
        {
            StopCoroutine(_turnRoutine);
            _turnRoutine = null;
        }

        if (phase == TurnPhase.EnemyTurn)
        {
            _turnRoutine = StartCoroutine(ExecuteEnemyPlayTurn());
        }
        else if (phase == TurnPhase.WaitingForEnemyDraw)
        {
            _turnRoutine = StartCoroutine(ExecuteEnemyDrawPhase());
        }
    }

    private IEnumerator ExecuteEnemyPlayTurn()
    {
        yield return new WaitForSeconds(thinkDelay);

        if (CardManager.Instance == null || RuleManager.Instance == null || TurnManager.Instance == null)
        {
            _turnRoutine = null;
            yield break;
        }

        if (!TurnManager.Instance.IsEnemyTurn)
        {
            _turnRoutine = null;
            yield break;
        }

        List<CardManager.CardRecord> hand = CardManager.Instance.GetCardsInLocation(enemyHandLocation);
        Card topCard = PlayPileZone.Instance != null ? PlayPileZone.Instance.GetTopCard() : null;

        CardManager.CardRecord chosenCard = ChooseBestValidCard(hand, topCard);

        if (chosenCard != null)
        {
            PlayCardToPile(chosenCard);
        }
        else
        {
            Debug.Log("Enemy can't play");
            TurnManager.Instance.PassEnemyTurnToPlayer();
        }

        _turnRoutine = null;
    }

    private IEnumerator ExecuteEnemyDrawPhase()
    {
        if (CardManager.Instance == null || TurnManager.Instance == null)
        {
            _turnRoutine = null;
            yield break;
        }

        int currentCount = CardManager.Instance.GetCountInLocation(enemyHandLocation);
        if (currentCount < targetHandSize)
        {
            yield return StartCoroutine(DrawUpToHandLimit());
        }

        if (TurnManager.Instance.IsWaitingForEnemyDraw)
        {
            TurnManager.Instance.CompleteEnemyDraw();
        }

        _turnRoutine = null;
    }

    private IEnumerator DrawUpToHandLimit()
    {
        List<CardManager.CardRecord> hand = CardManager.Instance.GetCardsInLocation(enemyHandLocation);
        int currentCount = hand != null ? hand.Count : 0;

        while (currentCount < targetHandSize)
        {
            if (!CardManager.Instance.TryDrawTopDeckCard(enemyHandLocation, out CardManager.CardRecord drawn))
            {
                Debug.Log("[EnemyController] Deck empty while drawing to hand limit.");
                break;
            }

            currentCount++;
            PrepareCardForHand(drawn.viewObject);

            if (drawn.cardId != null && CardManager.Instance.IsFaceDown(drawn.cardId))
            {
                CardAnimator animator = drawn.viewObject != null ? drawn.viewObject.GetComponent<CardAnimator>() : null;
                if (animator != null)
                {
                    animator.FlipToFaceUp(drawn.cardId);
                }
                else
                {
                    CardManager.Instance.SetFaceDown(drawn.cardId, false);
                }
            }

            Debug.Log($"[EnemyController] Drew {drawn.cardId} ({currentCount}/{targetHandSize} in hand)");

            if (drawStepDelay > 0f)
            {
                yield return new WaitForSeconds(drawStepDelay);
            }
        }
    }

    private void PrepareCardForHand(GameObject cardObj)
    {
        if (cardObj == null) return;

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

    private CardManager.CardRecord ChooseBestValidCard(List<CardManager.CardRecord> hand, Card topCard)
    {
        if (hand == null || hand.Count == 0) return null;

        CardManager.CardRecord bestChoice = null;
        int bestRank = int.MinValue;

        for (int i = 0; i < hand.Count; i++)
        {
            CardManager.CardRecord candidate = hand[i];
            if (candidate == null || candidate.data == null) continue;

            if (RuleManager.Instance.IsMoveValid(candidate.data, topCard, out _))
            {
                int rank = (int)candidate.data.value;
                if (rank > bestRank)
                {
                    bestRank = rank;
                    bestChoice = candidate;
                }
            }
        }

        return bestChoice;
    }

    private void PlayCardToPile(CardManager.CardRecord record)
    {
        if (record == null) return;

        Debug.Log($"[EnemyController] Playing {record.cardId} ({record.data.value} of {record.data.suit})");

        if (record.viewObject != null)
        {
            CardAnimator animator = record.viewObject.GetComponent<CardAnimator>();
            if (animator != null)
            {
                animator.AnimatePlayToPile(record.cardId, playDropOrigin, playLerpDuration);
                return;
            }
        }

        if (record.viewObject != null && playDropOrigin != null)
        {
            record.viewObject.transform.position = playDropOrigin.position;
        }

        CardManager.Instance.MoveCard(record.cardId, CardLocation.PlayPile);
    }
}