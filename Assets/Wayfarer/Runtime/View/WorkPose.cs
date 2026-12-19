using UnityEngine;

namespace Wayfarer.View
{
    /// A person at work: over the standing clip the back bends and turns, both hands keep to the
    /// tool (two-bone reach of each arm) and the tool goes through its stroke: a scythe's swing, a
    /// rake's pull, a fork's lift, a hoe's or an axe's blow. Humanoid people of Quaternius (their
    /// bones by name). Only for the eye; they work where they stand.
    [DefaultExecutionOrder(100)]   // after the clip, before what hangs from the hands (FollowUpright)
    public sealed class WorkPose : MonoBehaviour
    {
        sealed class Arm { public Transform upper, lower, hand, index, pinky; public float a, b; }

        Transform person, tool, head, load, spine, chest;
        Vector3 front;        // the way they face, in their own axes (these models look along -z)
        string work;
        Transform pelvis, neck, crown, tongs;
        Vector3? mark;        // what the blows fall on (the anvil's face)
        float length, tall, offset, pace;

        /// For checking: how far (metres) the worse hand is off its grip now, how near the shaft is
        /// to the middle of the body, and how high the tool's working end is over the feet.
        public string Work => work;
        public float Miss { get; private set; }
        public float Near { get; private set; }
        public float End => tool != null && person != null ? tool.position.y - person.position.y : 0f;
        Arm left, right;

        public void Begin(Transform who, Vector3 look, string job, Transform theTool, Transform toolHead, Transform toolLoad, float toolLength, int seed, Vector3? aim = null, Transform leftTool = null)
        {
            person = who; work = job; tool = theTool; head = toolHead; load = toolLoad; length = toolLength; mark = aim; tongs = leftTool;
            front = who.InverseTransformDirection(look).normalized;
            Transform Bone(string name)
            {
                foreach (var t in who.GetComponentsInChildren<Transform>(true)) if (t.name == name) return t;
                return null;
            }
            spine = Bone("spine_01"); chest = Bone("spine_03"); pelvis = Bone("pelvis"); neck = Bone("neck_01");
            Arm Of(string s)
            {
                var arm = new Arm { upper = Bone("upperarm" + s), lower = Bone("lowerarm" + s), hand = Bone("hand" + s), index = Bone("index_01" + s), pinky = Bone("pinky_01" + s) };
                if (arm.upper == null || arm.lower == null || arm.hand == null || arm.index == null || arm.pinky == null) return null;
                arm.a = (arm.lower.position - arm.upper.position).magnitude;
                arm.b = (arm.hand.position - arm.lower.position).magnitude;
                return arm;
            }
            left = Of("_l"); right = Of("_r");
            var top = Bone("Head");
            crown = top;
            if (spine == null || chest == null || top == null || left == null || right == null) { enabled = false; return; }
            tall = Mathf.Max(0.5f, top.position.y - who.position.y);
            if (work == "weed")   // on her knees: the skirt spread on the ground about her
                foreach (Transform t in who)
                    if (t.name == "Skirt") t.localScale = Vector3.Scale(t.localScale, new Vector3(1.15f, 0.5f, 1.25f));
            // mowers of one field keep time, each a beat after the one before; the rest to themselves
            offset = (seed & 1023) / 1023f;
            pace = 0.92f + 0.16f * ((seed >> 5 & 255) / 255f);
            if (work == "mow") { pace = 1f; offset = who.position.x * 0.06f; }
        }

        static float Ease(float t) => Mathf.SmoothStep(0f, 1f, t);
        static float Span(float t, float from, float to) => Mathf.Clamp01((t - from) / (to - from));

