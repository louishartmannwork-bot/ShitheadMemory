using UnityEngine;
using ShitheadMemory;

public enum GameState { PlayerTurn, WaitingForPlayerDraw, EnemyTurn, WaitingForEnemyDraw, Busy, GameOver }

public class TurnManager_3D : MonoBehaviour
{
    public static TurnManager_3D Instance;

    [Header("References")]
    [SerializeField] private HandManager_3D playerHandManager;
    [SerializeField] private DeckManager_3D deckManager;

    [Header("State")]
    [SerializeField] private GameState currentState = GameState.WaitingForPlayerDraw;

    [Header("Idle / Taking Too Long Reactions")]
    [SerializeField] private float idleWarningSeconds = 12f;
    private float currentStateIdleTimer = 0f;
    private bool hasTriggeredIdleWarningForCurrentState = false;

    private int illegalCardsOnTableCount = 0;

    private void Awake()
    {
        if (Instance == null) Instance = this;
        else Destroy(gameObject);
    }

    public bool IsPlayerTurn() => currentState == GameState.PlayerTurn || currentState == GameState.WaitingForPlayerDraw;
    public bool CanPlayerDrawCard() => CanPlayerDraw();
    public bool IsGameOver() => currentState == GameState.GameOver;

    public bool IsPlayerActiveState()
    {
        return currentState == GameState.PlayerTurn || currentState == GameState.WaitingForPlayerDraw;
    }

    public bool HasFullHandForDraw()
    {
        int handCount = playerHandManager != null ? playerHandManager.GetHandCount() : 0;
        return handCount >= 3;
    }

    private void Start()
    {
        currentState = GameState.WaitingForPlayerDraw;
    }

    private void Update()
    {
        if (currentState == GameState.GameOver) return;
        if (GameManager.Instance != null && !GameManager.Instance.IsInCardGamePhase) return;

        if (currentState == GameState.WaitingForPlayerDraw || currentState == GameState.PlayerTurn)
        {
            currentStateIdleTimer += Time.deltaTime;

            if (!hasTriggeredIdleWarningForCurrentState && currentStateIdleTimer >= idleWarningSeconds)
            {
                hasTriggeredIdleWarningForCurrentState = true;
                int mistakes = RuleManager_3D.Instance != null ? RuleManager_3D.Instance.playerMistakes : 0;

                if (currentState == GameState.WaitingForPlayerDraw)
                {
                    EnemyReactionManager_3D.Instance?.TriggerReaction(
                        EnemyReactionManager_3D.EnemyEventType.TakingTooLongToDraw,
                        mistakes
                    );
                }
                else if (currentState == GameState.PlayerTurn)
                {
                    EnemyReactionManager_3D.Instance?.TriggerReaction(
                        EnemyReactionManager_3D.EnemyEventType.TakingTooLongToPlay,
                        mistakes
                    );
                }
            }
        }
        else
        {
            ResetIdleTimer();
        }
    }

    private void ResetIdleTimer()
    {
        currentStateIdleTimer = 0f;
        hasTriggeredIdleWarningForCurrentState = false;
    }
    public void PrepareForNewMatch()
    {
        CancelInvoke();
        illegalCardsOnTableCount = 0;
        currentState = GameState.WaitingForPlayerDraw;
    }

    public bool CanPlayerDraw()
    {
        if (GameManager.Instance != null && !GameManager.Instance.IsInCardGamePhase) return false;
        if (currentState == GameState.GameOver) return false;
        if (illegalCardsOnTableCount > 0)
        {
            int mistakes = RuleManager_3D.Instance != null ? RuleManager_3D.Instance.playerMistakes : 0;
            EnemyReactionManager_3D.Instance?.TriggerReaction(
                EnemyReactionManager_3D.EnemyEventType.IllegalCardOnTable,
                mistakes
            );
            return false;
        }
        return currentState == GameState.WaitingForPlayerDraw;
    }

    public bool CanPlayerPlayCard()
    {
        if (GameManager.Instance != null && !GameManager.Instance.IsInCardGamePhase) return false;
        if (currentState == GameState.GameOver) return false;
        if (illegalCardsOnTableCount > 0) return false;

        return currentState == GameState.PlayerTurn;
    }

    public void OnPlayerCompletedMove()
    {
        if (currentState == GameState.GameOver) return;

        CheckWinCondition();
        if (currentState == GameState.GameOver) return;

        int cardCount = playerHandManager != null ? playerHandManager.GetHandCount() : 0;
        bool hasCardsToDraw = (deckManager != null && deckManager.HasCards()) ||
                             (RuleManager_3D.Instance != null && RuleManager_3D.Instance.player1PenaltyPile.Count > 0);

        if (cardCount < 3 && hasCardsToDraw)
        {
            currentState = GameState.WaitingForPlayerDraw;
        }
        else if (RuleManager_3D.Instance != null && RuleManager_3D.Instance.freeTurn)
        {
            RuleManager_3D.Instance.ResetFreeTurn();
            currentState = GameState.PlayerTurn;
            Debug.Log("[TurnManager] Queen bonus turn! Player goes again.");
        }
        else
        {
            TriggerEnemyTurnFlow();
        }
    }

