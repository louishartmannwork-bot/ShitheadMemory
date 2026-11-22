using System.Collections;
using UnityEngine;

public class GameManager : MonoBehaviour
{
    public static GameManager Instance;

    public enum GamePhase
    {
        CardGame,
        RoomExploration
    }

    public enum MatchEndReason
    {
        None,
        LossByMistakes,
        LossByEnemyClear,
        PlayerWin
    }

    [Header("Current Phase")]
    [SerializeField] private GamePhase currentPhase = GamePhase.CardGame;

    [Header("Card Game Managers (For Reset)")]
    [SerializeField] private DeckManager_3D deckManager;
    [SerializeField] private PileManager_3D pileManager;
    [SerializeField] private HandManager_3D playerHandManager;
    [SerializeField] private EnemyHandManager_3D enemyHandManager;
    [SerializeField] private EnemyAI_3D enemyAI;

    [Header("Progression & Win Tracking")]
    [SerializeField] private int playerWins = 0;
    [Tooltip("Optional: Persist win count across scene loads/restarts using PlayerPrefs.")]
    [SerializeField] private bool persistWinsInPlayerPrefs = false;
    [SerializeField] private string winCountPrefsKey = "CardGame_PlayerWins";

    public int PlayerWins => playerWins;

    public event System.Action<int> OnPlayerWinCountChanged;

    [Header("Timing & Cutscene Hooks")]
    [Tooltip("Delay before restarting the card game after a mistake-loss reaction/cutscene")]
    [SerializeField] private float restartDelayMistakeLoss = 3.5f;
    [Tooltip("Delay before restarting the card game after an enemy-clear loss reaction/cutscene")]
    [SerializeField] private float restartDelayEnemyClearLoss = 3.5f;

    [Header("Card Game Controls to Toggle on Win")]
    [SerializeField] private Behaviour[] cardGameBehavioursToDisableOnWin;
    [SerializeField] private GameObject[] cardGameObjectsToDisableOnWin;

    private bool isCardGameControlsLocked = false;
    public bool IsCardGameControlsLocked => isCardGameControlsLocked;

    private bool isResolvingMatchEnd = false;

