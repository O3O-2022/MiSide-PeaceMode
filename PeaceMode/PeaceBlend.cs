using System.Collections.Generic;
using Il2CppInterop.Runtime.Attributes;
using UnityEngine;

namespace MiSidePeaceMode
{
    // From one thing she does to the next (2026-12). A motion taken over by another used to fade out in a quarter of a second
    // while the new one was still coming in: her arms dropped towards her idle and rose again (up to 70% of the way), and
    // where our motions may not play (a hug) the one she was in was gone from one frame to the next.
    // Now the pose she is seen in is kept as a difference to whatever moves her from here on, and that difference runs out on
    // a spring that knows how fast she was moving: straight from where she is to where she goes, whatever comes next.
    public partial class PeaceDirector
    {
        class CarryBone
        {
            public Transform T;
            public int Part;                    // 0 trunk and head, 1 shoulder to elbow, 2 wrist, 3 fingers, 4 hips and legs
            public string Side;                 // "R" / "L" / null
            public Quaternion Shown, ShownWas;  // as she was last drawn, and the frame before
            public Quaternion Aim;              // where everything else has put it this frame
            public Quaternion Raw, Set;         // what it was before we turned it, and after (see CarryUndo)
            public Vector3 Off, Vel;            // the difference left (rad, about her parent bone's axes), and how it moves
            public Vector3 PosAim, PosShown, PosRaw, PosSet, PosOff, PosVel;   // (the hips)
            public float W;                     // how fast it runs out
            public float Till, At;              // or: gone for good after this long (s; 0: the spring), and how far that is
            public Vector3 Gone, GoneVel;       // (what was there when it began)
            public bool On, Pending, Wrote;
            public bool Behind;                 // (the wrist: it goes behind her back, not from one place before her to another)
            public bool Big;                    // (its jumps count: a foot is turned by the leg solver, a wrist by its hand)
        }

        readonly List<CarryBone> carryBones = new List<CarryBone>();
        Transform carryOf;
        public static bool DevNoCarry, DevOldStart, DevOldStove, DevHeadNull;
        bool carryWorld; Vector3 hipsWorld; Quaternion hipsTurn;   // (she herself is put somewhere else: her hips from where they were seen)
        float carryDt, carrySum; Vector3 carryRoot;
        bool carryChanging;
        // From one place before her to another (clasped hands to a hand on her heart) the joints' own way led through her chest:
        // there the hand itself goes from place to place, a little out in the middle. Seen from her chest: right, left.
        readonly Vector3[] wristShown = new Vector3[2], wristFrom = new Vector3[2], wristGoal = new Vector3[2];
        readonly bool[] wristWay = new bool[2];
        readonly float[] nearShown = new float[2], nearFrom = new float[2], nearGoal = new float[2];   // (how far out the part of the hand nearest her is)

        float HandNear(string side, Transform chest)
        {
            float z = 9f; var inv = Quaternion.Inverse(chest.rotation);
            foreach (var n in new[] { Arm(side, "wrist"), "Thumb2_" + side, "IndexFinger3_" + side, "MiddleFinger3_" + side, "LittleFinger3_" + side, "LittleFinger1_" + side })
            { var t = MotionBone(n); if (t != null) z = Mathf.Min(z, (inv * (t.position - chest.position)).z); }
            return z;
        }
        bool carryFresh;                        // Shown is from the frame before this one
        int carryFrame;

