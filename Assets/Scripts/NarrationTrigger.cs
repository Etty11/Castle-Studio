using UnityEngine;

[RequireComponent(typeof(BoxCollider))]
public sealed class NarrationTrigger : MonoBehaviour
{
    [SerializeField] SentencePanel panel;

    void Reset() => GetComponent<BoxCollider>().isTrigger = true;

    void OnTriggerEnter(Collider other)
    {
        if (panel && other.attachedRigidbody && other.attachedRigidbody.TryGetComponent<GroundMover>(out _))
            panel.Show();
    }
}
