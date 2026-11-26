using System;
using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(fileName = "EnemyReactionSet", menuName = "CardGame/Enemy Reaction Set")]
public class EnemyReactionSet_3D : ScriptableObject
{
    [Serializable]
    public class ReactionPayload
    {
        [TextArea(1, 3)]
        public List<string> dialogueLines = new List<string>();
        public List<Sprite> sprites = new List<Sprite>();
        public List<AudioClip> soundEffects = new List<AudioClip>();

        [Header("Local Wiggle Settings")]
        [Tooltip("How long the wiggle lasts in seconds")]
        public float wiggleDuration = 0.25f;
        [Tooltip("Max rotation angle in degrees for this reaction")]
        public float wiggleMagnitude = 6f;
    }

    [Serializable]
    public class ThresholdTier
    {
        [Tooltip("Minimum player wins required for this tier (0 = any win count)")]
        public int minPlayerWins = 0;

        [Tooltip("Minimum player mistakes required for this tier (0 = any mistake count)")]
        public int minMistakes = 0;

        public ReactionPayload payload = new ReactionPayload();
    }

    [Header("Threshold Tiers (Wins + Mistakes)")]
    public List<ThresholdTier> tiers = new List<ThresholdTier>();

    public ReactionPayload ResolvePayload(int playerWins, int mistakes)
    {
        ThresholdTier bestTier = null;

        for (int i = 0; i < tiers.Count; i++)
        {
            ThresholdTier tier = tiers[i];
            if (tier == null) continue;
            if (playerWins < tier.minPlayerWins || mistakes < tier.minMistakes) continue;

            if (bestTier == null || IsBetterMatch(tier.minPlayerWins, tier.minMistakes, bestTier.minPlayerWins, bestTier.minMistakes))
            {
                bestTier = tier;
            }
        }

        return bestTier != null ? bestTier.payload : null;
    }

    private static bool IsBetterMatch(int wins, int mistakes, int bestWins, int bestMistakes)
    {
        if (wins != bestWins) return wins > bestWins;
        return mistakes > bestMistakes;
    }
}
