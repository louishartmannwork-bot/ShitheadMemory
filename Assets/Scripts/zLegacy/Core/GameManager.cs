using System.Collections;
using UnityEngine;

public class GameManager : MonoBehaviour
{
    public static GameManager Instance;

    public enum GamePhase
    {
        CardGame,
        PostMatchCutscene,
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
    [Tooltip("Delay before restarting the card game after a player win (while testing match loops)")]
    [SerializeField] private float restartDelayPlayerWin = 3.5f;

    [Header("Card Game Controls to Toggle on Win")]
    [SerializeField] private Behaviour[] cardGameBehavioursToDisableOnWin;
    [SerializeField] private GameObject[] cardGameObjectsToDisableOnWin;

    [Tooltip("Buffer delay after the final card/action before end-of-game logic and cutscenes start")]
    [SerializeField] private float matchEndBufferDelay = 0.75f;

    private bool isCardGameControlsLocked = false;
    public bool IsCardGameControlsLocked => isCardGameControlsLocked;

    private bool isResolvingMatchEnd = false;
    private Coroutine pendingMatchEndRoutine;

    public GamePhase CurrentPhase => currentPhase;
    public bool IsInCardGamePhase => currentPhase == GamePhase.CardGame;
    public bool IsInPostMatchCutscene => currentPhase == GamePhase.PostMatchCutscene;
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

    public void EnterCardGamePhase(bool isRestart = false, bool unlockControls = true)
    {
        currentPhase = GamePhase.CardGame;
        isResolvingMatchEnd = false;

        SetCardGameControlsEnabled(unlockControls);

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
        CutsceneManager_3D.Instance?.StopActiveCutscene();
        CutsceneManager_3D.Instance?.RestoreCameraPose();

        currentPhase = GamePhase.RoomExploration;
        SetCardGameControlsEnabled(false);

        // TODO: Trigger win cutscene / enable Room Exploration player controller here.
        Debug.Log("[GameManager] Entered RoomExploration phase. Card game controls disabled.");
    }

    public void HandleMatchEnd(MatchEndReason reason)
    {
        if (isResolvingMatchEnd) return;
        isResolvingMatchEnd = true;

        if (pendingMatchEndRoutine != null)
        {
            StopCoroutine(pendingMatchEndRoutine);
        }
        pendingMatchEndRoutine = StartCoroutine(HandleMatchEndDelayedRoutine(reason));
    }

    private IEnumerator HandleMatchEndDelayedRoutine(MatchEndReason reason)
    {
        if (matchEndBufferDelay > 0f)
        {
            yield return new WaitForSeconds(matchEndBufferDelay);
        }

        pendingMatchEndRoutine = null;

        if (currentPhase == GamePhase.RoomExploration) yield break;

        currentPhase = GamePhase.PostMatchCutscene;
        SetCardGameControlsLocked(true);
        TurnManager_3D.Instance?.MarkMatchEnded();

        int mistakes = RuleManager_3D.Instance != null ? RuleManager_3D.Instance.playerMistakes : 0;
        float restartDelay = restartDelayEnemyClearLoss;

        switch (reason)
        {
            case MatchEndReason.LossByMistakes:
                Debug.Log("[GameManager] Match ended: LossByMistakes");
                restartDelay = restartDelayMistakeLoss;
                EnemyReactionManager_3D.Instance?.TriggerReaction(
                    EnemyReactionManager_3D.EnemyEventType.EnemyWins,
                    mistakes
                );
                break;

            case MatchEndReason.LossByEnemyClear:
                Debug.Log("[GameManager] Match ended: LossByEnemyClear");
                restartDelay = restartDelayEnemyClearLoss;
                EnemyReactionManager_3D.Instance?.TriggerReaction(
                    EnemyReactionManager_3D.EnemyEventType.EnemyWins,
                    mistakes
                );
                break;

            case MatchEndReason.PlayerWin:
                playerWins++;
                if (persistWinsInPlayerPrefs)
                {
                    PlayerPrefs.SetInt(winCountPrefsKey, playerWins);
                    PlayerPrefs.Save();
                }

                Debug.Log($"[GameManager] Match ended: PlayerWin (Total Wins: {playerWins})");
                restartDelay = restartDelayPlayerWin;
                OnPlayerWinCountChanged?.Invoke(playerWins);
                ApplyRuleProgressionForWins(playerWins);

                EnemyReactionManager_3D.Instance?.TriggerReaction(
                    EnemyReactionManager_3D.EnemyEventType.PlayerWins,
                    mistakes
                );
                break;
        }

        if (CutsceneManager_3D.Instance != null)
        {
            CutsceneManager_3D.Instance.PlayPostMatchCutscene(reason, () =>
            {
                StartCoroutine(RestartCardGameRoutine(restartDelay));
            });
        }
        else
        {
            StartCoroutine(RestartCardGameRoutine(restartDelay));
        }
    }

    private IEnumerator RestartCardGameRoutine(float delay)
    {
        if (delay > 0f)
        {
            yield return new WaitForSeconds(delay);
        }

        if (currentPhase == GamePhase.RoomExploration) yield break;

        if (CutsceneManager_3D.Instance != null)
        {
            yield return StartCoroutine(CutsceneManager_3D.Instance.FadeOutRoutine());

            if (currentPhase == GamePhase.RoomExploration)
            {
                CutsceneManager_3D.Instance.SetFadeAlpha(0f);
                yield break;
            }

            if (CutsceneManager_3D.Instance.FadeHoldDuration > 0f)
            {
                yield return new WaitForSeconds(CutsceneManager_3D.Instance.FadeHoldDuration);
            }
        }

        if (currentPhase == GamePhase.RoomExploration)
        {
            CutsceneManager_3D.Instance?.SetFadeAlpha(0f);
            yield break;
        }

        CutsceneManager_3D.Instance?.RestoreCameraPose();
        //EnemyReactionManager_3D.Instance?.PrepareForNewMatch();
        EnterCardGamePhase(isRestart: true, unlockControls: false);

        if (CutsceneManager_3D.Instance != null)
        {
            SetCardGameControlsEnabled(true);
            yield return StartCoroutine(CutsceneManager_3D.Instance.FadeInRoutine());
        }
        else
        {
            SetCardGameControlsEnabled(true);
        }
    }

    public void ResetCardGameBoard()
    {
        CutsceneManager_3D.Instance?.RestoreCameraPose();
        OpponentDialogueManager_3D.Instance?.ClearDialogue();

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