        void LateUpdate()
        {
            if (person == null) return;
            var fwd = person.TransformDirection(front);
            fwd.y = 0f;
            fwd.Normalize();
            var side = Vector3.Cross(Vector3.up, fwd);   // their right
            var feet = person.position;
            Vector3 At(float r, float u, float f) => feet + (side * r + Vector3.up * u + fwd * f) * tall;
            float Beat(float seconds) => Mathf.Repeat(Time.time * pace / seconds + offset, 1f);

            Miss = 0f;
            Near = 9f;
            switch (work)
            {
                case "mow":
                {
                    // the blade sweeps from the right round to the left along the ground, and goes
                    // back lifted a little off the stubble
                    float t = Beat(2.6f);
                    float cut = Ease(Span(t, 0.08f, 0.5f)), back = Ease(Span(t, 0.56f, 1f));
                    float yaw = Mathf.Lerp(52f, -58f, cut - back);
                    float lift = Mathf.Sin(Mathf.PI * Span(t, 0.5f, 1f)) * 0.07f;
                    Bend(17f, yaw * 0.62f, fwd, side);
                    var round = Quaternion.AngleAxis(yaw, Vector3.up);
                    Vector3 f = round * fwd, s = round * side;
                    var b = feet + f * tall * 0.86f + s * tall * 0.1f + Vector3.up * (0.05f + lift);
                    var k = feet + Quaternion.AngleAxis(yaw * 0.72f, Vector3.up) * (fwd * 0.36f + side * 0.04f) * tall + Vector3.up * tall * 0.56f;
                    Tool(b, k, f);
                    level = b.y;
                    Hands(0.84f, 1.28f, side, fwd, 0.12f);
                    if (head != null) head.rotation = Quaternion.LookRotation(-s + f * 0.25f, Vector3.up);
                    break;
                }
                case "rake":
                {
                    float t = Beat(2.9f);
                    float pull = Ease(Span(t, 0.1f, 0.6f)), reach = Ease(Span(t, 0.66f, 1f));
                    float o = pull - reach;
                    Bend(Mathf.Lerp(30f, 12f, o), Mathf.Lerp(-8f, 14f, o), fwd, side);
                    var b = At(0.05f, 0f, Mathf.Lerp(1.22f, 0.6f, o)) + Vector3.up * (0.07f + Mathf.Sin(Mathf.PI * Span(t, 0.6f, 1f)) * 0.16f);
                    Tool(b, At(0.1f, 0.6f, Mathf.Lerp(0.4f, 0.26f, o)), fwd);
                    level = b.y;
                    Hands(0.86f, 1.22f, side, fwd);
                    if (head != null) head.rotation = Quaternion.LookRotation(fwd, Vector3.up);
                    break;
                }
                case "fork":
                {
                    // into the heap before the feet, up with a forkful onto the stack, down empty
                    float t = Beat(4.2f);
                    float up = Ease(Span(t, 0.26f, 0.52f)), down = Ease(Span(t, 0.72f, 0.98f));
                    float o = up - down, stab = Mathf.Sin(Mathf.PI * Span(t, 0.06f, 0.26f));
                    Bend(Mathf.Lerp(34f, 2f, o) + stab * 5f, Mathf.Lerp(-24f, 8f, o), fwd, side);
                    // held to his left side: the butt goes past the hip, not through it
                    var dir = Vector3.Slerp((fwd * 0.8f - Vector3.up * 0.5f + side * 0.2f).normalized, (fwd * 0.42f + Vector3.up * 0.9f + side * 0.12f).normalized, o);
                    Hold(At(0.06f, Mathf.Lerp(0.46f, 0.74f, o), Mathf.Lerp(0.42f, 0.36f, o) + stab * 0.08f), dir, 0.7f, fwd);
                    level = feet.y + Mathf.Lerp(0.2f, 1.8f, o);
                    Hands(0.7f, 1.16f, side, fwd);
                    if (head != null)
                    {
                        var along = -tool.up;   // the tines go on from the shaft, levelling as they lift
                        var flat = Vector3.ProjectOnPlane(along, Vector3.up).normalized;
                        head.rotation = Quaternion.LookRotation(Vector3.Slerp(along, (flat + Vector3.up * 0.25f).normalized, 0.35f + 0.4f * o), Vector3.up);
                    }
                    if (load != null) load.gameObject.SetActive(t > 0.2f && t < 0.7f);
                    break;
                }
                case "punt":    // a long pole off the lake's bed, over the boat's right side
                {
                    float t = Beat(4.4f), o = Ease(Span(t, 0.1f, 0.6f)) - Ease(Span(t, 0.7f, 1f));
                    Bend(Mathf.Lerp(4f, 16f, o), Mathf.Lerp(10f, 24f, o), fwd, side);
                    Tool(At(0.46f, -0.5f, Mathf.Lerp(0.3f, -0.55f, o)), At(0.24f, 0.66f, Mathf.Lerp(0.3f, 0.2f, o)), fwd);
                    Hands(1.3f, 1.75f, side, fwd);
                    break;
                }
                case "hoe":
                case "chop":
                {
                    bool axe = work == "chop";
                    float t = Beat(axe ? 3.4f : 2.5f);
                    float raise = Ease(Span(t, 0.12f, axe ? 0.5f : 0.55f)), hit = Span(t, axe ? 0.58f : 0.6f, axe ? 0.68f : 0.74f);
                    float o = raise - hit * hit;
                    Bend(Mathf.Lerp(axe ? 26f : 24f, axe ? -8f : 6f, o), 0f, fwd, side);
                    if (axe)
                    {
                        Tool(At(0f, Mathf.Lerp(0.44f, 1.42f, o), Mathf.Lerp(0.72f, 0.02f, o * o)),
                             At(0.02f, Mathf.Lerp(0.62f, 1.12f, o), Mathf.Lerp(0.4f, 0.3f, o)), fwd);
                        Hands(Mathf.Lerp(0.62f, 0.46f, o), 0.78f, side, fwd);
                    }
                    else   // the hoe to his left side as well: up before him, down into the bed
                    {
                        var dir = Vector3.Slerp((fwd * 0.62f - Vector3.up * 0.78f + side * 0.22f).normalized, (fwd * 0.75f + Vector3.up * 0.62f + side * 0.3f).normalized, o);
                        Hold(At(0.08f, Mathf.Lerp(0.43f, 0.6f, o), 0.36f), dir, 0.8f, fwd);
                        level = feet.y + Mathf.Lerp(0.02f, 1.5f, o);
                        Hands(0.8f, 1.2f, side, fwd);
                    }
                    if (head != null)
                    {
                        var along = tool.up;
                        var edge = axe ? Vector3.Cross(side, along) : Vector3.Cross(side, along);
                        if (axe && Vector3.Dot(edge, o > 0.5f ? Vector3.up : fwd - Vector3.up) < 0f) edge = -edge;
                        head.rotation = Quaternion.LookRotation(edge, along);
                        if (!axe) head.rotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(fwd, along), along);
                    }
                    break;
                }
                case "hammer":
                {
                    // blows on the anvil before him, three and a rest
                    float t = Beat(3.6f), o = 1f;
                    if (t < 0.75f)
                    {
                        float q = Mathf.Repeat(t / 0.25f, 1f);
                        o = q < 0.6f ? Ease(q / 0.6f) : 1f - Span(q, 0.6f, 0.75f);
                    }
                    else o = 0.35f;
                    Bend(Mathf.Lerp(20f, 8f, o), Mathf.Lerp(-8f, 10f, o), fwd, side);
                    var face = mark ?? At(0f, 0.55f, 0.62f);   // the anvil's face, the hot iron on it
                    var away = Vector3.ProjectOnPlane(person.position - face, Vector3.up).normalized;
                    var down = face + away * 0.31f + Vector3.up * 0.1f + side * 0.03f;
                    var up = At(0.2f, 0.9f, 0.2f);
                    var dir = Vector3.Slerp((-away * 0.97f - Vector3.up * 0.16f).normalized, (fwd * 0.35f + Vector3.up * 0.93f).normalized, o);
                    Hold(Vector3.Lerp(down, up, o), dir, 0.31f, fwd);
                    Settle(0.31f, -1f, side, fwd);
                    Reach(right, tool.position + tool.up * 0.31f, tool.up, side, fwd, 1f);
                    var grip = face + away * 0.36f - side * 0.2f + Vector3.up * 0.1f;   // the tongs in his left
                    Reach(left, grip, (face - grip).normalized, side, fwd, -1f);
                    if (tongs != null) tongs.SetPositionAndRotation(Palm(left), Quaternion.LookRotation(face + Vector3.up * 0.03f - Palm(left), Vector3.up));
                    if (head != null) head.rotation = Quaternion.LookRotation(Vector3.Cross(side, tool.up), tool.up);
                    break;
                }
                case "reap":
                case "weed":
                {
                    // bent over the ground: the left hand takes hold, the right one cuts or pulls
                    float t = Beat(work == "reap" ? 2.4f : 3f);
                    float cut = Ease(Span(t, 0.3f, 0.55f)) - Ease(Span(t, 0.65f, 1f));
                    float rise = Ease(Span(t, 0.55f, 0.72f)) - Ease(Span(t, 0.85f, 1f));
                    bool reap = work == "reap";
                    // weeding she is down on her knees (her skirt hides them), reaping he stoops
                    if (!reap && pelvis != null) pelvis.position -= Vector3.up * tall * 0.38f;
                    Bend((reap ? 62f : 40f) - rise * 12f, Mathf.Lerp(8f, -10f, cut), fwd, side);
                    float low = reap ? 0.42f : 0.13f;
                    Reach(left, At(-0.1f - rise * 0.1f, low + 0.1f + rise * 0.14f, reap ? 0.42f : 0.38f), Vector3.up, side, fwd, -1f);
                    var grip = At(Mathf.Lerp(0.26f, 0.02f, cut), low + (reap ? 0f : rise * 0.16f), Mathf.Lerp(0.36f, reap ? 0.43f : 0.38f, cut));
                    if (tool != null)   // no farther than the arm goes
                    {
                        var arm = grip - right.upper.position;
                        grip = right.upper.position + Vector3.ClampMagnitude(arm, Span_(right));
                    }
                    if (tool != null)
                    {
                        var edge = Quaternion.AngleAxis(Mathf.Lerp(35f, -45f, cut), Vector3.up) * fwd;
                        tool.rotation = Quaternion.LookRotation(Vector3.up, -edge);   // the handle back toward the hand, the hook level
                        tool.position = grip + edge * 0.08f;
                        if (head != null) head.localRotation = Quaternion.Euler(0f, -90f, 0f);
                    }
                    Reach(right, grip, tool != null ? tool.up : Vector3.up, side, fwd, 1f);
                    break;
                }
                case "carry":   // a basket on the left arm, held out before the hip, clear of the skirt
                {
                    Reach(left, At(-0.31f, 0.60f + Mathf.Sin(Time.time * 0.9f * pace + offset * 6f) * 0.006f, 0.2f), fwd, side, fwd, -1f);
                    break;
                }
                case "smoke":
                {
                    float t = Time.time * 0.5f * pace + offset * 6f;
                    Bend(9f, Mathf.Sin(t) * 10f, fwd, side);
                    var hold = At(0.02f + Mathf.Sin(t) * 0.12f, 0.74f + Mathf.Sin(t * 2.1f) * 0.02f, 0.34f);
                    Reach(right, hold + (side * 0.06f) * tall, Vector3.up, side, fwd, 1f);
                    Reach(left, hold - (side * 0.06f) * tall, Vector3.up, side, fwd, -1f);
                    if (tool != null) tool.SetPositionAndRotation((Palm(right) + Palm(left)) * 0.5f + Vector3.up * 0.02f, Quaternion.LookRotation(fwd, Vector3.up));
                    break;
                }
            }
        }