        void CarryBuild()
        {
            if (carryOf == mitaBody && carryBones.Count > 0 && carryBones[0].T != null) return;
            carryOf = mitaBody; carryBones.Clear(); carryFresh = false;
            void Add(string n, int part, string side = null)
            {
                var t = MotionBone(n);
                if (t != null) carryBones.Add(new CarryBone { T = t, Part = part, Side = side, Big = part < 2 && !n.StartsWith("Twist") || part == 4 && !n.EndsWith("ankle") && !n.EndsWith("toe") });
            }
            Add("Hips", 4);
            foreach (var s in LegSide) foreach (var j in new[] { "leg", "knee", "ankle", "toe" }) Add(s + " " + j, 4);
            foreach (var n in new[] { "Spine", "Chest", "Neck1", "Head" }) Add(n, 0);
            foreach (var x in new[] { "R", "L" })
            {
                Add(Arm(x, "shoulder"), 1, x); Add(Arm(x, "arm"), 1, x); Add(Arm(x, "elbow"), 1, x);
                Add("TwistForearm1." + x, 1, x); Add("TwistForearm2." + x, 1, x);
                Add(Arm(x, "wrist"), 2, x);
                for (int j = 0; j < 3; j++) Add("Thumb" + j + "_" + x, 3, x);
                foreach (var f in Fingers4) for (int j = 1; j <= 3; j++) Add(f + j + "_" + x, 3, x);
            }
        }

        static Vector3 RotVec(Quaternion q)
        {
            if (q.w < 0f) q = new Quaternion(-q.x, -q.y, -q.z, -q.w);
            var v = new Vector3(q.x, q.y, q.z);
            float s = v.magnitude;
            return s < 1e-6f ? v * 2f : v * (2f * Mathf.Atan2(s, q.w) / s);
        }

        static Quaternion FromVec(Vector3 v)
        {
            float a = v.magnitude;
            return a < 1e-6f ? Quaternion.identity : Quaternion.AngleAxis(a * Mathf.Rad2Deg, v / a);
        }

        // from the next frame on, whatever her pose is then: from here to there. `next`: what she does now (its arms are there
        // at a certain time, and the old pose is gone by then); legs too when nothing of ours holds her feet any more
        [HideFromIl2Cpp] void CarryOver(Motion next = null, bool legs = false, float quick = 1f)
        {
            if (mitaBody == null || !carryFresh || fadeVal > 0.95f) return;
            float R = ArmsAt(next, "R"), L = ArmsAt(next, "L"), touchR = TouchAt(next, "R"), touchL = TouchAt(next, "L");
            foreach (var b in carryBones)
            {
                if (b.Part == 4 && !legs) continue;
                float at = b.Side == "R" ? R : b.Side == "L" ? L : next != null ? 0.45f : -1f;
                // half of it gone when half of the new one is there; nothing new for it: let down slowly, the hand after the arm
                // (a hand that has a place to be at a certain time is free of the old pose by then, to the millimetre: with only
                // the spring a tenth of it was still there, and her hand yawned into her face)
                float on = b.Side == "R" ? touchR : b.Side == "L" ? touchL : -1f;
                b.Till = on >= 0f ? Mathf.Clamp(on + 0.28f, 0.4f, 1.3f) / quick : 0f;
                b.W = (on >= 0f ? 5f : at >= 0f ? Mathf.Clamp(1.05f / (0.5f * at + 0.06f), 2.2f, 8f) : b.Part == 0 ? 5.6f : b.Part == 1 ? 5.2f : b.Part == 2 ? 4.7f : b.Part == 3 ? 4.3f : 6f) * quick;
                b.Behind = next != null && next.Hands.Exists(h => h.Side == b.Side && h.At.z < -0.05f);
                b.Pending = true;
            }
        }

        // let go of a pose (a hug) with the screen on: her root is put under her, and she does not jump with it
        void CarryRoot(Vector3 to)
        {
            if (!carryFresh || fadeVal > 0.3f || (to - mitaBody.position).sqrMagnitude > 0.25f) return;
            CarryOver(null, true); carryWorld = true;
        }

        bool Changing()
        {
            try { var an = mitaBody.GetComponent<Animator>(); return an != null && an.enabled && an.IsInTransition(0); } catch { return false; }
        }

        // when a motion's hand is to be on her (s); -1: it touches nothing
        static float TouchAt(Motion m, string side)
        {
            if (m == null) return -1f;
            foreach (var h in m.Hands)
            {
                if (h.Side != side || h.Anchor == null) continue;
                foreach (var (t, w) in h.On) if (w > 0.9f) return t;
                return m.FadeIn;
            }
            return -1f;
        }

