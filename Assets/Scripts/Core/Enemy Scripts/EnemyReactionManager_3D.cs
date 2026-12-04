using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using static UnityEditor.Rendering.MaterialUpgrader;

public class EnemyReactionManager_3D : MonoBehaviour
{
    public static EnemyReactionManager_3D Instance;

    public enum EnemyEventType
    {
        CardPlayed,
        IllegalMove,
        IllegalCardOnTable,
        RandomTableAction,
        TakingTooLongToDraw,
        TakingTooLongToPlay,
        EnemyTakesPenalty,
        PlayerPenaltyWithLegalMoves,
        PlayerPenaltyWithoutLegalMoves,
        SameRankRuleReversed,
        TryDrawWithFullHand,
        NotPlayerTurnAction,
        RefuseToDraw,
        EnemyWins,
        PlayerWins
    }

    [System.Serializable]
    public class ReactionTier
    {
        [Tooltip("Minimum mistakes required to trigger this specific tier (leave 0 for default)")]
        public int minMistakes = 0;

        [TextArea(1, 3)]
        public List<string> dialogueLines = new List<string>();
        public List<Sprite> sprites = new List<Sprite>();
        public List<AudioClip> soundEffects = new List<AudioClip>();

        [Header("Local Wiggle Settings")]
        [Tooltip("How long the wiggle lasts in seconds")]
        public float wiggleDuration = 0.25f;
        [Tooltip("Max rotation angle in degrees for this specific reaction")]
        public float wiggleMagnitude = 6f;
    }

    [System.Serializable]
    public class EventReactionConfig
    {
        public List<ReactionTier> tiers = new List<ReactionTier>();
    }

    [Header("Behavior Profile (Wins + Mistakes)")]
    [SerializeField] private EnemyBehaviorProfile_3D behaviorProfile;

    [Header("Fallback Event Reaction Categories")]
    public EventReactionConfig cardPlayed;
    public EventReactionConfig illegalMove;
    public EventReactionConfig randomTableAction;
    public EventReactionConfig IllegalCardOnTable;
    public EventReactionConfig takingTooLongToDraw;
    public EventReactionConfig takingTooLongToPlay;
    public EventReactionConfig enemyTakesPenalty;
    public EventReactionConfig playerPenaltyWithLegalMoves;
    public EventReactionConfig playerPenaltyWithoutLegalMoves;
    public EventReactionConfig sameRankRuleReversed;
    public EventReactionConfig tryDrawWithFullHand;
    public EventReactionConfig notPlayerTurnAction;
    public EventReactionConfig refuseToDraw;
    public EventReactionConfig enemyWins;
    public EventReactionConfig playerWins;

    [Header("Visual & Audio References")]
    public SpriteRenderer enemySpriteRenderer;
    public UnityEngine.UI.Image enemyUIImage;
    public AudioSource enemyAudioSource;

    [Header("Default Idle State")]
    public Sprite idleSprite;
    [SerializeField] private float resetDelay = 3.0f;

    private Coroutine resetSpriteRoutine;
    private Coroutine wiggleRoutine;
    private bool hasPlayedEndgameReaction = false;

    private void Awake()
    {
        if (Instance == null) Instance = this;
        else Destroy(gameObject);
    }

    public void PrepareForNewMatch()
    {
        hasPlayedEndgameReaction = false;
        if (resetSpriteRoutine != null)
        {
            StopCoroutine(resetSpriteRoutine);
            resetSpriteRoutine = null;
        }
        if (wiggleRoutine != null)
        {
            StopCoroutine(wiggleRoutine);
            wiggleRoutine = null;
        }

        Transform target = GetTargetTransform();
        if (target != null) target.localRotation = Quaternion.identity;

        if (idleSprite != null)
        {
            if (enemySpriteRenderer != null) enemySpriteRenderer.sprite = idleSprite;
            if (enemyUIImage != null) enemyUIImage.sprite = idleSprite;
        }
    }

    public void TriggerReaction(EnemyEventType eventType, int currentMistakes = 0)
    {
        bool isWinLossEvent = (eventType == EnemyEventType.EnemyWins || eventType == EnemyEventType.PlayerWins);

        if (TurnManager_3D.Instance != null && TurnManager_3D.Instance.IsGameOver() && hasPlayedEndgameReaction && !isWinLossEvent)
        {
            OpponentDialogueManager_3D.Instance?.ShowComplaint("Es gibt nichts mehr zu tun.", false);
            return;
        }

        if (isWinLossEvent)
        {
            hasPlayedEndgameReaction = true;
        }

        int playerWins = GameManager.Instance != null ? GameManager.Instance.PlayerWins : 0;
        EnemyReactionSet_3D.ReactionPayload profilePayload = behaviorProfile != null
    ? behaviorProfile.ResolveReaction(eventType, playerWins, currentMistakes)
    : null;

        if (profilePayload != null)
        {
            ApplyPayload(profilePayload, isWinLossEvent);
            return;
        }

        EventReactionConfig configGroup = GetConfigGroup(eventType);
        if (configGroup == null || configGroup.tiers == null || configGroup.tiers.Count == 0) return;

        ReactionTier selectedTier = null;
        int highestTierMatch = -1;

        foreach (var tier in configGroup.tiers)
        {
            if (currentMistakes >= tier.minMistakes && tier.minMistakes > highestTierMatch)
            {
                highestTierMatch = tier.minMistakes;
                selectedTier = tier;
            }
        }

        if (selectedTier == null) return;

        ExecuteDialogue(selectedTier.dialogueLines, isWinLossEvent);
        ApplyVisualAndAudio(selectedTier.sprites, selectedTier.soundEffects, selectedTier.wiggleDuration, selectedTier.wiggleMagnitude);
    }

