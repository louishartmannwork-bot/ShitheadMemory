using System;
using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(Collider), typeof(Rigidbody))]
public class DraggableCard : MonoBehaviour
{
    [Header("Drag Settings")]
    [SerializeField] private float dragHeight = 0.6f;
    [SerializeField] private float followSpeed = 20f;

    public string CardId { get; private set; }
    public bool IsDragging => _isDragging;

    public event Action<DraggableCard> OnDragStarted;
    public event Action<DraggableCard> OnDragEnded;

    private Camera _cam;
    private Rigidbody _rb;
    private Plane _dragPlane;
    private Vector3 _dragOffset;
    private Vector3 _targetPosition;
    private bool _isDragging;
    private bool _isHovered;

    public void SetCardId(string cardId)
    {
        CardId = cardId;
    }

    private void Awake()
    {
        _cam = Camera.main;
        _rb = GetComponent<Rigidbody>();
        _targetPosition = transform.position;
    }

    private void Update()
    {
        if (!_isDragging) return;

        if (Mouse.current == null)
        {
            CancelDrag();
            return;
        }

        if (TryGetMouseWorldPoint(out Vector3 hitPoint))
        {
            _targetPosition = new Vector3(
                hitPoint.x + _dragOffset.x,
                dragHeight,
                hitPoint.z + _dragOffset.z
            );
        }

        transform.position = Vector3.Lerp(
            transform.position,
            _targetPosition,
            Time.deltaTime * followSpeed
        );

        if (Mouse.current.leftButton.wasReleasedThisFrame)
        {
            FinishDrag();
        }
    }

    private void OnMouseEnter()
    {
        if (_isDragging) return;
        _isHovered = true;

        if (!string.IsNullOrEmpty(CardId) &&
            CardManager.Instance != null &&
            CardManager.Instance.TryGetLocation(CardId, out CardLocation loc) &&
            loc == CardLocation.PlayerHand)
        {
            PlayerHandZone.Instance?.SetHoveredCard(CardId);
        }
    }

    private void OnMouseExit()
    {
        if (!_isHovered) return;
        _isHovered = false;

        if (!string.IsNullOrEmpty(CardId))
        {
            PlayerHandZone.Instance?.ClearHoveredCard(CardId);
        }
    }

    private void OnMouseDown()
    {
        if (_isDragging) return;
        BeginDrag();
    }

    public void BeginDrag()
    {
        if (_isDragging) return;

        if (_cam == null)
        {
            _cam = Camera.main;
        }

        if (_isHovered && !string.IsNullOrEmpty(CardId))
        {
            _isHovered = false;
            PlayerHandZone.Instance?.ClearHoveredCard(CardId);
        }

        _isDragging = true;

        s_CardSettler settler = GetComponent<s_CardSettler>();
        if (settler != null)
        {
            settler.CancelSettling();
        }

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

        if (CardManager.Instance != null && !string.IsNullOrEmpty(CardId))
        {
            CardManager.Instance.MoveCard(CardId, CardLocation.Dragged);
        }

        _dragPlane = new Plane(Vector3.up, new Vector3(0f, dragHeight, 0f));

        if (TryGetMouseWorldPoint(out Vector3 hitPoint))
        {
            _dragOffset = new Vector3(
                transform.position.x - hitPoint.x,
                0f,
                transform.position.z - hitPoint.z
            );
        }
        else
        {
            _dragOffset = Vector3.zero;
        }

        _targetPosition = new Vector3(transform.position.x, dragHeight, transform.position.z);
        OnDragStarted?.Invoke(this);
    }

    public static event Action<DraggableCard> OnAnyDragEnded;

    private void FinishDrag()
    {
        if (!_isDragging) return;
        _isDragging = false;
        OnDragEnded?.Invoke(this);
        OnAnyDragEnded?.Invoke(this);
    }

    public void CancelDrag()
    {
        if (!_isDragging) return;
        _isDragging = false;
        OnDragEnded?.Invoke(this);
        OnAnyDragEnded?.Invoke(this);
    }

    private bool TryGetMouseWorldPoint(out Vector3 worldPoint)
    {
        if (_cam == null || Mouse.current == null)
        {
            worldPoint = Vector3.zero;
            return false;
        }

        Vector2 screenPos = Mouse.current.position.ReadValue();
        Ray ray = _cam.ScreenPointToRay(screenPos);

        if (_dragPlane.Raycast(ray, out float enter))
        {
            worldPoint = ray.GetPoint(enter);
            return true;
        }

        worldPoint = Vector3.zero;
        return false;
    }
}