        /// The back over the hips: forward by `pitch`, round by `yaw` (degrees), shared by two joints.
        void Bend(float pitch, float yaw, Vector3 fwd, Vector3 side)
        {
            var half = Quaternion.AngleAxis(yaw * 0.5f, Vector3.up) * Quaternion.AngleAxis(pitch * 0.5f, side);
            spine.rotation = half * spine.rotation;
            chest.rotation = half * chest.rotation;
        }

        /// The tool from its working end at `b` up through `through`, `face` the way it is turned to.
        void Tool(Vector3 b, Vector3 through, Vector3 face)
        {
            if (tool == null) return;
            var up = (through - b).normalized;
            var z = Vector3.ProjectOnPlane(-face, up);
            tool.SetPositionAndRotation(b, Quaternion.LookRotation(z.sqrMagnitude > 1e-5f ? z : Vector3.ProjectOnPlane(Vector3.right, up), up));
            if (head != null) head.localPosition = Vector3.zero;
        }

        /// The tool by the hand at `grip`, `at` metres from its working end, that end off along `dir`.
        void Hold(Vector3 grip, Vector3 dir, float at, Vector3 face) => Tool(grip + dir * at, grip, face);

        float Span_(Arm arm) => (arm.a + arm.b) * 0.97f + (arm.index.position - arm.hand.position).magnitude * 0.85f;
        static Vector3 Palm(Arm arm) => Vector3.Lerp(arm.hand.position, (arm.index.position + arm.pinky.position) * 0.5f, 0.85f);