    public void ApplyPayload(EnemyReactionSet_3D.ReactionPayload payload, bool stickyDialogue)
    {
        if (payload == null) return;
        ExecuteDialogue(payload.dialogueLines, stickyDialogue);
        ApplyVisualAndAudio(payload.sprites, payload.soundEffects, payload.wiggleDuration, payload.wiggleMagnitude);
    }

    public void ApplyCutsceneBeat(string dialogueLine, Sprite sprite, AudioClip sfx, float wiggleDuration, float wiggleMagnitude)
    {
        if (!string.IsNullOrWhiteSpace(dialogueLine))
        {
            OpponentDialogueManager_3D.Instance?.ShowComplaint(dialogueLine, true);
        }

        List<Sprite> spriteList = null;
        if (sprite != null)
        {
            spriteList = new List<Sprite> { sprite };
        }

        List<AudioClip> clipList = null;
        if (sfx != null)
        {
            clipList = new List<AudioClip> { sfx };
        }

        ApplyVisualAndAudio(spriteList, clipList, wiggleDuration, wiggleMagnitude);
    }

    private void ApplyVisualAndAudio(List<Sprite> sprites, List<AudioClip> soundEffects, float wiggleDuration, float wiggleMagnitude)
    {
        if (sprites != null && sprites.Count > 0)
        {
            Sprite randomSprite = sprites[Random.Range(0, sprites.Count)];
            if (randomSprite != null)
            {
                if (enemySpriteRenderer != null) enemySpriteRenderer.sprite = randomSprite;
                if (enemyUIImage != null) enemyUIImage.sprite = randomSprite;

                if (resetSpriteRoutine != null) StopCoroutine(resetSpriteRoutine);
                resetSpriteRoutine = StartCoroutine(ResetToIdleAfterDelay(resetDelay));
            }
        }

        if (enemyAudioSource != null && soundEffects != null && soundEffects.Count > 0)
        {
            AudioClip randomClip = soundEffects[Random.Range(0, soundEffects.Count)];
            if (randomClip != null)
            {
                enemyAudioSource.PlayOneShot(randomClip);
            }
        }

        Transform targetTransform = GetTargetTransform();
        if (targetTransform != null && wiggleDuration > 0f && wiggleMagnitude > 0f)
        {
            if (wiggleRoutine != null) StopCoroutine(wiggleRoutine);
            wiggleRoutine = StartCoroutine(WiggleRoutine(targetTransform, wiggleDuration, wiggleMagnitude));
        }
    }

    private void ExecuteDialogue(List<string> lines, bool isWinLossEvent)
    {
        if (lines == null || lines.Count == 0) return;
        string randomLine = lines[Random.Range(0, lines.Count)];
        OpponentDialogueManager_3D.Instance?.ShowComplaint(randomLine, isWinLossEvent);
    }

    private Transform GetTargetTransform()
    {
        if (enemySpriteRenderer != null) return enemySpriteRenderer.transform;
        if (enemyUIImage != null) return enemyUIImage.transform;
        return null;
    }

    private IEnumerator WiggleRoutine(Transform targetTransform, float duration, float magnitude)
    {
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float progress = elapsed / duration;
            float currentMagnitude = magnitude * (1f - progress);
            float zRot = Mathf.Sin(elapsed * 45f) * currentMagnitude;

            targetTransform.localRotation = Quaternion.Euler(0, 0, zRot);
            yield return null;
        }

        targetTransform.localRotation = Quaternion.identity;
        wiggleRoutine = null;
    }

    private EventReactionConfig GetConfigGroup(EnemyEventType eventType)
    {
        switch (eventType)
        {
            case EnemyEventType.CardPlayed: return cardPlayed;
            case EnemyEventType.IllegalMove: return illegalMove;
            case EnemyEventType.RandomTableAction: return randomTableAction;
            case EnemyEventType.IllegalCardOnTable: return IllegalCardOnTable;
            case EnemyEventType.TakingTooLongToDraw: return takingTooLongToDraw;
            case EnemyEventType.TakingTooLongToPlay: return takingTooLongToPlay;
            case EnemyEventType.EnemyTakesPenalty: return enemyTakesPenalty;
            case EnemyEventType.PlayerPenaltyWithLegalMoves: return playerPenaltyWithLegalMoves;
            case EnemyEventType.PlayerPenaltyWithoutLegalMoves: return playerPenaltyWithoutLegalMoves;
            case EnemyEventType.SameRankRuleReversed: return sameRankRuleReversed;
            case EnemyEventType.TryDrawWithFullHand: return tryDrawWithFullHand;
            case EnemyEventType.NotPlayerTurnAction: return notPlayerTurnAction;
            case EnemyEventType.RefuseToDraw: return refuseToDraw;
            case EnemyEventType.EnemyWins: return enemyWins;
            case EnemyEventType.PlayerWins: return playerWins;
            default: return null;
        }
    }

    private IEnumerator ResetToIdleAfterDelay(float delay)
    {
        yield return new WaitForSeconds(delay);

        if (TurnManager_3D.Instance != null && TurnManager_3D.Instance.IsGameOver())
        {
            yield break;
        }

        if (idleSprite != null)
        {
            if (enemySpriteRenderer != null) enemySpriteRenderer.sprite = idleSprite;
            if (enemyUIImage != null) enemyUIImage.sprite = idleSprite;
        }

        resetSpriteRoutine = null;
    }
}