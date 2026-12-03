using UnityEngine;

[DisallowMultipleComponent]
public sealed class GhostBreathing : MonoBehaviour
{
    [SerializeField, Min(.1f)] float breathDuration = 3.0f;
    [SerializeField, Min(0f)] float hoverHeight = .25f;
    [SerializeField, Range(0f, .1f)] float breathExpansion = .035f;

    Vector3 restingPosition;
    Vector3 restingScale;
    float phase;

    void OnEnable()
    {
        restingPosition = transform.localPosition;
        restingScale = transform.localScale;
        phase = 0f;
    }

    void LateUpdate()
    {
        phase = Mathf.Repeat(phase + Time.deltaTime / breathDuration, 1f);
        float inhale = .5f * (1f - Mathf.Cos(phase * 2f * Mathf.PI));
        float expansion = breathExpansion * inhale;

        transform.localPosition = restingPosition + Vector3.up * (hoverHeight * inhale);
        transform.localScale = Vector3.Scale(restingScale,
            new Vector3(1f + expansion, 1f + expansion * .5f, 1f + expansion));
    }

    void OnDisable()
    {
        transform.localPosition = restingPosition;
        transform.localScale = restingScale;
    }
}