        float? level;   // how high the tool's working end must come to be, through the next Settle

        /// The tool brought where both hands can have it: never out of an arm's reach (a hand would
        /// stop short of it in the air), never through the body (kept a forearm's breadth before it).
        void Settle(float low, float high, Vector3 side, Vector3 fwd, float nib = 0f)
        {
            float? want = level;
            level = null;
            if (tool == null) return;
            const float girth = 0.2f;
            for (int i = 0; i < 24; i++)
            {
                var off = tool.forward * nib;
                var push = Vector3.zero;
                void Within(Arm arm, float at)
                {
                    var d = tool.position + tool.up * at + off - arm.upper.position;
                    float over = d.magnitude - Span_(arm);
                    if (over > 0f) push -= d.normalized * over;
                }
                Within(right, low);
                if (high >= 0f) Within(left, high);
                if (pelvis != null && neck != null)
                {
                    var (on, body) = Closest(tool.position, tool.position + tool.up * length, pelvis.position, neck.position);
                    var gap = on - body;
                    float lack = girth - gap.magnitude;
                    if (lack > 0f) push += (Vector3.Dot(gap, fwd) > 0.02f ? gap.normalized : fwd) * lack;
                }
                if (crown != null)   // and clear of the hat's brim
                {
                    var brim = crown.position + crown.up * 0.1f;
                    var (on, _) = Closest(tool.position, tool.position + tool.up * length, brim, brim + Vector3.up * 0.01f);
                    var gap = Vector3.ProjectOnPlane(on - brim, Vector3.up);
                    float lack = (work is "fork" ? 0.17f : work is "mow" ? 0.12f : 0.25f) - (on - brim).magnitude;
                    if (lack > 0f) push += (gap.sqrMagnitude > 1e-4f ? gap.normalized : fwd) * lack * 0.7f;
                }
                if (push.sqrMagnitude < 1e-6f && (want == null || Mathf.Abs(tool.position.y - want.Value) < 0.01f)) break;
                tool.position += push * 0.8f;
                if (want is { } y)   // turned about the right hand till its end is as high as it should be
                {
                    var grip = tool.position + tool.up * low;
                    var dir = -tool.up;
                    var flat = Vector3.ProjectOnPlane(dir, Vector3.up).normalized;
                    float fall = Mathf.Clamp((y - grip.y) / low, -0.95f, 0.95f);
                    dir = flat * Mathf.Sqrt(1f - fall * fall) + Vector3.up * fall;
                    var turned = Quaternion.FromToRotation(-tool.up, dir) * tool.rotation;
                    tool.SetPositionAndRotation(grip + dir * low, turned);
                }
            }
            if (pelvis != null && neck != null)
            {
                var (on, body) = Closest(tool.position, tool.position + tool.up * length, pelvis.position, neck.position);
                Near = (on - body).magnitude;
            }
        }

