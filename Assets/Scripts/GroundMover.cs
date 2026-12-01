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
        if (!Pressed || !ground || !Camera.main || SentencePanel.CoversPointer()) return;
        Ray ray = Camera.main.ScreenPointToRay(Pointer);
        if (ground.Raycast(ray, out RaycastHit hit, Mathf.Infinity))
            destination = new Vector3(hit.point.x, body.position.y, hit.point.z);
    }

    void FixedUpdate()
    {
        body.MovePosition(Vector3.MoveTowards(body.position, destination, speed * Time.fixedDeltaTime));
    }
}
