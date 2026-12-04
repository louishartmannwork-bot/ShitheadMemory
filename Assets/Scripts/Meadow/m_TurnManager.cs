using System;
using UnityEngine;
using UCGS;

public enum TurnPhase
{
    PlayerTurn,
    WaitingForPlayerDraw,
    EnemyTurn,
    WaitingForEnemyDraw
}

public class TurnManager : MonoBehaviour
{
    public static TurnManager Instance { get; private set; }

    public event Action<TurnPhase> OnTurnPhaseChanged;
    public event Action<TurnPhase, CardManager.CardRecord> OnValidPlayCompleted;

    [Header("Turn Settings")]
    [SerializeField] private TurnPhase startingPhase = TurnPhase.PlayerTurn;

    [Tooltip("Transition into WaitingForPlayerDraw / WaitingForEnemyDraw automatically when RuleManager reports a valid play.")]
    [SerializeField] private bool enterDrawPhaseOnValidPlay = true;

    public TurnPhase CurrentPhase { get; private set; }
    public int TurnNumber { get; private set; } = 1;

    public bool IsPlayerTurn => CurrentPhase == TurnPhase.PlayerTurn;
    public bool IsWaitingForPlayerDraw => CurrentPhase == TurnPhase.WaitingForPlayerDraw;
    public bool IsEnemyTurn => CurrentPhase == TurnPhase.EnemyTurn;
    public bool IsWaitingForEnemyDraw => CurrentPhase == TurnPhase.WaitingForEnemyDraw;

    private RuleManager _subscribedRules;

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
        EnsureRuleSubscription();
    }

    private void Start()
    {
        EnsureRuleSubscription();
        SetPhase(startingPhase, incrementTurnCount: false);
    }

    private void Update()
    {
        if (_subscribedRules != RuleManager.Instance)
        {
            EnsureRuleSubscription();
        }
    }

    private void OnDisable()
    {
        UnsubscribeFromRules();
    }

    private void EnsureRuleSubscription()
    {
        if (_subscribedRules == RuleManager.Instance && _subscribedRules != null)
        {
            return;
        }

        UnsubscribeFromRules();

        if (RuleManager.Instance != null)
        {
            _subscribedRules = RuleManager.Instance;
            _subscribedRules.OnValidPlay += HandleValidPlay;
        }
    }

    private void UnsubscribeFromRules()
    {
        if (_subscribedRules != null)
        {
            _subscribedRules.OnValidPlay -= HandleValidPlay;
            _subscribedRules = null;
        }
    }

    private void HandleValidPlay(CardManager.CardRecord playedRecord, Card previousTopCard)
    {
        Debug.Log($"[TurnManager] Turn {TurnNumber} ({CurrentPhase}) valid play: {playedRecord?.cardId}");
        OnValidPlayCompleted?.Invoke(CurrentPhase, playedRecord);

        if (!enterDrawPhaseOnValidPlay) return;

        if (CurrentPhase == TurnPhase.PlayerTurn)
        {
            SetPhase(TurnPhase.WaitingForPlayerDraw, incrementTurnCount: false);
        }
        else if (CurrentPhase == TurnPhase.EnemyTurn)
        {
            SetPhase(TurnPhase.WaitingForEnemyDraw, incrementTurnCount: false);
        }
    }

    /// <summary>
    /// Call when the player finishes drawing up to hand limit.
    /// </summary>
    public void CompletePlayerDraw()
    {
        if (CurrentPhase != TurnPhase.WaitingForPlayerDraw) return;
        SetPhase(TurnPhase.EnemyTurn, incrementTurnCount: false);
    }

    /// <summary>
    /// Call when the enemy finishes drawing up to hand limit.
    /// </summary>
    public void CompleteEnemyDraw()
    {
        if (CurrentPhase != TurnPhase.WaitingForEnemyDraw) return;
        SetPhase(TurnPhase.EnemyTurn, incrementTurnCount: false);
        SetPhase(TurnPhase.PlayerTurn, incrementTurnCount: true);
    }

    /// <summary>
    /// Fallback/manual step through the 4-phase cycle.
    /// </summary>
    public void AdvancePhase()
    {
        switch (CurrentPhase)
        {
            case TurnPhase.PlayerTurn:
                SetPhase(TurnPhase.WaitingForPlayerDraw, incrementTurnCount: false);
                break;
            case TurnPhase.WaitingForPlayerDraw:
                SetPhase(TurnPhase.EnemyTurn, incrementTurnCount: false);
                break;
            case TurnPhase.EnemyTurn:
                SetPhase(TurnPhase.WaitingForEnemyDraw, incrementTurnCount: false);
                break;
            case TurnPhase.WaitingForEnemyDraw:
                SetPhase(TurnPhase.PlayerTurn, incrementTurnCount: true);
                break;
        }
    }

    public void SetPhase(TurnPhase nextPhase, bool incrementTurnCount = false)
    {
        if (incrementTurnCount)
        {
            TurnNumber++;
        }

        CurrentPhase = nextPhase;
        Debug.Log($"[TurnManager] Turn {TurnNumber} -> Phase: {CurrentPhase}");
        OnTurnPhaseChanged?.Invoke(CurrentPhase);
    }
}