        /// The nearest points of two segments.
        static (Vector3, Vector3) Closest(Vector3 a0, Vector3 a1, Vector3 b0, Vector3 b1)
        {
            (Vector3, Vector3) best = (a0, b0);
            float least = float.MaxValue;
            for (int i = 0; i <= 16; i++)
            {
                var p = Vector3.Lerp(a0, a1, i / 16f);
                var ab = b1 - b0;
                var q = b0 + ab * Mathf.Clamp01(Vector3.Dot(p - b0, ab) / ab.sqrMagnitude);
                if ((p - q).sqrMagnitude < least) { least = (p - q).sqrMagnitude; best = (p, q); }
            }
            return best;
        }

        /// The right hand at `low` and the left at `high` along the shaft (metres from its working
        /// end); `nib`: that far off the shaft, on the handles.
        void Hands(float low, float high, Vector3 side, Vector3 fwd, float nib = 0f)
        {
            if (tool == null) return;
            Settle(low, Mathf.Min(high, length - 0.05f), side, fwd, nib);
            var off = tool.forward * nib;
            Reach(right, tool.position + tool.up * low + off, tool.up, side, fwd, 1f);
            Reach(left, tool.position + tool.up * Mathf.Min(high, length - 0.05f) + off, tool.up, side, fwd, -1f);
        }