    public void OnCardDrawn()
    {
        if (currentState != GameState.WaitingForPlayerDraw) return;

        int cardCount = playerHandManager != null ? playerHandManager.GetHandCount() : 0;
        bool deckHasCards = deckManager != null && deckManager.HasCards();
        bool hasPenaltyCards = RuleManager_3D.Instance != null && RuleManager_3D.Instance.player1PenaltyPile.Count > 0;
        bool noCardsLeftToDraw = !deckHasCards && !hasPenaltyCards;

        Debug.Log($"[TurnManager] Card drawn. Current hand count: {cardCount}");

        if (cardCount >= 3 || noCardsLeftToDraw)
        {
            if (RuleManager_3D.Instance != null && RuleManager_3D.Instance.freeTurn)
            {
                RuleManager_3D.Instance.ResetFreeTurn();
                currentState = GameState.PlayerTurn;
                Debug.Log("[TurnManager] Player finished drawing up to 3. Queen bonus turn active!");
            }
            else
            {
                Debug.Log("[TurnManager] Player finished drawing. Transitioning flow to EnemyTurn.");
                TriggerEnemyTurnFlow();
            }
        }
    }

    private void TriggerEnemyTurnFlow()
    {
        currentState = GameState.Busy;
        Invoke(nameof(StartEnemyTurn), 0.6f);
    }

    public void StartEnemyTurn()
    {
        if (currentState == GameState.GameOver) return;
        CancelInvoke(nameof(StartEnemyTurn));
        currentState = GameState.EnemyTurn;

        EnemyAI_3D.Instance?.PlayTurn();
    }

    public void TriggerEnemyRedrawAfterPenalty()
    {
        currentState = GameState.WaitingForEnemyDraw;
        Debug.Log("[TurnManager] Player took penalty. Waiting for enemy to redraw hand.");

        Invoke(nameof(ExecuteEnemyRedraw), 0.8f);
    }

    private void ExecuteEnemyRedraw()
    {
        CancelInvoke(nameof(ExecuteEnemyRedraw));

        if (EnemyAI_3D.Instance != null)
        {
            EnemyAI_3D.Instance.CheckAndDrawCards();
        }

        Debug.Log("[Enemy Redraw] Enemy finished redrawing. Returning to PlayerTurn.");
        currentState = GameState.PlayerTurn;
    }

    public void ScheduleEndEnemyTurn(float delay = 0.8f)
    {
        CancelInvoke(nameof(StartPlayerTurn));
        Invoke(nameof(StartPlayerTurn), delay);
    }

    public void ScheduleEnemyBonusTurn(float delay = 0.8f)
    {
        if (currentState == GameState.GameOver) return;
        CancelInvoke(nameof(StartEnemyTurn));
        currentState = GameState.Busy;
        Invoke(nameof(StartEnemyTurn), delay);
    }

    public void StartPlayerTurn()
    {
        if (currentState == GameState.GameOver) return;

        CheckWinCondition();
        if (currentState == GameState.GameOver) return;

        int cardCount = playerHandManager != null ? playerHandManager.GetHandCount() : 0;
        bool hasCardsToDraw = (deckManager != null && deckManager.HasCards()) ||
                             (RuleManager_3D.Instance != null && RuleManager_3D.Instance.player1PenaltyPile.Count > 0);

        if (cardCount < 3 && hasCardsToDraw)
        {
            currentState = GameState.WaitingForPlayerDraw;
        }
        else
        {
            currentState = GameState.PlayerTurn;
        }
    }

    public void MarkMatchEnded()
    {
        currentState = GameState.GameOver;
        CancelInvoke();
    }

    public void CheckWinCondition()
    {
        if (currentState == GameState.GameOver) return;

        bool deckEmpty = deckManager != null && !deckManager.HasCards();

        int playerHandCount = playerHandManager != null ? playerHandManager.GetHandCount() : 99;
        int playerPenaltyCount = RuleManager_3D.Instance != null ? RuleManager_3D.Instance.player1PenaltyPile.Count : 99;

        EnemyHandManager_3D enemyHandMgr = EnemyAI_3D.Instance != null ? EnemyAI_3D.Instance.enemyHandManager : null;
        int enemyHandCount = enemyHandMgr != null ? enemyHandMgr.GetEnemyHandCardData().Count : 99;
        int enemyPenaltyCount = RuleManager_3D.Instance != null ? RuleManager_3D.Instance.player2PenaltyPile.Count : 99;

        if (deckEmpty && playerHandCount == 0 && playerPenaltyCount == 0)
        {
            Debug.Log("[WinCondition] PLAYER 1 WINS! All cards, hand, and penalty pile cleared.");
            MarkMatchEnded();

            if (GameManager.Instance != null)
                GameManager.Instance.HandleMatchEnd(GameManager.MatchEndReason.PlayerWin);
            else
                EnemyReactionManager_3D.Instance?.TriggerReaction(EnemyReactionManager_3D.EnemyEventType.PlayerWins);
            return;
        }

        if (deckEmpty && enemyHandCount == 0 && enemyPenaltyCount == 0)
        {
            Debug.Log("[WinCondition] ENEMY WINS! Opponent cleared all cards, hand, and penalty pile.");
            MarkMatchEnded();

            if (GameManager.Instance != null)
                GameManager.Instance.HandleMatchEnd(GameManager.MatchEndReason.LossByEnemyClear);
            else
                EnemyReactionManager_3D.Instance?.TriggerReaction(EnemyReactionManager_3D.EnemyEventType.EnemyWins);
            return;
        }
    }

    public void RegisterIllegalCardOnTable() => illegalCardsOnTableCount++;
    public void ResolveIllegalCardOnTable() => illegalCardsOnTableCount = Mathf.Max(0, illegalCardsOnTableCount - 1);

    public void SetGameOver()
    {
        if (currentState == GameState.GameOver) return;
        MarkMatchEnded();

        if (GameManager.Instance != null)
            GameManager.Instance.HandleMatchEnd(GameManager.MatchEndReason.LossByMistakes);
        else
            EnemyReactionManager_3D.Instance?.TriggerReaction(EnemyReactionManager_3D.EnemyEventType.EnemyWins);
    }
}