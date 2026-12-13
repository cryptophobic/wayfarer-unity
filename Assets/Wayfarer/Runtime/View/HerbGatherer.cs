using System;
using System.Collections.Generic;
using UnityEngine;
using Wayfarer.Battle;

namespace Wayfarer.View
{
    /// The herb witch about her bog: from her fire to a few places by the water or the reeds, a
    /// stoop to pick at each, back to stir the cauldron, a rest, and again. When the hero comes near
    /// she stops and turns to him (one talks to her where she stands). Only for the eye: the world
    /// file keeps her where it put her; WorldView plans her ways (HerbWays).
    public sealed class HerbGatherer : MonoBehaviour
    {
        /// The hero, set by Explorer when he is made.
        public static Transform Hero;

        public float speed = 0.8f;          // metres a second, an unhurried walk
        public float heedHero = 2.6f;       // nearer than this, she stops for him

        Animator anim;
        Vector3 home, camp;
        bool hasCamp;
        Func<int, List<Vector3>> wayTo;     // to the n-th place she picks at (null: none); -1: home
        int places;
        Func<int, Vector3> lookAt;          // which way she faces picking there (the water)
        System.Random rng;
        Quaternion offset;                  // the model's own turn (its file may face backwards)

        readonly List<Vector3> way = new();
        int next;
        float wait;
        string playing;
        int stage;                          // 0 resting, 1 walking out, 2 picking, 3 walking home, 4 stirring
        int picksLeft, place;
        bool heeding;

        public void Begin(Animator animator, Vector3 home, Vector3? camp, int places, Func<int, List<Vector3>> wayTo,
                          Func<int, Vector3> lookAt, int seed, Quaternion offset)
        {
            this.offset = offset;
            anim = animator;
            this.home = home;
            hasCamp = camp.HasValue;
            this.camp = camp ?? home;
            this.places = places;
            this.wayTo = wayTo;
            this.lookAt = lookAt;
            rng = new System.Random(seed);
            wait = 2f + (float)rng.NextDouble() * 4f;
        }

        void Play(string state, float fade = 0.2f)
        {
            if (anim == null || playing == state) return;
            playing = state;
            anim.CrossFadeInFixedTime(state, fade);
        }

        void Face(Vector3 target, float turnSpeed = 360f)
        {
            var d = target - transform.position;
            d.y = 0f;
            if (d.sqrMagnitude < 0.0001f) return;
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(d) * offset, turnSpeed * Time.deltaTime);
        }

        void Update()
        {
            if (anim == null || places == 0) return;
            // the hero near: stand, look at him (talking with her happens here)
            if (Hero != null && Vector3.Distance(Hero.position, transform.position) < heedHero)
            {
                if (!heeding) { heeding = true; Play(UnitAnims.Idle); }
                Face(Hero.position, 240f);
                return;
            }
            if (heeding) { heeding = false; playing = null; if (stage is 1 or 3) Play(UnitAnims.Walk); }

            switch (stage)
            {
                case 0:   // resting at home
                case 2:   // picking
                case 4:   // stirring
                    if (stage == 2) Face(lookAt(place));
                    if (stage == 4) Face(camp);
                    wait -= Time.deltaTime;
                    if (wait > 0f) break;
                    if (stage == 2 && --picksLeft > 0) { Pick(); break; }
                    if (stage == 4) { Rest(); break; }
                    if (stage == 0) { picksLeft = 0; GoOut(2 + rng.Next(2)); break; }
                    // done picking here: another place, or home
                    if (trips > 0) GoOut(trips); else GoHome();
                    break;
                case 1:
                case 3:
                    if (Walk())
                    {
                        if (stage == 1) { picksLeft = 2 + rng.Next(2); Pick(); }
                        else if (hasCamp) { stage = 4; Play(UnitAnims.Interact, 0.25f); wait = 2.2f; }
                        else Rest();
                    }
                    break;
            }
        }

        int trips;   // places still to visit this round

        void GoOut(int count)
        {
            trips = count - 1;
            place = rng.Next(places);
            if (!Follow(wayTo(place))) { GoHome(); return; }
            stage = 1;
            Play(UnitAnims.Walk);
        }

        void GoHome()
        {
            trips = 0;
            if (!Follow(wayTo(-1))) { Rest(); return; }
            stage = 3;
            Play(UnitAnims.Walk);
        }

        void Rest()
        {
            stage = 0;
            playing = null;
            Play(UnitAnims.Idle);
            wait = 5f + (float)rng.NextDouble() * 8f;
        }

        void Pick()
        {
            // a stoop and a reach (Interact plays once and goes back to idle by itself)
            stage = 2;
            playing = null;
            Play(UnitAnims.Interact, 0.15f);
            wait = 1.6f + (float)rng.NextDouble() * 0.6f;
        }

        bool Follow(List<Vector3> points)
        {
            way.Clear();
            if (points == null || points.Count == 0) return false;
            way.AddRange(points);
            next = 0;
            return true;
        }

        /// A step along the way; true when at its end.
        bool Walk()
        {
            if (next >= way.Count) return true;
            var p = transform.position;
            var target = way[next];
            var flat = new Vector3(target.x - p.x, 0f, target.z - p.z);
            float step = speed * Time.deltaTime;
            if (flat.magnitude <= step)
            {
                transform.position = target;
                next++;
                return next >= way.Count;
            }
            var move = flat.normalized * step;
            // the height between two points of the way follows the ground under them
            float t = 1f - (flat.magnitude - step) / Mathf.Max(0.001f, flat.magnitude);
            transform.position = new Vector3(p.x + move.x, Mathf.Lerp(p.y, target.y, t), p.z + move.z);
            Face(target, 300f);
            return false;
        }
    }
}