        /// The arm's palm to `target`, the fist closed about `along`; the elbow down and out.
        void Reach(Arm arm, Vector3 target, Vector3 along, Vector3 side, Vector3 fwd, float sign)
        {
            float palm = (arm.index.position - arm.hand.position).magnitude * 0.85f;
            var from = arm.upper.position;
            var wrist = target - (target - from).normalized * palm;
            var d = wrist - from;
            float len = Mathf.Clamp(d.magnitude, Mathf.Abs(arm.a - arm.b) + 0.01f, (arm.a + arm.b) * 0.995f);
            var dir = d.normalized;
            wrist = from + dir * len;
            float cos = Mathf.Clamp((arm.a * arm.a + len * len - arm.b * arm.b) / (2f * arm.a * len), -1f, 1f);
            var pole = Vector3.ProjectOnPlane(Vector3.down + side * sign * 0.7f - fwd * 0.2f, dir).normalized;
            var elbow = from + dir * (cos * arm.a) + pole * (Mathf.Sqrt(1f - cos * cos) * arm.a);
            arm.upper.rotation = Quaternion.FromToRotation(arm.lower.position - from, elbow - from) * arm.upper.rotation;
            arm.lower.rotation = Quaternion.FromToRotation(arm.hand.position - arm.lower.position, wrist - arm.lower.position) * arm.lower.rotation;
            // the fingers on past the wrist to the shaft, then the fist's line along it
            var fingers = (arm.index.position + arm.pinky.position) * 0.5f - arm.hand.position;
            arm.hand.rotation = Quaternion.FromToRotation(fingers, target - arm.hand.position) * arm.hand.rotation;
            var axis = (target - arm.hand.position).normalized;
            var fist = Vector3.ProjectOnPlane(arm.index.position - arm.pinky.position, axis);
            var line = Vector3.ProjectOnPlane(along, axis);
            if (Vector3.Dot(fist, line) < 0f) line = -line;
            if (fist.sqrMagnitude > 1e-8f && line.sqrMagnitude > 1e-4f)
                arm.hand.rotation = Quaternion.FromToRotation(fist, line) * arm.hand.rotation;
            Miss = Mathf.Max(Miss, (Palm(arm) - target).magnitude);
        }

        void OnDestroy()
        {
            if (tool != null) Destroy(tool.gameObject);
            if (tongs != null) Destroy(tongs.gameObject);
        }
    }
}
