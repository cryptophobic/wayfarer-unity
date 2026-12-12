using System;
using UnityEngine;

namespace Wayfarer.View
{
    /// A small bird with no animation of its own (a hen, a duck), made alive by moving the whole
    /// model: on the ground it stands, looks about, pecks a few times, takes a few steps; on the
    /// water it glides, turns, now and then dips its head under. It keeps within `range` metres of
    /// where it was put and only where `may` says it may be (the ground's walkable tiles, or the
    /// pond's water). Purely for the eye: it blocks nothing and the world's rules never see it.
    public sealed class Critter : MonoBehaviour
    {
        public bool swims;
        public float range = 2.5f;
        public float speed = 0.45f;
        public Func<Vector3, bool> may;          // may it be at this point (world)?
        public Func<Vector3, float> height;      // where its feet (or its belly on the water) are at a point

        Transform body;                          // the model, tilted for a peck or a dip
        Vector3 home, target;
        float wait, phase, stepPhase;
        int pecks;
        enum Doing { Stand, Peck, Walk }
        Doing doing;
        System.Random rng;

        public void Begin(Transform model, int seed)
        {
            body = model;
            home = transform.position;
            rng = new System.Random(seed);
            wait = (float)rng.NextDouble() * 3f;
            doing = Doing.Stand;
        }

        float R() => (float)rng.NextDouble();

        void Update()
        {
            if (body == null || rng == null) return;
            float dt = Time.deltaTime;
            switch (doing)
            {
                case Doing.Stand:
                    wait -= dt;
                    if (swims) Drift(dt, 0.1f);
                    if (wait > 0f) break;
                    float r = R();
                    if (r < (swims ? 0.25f : 0.45f)) { doing = Doing.Peck; pecks = swims ? 1 : 2 + rng.Next(3); phase = 0f; }
                    else if (r < 0.85f && PickTarget()) doing = Doing.Walk;
                    else { wait = 0.6f + R() * 1.2f; Turn((R() - 0.5f) * 120f); }
                    break;
                case Doing.Peck:
                    // a hen: quick pecks; a duck: one slow dip, head under, tail up
                    float len = swims ? 2.2f : 0.32f;
                    phase += dt / len;
                    float tilt = Mathf.Sin(Mathf.Clamp01(phase) * Mathf.PI) * (swims ? 70f : 40f);
                    body.localRotation = Quaternion.Euler(tilt, 0f, 0f);
                    if (phase >= 1f)
                    {
                        phase = 0f;
                        if (--pecks <= 0) { body.localRotation = Quaternion.identity; doing = Doing.Stand; wait = 0.5f + R() * 2f; }
                    }
                    break;
                case Doing.Walk:
                    var to = target - transform.position;
                    to.y = 0f;
                    if (to.magnitude < 0.05f) { doing = Doing.Stand; wait = 0.4f + R() * 2.5f; body.localPosition = Vector3.zero; break; }
                    var dir = to.normalized;
                    transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(dir), 360f * dt);
                    var next = transform.position + dir * Mathf.Min(to.magnitude, speed * dt);
                    if (may != null && !may(next)) { doing = Doing.Stand; wait = 0.3f; break; }
                    next.y = height != null ? height(next) : next.y;
                    transform.position = next;
                    // a hen's bob with each step; a duck just glides
                    stepPhase += dt * 9f;
                    body.localPosition = swims ? Vector3.zero : Vector3.up * Mathf.Abs(Mathf.Sin(stepPhase)) * 0.025f;
                    break;
            }
        }

        /// On the water: a slow sway and the faintest bob, so it never sits dead still.
        void Drift(float dt, float amount)
        {
            stepPhase += dt;
            body.localPosition = Vector3.up * Mathf.Sin(stepPhase * 1.7f) * 0.008f;
            transform.Rotate(0f, Mathf.Sin(stepPhase * 0.6f) * amount * 20f * dt, 0f);
        }

        void Turn(float degrees) => transform.Rotate(0f, degrees, 0f);

        /// A point a little way off, within range of home, that it may go to (a few tries).
        bool PickTarget()
        {
            for (int i = 0; i < 6; i++)
            {
                float a = R() * Mathf.PI * 2f, d = 0.4f + R() * (swims ? 2.2f : 1.2f);
                var t = transform.position + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * d;
                if ((t - home).sqrMagnitude > range * range) continue;
                if (may != null && !may(t)) continue;
                target = t;
                return true;
            }
            return false;
        }
    }
}