        // when a motion has an arm where it wants it (s); -1: it leaves that arm alone
        static float ArmsAt(Motion m, string side)
        {
            if (m == null) return -1f;
            float at = -1f;
            string s = side == "R" ? "Right " : "Left ";
            foreach (var tr in m.Tracks)
                if (tr.Aim && tr.Bone.StartsWith(s)) at = Mathf.Max(at, Mathf.Max(m.FadeIn, tr.Dirs.Count > 1 ? tr.Dirs[1].t : 0f));
            if (at < 0f && m.Hands.Exists(h => h.Side == side)) at = m.FadeIn;
            return at;
        }

        // first thing in LateUpdate: a bone the animator left alone still has what we added last time
        void CarryUndo()
        {
            foreach (var b in carryBones)
            {
                if (!b.Wrote) continue;
                b.Wrote = false;
                if (b.T == null) continue;
                if (Same(b.T.localRotation, b.Set)) b.T.localRotation = b.Raw;
                if (b.Part == 4 && b.PosSet != b.PosRaw && (b.T.localPosition - b.PosSet).sqrMagnitude < 1e-10f) b.T.localPosition = b.PosRaw;
            }
        }

        static bool Same(Quaternion a, Quaternion b) => Mathf.Abs(a.x - b.x) + Mathf.Abs(a.y - b.y) + Mathf.Abs(a.z - b.z) + Mathf.Abs(a.w - b.w) < 1e-5f;

