using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

[RequireComponent(typeof(Rigidbody), typeof(CapsuleCollider))]
public sealed class GroundMover : MonoBehaviour
{
    [SerializeField] Collider ground;
    [SerializeField, Min(0.1f)] float speed = 5f;
    Rigidbody body;
    Vector3 destination;
    System.Func<bool> coversPointer;
    float walkLimit = float.PositiveInfinity;
    bool inputEnabled = true;

    public void Configure(Collider floor, System.Func<bool> blockedByUi)
    {
        ground = floor;
        coversPointer = blockedByUi;
    }

    public void SetWalkLimit(float x)
    {
        walkLimit = x;
        destination.x = Mathf.Min(destination.x, x);
    }

    public void StopWalking() => destination = body.position;

    public void MoveForEnding(Vector3 point)
    {
        inputEnabled = false;
        destination = point;
    }

    public static Vector2 Pointer {
        get {
#if ENABLE_INPUT_SYSTEM
            return Mouse.current == null ? Vector2.zero : Mouse.current.position.ReadValue();
#else
            return Input.mousePosition;
#endif
        }
    }

    public static bool Pressed {
        get {
#if ENABLE_INPUT_SYSTEM
            return Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;
#else
            return Input.GetMouseButtonDown(0);
#endif
        }
    }

    public static bool Released {
        get {
#if ENABLE_INPUT_SYSTEM
            return Mouse.current != null && Mouse.current.leftButton.wasReleasedThisFrame;
#else
            return Input.GetMouseButtonUp(0);
#endif
        }
    }

    void Awake()
    {
        body = GetComponent<Rigidbody>();
        body.isKinematic = true;
        body.useGravity = false;
        body.interpolation = RigidbodyInterpolation.Interpolate;
        destination = body.position;
    }

    void Update()
    {
        if (!inputEnabled || !Pressed || !ground || !Camera.main || (coversPointer?.Invoke() ?? SentencePanel.CoversPointer())) return;
        Ray ray = Camera.main.ScreenPointToRay(Pointer);
        if (ground.Raycast(ray, out RaycastHit hit, Mathf.Infinity))
            destination = new Vector3(Mathf.Min(hit.point.x, walkLimit), body.position.y, hit.point.z);
    }

    void FixedUpdate()
    {
        body.MovePosition(Vector3.MoveTowards(body.position, destination, speed * Time.fixedDeltaTime));
    }
}
