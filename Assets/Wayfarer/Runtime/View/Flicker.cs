using UnityEngine;

namespace Wayfarer.View
{
    /// A fire's light: its brightness and a little of its place waver like flames (smooth noise,
    /// each fire out of step with the others). Only for the eye.
    public sealed class Flicker : MonoBehaviour
    {
        public float intensity = 1.2f;
        Light glow;
        Vector3 home;
        float seed;

        void Start()
        {
            glow = GetComponent<Light>();
            home = transform.localPosition;
            seed = Random.value * 100f;
        }

        void Update()
        {
            if (glow == null) return;
            float t = Time.time * 6f + seed;
            float n = Mathf.PerlinNoise(t, seed) * 0.7f + Mathf.PerlinNoise(t * 2.7f, seed + 5f) * 0.3f;
            glow.intensity = intensity * (0.7f + 0.6f * n);
            transform.localPosition = home + new Vector3(Mathf.PerlinNoise(t * 0.5f, 1f) - 0.5f, 0f, Mathf.PerlinNoise(1f, t * 0.5f) - 0.5f) * 0.05f;
        }
    }
}
