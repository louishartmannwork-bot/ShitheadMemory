using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
public class s_CardSettler : MonoBehaviour
{
    [Header("Settle Settings")]
    [Tooltip("Speed threshold (m/s or rad/s) below which the card counts as settling.")]
    [SerializeField] private float velocityThreshold = 0.15f;

    [Tooltip("Seconds of settling needed before freezing.")]
    [SerializeField] private float settleDuration = 0.2f;

    [Tooltip("How fast still-time decays during brief micro-jitters (higher = stricter).")]
    [SerializeField] private float jitterDecayRate = 2f;

    [Tooltip("Safety fallback so cards always freeze.")]
    [SerializeField] private float maxFallTime = 1.5f;

    private Rigidbody _rb;
    private float _stillTimer;
    private float _activeTimer;
    private bool _isSettling;

    private void Awake()
    {
        _rb = GetComponent<Rigidbody>();
    }

    private void OnEnable()
    {
        BeginSettling();
    }

    /// <summary>
    /// Call this whenever the card is spawned or released from a drag.
    /// </summary>
    public void BeginSettling()
    {
        _stillTimer = 0f;
        _activeTimer = 0f;
        _isSettling = true;
        _rb.isKinematic = false;
        _rb.useGravity = true;
    }

    /// <summary>
    /// Call this when the player picks up the card so settling doesn't interrupt dragging.
    /// </summary>
    public void CancelSettling()
    {
        _isSettling = false;
    }

    private void FixedUpdate()
    {
        if (!_isSettling || _rb.isKinematic) return;

        _activeTimer += Time.fixedDeltaTime;

        float thresholdSq = velocityThreshold * velocityThreshold;
        bool isNearlyStill =
            _rb.linearVelocity.sqrMagnitude < thresholdSq &&
            _rb.angularVelocity.sqrMagnitude < thresholdSq;

        if (isNearlyStill)
        {
            _stillTimer += Time.fixedDeltaTime;
            if (_stillTimer >= settleDuration)
            {
                FreezeCard();
                return;
            }
        }
        else
        {
            // Decay instead of hard-resetting so minor contact jitter doesn't stall settling forever
            _stillTimer = Mathf.Max(0f, _stillTimer - Time.fixedDeltaTime * jitterDecayRate);
        }

        if (_activeTimer >= maxFallTime)
        {
            FreezeCard();
        }
    }

    private void FreezeCard()
    {
        _isSettling = false;

        if (!_rb.isKinematic)
        {
            _rb.linearVelocity = Vector3.zero;
            _rb.angularVelocity = Vector3.zero;
        }

        _rb.isKinematic = true;
    }
}
