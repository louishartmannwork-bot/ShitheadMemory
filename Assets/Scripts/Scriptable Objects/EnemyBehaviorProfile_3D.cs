using System;
using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(fileName = "EnemyBehaviorProfile", menuName = "CardGame/Enemy Behavior Profile")]
public class EnemyBehaviorProfile_3D : ScriptableObject
{
    [Serializable]
    public class EventReactionBinding
    {
        public EnemyReactionManager_3D.EnemyEventType eventType = EnemyReactionManager_3D.EnemyEventType.CardPlayed;

        [SerializeField]
        private EnemyReactionSet_3D reactionSet;

        public EnemyReactionSet_3D ReactionSet => reactionSet;
    }

    [Serializable]
    public class CutsceneDialogueStep
    {
        [TextArea(1, 3)]
        public string dialogueLine;

        [Tooltip("Optional sprite override for this line; if null, no sprite change is forced.")]
        public Sprite portraitSprite;

        [Tooltip("Optional sound effect played when this line appears.")]
        public AudioClip soundEffect;

        [Header("Local Wiggle Settings")]
        public float wiggleDuration = 0.25f;
        public float wiggleMagnitude = 6f;
    }

    [Serializable]
    public class PostMatchCutsceneRule
    {
        public GameManager.MatchEndReason matchEndReason = GameManager.MatchEndReason.LossByMistakes;

        [Header("Progression & Mistake Thresholds")]
        public int minPlayerWins = 0;
        public int minMistakes = 0;

        [Header("Camera Override")]
        public Transform cameraTargetOverride;

        [Header("Click-to-Advance Dialogue Steps")]
        public List<CutsceneDialogueStep> steps = new List<CutsceneDialogueStep>();
    }

    [Header("Event Reaction Sets")]
    [SerializeField]
    private List<EventReactionBinding> eventReactions = new List<EventReactionBinding>();

    [Header("Post-Match Cutscenes")]
    public List<PostMatchCutsceneRule> cutsceneRules = new List<PostMatchCutsceneRule>();

    public EnemyReactionSet_3D GetReactionSet(EnemyReactionManager_3D.EnemyEventType eventType)
    {
        for (int i = 0; i < eventReactions.Count; i++)
        {
            EventReactionBinding binding = eventReactions[i];
            if (binding != null && binding.eventType == eventType && binding.ReactionSet != null)
            {
                return binding.ReactionSet;
            }
        }
        return null;
    }

    public EnemyReactionSet_3D.ReactionPayload ResolveReaction(EnemyReactionManager_3D.EnemyEventType eventType, int playerWins, int mistakes)
    {
        EnemyReactionSet_3D set = GetReactionSet(eventType);
        return set != null ? set.ResolvePayload(playerWins, mistakes) : null;
    }

    public PostMatchCutsceneRule ResolveCutscene(GameManager.MatchEndReason reason, int playerWins, int mistakes)
    {
        PostMatchCutsceneRule bestMatch = null;

        for (int i = 0; i < cutsceneRules.Count; i++)
        {
            PostMatchCutsceneRule rule = cutsceneRules[i];
            if (rule == null || rule.matchEndReason != reason) continue;
            if (playerWins < rule.minPlayerWins || mistakes < rule.minMistakes) continue;

            if (bestMatch == null || IsBetterThresholdMatch(
                rule.minPlayerWins, rule.minMistakes,
                bestMatch.minPlayerWins, bestMatch.minMistakes))
            {
                bestMatch = rule;
            }
        }

        return bestMatch;
    }

    private static bool IsBetterThresholdMatch(int wins, int mistakes, int bestWins, int bestMistakes)
    {
        if (wins != bestWins) return wins > bestWins;
        return mistakes > bestMistakes;
    }
}