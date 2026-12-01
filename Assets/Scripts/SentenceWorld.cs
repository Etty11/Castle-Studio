using UnityEngine;

public sealed class SentenceWorld : MonoBehaviour
{
    [SerializeField] SentencePanel panel;
    [SerializeField] Renderer door;
    [SerializeField] GameObject spikes;

    [SerializeField] Transform bolt;
    Vector3 boltStart;
    Vector3 closedPosition;
    MaterialPropertyBlock colors;

    void Awake()
    {
        if (bolt) boltStart = bolt.localPosition;
        if (door) closedPosition = door.transform.localPosition;


    }

    void OnEnable()
    {
        if (!panel) return;
        panel.BellSilencedChanged += LiftBolt;
        LiftBolt();
        panel.Changed += Apply;
        Apply(panel.Swapped, panel.HasSpikes);
    }

    void OnDisable()
    {
        if (!panel) return;
        panel.Changed -= Apply;
        panel.BellSilencedChanged -= LiftBolt;
    }

    void LiftBolt()
    {
        if (bolt) bolt.localPosition = boltStart + (panel.BellSilenced ? Vector3.up * 2.7f : Vector3.zero);
    }

    void Apply(bool swapped, bool hasSpikes)
    {
        if (door)
        {
            door.transform.localPosition = closedPosition + (swapped ? Vector3.up * 3 : Vector3.zero);
            Color tint = swapped ? Color.green : Color.red;
            colors ??= new MaterialPropertyBlock();
            door.GetPropertyBlock(colors);
            colors.SetColor("_BaseColor", tint);
            colors.SetColor("_Color", tint);
            door.SetPropertyBlock(colors);
        }
        if (spikes) spikes.SetActive(hasSpikes);

    }
}
