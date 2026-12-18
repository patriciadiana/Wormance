using UnityEngine;

public abstract class Pickup : MonoBehaviour, IVisitor,IInteractable
{
    [SerializeField] private bool allowAIAutoCollect = true;
    [SerializeField] private Transform handTransform;

    private bool _isConsumed;
    private bool _isHeldByPlayer;
        public bool isPicked= false;

    public bool AllowAIAutoCollect => allowAIAutoCollect;

    private void Awake()
    {
        // Ensure trigger callbacks are reliable even when the player uses CharacterController.
        Rigidbody body = GetComponent<Rigidbody>();
        if (body == null)
        {
            body = gameObject.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;
        }
    }

    protected abstract void ApplyPickupEffect(Stats stats);

    public void Visit(IVisitable visitable)
    {
        if (visitable is WormAI worm && worm.Stats != null)
        {
            ApplyPickupEffect(worm.Stats);
        }
    }

    public bool TryCollect(IVisitable visitable)
    {
        if (_isConsumed || visitable == null)
        {
            return false;
        }

        if (visitable is PlayerEntity)
        {
            return false;
        }

        if (visitable is not WormAI worm || worm.Stats == null)
        {
            return false;
        }

        _isHeldByPlayer = false;
        _isConsumed = true;
        visitable.Accept(this);
        Destroy(gameObject);
        return true;
    }

    public bool TryHoldInPlayerHand(PlayerHandInventory handInventory)
    {
        if (_isConsumed || _isHeldByPlayer || handInventory == null || handInventory.HasHeldPickup)
        {
            return false;
        }

        Transform targetHand = handTransform != null ? handTransform : handInventory.HandTransform;
        if (targetHand == null)
        {
            Debug.LogError($"No hand anchor is assigned for pickup {name}.", this);
            return false;
        }

        if (!handInventory.TryHoldPickup(this.gameObject))
        {
            return false;
        }

        _isHeldByPlayer = true;
        transform.SetParent(targetHand, false);
        transform.localPosition = Vector3.zero;
        transform.localRotation = Quaternion.identity;

        SetWorldPhysicsEnabled(false);

        return true;
    }

    private void SetVisualEnabled(bool enabled)
    {
        Renderer[] renderers = GetComponentsInChildren<Renderer>(true);
        foreach (Renderer currentRenderer in renderers)
        {
            currentRenderer.enabled = enabled;
        }
    }

    private void SetWorldPhysicsEnabled(bool enabled)
    {
        Collider[] colliders = GetComponentsInChildren<Collider>(true);
        foreach (Collider col in colliders)
            col.enabled = enabled;

        Rigidbody[] rigidbodies = GetComponentsInChildren<Rigidbody>(true);
        foreach (Rigidbody body in rigidbodies)
        {
            if (!enabled && !body.isKinematic)
            {
                body.linearVelocity = Vector3.zero;
                body.angularVelocity = Vector3.zero;
            }

            body.detectCollisions = enabled;
            body.isKinematic = !enabled;

            if (enabled)
                body.useGravity = true;
        }
    }

    public void OnTriggerEnter(Collider other)
    {
        //HandleTriggerContact(other);
    }

    public void OnTriggerStay(Collider other)
    {
        // Fallback when enter is skipped due to timing/physics order.
        //HandleTriggerContact(other);
    }

    public void HandleTriggerContact(Collider other)
    {
        if (_isConsumed || _isHeldByPlayer)
        {
            return;
        }

        PlayerHandInventory handInventory = ResolveHandInventory(other);
        if (handInventory != null)
        {
            // Just call it normally now, no extra parameters needed
            TryHoldInPlayerHand(handInventory);
            return;
        }

        WormAI worm = other.GetComponentInParent<WormAI>();
        if (worm != null && allowAIAutoCollect)
        {
            TryCollect(worm);
        }
    }

    private PlayerHandInventory ResolveHandInventory(Collider other)
    {
        PlayerHandInventory handInventory = other.GetComponentInParent<PlayerHandInventory>();
        if (handInventory != null)
        {
            return handInventory;
        }

        Transform root = other.transform.root;
        if (root != null)
        {
            handInventory = root.GetComponentInChildren<PlayerHandInventory>(true);
        }

        return handInventory;
    }

    public bool ReleaseFromPlayerHand(Vector3 worldPosition)
    {
        if (_isConsumed || !_isHeldByPlayer)
            return false;

        _isHeldByPlayer = false;

        transform.SetParent(null, true);
        transform.position = worldPosition;

        SetVisualEnabled(true);
        SetWorldPhysicsEnabled(true);

        return true;
    }


    public string GetPrompt()
    {
        return isPicked? "Picked up" : "Pick up";
    }

    public void Interact(GameObject interactor)
    {
        if (interactor == null)
        {
            return;
        }

        PlayerHandInventory handInventory = interactor.GetComponentInParent<PlayerHandInventory>();
        if (handInventory == null)
        {
            handInventory = interactor.GetComponentInChildren<PlayerHandInventory>(true);
        }

        if (handInventory == null)
        {
            return;
        }

        if (_isHeldByPlayer)
        {
            if (handInventory.HeldPickup == gameObject)
                handInventory.SetHeldPickup(null);

            ReleaseFromPlayerHand(interactor.transform.position + interactor.transform.forward * 0.5f);
            return;
        }

        if (handInventory.HasHeldPickup &&
            !handInventory.TryReleaseHeldPickup(
                interactor.transform.position + interactor.transform.forward * 0.5f))
        {
            return;
        }

        TryHoldInPlayerHand(handInventory);
    }
}