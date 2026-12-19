using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace Wayfarer.View
{
    /// A beast of the unit models (a cow in its yard, a dog in the street) that now and then walks a
    /// few steps: it stands grazing or idling, then picks a point within `range` metres of where it
    /// was put that it `may` reach in a straight line, walks there with its walk clip, and stands
    /// again. The clips are blended on a mixer (input 0 the resting clip, 1 the walk). Purely for
    /// the eye: it blocks nothing and the world's rules never see it.
    public sealed class Roamer : MonoBehaviour
    {
        public float range = 1.5f;
        [Tooltip("How near (metres, middle to middle) it comes to another beast or person")] public float keep = 1.1f;

        // everyone a roamer keeps clear of: the other roamers, herdsmen, the hero (no domain reload: cleared each Play)
        static readonly List<Transform> bodies = new();
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Forget() => bodies.Clear();

        /// Someone the roaming beasts walk round (they themselves are added by Begin).
        public static void Body(Transform t)
        {
            if (t != null && !bodies.Contains(t)) bodies.Add(t);
        }

        Transform hero;

        /// Would standing at `p` bring it nearer than `keep` to someone else, coming from `from`
        /// (moving away from someone already that near is let be)?
        bool Crowded(Vector3 from, Vector3 p)
        {
            if (hero == null) { var e = FindAnyObjectByType<Explorer>(); if (e != null && e.Hero != null) Body(hero = e.Hero); }
            for (int i = bodies.Count - 1; i >= 0; i--)
            {
                var b = bodies[i];
                if (b == null) { bodies.RemoveAt(i); continue; }
                if (b == transform) continue;
                var o = b.position; o.y = 0f;
                var at = p; at.y = 0f;
                var was = from; was.y = 0f;
                float d = (at - o).sqrMagnitude;
                if (d < keep * keep && d < (was - o).sqrMagnitude) return true;
            }
            return false;
        }
        public float speed = 0.5f;
        public Vector3? drink, bowl;             // where it stands to drink, and the water it bows to
        bool drinking;
        public Func<Vector3, bool> may;          // may it stand at this point (world)?
        public Func<Vector3, float> height;      // the ground's height at a point

        AnimationMixerPlayable mixer;
        Quaternion modelTurn;                    // the model's own turn on top of the way it walks
        float footing;                           // its position above the ground (feet on it)
        Vector3 home, target;
        float wait, walkWeight;
        bool walking;
        System.Random rng;

        /// Take over a beast already standing in its pose: `graph` plays into its Animator through `mixer`.
        public void Begin(AnimationMixerPlayable mixer, float yaw, int seed)
        {
            this.mixer = mixer;
            modelTurn = Quaternion.Inverse(Quaternion.Euler(0f, yaw, 0f)) * transform.rotation;
            home = transform.position;
            footing = height != null ? transform.position.y - height(transform.position) : 0f;
            rng = new System.Random(seed);
            Body(transform);
            wait = 2f + (float)rng.NextDouble() * 8f;   // not all set off at once
        }

        float R() => (float)rng.NextDouble();

        void Update()
        {
            if (rng == null || !mixer.IsValid()) return;
            float dt = Time.deltaTime;
            if (!walking)
            {
                if (drinking && bowl is { } water)   // its nose to the water
                    transform.rotation = Quaternion.RotateTowards(transform.rotation,
                        Quaternion.LookRotation(Vector3.ProjectOnPlane(water - transform.position, Vector3.up)) * modelTurn, 120f * dt);
                wait -= dt;
                if (wait <= 0f)
                {
                    if (PickTarget()) walking = true;
                    else wait = 1f + R() * 3f;
                }
            }
            else
            {
                var to = target - transform.position;
                to.y = 0f;
                if (to.magnitude < 0.05f) Stop();
                else
                {
                    var dir = to.normalized;
                    var face = Quaternion.LookRotation(dir) * modelTurn;
                    transform.rotation = Quaternion.RotateTowards(transform.rotation, face, 120f * dt);
                    // set off only once turned most of the way: no walking sideways
                    if (Quaternion.Angle(transform.rotation, face) < 35f)
                    {
                        var next = transform.position + dir * Mathf.Min(to.magnitude, speed * walkWeight * dt);
                        if (may != null && !may(next) || Crowded(transform.position, next)) Stop();
                        else
                        {
                            if (height != null) next.y = height(next) + footing;
                            transform.position = next;
                        }
                    }
                }
            }
            walkWeight = Mathf.MoveTowards(walkWeight, walking ? 1f : 0f, dt * 3f);
            mixer.SetInputWeight(0, 1f - walkWeight);
            mixer.SetInputWeight(1, walkWeight);
        }

        void Stop()
        {
            walking = false;
            drinking = drink is { } d && (d - transform.position).sqrMagnitude < 0.09f;
            wait = 4f + R() * 10f;   // beasts stand far more than they walk
        }

        /// A point a few steps off, within range of home, reachable in a straight line (a few tries).
        bool PickTarget()
        {
            if (drink is { } d0 && !drinking && R() < 0.6f)
            {
                var to = new Vector3(d0.x, transform.position.y, d0.z);
                if (Clear(transform.position, to)) { target = to; return true; }
            }
            for (int i = 0; i < 8; i++)
            {
                float a = R() * Mathf.PI * 2f, d = 0.6f + R() * range;
                var t = transform.position + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * d;
                if ((t - home).sqrMagnitude > range * range) continue;
                if (!Clear(transform.position, t)) continue;
                target = t;
                return true;
            }
            return false;
        }

        bool Clear(Vector3 from, Vector3 to)
        {
            if (may == null) return true;
            int n = Mathf.CeilToInt(Vector3.Distance(from, to) / 0.3f);
            var last = from;
            for (int i = 1; i <= n; i++)
            {
                var p = Vector3.Lerp(from, to, i / (float)n);
                if (!may(p) || Crowded(last, p)) return false;
                last = p;
            }
            return true;
        }
    }
}
