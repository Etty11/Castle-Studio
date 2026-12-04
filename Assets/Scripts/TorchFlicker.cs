using UnityEngine;

[DisallowMultipleComponent, RequireComponent(typeof(Light))]
public sealed class TorchFlicker : MonoBehaviour
{
    Light lamp;
    float restingIntensity;
    float phase;

    void Awake()
    {
        lamp = GetComponent<Light>();
        restingIntensity = lamp.intensity;
        phase = Mathf.Repeat(Vector3.Dot(transform.position, new Vector3(7.21f, 4.12f, 2.67f)), 100f);
    }

    void Update()
    {
        float time = Time.time;
        float slow = Mathf.PerlinNoise(phase, time * 2.1f) - .5f;
        float quick = Mathf.PerlinNoise(phase + 31f, time * 6.4f) - .5f;
        lamp.intensity = restingIntensity * (1f + .18f * slow + .07f * quick);
    }

    void OnDisable()
    {
        if (lamp) lamp.intensity = restingIntensity;
    }
}
