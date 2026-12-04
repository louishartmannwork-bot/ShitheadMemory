using System;
using System.Collections;
using UnityEngine;

public class CardAnimator : MonoBehaviour
{
    [Header("Flip Settings")]
    [SerializeField] private float flipDuration = 0.25f;
    [SerializeField] private float flipLiftHeight = 0.12f;

    [Tooltip("Flip axis applied relative to current yaw (180 on Z flips a flat card face-up/face-down).")]
    [SerializeField] private Vector3 flipAxisEuler = new Vector3(0f, 0f, 180f);

    [Header("Play Motion Settings")]
    [SerializeField] private float defaultPlayLerpDuration = 0.25f;
    [SerializeField] private Vector3 defaultTargetScale = Vector3.one;

    private Coroutine _flipRoutine;
    private Coroutine _moveRoutine;
    private DraggableCard _draggable;
    private Rigidbody _rb;
    private s_CardSettler _settler;

    public bool IsFlipping => _flipRoutine != null;
    public bool IsMoving => _moveRoutine != null;

    private void Awake()
    {
        _draggable = GetComponent<DraggableCard>();
        _rb = GetComponent<Rigidbody>();
        _settler = GetComponent<s_CardSettler>();
    }

    private void OnDisable()
    {
        if (_flipRoutine != null)
        {
            StopCoroutine(_flipRoutine);
            _flipRoutine = null;
        }

        if (_moveRoutine != null)
        {
            StopCoroutine(_moveRoutine);
            _moveRoutine = null;
        }
    }

    public void FlipToFaceUp(string cardId = null, Action onComplete = null)
    {
        if (!string.IsNullOrEmpty(cardId) &&
            CardManager.Instance != null &&
            !CardManager.Instance.IsFaceDown(cardId))
        {
            onComplete?.Invoke();
            return;
        }

        StartFlip(targetFaceDown: false, cardId, onComplete);
    }

    public void FlipToFaceDown(string cardId = null, Action onComplete = null)
    {
        if (!string.IsNullOrEmpty(cardId) &&
            CardManager.Instance != null &&
            CardManager.Instance.IsFaceDown(cardId))
        {
            onComplete?.Invoke();
            return;
        }

        StartFlip(targetFaceDown: true, cardId, onComplete);
    }

    private void StartFlip(bool targetFaceDown, string cardId, Action onComplete)
    {
        if (_flipRoutine != null)
        {
            StopCoroutine(_flipRoutine);
            _flipRoutine = null;
        }

        _flipRoutine = StartCoroutine(FlipRoutine(targetFaceDown, cardId, onComplete));
    }

    private IEnumerator FlipRoutine(bool targetFaceDown, string cardId, Action onComplete)
    {
        Quaternion startRot = transform.rotation;
        Quaternion targetRot = startRot * Quaternion.Euler(flipAxisEuler);

        float baseY = transform.position.y;
        float elapsed = 0f;

        while (elapsed < flipDuration)
        {
            if (_draggable != null && _draggable.IsDragging)
            {
                _flipRoutine = null;
                yield break;
            }

            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / flipDuration);
            float smoothT = Mathf.Sin(t * Mathf.PI * 0.5f);

            float arc = Mathf.Sin(t * Mathf.PI) * flipLiftHeight;
            Vector3 pos = transform.position;
            pos.y = baseY + arc;
            transform.position = pos;

            transform.rotation = Quaternion.Slerp(startRot, targetRot, smoothT);
            yield return null;
        }

        if (_draggable == null || !_draggable.IsDragging)
        {
            Vector3 finalPos = transform.position;
            finalPos.y = baseY;
            transform.position = finalPos;
            transform.rotation = targetRot;
        }

        if (!string.IsNullOrEmpty(cardId) && CardManager.Instance != null)
        {
            CardManager.Instance.SetFaceDown(cardId, targetFaceDown);
        }

        _flipRoutine = null;
        onComplete?.Invoke();
    }

    /// <summary>
    /// Smoothly glides the card to dropOrigin, reveals it face-up if requested,
    /// moves it to CardLocation.PlayPile, and releases it to physics + settling.
    /// </summary>
    public void AnimatePlayToPile(
        string cardId,
        Transform dropOrigin,
        float duration = -1f,
        Action onComplete = null)
    {
        if (_flipRoutine != null)
        {
            StopCoroutine(_flipRoutine);
            _flipRoutine = null;
        }

        if (_moveRoutine != null)
        {
            StopCoroutine(_moveRoutine);
            _moveRoutine = null;
        }

        float actualDuration = duration >= 0f ? duration : defaultPlayLerpDuration;
        _moveRoutine = StartCoroutine(PlayToPileRoutine(cardId, dropOrigin, actualDuration, onComplete));
    }

    private IEnumerator PlayToPileRoutine(
        string cardId,
        Transform dropOrigin,
        float duration,
        Action onComplete)
    {
        transform.SetParent(null);
        _settler?.CancelSettling();
        PrepareKinematicForMotion();

        if (dropOrigin != null && duration > 0f)
        {
            Vector3 startPos = transform.position;
            Vector3 endPos = dropOrigin.position;

            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                float smoothT = Mathf.SmoothStep(0f, 1f, t);

                transform.position = Vector3.Lerp(startPos, endPos, smoothT);
                yield return null;
            }

            transform.position = endPos;
        }

        if (!string.IsNullOrEmpty(cardId) && CardManager.Instance != null)
        {
            CardManager.Instance.MoveCard(cardId, CardLocation.PlayPile);
        }

        ReleaseToPhysicsAndSettler();
        _moveRoutine = null;
        onComplete?.Invoke();
    }

    private void PrepareKinematicForMotion()
    {
        if (_rb == null) _rb = GetComponent<Rigidbody>();
        if (_rb != null)
        {
            if (!_rb.isKinematic)
            {
                _rb.linearVelocity = Vector3.zero;
                _rb.angularVelocity = Vector3.zero;
            }
            _rb.isKinematic = true;
            _rb.useGravity = false;
        }
    }

    private void ReleaseToPhysicsAndSettler()
    {
        if (_rb == null) _rb = GetComponent<Rigidbody>();
        if (_rb != null)
        {
            _rb.isKinematic = false;
            _rb.useGravity = true;
            _rb.WakeUp();
        }

        if (_settler == null) _settler = GetComponent<s_CardSettler>();
        _settler?.BeginSettling();
    }

    public void SetDefaultTargetScale(Vector3 scale)
    {
        defaultTargetScale = scale;
    }
}