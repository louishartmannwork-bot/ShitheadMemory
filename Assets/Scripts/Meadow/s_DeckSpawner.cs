using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UCGS;

public class DeckSpawner : MonoBehaviour
{
    public static DeckSpawner Instance { get; private set; }

    [Header("References")]
    [SerializeField] private GameObject cardPrefab;
    [SerializeField] private Transform deckSpawnPoint;

    [Header("Spawn Settings")]
    [SerializeField] private bool spawnOnStart = true;
    [SerializeField] private float cardHeightSpacing = 0.015f;
    [SerializeField] private float spawnDelay = 0.01f;
    [SerializeField] private float randomRotationJitter = 3f;

    private Coroutine _spawnRoutine;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
    }

    private void Start()
    {
        if (spawnOnStart)
        {
            SpawnNewDeck();
        }
    }

    public void SpawnNewDeck()
    {
        if (_spawnRoutine != null)
        {
            StopCoroutine(_spawnRoutine);
        }

        if (CardManager.Instance != null)
        {
            CardManager.Instance.ClearAllCards();
        }

        _spawnRoutine = StartCoroutine(SpawnDeckRoutine());
    }

    private IEnumerator SpawnDeckRoutine()
    {
        if (cardPrefab == null || CardManager.Instance == null)
        {
            Debug.LogError("[DeckSpawner] Missing cardPrefab or CardManager.Instance!");
            yield break;
        }

        // 1. Build standard 52-card list
        List<Card> deckData = new List<Card>(52);
        foreach (CardSuit suit in System.Enum.GetValues(typeof(CardSuit)))
        {
            foreach (CardValue value in System.Enum.GetValues(typeof(CardValue)))
            {
                deckData.Add(new Card(suit, value, null));
            }
        }

        // 2. Fisher-Yates shuffle
        for (int i = deckData.Count - 1; i > 0; i--)
        {
            int j = Random.Range(0, i + 1);
            (deckData[i], deckData[j]) = (deckData[j], deckData[i]);
        }

        // Sync default card scale to hand zones if available
        PlayerHandZone.Instance?.SetDefaultCardScale(cardPrefab.transform.localScale);
        EnemyHandZone.Instance?.SetDefaultCardScale(cardPrefab.transform.localScale);

        Transform anchor = deckSpawnPoint != null ? deckSpawnPoint : transform;

        // 3. Instantiate and register each card in CardManager
        for (int i = 0; i < deckData.Count; i++)
        {
            Card data = deckData[i];
            Vector3 spawnPos = anchor.position + new Vector3(0f, i * cardHeightSpacing, 0f);
            Quaternion spawnRot = anchor.rotation * Quaternion.Euler(
                0f,
                Random.Range(-randomRotationJitter, randomRotationJitter),
                0f
            );

            GameObject cardObj = Instantiate(cardPrefab, spawnPos, spawnRot);
            cardObj.name = $"Card_{data.suit}_{data.value}_{i}";

            cardObj.GetComponent<Card3DViewTest>()?.SetupCard(data);

            string cardId = $"{data.suit}_{data.value}_{i}";
            CardManager.Instance.RegisterCard(cardId, data, cardObj, CardLocation.Deck);

            // Start settling if your card prefab uses s_CardSettler / CardSettler
            s_CardSettler settler = cardObj.GetComponent<s_CardSettler>();
            if (settler != null)
            {
                settler.BeginSettling();
            }

            if (spawnDelay > 0f)
            {
                yield return new WaitForSeconds(spawnDelay);
            }
        }

        _spawnRoutine = null;
    }
}