        // after everything else has posed her
        void TickCarry()
        {
            if (mitaBody == null || (skin != null && skin.OwnAnimator) || DevNoCarry) { carryFresh = false; return; }
            CarryBuild();
            float dt = Mathf.Min(Time.deltaTime, 0.04f);
            if (dt <= 0f) return;
            bool black = fadeVal > 0.95f, cont = carryFresh && carryFrame == Time.frameCount - 1;
            // The game's own clips cut from one to the next in places: a joint that far on in a single frame is no movement
            // of hers, and goes the same way.
            var root = mitaBody.position; var from = carryRoot; bool moved = (root - carryRoot).sqrMagnitude > 0.04f; carryRoot = root;
            bool cut = false;
            float most = Mathf.Max(25f, 1500f * Mathf.Min(dt, 0.03f));
            if (cont && !black)
                foreach (var b in carryBones)
                    if (b.T != null && b.Big && !b.Pending && Quaternion.Angle(b.T.localRotation, b.Aim) > most)
                    { cut = true; if (DevRunner.Active) Plugin.Log.LogInfo($"[anim] cut: {b.T.name} {Quaternion.Angle(b.T.localRotation, b.Aim):0} deg in a frame{(moved ? ", moved" : "")}: carried over"); break; }
            // (or all of her a little, where one still pose is swapped for another)
            float sum = 0f;
            if (cont && !black) foreach (var b in carryBones) if (b.T != null && b.Big && !b.Pending) sum += Quaternion.Angle(b.T.localRotation, b.Aim);
            if (!cut && sum > Mathf.Max(30f, 1500f * Mathf.Min(dt, 0.03f)) && sum > 5f * carrySum + 10f)
            { cut = true; if (DevRunner.Active) Plugin.Log.LogInfo($"[anim] cut: {sum:0} deg over all of her in a frame (before: {carrySum:0}): carried over"); }
            carrySum = sum;
            var chest = MotionBone("Chest");
            for (int s = 0; s < 2 && chest != null; s++) { var w = MotionBone(Arm(s == 0 ? "R" : "L", "wrist")); if (w != null) { wristGoal[s] = Quaternion.Inverse(chest.rotation) * (w.position - chest.position); if (wristWay[s]) nearGoal[s] = HandNear(s == 0 ? "R" : "L", chest); } }
            // The game changes from one of her clips to the next in a sixth of a second, at an even pace: her hand was at full
            // speed from the first frame. While it does, what it moves her by goes into the difference too, and she follows on the
            // spring. (Not her legs while she is on her way: her steps are the walk's.)
            float went = new Vector2(root.x - from.x, root.z - from.z).magnitude;
            bool changing = Changing();
            bool eased = cont && !black && !moved && (changing || carryChanging);   // (the last step of it as well)
            carryChanging = changing;
            bool easedLegs = eased && went < 0.15f * dt;
            foreach (var b in carryBones)
            {
                if (b.T == null) { carryOf = null; carryFresh = false; return; }
                if (cut && !b.Pending && Quaternion.Angle(b.T.localRotation, b.Aim) > 1.5f) { b.Pending = true; b.W = 7f; b.Till = b.At > 0f ? Mathf.Max(0.2f, b.Till - b.At) : 0f; }
                var was = b.Aim;
                b.Aim = b.T.localRotation;
                var now = b.T.localRotation;
                bool hips = b.Part == 4 && b.T == carryBones[0].T;
                var pos = hips ? b.T.localPosition : Vector3.zero;
                if (black || !cont) { b.On = b.Pending = false; b.Till = b.At = 0f; b.Off = b.Vel = b.PosOff = b.PosVel = Vector3.zero; }
                bool fresh = b.Pending;
                if (b.Pending)
                {
                    b.Pending = false;
                    b.On = true;
                    b.Off = RotVec(b.Shown * Quaternion.Inverse(now));
                    // (it goes on a little the way it was going; not a whip)
                    b.Vel = Vector3.ClampMagnitude(RotVec(b.Shown * Quaternion.Inverse(b.ShownWas)) / Mathf.Max(carryDt, 0.004f), 4f) * 0.5f;
                    if (hips && carryWorld && b.T.parent != null)
                    {
                        b.Off = RotVec(Quaternion.Inverse(b.T.parent.rotation) * hipsTurn * Quaternion.Inverse(now)); b.Vel = Vector3.zero;
                        b.PosShown = b.T.parent.InverseTransformPoint(hipsWorld);
                    }
                    if (hips) { b.PosOff = b.PosShown - pos; b.PosVel = Vector3.zero; }
                    b.At = 0f;
                    if (b.Part == 2)
                    {
                        int s = b.Side == "R" ? 0 : 1;
                        wristFrom[s] = wristShown[s]; nearFrom[s] = nearShown[s]; if (!wristWay[s]) nearGoal[s] = nearShown[s];
                        wristWay[s] = b.Till > 0f && !b.Behind && wristFrom[s].z > 0.03f && Mathf.Abs(wristFrom[s].x) < 0.42f;
                    }
                    if (b.Till > 0f) { b.Gone = b.Off; b.GoneVel = b.Vel; b.Off = b.Vel = Vector3.zero; }
                }
                // (the old pose as it is by now: no jolt at either end)
                var held = Quaternion.identity;
                if (b.Till > 0f)
                {
                    b.At += dt;
                    float x = b.At / b.Till;
                    if (x >= 1f) b.Till = b.At = 0f;
                    else { float x3 = x * x * x; held = FromVec(b.Gone * (1f - x3 * (10f - x * (15f - 6f * x))) + b.GoneVel * (b.Till * (x - x3 * (6f - x * (8f - 3f * x))))); b.On = true; }
                }
                if (!fresh && (b.Part == 4 ? easedLegs : eased))
                {
                    var add = RotVec(was * Quaternion.Inverse(now));
                    if (add.sqrMagnitude > 1e-8f && add.sqrMagnitude < 1f)
                    {
                        if (!b.On) { b.On = true; b.Off = b.PosOff = b.PosVel = Vector3.zero; b.Vel = Vector3.zero; b.W = 8f; }
                        else if (b.Till > 0f) b.W = 8f;
                        b.Off = RotVec(FromVec(b.Off) * held * was * Quaternion.Inverse(held * now));
                    }
                    if (hips && b.On && (b.PosAim - pos).sqrMagnitude < 0.01f) b.PosOff += b.PosAim - pos;
                }
                if (hips) b.PosAim = pos;
                if (b.On)
                {
                    // a critically damped spring to nothing (exact, whatever the frame rate)
                    float e = Mathf.Exp(-b.W * dt);
                    var c = b.Vel + b.Off * b.W;
                    b.Off = (b.Off + c * dt) * e; b.Vel = (b.Vel - c * (b.W * dt)) * e;
                    if (hips) { c = b.PosVel + b.PosOff * b.W; b.PosOff = (b.PosOff + c * dt) * e; b.PosVel = (b.PosVel - c * (b.W * dt)) * e; }
                    if (b.Off.sqrMagnitude < 1e-7f && b.Vel.sqrMagnitude < 1e-6f && b.PosOff.sqrMagnitude < 1e-9f && b.Till <= 0f) b.On = false;
                    else
                    {
                        b.Raw = now; now = FromVec(b.Off) * held * now;
                        b.T.localRotation = now; b.Set = b.T.localRotation; b.Wrote = true;
                        if (hips) { b.PosRaw = pos; pos += b.PosOff; b.T.localPosition = pos; b.PosSet = b.T.localPosition; }
                    }
                }
                b.ShownWas = cont ? b.Shown : now; b.Shown = now; b.PosShown = pos;
            }
            if (chest != null)
                foreach (var b in carryBones)
                {
                    if (b.Part != 2) continue;
                    int s = b.Side == "R" ? 0 : 1;
                    if (wristWay[s] && b.Till <= 0f) wristWay[s] = false;
                    if (wristWay[s])
                    {
                        float x = b.At / b.Till, q = x * x * x * (10f - x * (15f - 6f * x));
                        var at = Vector3.Lerp(wristFrom[s], wristGoal[s], q);
                        at.y = Mathf.Lerp(wristFrom[s].y, wristGoal[s].y, q * q);   // (what comes is on its way up from her side at first: not down to it)
                        at.z = Mathf.Lerp(wristFrom[s].z, wristGoal[s].z, q * q) + 0.14f * q * (1f - q);
                        var arm = MotionBone(Arm(b.Side, "arm")); var elbow = MotionBone(Arm(b.Side, "elbow"));
                        if (arm != null && elbow != null)
                        {
                            var hand = b.T.rotation;
                            BendArm(arm, elbow, b.T, chest.position + chest.rotation * at);
                            b.T.rotation = hand;
                            // (her fingers turn on the way: none of them nearer to her than at either end)
                            float lack = Mathf.Lerp(nearFrom[s], nearGoal[s], q * q) + 0.16f * q * (1f - q) - HandNear(b.Side, chest);
                            if (lack > 0f) { at.z += Mathf.Min(lack, 0.12f); BendArm(arm, elbow, b.T, chest.position + chest.rotation * at); b.T.rotation = hand; }
                            foreach (var o in carryBones)
                                if (o.T == arm || o.T == elbow || o == b)
                                {
                                    if (!o.Wrote) { o.Raw = o.Aim; o.Wrote = true; }
                                    o.Set = o.Shown = o.T.localRotation;
                                }
                        }
                    }
                    wristShown[s] = Quaternion.Inverse(chest.rotation) * (b.T.position - chest.position); nearShown[s] = HandNear(b.Side, chest);
                }
            carryWorld = false; hipsWorld = carryBones[0].T.position; hipsTurn = carryBones[0].T.rotation;
            carryDt = dt; carryFresh = true; carryFrame = Time.frameCount;
        }

        // what is playing makes way: her hips and feet fade as they did (the legs are solved with them), the rest is carried over
        [HideFromIl2Cpp] void LetGo(Motion next)
        {
            if (motionPlay != null) { motionFading.Add(motionPlay); motionPlay = null; }
            foreach (var p in motionFading) if (!p.LowerOnly) { p.LowerOnly = true; p.StopAt = Time.time; }
            CarryOver(next);
        }
    }
}