    public GamePhase CurrentPhase => currentPhase;
    public bool IsInCardGamePhase => currentPhase == GamePhase.CardGame;
    public bool IsInRoomExplorationPhase => currentPhase == GamePhase.RoomExploration;

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
        }
        else
        {
            Destroy(gameObject);
            return;
        }

        if (deckManager == null) deckManager = FindAnyObjectByType<DeckManager_3D>();
        if (pileManager == null) pileManager = PileManager_3D.Instance;
        if (playerHandManager == null) playerHandManager = HandManager_3D.Instance;
        if (enemyHandManager == null) enemyHandManager = FindAnyObjectByType<EnemyHandManager_3D>();
        if (enemyAI == null) enemyAI = EnemyAI_3D.Instance != null ? EnemyAI_3D.Instance : FindAnyObjectByType<EnemyAI_3D>();

        if (persistWinsInPlayerPrefs)
        {
            playerWins = PlayerPrefs.GetInt(winCountPrefsKey, 0);
        }
    }

    private void Start()
    {
        EnterCardGamePhase(isRestart: false);
    }

    public void EnterCardGamePhase(bool isRestart = false)
    {
        currentPhase = GamePhase.CardGame;
        isResolvingMatchEnd = false;

        SetCardGameControlsEnabled(true);

        if (isRestart)
        {
            ResetCardGameBoard();
            Debug.Log("[GameManager] Card game reset and restarted.");
        }
        else
        {
            ApplyRuleProgressionForWins(playerWins);
            Debug.Log("[GameManager] Entered CardGame phase.");
        }
    }

    public void EnterRoomExplorationPhase()
    {
        currentPhase = GamePhase.RoomExploration;
        SetCardGameControlsEnabled(false);

        // TODO: Trigger win cutscene / enable Room Exploration player controller here.
        Debug.Log("[GameManager] Entered RoomExploration phase. Card game controls disabled.");
    }

    public void HandleMatchEnd(MatchEndReason reason)
    {
        if (isResolvingMatchEnd) return;
        isResolvingMatchEnd = true;

        SetCardGameControlsLocked(true);

        TurnManager_3D.Instance?.MarkMatchEnded();

        switch (reason)
        {
            case MatchEndReason.LossByMistakes:
                Debug.Log("[GameManager] Match ended: LossByMistakes");
                EnemyReactionManager_3D.Instance?.TriggerReaction(
                    EnemyReactionManager_3D.EnemyEventType.EnemyWins,
                    RuleManager_3D.Instance != null ? RuleManager_3D.Instance.playerMistakes : 0
                );
                // TODO: Trigger mistake-loss cutscene here if needed
                StartCoroutine(RestartCardGameRoutine(restartDelayMistakeLoss));
                break;

            case MatchEndReason.LossByEnemyClear:
                Debug.Log("[GameManager] Match ended: LossByEnemyClear");
                EnemyReactionManager_3D.Instance?.TriggerReaction(
                    EnemyReactionManager_3D.EnemyEventType.EnemyWins,
                    RuleManager_3D.Instance != null ? RuleManager_3D.Instance.playerMistakes : 0
                );
                // TODO: Trigger enemy-clear loss cutscene here if needed
                StartCoroutine(RestartCardGameRoutine(restartDelayEnemyClearLoss));
                break;

            case MatchEndReason.PlayerWin:
                playerWins++;
                if (persistWinsInPlayerPrefs)
                {
                    PlayerPrefs.SetInt(winCountPrefsKey, playerWins);
                    PlayerPrefs.Save();
                }

                Debug.Log($"[GameManager] Match ended: PlayerWin (Total Wins: {playerWins})");
                OnPlayerWinCountChanged?.Invoke(playerWins);
                ApplyRuleProgressionForWins(playerWins);

                EnemyReactionManager_3D.Instance?.TriggerReaction(
                    EnemyReactionManager_3D.EnemyEventType.PlayerWins,
                    RuleManager_3D.Instance != null ? RuleManager_3D.Instance.playerMistakes : 0
                );
                // JUST FOR TESTING!
                StartCoroutine(RestartCardGameRoutine(restartDelayEnemyClearLoss));
                break;
        }
    }

    private IEnumerator RestartCardGameRoutine(float delay)
    {
        yield return new WaitForSeconds(delay);

        if (currentPhase != GamePhase.CardGame) yield break;

        // TODO: Play pre-reset cutscene here when adding cutscenes
        EnterCardGamePhase(isRestart: true);
    }

    public void ResetCardGameBoard()
    {
        playerHandManager?.ClearPlayerHandVisuals();
        enemyHandManager?.ClearAllVisuals();
        pileManager?.ClearPile();
        RuleManager_3D.Instance?.PrepareForNewMatch();

        deckManager?.ResetDeck();
        enemyAI?.PrepareForNewMatch();

        TurnManager_3D.Instance?.PrepareForNewMatch();
    }

    public void SetCardGameControlsLocked(bool locked)
    {
        isCardGameControlsLocked = locked;
        bool controlsEnabled = !locked;

        if (cardGameBehavioursToDisableOnWin != null)
        {
            foreach (var behaviour in cardGameBehavioursToDisableOnWin)
            {
                if (behaviour != null) behaviour.enabled = controlsEnabled;
            }
        }

        if (cardGameObjectsToDisableOnWin != null)
        {
            foreach (var obj in cardGameObjectsToDisableOnWin)
            {
                if (obj != null) obj.SetActive(controlsEnabled);
            }
        }

        if (locked)
        {
            PlayerHandCursor_3D.Instance?.NotifyCardReleased();
            Cursor.visible = true;
            Cursor.lockState = CursorLockMode.None;
        }
        else
        {
            Cursor.visible = false;
            Cursor.lockState = CursorLockMode.Confined;
        }
    }

    private void SetCardGameControlsEnabled(bool enabled)
    {
        SetCardGameControlsLocked(!enabled);
    }

    public void ApplyRuleProgressionForWins(int wins)
    {
        if (RuleManager_3D.Instance == null) return;

        // Example progression milestones—adjust thresholds & rules to match your design:
        // Win 1+: unlock 4 suit-lock rule
        // Win 2+: unlock 10 face-card rule
        RuleManager_3D.Instance.ApplyProgressionTier(wins);
    }

    public void ResetWinCount(bool clearPlayerPrefs = true)
    {
        playerWins = 0;
        if (clearPlayerPrefs && persistWinsInPlayerPrefs)
        {
            PlayerPrefs.DeleteKey(winCountPrefsKey);
            PlayerPrefs.Save();
        }
        OnPlayerWinCountChanged?.Invoke(playerWins);
        Debug.Log("[GameManager] Player win count reset to 0.");
    }
}