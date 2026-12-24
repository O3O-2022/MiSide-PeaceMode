using System;
using System.Collections.Generic;
using Il2CppInterop.Runtime.Attributes;
using UnityEngine;

namespace MiSidePeaceMode
{
    // Our own animations (2026-10). The borrowed story clips were made for their own scenes: the "Talk" ones point at
    // things that aren't here (Talk 1-3, IdleTalk hold an arm out at nothing), TakeHand / IdleHand walk her off her spot,
    // Yawns and Look Lamp start sitting. A Unity clip can't be made at runtime for this rig (generic, SetCurve is editor
    // only), so these are keyframes on her bones, laid over whatever the animator gives (her idle) after it ran:
    //   Turn: a bone turned about an axis of her body (x = her right, y = up, z = where she faces), in degrees;
    //   Aim:  a bone pointed along a direction of her body (an arm: from its joint towards the next joint).
    // A motion fades in and out over her own pose, so it starts and ends wherever she is.
    // What keeps them from looking like a puppet (reworked 2026-12): the keys are run through without stopping at each one,
    // every joint follows its keys on a spring (it gives a little past the end and settles), and the joints don't move as
    // one - the body starts, the arm follows, the hand comes last (Delay). Names start with '@' and go
    // wherever a clip name goes (a line's clip, a gesture).
    public class Motion
    {
        public string Name;
        public float Length, FadeIn = 0.25f, FadeOut = 0.35f;
        public float Rest => 0.15f + FadeOut * 0.45f;   // s it takes past its length to come to rest
        public bool Hold;                 // a pose: stays (at its last keys) until something else plays or EndMotion
        public (float t, float w)[] Contact;   // how far her eyes stay on you (1: all the time)
        public float ContactAt(float t)
        {
            if (Contact == null) return 1f;
            float w = 1f;
            foreach (var (at, v) in Contact) if (t >= at) w = v;
            return w;
        }
        public readonly List<MotionTrack> Tracks = new List<MotionTrack>();
        public readonly List<HandTrack> Hands = new List<HandTrack>();   // hands put on something (PeaceHands)
        public readonly List<HandGrip> Grips = new List<HandGrip>();
        public readonly List<(float t, string look)> Looks = new List<(float, string)>();   // more than the story's faces show (PeaceFace)
        public readonly List<(float t, string face)> Faces = new List<(float, string)>();   // her face with it (a line's own face goes first)
    }

    public class MotionTrack
    {
        public string Bone, Toward;       // Toward: the next joint (Aim)
        public bool Aim;
        public bool Straight;             // a finger joint in line with the one before it (opened out), as far as Amount
        public string Palm;               // Spread: turned about the palm's normal ("R"/"L" hand), Angles in degrees
        public bool Curl;                 // (with Palm) bent towards the palm instead
        public float Amount = 1f;
        public string Shift;              // "Hips", "FootR", "FootL": moved (Dirs as offsets in cm: x her right, y up, z front)
        public Vector3 Axis;              // Turn: her body axis
        public float Delay;               // s behind the motion: the further out the joint, the later
        public float Freq = 5f, Damp = 0.72f;   // the spring it follows its keys on (Hz; below 1 it gives past the end a little)
        public readonly List<(float t, float a)> Angles = new List<(float, float)>();
        public readonly List<(float t, Vector3 d)> Dirs = new List<(float, Vector3)>();

        public bool Lower => Shift != null || Bone == "Hips" || Bone.EndsWith(" leg") || Bone.EndsWith(" knee") || Bone.EndsWith(" ankle");

        public MotionTrack Late(float s) { Delay = s; return this; }
        public MotionTrack Spring(float hz, float damp) { Freq = hz; Damp = damp; return this; }

        // a smooth curve through the keys: it rests only where it turns back, and runs through the ones on the way
        static float Curve(Func<int, float> T, Func<int, float> V, int n, float t)
        {
            if (n == 0) return 0f;
            if (t <= T(0)) return V(0);
            if (t >= T(n - 1)) return V(n - 1);
            int i = 1; while (t > T(i)) i++;
            float Slope(int k) => (V(k) - V(k - 1)) / Mathf.Max(1e-4f, T(k) - T(k - 1));
            float Tan(int k)
            {
                if (k <= 0 || k >= n - 1) return 0f;
                float a = Slope(k), b = Slope(k + 1);
                return a * b <= 0f ? 0f : 2f * a * b / (a + b);
            }
            float h = T(i) - T(i - 1), x = (t - T(i - 1)) / Mathf.Max(1e-4f, h), x2 = x * x, x3 = x2 * x;
            return (2f * x3 - 3f * x2 + 1f) * V(i - 1) + (x3 - 2f * x2 + x) * h * Tan(i - 1) + (-2f * x3 + 3f * x2) * V(i) + (x3 - x2) * h * Tan(i);
        }

        public float AngleAt(float t) => Curve(i => Angles[i].t, i => Angles[i].a, Angles.Count, t);

        public Vector3 DirAt(float t)
        {
            int n = Dirs.Count;
            if (n == 0) return Vector3.forward;
            if (n == 1) return Dirs[0].d;
            var v = new Vector3(Curve(i => Dirs[i].t, i => Dirs[i].d.x, n, t), Curve(i => Dirs[i].t, i => Dirs[i].d.y, n, t), Curve(i => Dirs[i].t, i => Dirs[i].d.z, n, t));
            return v.sqrMagnitude > 1e-6f ? v.normalized : Dirs[0].d;
        }

        public Vector3 ShiftAt(float t)
        {
            int n = Dirs.Count;
            return new Vector3(Curve(i => Dirs[i].t, i => Dirs[i].d.x, n, t), Curve(i => Dirs[i].t, i => Dirs[i].d.y, n, t), Curve(i => Dirs[i].t, i => Dirs[i].d.z, n, t));
        }
    }

    // a value following another one like a weight on a spring
    public struct MotionSpring
    {
        public float X, V;
        public void Step(float target, float hz, float damp, float dt)
        {
            float w = 2f * Mathf.PI * hz;
            int n = Mathf.Clamp(Mathf.CeilToInt(dt / 0.006f), 1, 40);
            float h = dt / n;
            for (int i = 0; i < n; i++) { V += (w * w * (target - X) - 2f * damp * w * V) * h; X += V * h; }
        }
    }

    // one motion being played, with where each of its joints is now
    public class MotionPlay
    {
        public readonly Motion M;
        public float Start;
        public float StopAt = -1f;        // something else took over: from here it only fades
        public bool LowerOnly;            // (then only her hips and feet are its: the rest is carried over, see PeaceBlend)
        public readonly Quaternion[] HandTurn;   // the way each hand turns to where it faces
        public readonly MotionSpring[] Hs, Gs;   // hands, grips
        public readonly MotionSpring[] S, Sy, Sz;   // (y, z: only what is moved, not turned)
        public MotionPlay(Motion m, float start) { M = m; Start = start; S = new MotionSpring[m.Tracks.Count]; Sy = new MotionSpring[m.Tracks.Count]; Sz = new MotionSpring[m.Tracks.Count]; Hs = new MotionSpring[m.Hands.Count]; HandTurn = new Quaternion[m.Hands.Count]; Gs = new MotionSpring[m.Grips.Count]; }

        // how much of the motion is asked for at time t (0-1)
        public float Env(float t)
        {
            float a = Mathf.Clamp01(t / Mathf.Max(0.01f, M.FadeIn));
            a = a * a * (3f - 2f * a);
            // (on its way out it runs on past its length: off soon, and slowly to rest)
            float b = M.Hold ? 1f : Mathf.Clamp01((M.Length + M.Rest - t) / Mathf.Max(0.01f, M.FadeOut + M.Rest));
            b = Mathf.Pow(b * b * (3f - 2f * b), 1.2f);
            float w = Mathf.Min(a, b);
            if (StopAt >= 0f) { float c = Mathf.Clamp01(1f - (t - (StopAt - Start)) / StopTime); w *= c * c * (3f - 2f * c); }
            return w;
        }

        public const float StopTime = 0.55f;
        public const float Tail = 0.5f;   // (the springs coming to rest)
        public bool Over(float now) => (StopAt >= 0f && now - StopAt > StopTime + Tail) || (!M.Hold && now - Start > M.Length + M.Rest + Tail);
    }

    public static partial class Motions
    {
        static readonly Vector3 R = Vector3.right, U = Vector3.up, F = Vector3.forward;

        static MotionTrack Turn(Motion m, string bone, Vector3 axis, params float[] tv)
        {
            var tr = new MotionTrack { Bone = bone, Axis = axis };
            for (int i = 0; i + 1 < tv.Length; i += 2) tr.Angles.Add((tv[i], tv[i + 1]));
            m.Tracks.Add(tr);
            return tr;
        }

        static MotionTrack Aim(Motion m, string bone, string toward, params (float t, Vector3 d)[] keys)
        {
            var tr = new MotionTrack { Bone = bone, Toward = toward, Aim = true };
            foreach (var k in keys) tr.Dirs.Add((k.t, k.d.normalized));
            m.Tracks.Add(tr);
            return tr;
        }

        // her weight: the hips moved (cm), the feet staying where they are - the knees give (see SolveLegs)
        static MotionTrack Shift(Motion m, string what, params (float t, float x, float y, float z)[] keys)
        {
            var tr = new MotionTrack { Shift = what, Freq = 3.5f, Damp = 0.75f };
            foreach (var k in keys) tr.Dirs.Add((k.t, new Vector3(k.x, k.y, k.z)));
            m.Tracks.Insert(0, tr);
            return tr;
        }

        // the heel up, the toes on the floor (degrees), and the knee turned in (+) or out
        static void Heel(Motion m, string side, params float[] tv) => Turn(m, (side == "R" ? "Right" : "Left") + " ankle", R, tv).Spring(4f, 0.75f);

        static readonly string[] Fingers = { "IndexFinger", "MiddleFinger", "RingFinger", "LittleFinger" };

        static void Straighten(Motion m, float amount, params string[] bones)
        { foreach (var b in bones) m.Tracks.Add(new MotionTrack { Bone = b, Straight = true, Amount = amount, Delay = 0.08f }); }

        // the hand opened (0-1), the little finger a touch behind the first one
        static void OpenHand(Motion m, string side, float amount)
        {
            for (int f = 0; f < 4; f++)
                for (int j = 2; j <= 3; j++)
                    m.Tracks.Add(new MotionTrack { Bone = Fingers[f] + j + "_" + side, Straight = true, Amount = amount * (1f - 0.08f * f), Delay = 0.08f + 0.03f * f });
        }

        static void Spread(Motion m, string bone, string side, float deg)
        {
            var tr = new MotionTrack { Bone = bone, Palm = side };
            tr.Angles.Add((0f, deg));
            m.Tracks.Add(tr);
        }

        // her right arm (the one nearer your left), up to the shoulder, the forearm up: a hand by her face
        static readonly Vector3 ArmUpR = new Vector3(0.75f, -0.05f, 0.35f), ForearmUpR = new Vector3(0.12f, 1f, 0.22f);

        public static readonly Dictionary<string, Motion> All = Build();

        static Dictionary<string, Motion> Build()
        {
            var d = new Dictionary<string, Motion>();
            void Add(Motion m) => d[m.Name] = m;

            // yes: her chin comes up a touch, a real nod and a smaller one after it; her neck leads, her chest gives with it
            var nod = new Motion { Name = "@nod", Length = 1.25f, FadeIn = 0.08f, FadeOut = 0.3f };
            Turn(nod, "Chest", R, 0f, 0f, 0.26f, 2.2f, 0.45f, 0.4f, 0.68f, 1.3f, 1.0f, 0f).Late(0.05f);
            Turn(nod, "Neck1", R, 0f, 0f, 0.1f, -1.5f, 0.27f, 6f, 0.45f, 0.5f, 0.64f, 3.5f, 0.95f, 0f);
            Turn(nod, "Head", R, 0f, 0f, 0.11f, -3f, 0.29f, 14f, 0.48f, 1f, 0.67f, 7.5f, 1.0f, 0f).Late(0.03f);
            Shift(nod, "Hips", (0f, 0f, 0f, 0f), (0.12f, 0f, 0.5f, 0f), (0.32f, 0f, -2.2f, -0.6f), (0.5f, 0f, -0.4f, 0f), (0.7f, 0f, -1.2f, -0.3f), (1.05f, 0f, 0f, 0f));
            nod.Faces.AddRange(new[] { (0f, "smile") });
            nod.Looks.AddRange(new[] { (0f, "smile2"), (0.22f, "happy"), (0.75f, "smile2") });
            Add(nod);

            // no: from side to side, dying out, her chin a little down
            var shake = new Motion { Name = "@shake", Length = 1.6f, FadeIn = 0.1f, FadeOut = 0.35f };
            Turn(shake, "Chest", U, 0f, 0f, 0.2f, 1.5f, 0.45f, -1.8f, 0.7f, 1.2f, 1.1f, 0f).Late(0.08f);
            Turn(shake, "Neck1", U, 0f, 0f, 0.18f, 5f, 0.42f, -5.5f, 0.66f, 4f, 0.9f, -2f, 1.2f, 0f);
            Turn(shake, "Head", U, 0f, 0f, 0.18f, 11f, 0.42f, -13f, 0.66f, 9.5f, 0.9f, -5f, 1.2f, 0f).Late(0.035f);
            Turn(shake, "Head", R, 0f, 0f, 0.35f, 5f, 0.9f, 4f, 1.3f, 0f);
            Turn(shake, "Head", F, 0f, 0f, 0.42f, -2.5f, 0.66f, 2f, 1.0f, 0f).Late(0.05f);
            Shift(shake, "Hips", (0f, 0f, 0f, 0f), (0.25f, -1.4f, -0.6f, 0f), (0.5f, 1.6f, -0.9f, 0f), (0.75f, -1f, -0.6f, 0f), (1.25f, 0f, 0f, 0f));
            Turn(shake, "Hips", U, 0f, 0f, 0.24f, -2.5f, 0.48f, 3f, 0.72f, -2f, 1.1f, 0f);
            shake.Faces.AddRange(new[] { (0f, "discontent") });
            shake.Looks.AddRange(new[] { (0f, "pout") });
            Add(shake);

            // a question: her head goes over to one side, her body leaning into it, and hangs there not quite still
            var tilt = new Motion { Name = "@tilt", Length = 2.2f, FadeIn = 0.2f, FadeOut = 0.5f };
            Turn(tilt, "Spine", F, 0f, 0f, 0.45f, 2.2f, 1.2f, 1.6f, 1.8f, 2f);
            Turn(tilt, "Chest", F, 0f, 0f, 0.45f, 2f, 1.2f, 1.4f, 1.8f, 1.8f).Late(0.04f);
            Turn(tilt, "Neck1", F, 0f, 0f, 0.38f, 5.5f, 1.1f, 4.2f, 1.7f, 4.8f).Late(0.06f);
            Turn(tilt, "Head", F, 0f, 0f, 0.4f, 13f, 1.1f, 10.5f, 1.7f, 12f).Late(0.1f).Spring(3f, 0.6f);
            Turn(tilt, "Head", U, 0f, 0f, 0.45f, -6f, 1.7f, -4f).Late(0.1f);
            Turn(tilt, "Head", R, 0f, 0f, 0.5f, -2.5f, 1.4f, 0.5f).Late(0.1f);
            Shift(tilt, "Hips", (0f, 0f, 0f, 0f), (0.5f, 4.5f, -1.6f, 0f), (1.2f, 3.8f, -1.2f, 0f), (1.75f, 4.3f, -1.5f, 0f));
            Turn(tilt, "Hips", F, 0f, 0f, 0.5f, 5f, 1.2f, 4f, 1.8f, 4.6f);
            Heel(tilt, "L", 0f, 0f, 0.55f, 16f, 1.2f, 12f, 1.8f, 14f);
            tilt.Faces.AddRange(new[] { (0.1f, "quest") });
            tilt.Looks.AddRange(new[] { (0.1f, "curious") });
            Add(tilt);

            // shy: her head goes down and away and her shoulders come up; a peek back at you; down again
            var shy = new Motion { Name = "@shy", Length = 3.4f, FadeIn = 0.35f, FadeOut = 0.6f };
            Turn(shy, "Spine", R, 0f, 0f, 0.6f, 3.5f, 1.7f, 2f, 2.4f, 3.8f, 2.9f, 3f).Spring(2.5f, 0.8f);
            Turn(shy, "Spine", F, 0f, 0f, 0.5f, -2f, 1.2f, 1.6f, 2.0f, -1.6f, 2.8f, 1f).Spring(2.5f, 0.8f);
            Turn(shy, "Chest", U, 0f, 0f, 0.6f, 5f, 1.3f, -2.5f, 2.1f, 4.5f, 2.9f, 0f).Late(0.06f).Spring(2.5f, 0.8f);
            Turn(shy, "Right shoulder", F, 0f, 0f, 0.55f, 6f, 1.6f, 3f, 2.3f, 6.5f, 2.9f, 3f).Late(0.05f);
            Turn(shy, "Left shoulder", F, 0f, 0f, 0.6f, -5f, 1.6f, -2.5f, 2.35f, -5.5f, 2.9f, -3f).Late(0.09f);
            Turn(shy, "Neck1", R, 0f, 0f, 0.5f, 1.5f, 1.5f, 0f, 2.2f, 1.5f);
            Turn(shy, "Head", R, 0f, 0f, 0.5f, 5f, 1.05f, 4.5f, 1.5f, 0f, 1.8f, 0.5f, 2.25f, 5f, 2.8f, 3f).Late(0.06f).Spring(3.5f, 0.75f);
            Turn(shy, "Head", U, 0f, 0f, 0.55f, 17f, 1.05f, 15f, 1.5f, 3f, 1.8f, 3f, 2.3f, 14f, 2.8f, 12f).Late(0.06f).Spring(3.5f, 0.75f);
            Turn(shy, "Head", F, 0f, 0f, 0.6f, -7f, 1.5f, -9f, 2.3f, -5f).Late(0.1f);
            Shift(shy, "Hips", (0f, 0f, 0f, 0f), (0.6f, -3.2f, -2.6f, -1.2f), (1.3f, 2.6f, -1.8f, -0.6f), (2.1f, -2.8f, -2.8f, -1.2f), (2.9f, 1f, -1f, 0f)).Spring(2.4f, 0.8f);
            Turn(shy, "Hips", U, 0f, 0f, 0.6f, 9f, 1.35f, -6f, 2.1f, 8f, 2.9f, 0f).Spring(2.4f, 0.8f);
            Turn(shy, "Hips", F, 0f, 0f, 0.6f, -3f, 1.35f, 2.5f, 2.1f, -3f, 2.9f, 0f).Spring(2.4f, 0.8f);
            Heel(shy, "R", 0f, 0f, 0.6f, 22f, 0.95f, 12f, 1.3f, 0f, 1.65f, 4f, 2.1f, 22f, 2.8f, 0f);
            Heel(shy, "L", 0f, 0f, 0.85f, 0f, 1.3f, 16f, 1.7f, 9f, 2.05f, 0f, 2.8f, 0f);
            Turn(shy, "Right leg", U, 0f, 0f, 0.6f, -14f, 2.2f, -13f, 2.9f, 0f);
            shy.Faces.AddRange(new[] { (0.1f, "shy"), (1.35f, "smile"), (2.05f, "shy") });
            shy.Looks.AddRange(new[] { (0.1f, "shy"), (1.3f, "smile2"), (2.0f, "shy") });
            shy.Contact = new[] { (0.3f, 0f), (1.3f, 1f), (2.0f, 0f), (2.8f, 1f) };
            Add(shy);

            // a glance away (caught looking at you): off fast, creeps back half way, then to you
            var away = new Motion { Name = "@lookaway", Length = 2.0f, FadeIn = 0.1f, FadeOut = 0.45f };
            Turn(away, "Chest", U, 0f, 0f, 0.35f, -3.5f, 1.2f, -2f).Late(0.08f);
            Turn(away, "Neck1", U, 0f, 0f, 0.22f, -8f, 0.9f, -7f, 1.35f, -3f);
            Turn(away, "Head", U, 0f, 0f, 0.24f, -26f, 0.85f, -23f, 1.35f, -9f, 1.6f, -8f).Late(0.03f).Spring(4f, 0.7f);
            Turn(away, "Head", R, 0f, 0f, 0.14f, 3f, 0.3f, 4f, 0.9f, 4f, 1.4f, 2f).Late(0.03f);
            Turn(away, "Head", F, 0f, 0f, 0.3f, 4f, 1.4f, -2f).Late(0.08f);
            Shift(away, "Hips", (0f, 0f, 0f, 0f), (0.35f, -3.4f, -1.4f, 0f), (1.0f, -3f, -1f, 0f), (1.5f, -1f, -0.4f, 0f));
            Turn(away, "Hips", U, 0f, 0f, 0.35f, -10f, 1.0f, -9f, 1.5f, -3f).Late(0.05f);
            Heel(away, "R", 0f, 0f, 0.4f, 15f, 1.0f, 13f, 1.5f, 2f);
            away.Faces.AddRange(new[] { (0.05f, "surprise"), (0.4f, "shy") });
            away.Looks.AddRange(new[] { (0f, "startled"), (0.45f, "shy") });
            away.Contact = new[] { (0.05f, 0f), (1.3f, 1f) };
            Add(away);

            // hello: the elbow leads the hand up by her face; the forearm swings and the hand trails behind it, dying out
            var wave = new Motion { Name = "@wave", Length = 2.6f, FadeIn = 0.45f, FadeOut = 0.5f };
            Turn(wave, "Spine", F, 0f, 0f, 0.5f, 1.8f, 1.9f, 1.4f);
            Turn(wave, "Chest", F, 0f, 0f, 0.5f, 2.2f, 0.85f, 1.2f, 1.2f, 2.4f, 1.55f, 1.3f, 1.9f, 2f).Late(0.05f);
            Turn(wave, "Right shoulder", F, 0f, 0f, 0.4f, 9f, 1.9f, 7f);
            Aim(wave, "Right arm", "Right elbow", (0f, new Vector3(0.62f, -0.8f, 0.35f)), (0.42f, new Vector3(0.68f, -0.34f, 0.46f)),
                (0.8f, new Vector3(0.7f, -0.42f, 0.42f)), (1.2f, new Vector3(0.67f, -0.36f, 0.47f)), (1.6f, new Vector3(0.7f, -0.42f, 0.43f)), (2.1f, new Vector3(0.66f, -0.5f, 0.44f))).Spring(3f, 0.75f);
            Aim(wave, "Right elbow", "Right wrist", (0f, new Vector3(0.45f, 0.2f, 0.8f)), (0.45f, new Vector3(0.2f, 1f, 0.24f)), (2.1f, new Vector3(0.18f, 1f, 0.28f))).Late(0.05f).Spring(3f, 0.7f);
            Turn(wave, "Right elbow", F, 0.35f, 0f, 0.55f, -15f, 0.75f, 17f, 0.95f, -17f, 1.15f, 16f, 1.36f, -13f, 1.58f, 10f, 1.85f, 0f).Late(0.05f).Spring(6f, 0.75f);
            Turn(wave, "Right wrist", F, 0.35f, 0f, 0.55f, -14f, 0.75f, 17f, 0.95f, -17f, 1.15f, 15f, 1.36f, -12f, 1.58f, 8f, 1.85f, 0f).Late(0.12f).Spring(5f, 0.6f);
            OpenHand(wave, "R", 0.75f);
            Turn(wave, "Neck1", F, 0f, 0f, 0.5f, -3f, 1.9f, -2.5f).Late(0.05f);
            Turn(wave, "Head", F, 0f, 0f, 0.5f, -9f, 0.9f, -6.5f, 1.3f, -9f, 1.9f, -7f).Late(0.1f);
            Turn(wave, "Head", R, 0f, 0f, 0.4f, -2f, 0.7f, 2.5f, 1.2f, 0f).Late(0.1f);
            Shift(wave, "Hips", (0f, 0f, 0f, 0f), (0.18f, -1f, -2.4f, 0f), (0.5f, -4.4f, 0.4f, 0f), (0.85f, -3.4f, -1f, 0f), (1.2f, -4.4f, 0.2f, 0f), (1.55f, -3.4f, -0.9f, 0f), (2.0f, -3f, -0.4f, 0f));
            Turn(wave, "Hips", F, 0f, 0f, 0.5f, -5f, 1.9f, -3.5f);
            Turn(wave, "Hips", U, 0f, 0f, 0.5f, -5f, 1.9f, -3f);
            Heel(wave, "R", 0f, 0f, 0.5f, 24f, 0.85f, 17f, 1.2f, 24f, 1.55f, 17f, 2.0f, 8f);
            wave.Faces.AddRange(new[] { (0f, "smile") });
            wave.Looks.AddRange(new[] { (0f, "smile2"), (0.5f, "happy"), (1.45f, "smile2") });
            Add(wave);

            // explaining: an open hand turned up towards you, two beats with the words, her head going with them
            var explain = new Motion { Name = "@explain", Length = 2.8f, FadeIn = 0.35f, FadeOut = 0.55f };
            Turn(explain, "Spine", R, 0f, 0f, 0.6f, 2f, 1.0f, 0.8f, 1.55f, 2.2f, 2.2f, 0.5f).Spring(3f, 0.8f);
            Turn(explain, "Chest", U, 0f, 0f, 0.6f, -3.5f, 1.1f, -1f, 1.55f, -4f, 2.2f, -1f).Late(0.04f).Spring(3f, 0.8f);
            Turn(explain, "Right shoulder", F, 0f, 0f, 0.55f, 3f, 1.0f, 1f, 1.5f, 3.5f, 2.2f, 1f).Late(0.03f);
            Aim(explain, "Right arm", "Right elbow", (0f, new Vector3(0.32f, -0.92f, 0.12f)), (0.55f, new Vector3(0.36f, -0.82f, 0.4f)), (1.0f, new Vector3(0.36f, -0.87f, 0.3f)),
                (1.5f, new Vector3(0.44f, -0.8f, 0.4f)), (2.2f, new Vector3(0.36f, -0.88f, 0.28f))).Spring(3f, 0.75f);
            Aim(explain, "Right elbow", "Right wrist", (0f, new Vector3(0.05f, 0.05f, 1f)), (0.6f, new Vector3(0.22f, 0.28f, 1f)), (1.02f, new Vector3(0.18f, -0.06f, 1f)),
                (1.55f, new Vector3(0.42f, 0.22f, 1f)), (2.2f, new Vector3(0.25f, -0.05f, 1f))).Late(0.06f).Spring(3.2f, 0.65f);
            // (the palm turned up, half from the forearm and half from the wrist)
            Turn(explain, "Right elbow", F, 0f, 0f, 0.5f, -24f, 2.2f, -20f).Late(0.05f);
            Turn(explain, "Right wrist", F, 0f, 0f, 0.55f, -26f, 2.2f, -20f).Late(0.12f);
            Turn(explain, "Right wrist", R, 0f, 0f, 0.5f, -14f, 0.78f, 12f, 1.05f, 4f, 1.45f, -12f, 1.72f, 12f, 2.2f, 2f).Late(0.12f).Spring(4f, 0.6f);
            OpenHand(explain, "R", 0.6f);
            Turn(explain, "Neck1", R, 0f, 0f, 0.7f, 2f, 1.05f, 0f, 1.65f, 2f, 2.1f, 0f).Late(0.04f);
            Turn(explain, "Head", F, 0f, 0f, 0.6f, 6f, 1.15f, 3f, 1.65f, -5f, 2.3f, 0f).Late(0.08f).Spring(3f, 0.7f);
            Turn(explain, "Head", R, 0f, 0f, 0.45f, -2f, 0.75f, 5f, 1.1f, 0f, 1.4f, -1.5f, 1.7f, 4.5f, 2.2f, 0f).Late(0.06f);
            Shift(explain, "Hips", (0f, 0f, 0f, 0f), (0.6f, 2.8f, -1.4f, 1.4f), (1.05f, 0.6f, -0.5f, 0.3f), (1.6f, -3f, -1.5f, 1.2f), (2.3f, 0f, 0f, 0f)).Spring(2.6f, 0.8f);
            Turn(explain, "Hips", U, 0f, 0f, 0.6f, -5f, 1.1f, 0f, 1.6f, 6f, 2.3f, 0f).Spring(2.6f, 0.8f);
            Heel(explain, "L", 0f, 0f, 0.6f, 12f, 1.05f, 0f, 2.3f, 0f);
            Heel(explain, "R", 0f, 0f, 1.1f, 0f, 1.6f, 12f, 2.2f, 0f);
            explain.Faces.AddRange(new[] { (0f, "smile") });
            explain.Looks.AddRange(new[] { (0f, "bright"), (1.0f, "smile2"), (1.4f, "bright") });
            Add(explain);

            // yay: down a little first, then both fists up - not the same height, not the same moment - and a bounce that dies out
            var cheer = new Motion { Name = "@cheer", Length = 2.3f, FadeIn = 0.3f, FadeOut = 0.5f };
            Turn(cheer, "Spine", R, 0f, 0f, 0.14f, 4f, 0.4f, -3f, 0.62f, 1.5f, 0.85f, -2.5f, 1.08f, 1f, 1.32f, -1.5f, 1.8f, 0f).Spring(4f, 0.7f);
            Turn(cheer, "Chest", F, 0f, 0f, 0.4f, 4f, 0.74f, -4f, 1.08f, 3.2f, 1.42f, -2f, 1.8f, 0f).Late(0.04f);
            Turn(cheer, "Right shoulder", F, 0f, 0f, 0.4f, 9f, 0.62f, 5f, 0.85f, 9f, 1.08f, 5f, 1.32f, 7f, 1.8f, 4f).Late(0.03f);
            Turn(cheer, "Left shoulder", F, 0f, 0f, 0.44f, -8f, 0.66f, -4f, 0.89f, -8f, 1.12f, -4f, 1.36f, -6f, 1.8f, -4f).Late(0.05f);
            Aim(cheer, "Right arm", "Right elbow", (0f, new Vector3(0.45f, -0.85f, 0.25f)), (0.38f, new Vector3(0.62f, -0.38f, 0.5f)), (0.62f, new Vector3(0.56f, -0.6f, 0.46f)),
                (0.85f, new Vector3(0.62f, -0.42f, 0.5f)), (1.08f, new Vector3(0.56f, -0.6f, 0.46f)), (1.32f, new Vector3(0.6f, -0.5f, 0.48f)), (1.8f, new Vector3(0.52f, -0.65f, 0.42f))).Spring(4f, 0.65f);
            Aim(cheer, "Right elbow", "Right wrist", (0f, new Vector3(-0.1f, 0.5f, 0.8f)), (0.4f, new Vector3(0.02f, 1f, 0.3f)), (0.64f, new Vector3(-0.08f, 1f, 0.5f)),
                (0.87f, new Vector3(0.02f, 1f, 0.32f)), (1.1f, new Vector3(-0.08f, 1f, 0.5f)), (1.8f, new Vector3(-0.05f, 1f, 0.45f))).Late(0.05f).Spring(4f, 0.6f);
            Aim(cheer, "Left arm", "Left elbow", (0f, new Vector3(-0.45f, -0.85f, 0.25f)), (0.43f, new Vector3(-0.58f, -0.48f, 0.5f)), (0.67f, new Vector3(-0.54f, -0.66f, 0.44f)),
                (0.9f, new Vector3(-0.58f, -0.5f, 0.5f)), (1.13f, new Vector3(-0.54f, -0.66f, 0.44f)), (1.37f, new Vector3(-0.56f, -0.58f, 0.46f)), (1.8f, new Vector3(-0.5f, -0.7f, 0.4f))).Late(0.03f).Spring(4f, 0.65f);
            Aim(cheer, "Left elbow", "Left wrist", (0f, new Vector3(0.1f, 0.5f, 0.8f)), (0.45f, new Vector3(0f, 1f, 0.36f)), (0.69f, new Vector3(0.1f, 1f, 0.54f)),
                (0.92f, new Vector3(0f, 1f, 0.36f)), (1.15f, new Vector3(0.1f, 1f, 0.54f)), (1.8f, new Vector3(0.06f, 1f, 0.48f))).Late(0.09f).Spring(4f, 0.6f);
            foreach (var x in new[] { "R", "L" }) { Hand(cheer, x, null, V(0, 0, 0), V(0.05f, 1f, 0.1f), V(-0.75f, 0f, 0.6f), 0f, 0f, 0.35f, 1f, 1.8f, 1f, 2.2f, 0f); FullFist(cheer, x); }
            Turn(cheer, "Neck1", R, 0f, 0f, 0.14f, 3f, 0.4f, -3f, 0.9f, -1f, 1.8f, 0f);
            Turn(cheer, "Head", F, 0f, 0f, 0.42f, -7f, 0.76f, 6f, 1.1f, -5f, 1.45f, 3f, 1.8f, 0f).Late(0.08f).Spring(4f, 0.65f);
            Turn(cheer, "Head", R, 0f, 0f, 0.16f, 5f, 0.42f, -4f, 0.65f, 2f, 0.88f, -2f, 1.4f, 0f).Late(0.06f);
            // (two small hops: down, off the floor, down with the knees giving, once more lower)
            Shift(cheer, "Hips", (0f, 0f, 0f, 0f), (0.16f, 0f, -7f, -1.5f), (0.36f, 0f, 9f, 0f), (0.54f, 0f, -5f, -1f), (0.76f, 0f, 6.5f, 0f), (0.94f, 0f, -4f, -0.8f), (1.2f, 1.5f, 0.8f, 0f), (1.5f, -1f, -1f, 0f), (1.85f, 0f, 0f, 0f)).Spring(6f, 0.8f);
            foreach (var side in new[] { "R", "L" })
            {
                float late = side == "R" ? 0f : 0.03f;
                Shift(cheer, "Foot" + side, (0f, 0f, 0f, 0f), (0.2f, 0f, 0f, 0f), (0.37f + late, 0f, 6.5f, -1.2f), (0.52f, 0f, 0f, 0f), (0.6f, 0f, 0f, 0f), (0.77f + late, 0f, 4.6f, -0.8f), (0.92f, 0f, 0f, 0f), (1.85f, 0f, 0f, 0f)).Spring(7f, 0.85f);
                Heel(cheer, side, 0f, 0f, 0.16f, 0f, 0.36f, 34f, 0.52f, 4f, 0.6f, 2f, 0.76f, 28f, 0.92f, 3f, 1.2f, 8f, 1.6f, 0f);
            }
            Turn(cheer, "Hips", F, 0f, 0f, 0.36f, 3f, 0.76f, -3.5f, 1.2f, 3f, 1.8f, 0f);
            cheer.Faces.AddRange(new[] { (0.05f, "smiletonque") });
            cheer.Looks.AddRange(new[] { (0f, "smile2"), (0.25f, "joy"), (1.0f, "laugh") });
            Add(cheer);

            // ---- poses for the camera (held until the photo is taken) ----
            Motion Pose(string name) { var m = new Motion { Name = name, Length = 1f, FadeIn = 0.4f, FadeOut = 0.3f, Hold = true }; Add(m); return m; }

            var hi = Pose("@pose_hi");
            Aim(hi, "Right arm", "Right elbow", (0f, ArmUpR));
            Aim(hi, "Right elbow", "Right wrist", (0f, ForearmUpR));
            Turn(hi, "Head", F, 0f, -8f);

            // a V by her face: the hand up near her cheek, two fingers out, the others folded under her thumb
            var v = Pose("@pose_v");
            Aim(v, "Right arm", "Right elbow", (0f, new Vector3(0.5f, -0.55f, 0.5f)));
            Aim(v, "Right elbow", "Right wrist", (0f, new Vector3(-0.25f, 1f, 0.3f)));
            Hand(v, "R", null, Vector3.zero, new Vector3(-0.12f, 1f, 0.1f), new Vector3(-0.1f, 0.1f, 1f));
            VSign(v, "R");
            Turn(v, "Head", F, 0f, -10f);
            Turn(v, "Head", U, 0f, 6f);

            // both arms thrown up
            var hands = Pose("@pose_cheer");
            foreach (var (side, x) in new[] { ("Right", 1f), ("Left", -1f) })
            {
                Aim(hands, side + " arm", side + " elbow", (0f, new Vector3(0.62f * x, 0.75f, 0.12f)));
                Aim(hands, side + " elbow", side + " wrist", (0f, new Vector3(0.12f * x, 1f, 0.08f)));
                Turn(hands, side + " shoulder", F, 0f, 8f * x);
            }
            Turn(hands, "Head", F, 0f, 6f);

            // hello with both hands, beside her shoulders
            var both = Pose("@pose_both");
            Aim(both, "Right arm", "Right elbow", (0f, new Vector3(0.55f, -0.6f, 0.45f)));
            Aim(both, "Right elbow", "Right wrist", (0f, new Vector3(-0.05f, 1f, 0.45f)));
            Aim(both, "Left arm", "Left elbow", (0f, new Vector3(-0.55f, -0.6f, 0.45f)));
            Aim(both, "Left elbow", "Left wrist", (0f, new Vector3(0.05f, 1f, 0.45f)));
            Turn(both, "Head", F, 0f, -5f);

            // a finger to her chin, the other hand under that elbow (as @think, held)
            var chin = Pose("@pose_chin");
            Aim(chin, "Right arm", "Right elbow", (0f, V(0.2f, -0.78f, 0.6f)));
            Aim(chin, "Right elbow", "Right wrist", (0f, V(-0.42f, 0.86f, 0.3f)));
            Aim(chin, "Left arm", "Left elbow", (0f, V(-0.3f, -0.72f, 0.62f)));
            Aim(chin, "Left elbow", "Left wrist", (0f, V(0.86f, 0f, 0.5f)));
            Hand(chin, "R", "Head", V(0.03f, -0.03f, 0.09f), V(-0.12f, 1f, -0.12f), V(-0.9f, -0.1f, -0.4f)).Tip = "IndexFinger3";
            Grip(chin, "R", BPoint, BFist, TFist);
            Hand(chin, "L", "Right elbow", V(0.03f, -0.04f, 0.066f), V(-0.95f, 0.1f, 0.3f), V(0f, 1f, 0.1f));
            SoftHand(chin, "L");
            Turn(chin, "Head", F, 0f, 8f);
            Turn(chin, "Head", R, 0f, -4f);

            var ptilt = Pose("@pose_tilt");
            Turn(ptilt, "Head", F, 0f, 15f);
            Turn(ptilt, "Neck1", F, 0f, 5f);

            var pshy = Pose("@pose_shy");
            Turn(pshy, "Head", R, 0f, 13f);
            Turn(pshy, "Head", U, 0f, 12f);
            Turn(pshy, "Head", F, 0f, -6f);
            Turn(pshy, "Spine", R, 0f, 4f);
            Arms(pshy, 3f, 0.04f, (0f, ChestU, ChestF));
            Clasp(pshy, -0.02f);

            BuildMore(d);
            BuildRead(d);
            return d;
        }
    }

    public partial class PeaceDirector
    {
        Motion motion;
        MotionPlay motionPlay;                                                 // the one playing
        readonly List<MotionPlay> motionFading = new List<MotionPlay>();       // and those it took over from, on their way out
        bool motionLookOff;   // her look at you (Character_Look) turned off while one of ours moves her head: it sets the head after us
        readonly Dictionary<string, Transform> motionBones = new Dictionary<string, Transform>();
        Transform motionBonesOf;

        bool CanMove => mitaBody != null && !hugging && !lying && !(posed && !showcasing) && (skin == null || !skin.OwnAnimator)
                        && activity != MitaActivity.Sleeping && activity != MitaActivity.OnSofa;

        // a clip name for her line or gesture: one of ours ('@'), or a borrowed one we'd rather not show here
        string MotionFor(string clip)
        {
            if (clip == null) return null;
            switch (clip)
            {
                case "Mita IdleTalk": case "Mita Talk 1": case "Mita Talk 3": return "@explain";   // (an arm held out at nothing / hunched pointing up)
                case "Mita Talk 2": return "@tilt";                                                   // (a hand behind her head, the other pointing down)
                case "Mita TakeHand": return heldClip == null ? "@shy" : clip;                         // (walks her into you unless she is holding your hand)
                case "Mita IdleHand": return "@cheer";                                                 // (walks off her spot)
                case "Mita Talk 4": case "Mita Pointer": return "@explain";                            // (a finger out at nothing, frozen there; Pointer brings a cookie)
                case "Mita Start Thinks": case "Mita Thinks": return "@think";                         // (her face down out of sight)
                default: return clip;
            }
        }

        bool devKeepPose;   // (a pose started by the dev command stays without the photo menu: stills)
        public void DevMotion(string name)
        {
            if (name == "off") { devKeepPose = false; EndMotion(); return; }
            if (!PlayMotion(name)) Plugin.Log.LogWarning("[dev] motion " + name + ": not played (unknown, or she can't now)");
            else devKeepPose = motion != null && motion.Hold;
        }

        int motionFace;          // the next of the motion's faces
        bool motionFaces, motionFaced;

        void TickMotionFace(float t)
        {
            var f = motionPlay.M.Faces;
            if (motionFaces && !sleepFace && !inBedTalk)
            {
                string now = null;
                foreach (var (at, look) in motionPlay.M.Looks) if (t >= at) now = look;
                faceLook = t < motionPlay.M.Length - 0.25f ? now : null;
            }
            if (!motionFaces || motionFace >= f.Count || t < f[motionFace].t) return;
            if (sleepFace || inBedTalk) return;
            try { mita?.FaceEmotion(f[motionFace].face); motionFaced = true; } catch { }
            motionFace++;
        }

        [HideFromIl2Cpp] bool PlayMotion(string name, bool faces = true)
        {
            if (name == "@cheer") name = "@cheer" + cheerLevel;   // (as glad as the line is)
            if (name == null || !Motions.All.TryGetValue(name, out var m) || !CanMove) return false;
            // over her plain idle (a gesture clip still playing would fight it)
            gestureToken++;
            // (not when she idles already: begun again from its first frame her body jumped, up to 13 cm)
            if (planting || !Idling) ReIdle();
            LetGo(m);
            EndMotion();
            motion = m;
            motionPlay = new MotionPlay(m, Time.time);
            motionFace = 0; motionFaces = faces; motionFaced = false;
            if (!gazeRuns && m.Tracks.Exists(tr => tr.Bone == "Head" || tr.Bone == "Neck1" || tr.Bone == "Chest" || tr.Bone == "Spine"))
                try { mitaLook?.Activation(false); motionLookOff = true; } catch { }
            gestureUntil = Time.time + m.Length;
            Plugin.Log.LogInfo($"[anim] motion {m.Name}");
            return true;
        }

        bool Idling { get { var i = (skin != null && !skin.OwnAnimator ? skin.IdleClip : null) ?? Clip("Mita Idle") ?? originalIdle; return i != null && ClipOn(i.name); } }

        void EndMotion()
        {
            // (ended from outside - the photo is taken: it fades like one taken over)
            if (motionPlay != null) LetGo(null);
            motion = null;
            faceLook = null;
            if (motionFaced) { motionFaced = false; try { mita?.FaceEmotion(Pn.IdleEmo ?? "smile"); } catch { } }
            if (!motionLookOff) return;
            motionLookOff = false;
            try { mitaLook?.Activation(true); mitaLook?.LookOnPlayer(); } catch { }
        }

        Transform MotionBone(string n)
        {
            if (motionBonesOf != mitaBody) { motionBones.Clear(); motionBonesOf = mitaBody; }
            if (!motionBones.TryGetValue(n, out var t) || t == null) motionBones[n] = t = Util.FindDeep(mitaBody, n);
            return t;
        }

        // LateUpdate: after the animator (and her look at you), before her skin copies the bones
        void TickMotion()
        {
            bool moving = motionPlay != null || motionFading.Count > 0;
            TickSeated();
            if (!CanMove) { legsHeld = false; feetW = 0f; feetOn = false; carryX = carryZ = default; if (motionPlay != null || motionFading.Count > 0) CarryOver(null, true, 1.3f); motionFading.Clear(); motionPlay = null; if (motion != null) EndMotion(); return; }
            // (standing about: her idle sways her whole body, feet and all, a few cm over the floor)
            bool stands = moving || (activity == MitaActivity.Free && !posed && !cardGame && !tvGame && !GameRunning && heldClip == null && Time.time > gestureUntil + 0.3f) || (showcasing && Time.time > gestureUntil + 0.3f);
            if (!stands && feetW <= 0f && !Carrying) { feetOn = false; carryX = carryZ = default; return; }
            HoldFeet();
            if (!legsHeld) return;
            PlantFeet(stands);
            if (!moving && feetW <= 0f && !Carrying) { legsHeld = false; carryX = carryZ = default; return; }
            var lean = UpperWeight();
            try { if (moving) TickMotionPlays(); } finally { CarryHips(UpperWeight() - lean); SolveLegs(); }
        }

        void TickMotionPlays()
        {
            // (a stutter: her motions wait for it, else they are half over in one frame)
            float lost = Time.deltaTime - 0.04f;
            if (lost > 0f)
            {
                if (motionPlay != null) { motionPlay.Start += lost; gestureUntil += lost; }
                foreach (var p in motionFading) { p.Start += lost; if (p.StopAt >= 0f) p.StopAt += lost; }
            }
            for (int i = motionFading.Count - 1; i >= 0; i--)
                if (motionFading[i].Over(Time.time)) motionFading.RemoveAt(i); else ApplyMotion(motionFading[i]);
            if (motionPlay == null) return;
            // (the keys are through: her look comes back while the springs settle)
#if DEVTOOLS
            if (DevFreeze >= 0f) { TickMotionFace(Mathf.Min(DevFreeze, Time.time - motionPlay.Start)); ApplyMotion(motionPlay); return; }
#endif
            if (!motionPlay.M.Hold && Time.time - motionPlay.Start >= motionPlay.M.Length)
            {
                var last = motionPlay; motionPlay = null;   // (EndMotion must not fade it a second time)
                motionFading.Add(last);
                EndMotion();
                ApplyMotion(last);
                return;
            }
            TickMotionFace(Time.time - motionPlay.Start);
            ApplyMotion(motionPlay);
        }

        // ---- her legs: the hips move, the feet stay ----
        // The feet as her own pose has them this frame, taken before anything moves; after the motion each leg is bent
        // again (thigh and shin, two bones) so its foot is back there - or as far off the floor as the motion lifts it.
        bool legsHeld;
        readonly Vector3[] footAt = new Vector3[2];
        readonly Vector3[] footMove = new Vector3[2];
        readonly Quaternion[] footRot = new Quaternion[2];
        readonly float[] footPitch = new float[2];
        readonly Vector3[] toeVec = new Vector3[2];         // from the ankle to where the toes bend
        readonly Quaternion[] toeRot = new Quaternion[2];
        static readonly string[] LegSide = { "Right", "Left" };

        // Where each foot stands in the world. Her clips move her whole body (the idles rock it about 2 cm, and turn it), and
        // the feet went along: so they are kept to the spot they were put down on, and when her body has gone too far from
        // it - she turned to you - that foot is lifted and set down again, one at a time.
        bool feetOn; float feetW;                                      // in use; how far it has taken over (0-1)
        readonly Vector3[] plantAt = new Vector3[2], stepFrom = new Vector3[2];          // the toe joint (the part on the floor)
        readonly Quaternion[] plantRot = new Quaternion[2], plantToe = new Quaternion[2], stepRot = new Quaternion[2];
        readonly float[] stepT = { -1f, -1f };                         // s into its step; below 0: standing
        Vector3 feetBodyWas; float feetSpeed, feetGoing;
        const float StepLead = 0.14f, StepTime = 0.32f, StepLift = 0.035f, StepFar = 0.075f, StepTurn = 18f;   // (StepLead: her weight goes over to the other foot first)

        void PlantFeet(bool stands)
        {
            float dt = Time.deltaTime;
            var bp = mitaBody.position;
            var went = bp - feetBodyWas; went.y = 0f; feetBodyWas = bp;
            float moved = went.magnitude;
            if (moved > 0.3f) { carryX = carryZ = default; feetOn = false; feetSpeed = 0f; feetW = 0f; }       // (put somewhere else)
            else if (dt > 0f) feetSpeed = Mathf.Lerp(feetSpeed, moved / dt, 1f - Mathf.Exp(-dt * 12f));
            bool low = footAt[0].y + toeVec[0].y < bp.y + 0.12f && footAt[1].y + toeVec[1].y < bp.y + 0.12f;
            // (walking: the clip's own steps. A blend from one clip to the next carries her body along too, that is no walk)
            feetGoing = feetSpeed > 0.5f ? feetGoing + dt : 0f;
            bool walks = feetGoing > 0.25f;
            try { walks |= mita != null && mita.nma != null && mita.nma.enabled && mita.nma.velocity.sqrMagnitude > 0.01f; } catch { }
            bool hold = stands && low && !walks;
            if (!hold) { feetW = Mathf.MoveTowards(feetW, 0f, dt / 0.2f); if (feetW <= 0f) { feetOn = false; return; } }
            if (!feetOn)
            {
                feetOn = true;
                for (int i = 0; i < 2; i++) { plantAt[i] = footAt[i] + toeVec[i]; plantRot[i] = footRot[i]; plantToe[i] = toeRot[i]; stepT[i] = -1f; }
            }
            if (hold) feetW = 1f;   // (planted where they are: nothing to blend in)

            if (hold && stepT[0] < 0f && stepT[1] < 0f)
            {
                int which = -1; float worst = 1f;
                for (int i = 0; i < 2; i++)
                {
                    var off = footAt[i] + toeVec[i] - plantAt[i]; off.y = 0f;
                    float far = Mathf.Max(off.magnitude / StepFar, Quaternion.Angle(footRot[i], plantRot[i]) / StepTurn);
                    if (far > worst) { worst = far; which = i; }
                }
                if (which >= 0) { stepT[which] = 0f; stepFrom[which] = plantAt[which]; stepRot[which] = plantRot[which]; }
            }
            for (int i = 0; i < 2; i++)
            {
                var rawToe = footAt[i] + toeVec[i];
                var local = Quaternion.Inverse(footRot[i]) * -toeVec[i];             // from the toe joint back to the ankle, in the foot
                float up = 0f;
                if (stepT[i] >= 0f)
                {
                    stepT[i] += dt;
                    float x = Mathf.Clamp01((stepT[i] - StepLead) / StepTime), e = x * x * (3f - 2f * x);
                    plantAt[i] = Vector3.Lerp(stepFrom[i], rawToe, e);
                    plantRot[i] = Quaternion.Slerp(stepRot[i], footRot[i], e);
                    plantToe[i] = toeRot[i];
                    up = Mathf.Sin(x * Mathf.PI) * StepLift;
                    if (x >= 1f) stepT[i] = -1f;
                }
                plantAt[i].y = rawToe.y;
                var toe = Vector3.Lerp(rawToe, plantAt[i], feetW) + Vector3.up * up * feetW;
                footRot[i] = Quaternion.Slerp(footRot[i], plantRot[i], feetW);
                toeRot[i] = Quaternion.Slerp(toeRot[i], plantToe[i], feetW);
                toeVec[i] = footRot[i] * -local;
                footAt[i] = toe - toeVec[i];
            }
        }

        // Her hips carry her weight: over the foot that stands when the other one's heel comes up or it is about to step, and
        // back the other way from where her chest, head and arms go. (With the feet held and the hips moved only by the keys
        // she stood like a figure screwed to the floor, her upper body bending on a stiff pelvis.)
        MotionSpring carryX, carryZ;
        bool Carrying => Mathf.Abs(carryX.X) + Mathf.Abs(carryZ.X) > 0.001f;   // (her hips still on their way back)
        const float CarryLoad = 0.7f, CarryLean = 0.6f, CarryMax = 0.05f, HipsMore = 1.3f;

        static readonly (string bone, float w)[] Weights = { ("Chest", 0.35f), ("Head", 0.2f), ("Right elbow", 0.06f), ("Left elbow", 0.06f), ("Right wrist", 0.04f), ("Left wrist", 0.04f) };

        // where the weight above her hips is, from the hips
        Vector3 UpperWeight()
        {
            var hips = MotionBone("Hips");
            var sum = Vector3.zero;
            if (hips == null) return sum;
            foreach (var (bone, w) in Weights) { var b = MotionBone(bone); if (b != null) sum += (b.position - hips.position) * w; }
            return sum;
        }

        void CarryHips(Vector3 lean)
        {
            var hips = MotionBone("Hips");
            if (hips == null || !legsHeld) return;
            float Load(int i)
            {
                float up = Mathf.Max(Mathf.Clamp01(footPitch[i] / 28f), Mathf.Clamp01(footMove[i].y / 4f));
                if (stepT[i] >= 0f) up = 1f;
                return 1f - 0.75f * up;
            }
            float r = Load(0), l = Load(1);
            Vector3 right = footAt[0] + toeVec[0], left = footAt[1] + toeVec[1];
            var want = (right - left) * (0.5f * (r - l) / (r + l)) * CarryLoad - lean * CarryLean;
            want.y = 0f;
            want = Vector3.ClampMagnitude(want, CarryMax) * feetW;
            carryX.Step(want.x, 2.2f, 0.85f, Time.deltaTime); carryZ.Step(want.z, 2.2f, 0.85f, Time.deltaTime);
            hips.position += new Vector3(carryX.X, 0f, carryZ.X);
        }

        void HoldFeet()
        {
            legsHeld = false;
            for (int i = 0; i < 2; i++)
            {
                var a = MotionBone(LegSide[i] + " ankle");
                if (a == null) return;
                footAt[i] = a.position; footRot[i] = a.rotation; footMove[i] = Vector3.zero; footPitch[i] = 0f;
                var toe = MotionBone(LegSide[i] + " toe");
                toeVec[i] = toe != null ? toe.position - a.position : Vector3.zero;
                toeRot[i] = toe != null ? toe.rotation : Quaternion.identity;
            }
            legsHeld = true;
        }

        void SolveLegs()
        {
            if (!legsHeld) return;
            legsHeld = false;
            var body = mitaBody.rotation;
            float cm = 0.01f;
            // (the hips no higher than the legs reach: else a foot comes off the floor, or is dragged)
            float low = 0f;
            for (int i = 0; i < 2; i++)
            {
                var thigh = MotionBone(LegSide[i] + " leg"); var knee = MotionBone(LegSide[i] + " knee"); var ankle = MotionBone(LegSide[i] + " ankle");
                if (thigh == null || knee == null || ankle == null) continue;
                var to = footAt[i] + body * footMove[i] * cm + (toeVec[i] - Quaternion.AngleAxis(footPitch[i], body * Vector3.right) * toeVec[i]) - thigh.position;
                float max = ((knee.position - thigh.position).magnitude + (ankle.position - knee.position).magnitude) * 0.998f;
                float side = to.x * to.x + to.z * to.z;
                if (side < max * max) low = Mathf.Max(low, -to.y - Mathf.Sqrt(max * max - side));
            }
            if (low > 0f) { var hips = MotionBone("Hips"); if (hips != null) hips.position += Vector3.down * Mathf.Min(low, 0.05f); }
            for (int i = 0; i < 2; i++)
            {
                var thigh = MotionBone(LegSide[i] + " leg"); var knee = MotionBone(LegSide[i] + " knee"); var ankle = MotionBone(LegSide[i] + " ankle");
                if (thigh == null || knee == null || ankle == null) continue;
                // (the heel comes up over the toes, which stay on the floor: turned about the ankle the shoe's tip went into it)
                var tip = Quaternion.AngleAxis(footPitch[i], body * Vector3.right);
                var goal = footAt[i] + body * footMove[i] * cm + (toeVec[i] - tip * toeVec[i]);
                float a = (knee.position - thigh.position).magnitude, b = (ankle.position - knee.position).magnitude;
                var to = goal - thigh.position;
                float reach = Mathf.Clamp(to.magnitude, Mathf.Abs(a - b) + 0.01f, (a + b) * 0.9985f);
                if (a < 0.01f || b < 0.01f || to.sqrMagnitude < 1e-6f) continue;
                // the knee keeps pointing the way it did (its own bend; straight: her front)
                var line = to.normalized;
                var pole = Vector3.ProjectOnPlane(knee.position - thigh.position, (ankle.position - thigh.position).normalized);
                pole = Vector3.ProjectOnPlane(body * Vector3.forward * 0.03f + pole, line).normalized;
                float along = (a * a - b * b + reach * reach) / (2f * reach);
                float outw = Mathf.Sqrt(Mathf.Max(0f, a * a - along * along));
                var kneeGoal = thigh.position + line * along + pole * outw;
                thigh.rotation = Quaternion.FromToRotation(knee.position - thigh.position, kneeGoal - thigh.position) * thigh.rotation;
                knee.rotation = Quaternion.FromToRotation(ankle.position - knee.position, thigh.position + line * reach - knee.position) * knee.rotation;
                // the foot flat as it was, tipped onto its toes as far as asked
                ankle.rotation = tip * footRot[i];
                var toeB = MotionBone(LegSide[i] + " toe");
                if (toeB != null)   // flat on the floor; in the air they hang with the foot
                    toeB.rotation = Quaternion.AngleAxis(footPitch[i] * Mathf.Clamp01(footMove[i].y / 4f), body * Vector3.right) * toeRot[i];
            }
        }

        [HideFromIl2Cpp] void ApplyMotion(MotionPlay play)
        {
            float now = Time.time - play.Start, dt = Mathf.Min(Time.deltaTime, 0.04f);
#if DEVTOOLS
            if (DevFreeze >= 0f) now = Mathf.Min(now, DevFreeze);
#endif
            var body = mitaBody.rotation;
            for (int k = 0; k < play.M.Tracks.Count; k++)
            {
                var tr = play.M.Tracks[k];
                if (play.LowerOnly && !tr.Lower) continue;
                float t = Mathf.Max(0f, now - tr.Delay);
                float env = play.Env(t);
                if (tr.Shift != null)
                {
                    var v = tr.ShiftAt(t) * env;
                    play.S[k].Step(v.x, tr.Freq, tr.Damp, dt); play.Sy[k].Step(v.y, tr.Freq, tr.Damp, dt); play.Sz[k].Step(v.z, tr.Freq, tr.Damp, dt);
                    var off = new Vector3(play.S[k].X, play.Sy[k].X, play.Sz[k].X);
                    if (tr.Shift == "Hips") { var hb = MotionBone("Hips"); if (hb != null) hb.position += body * new Vector3(off.x * HipsMore, off.y, off.z * HipsMore) * 0.01f; }
                    else footMove[tr.Shift == "FootR" ? 0 : 1] += off;
                    continue;
                }
                // turns: the angle itself on the spring; the rest: how far it has taken over
                bool turn = !tr.Aim && !tr.Straight;
                play.S[k].Step(turn ? tr.AngleAt(t) * env : env, tr.Freq, tr.Damp, dt);
                float w = play.S[k].X;
                if (tr.Bone == "Right ankle" || tr.Bone == "Left ankle") { footPitch[tr.Bone[0] == 'R' ? 0 : 1] += w; continue; }
                var b = MotionBone(tr.Bone);
                if (b == null) continue;
                if (tr.Straight)
                {
                    // in line with the bone before it (its parent's direction, from the parent's joint to this one)
                    var next = b.childCount > 0 ? b.GetChild(0) : null;
                    var par = b.parent;
                    if (next == null || par == null) continue;
                    var cur = next.position - b.position;
                    var want = b.position - par.position;
                    if (cur.sqrMagnitude < 1e-8f || want.sqrMagnitude < 1e-8f) continue;
                    b.rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(cur, want), w * tr.Amount) * b.rotation;
                }
                else if (tr.Palm != null)
                {
                    // fanned out (or in) about the palm's normal
                    var wr = MotionBone(tr.Palm == "R" ? "Right wrist" : "Left wrist");
                    var a = MotionBone(tr.Palm == "R" ? "IndexFinger1_R" : "IndexFinger1_L");
                    var l = MotionBone(tr.Palm == "R" ? "LittleFinger1_R" : "LittleFinger1_L");
                    if (wr == null || a == null || l == null) continue;
                    var n = Vector3.Cross(a.position - wr.position, l.position - wr.position);
                    // (bending: about the line across the knuckles, the same way round on both hands)
                    if (tr.Curl) n = tr.Palm == "R" ? l.position - a.position : a.position - l.position;
                    if (n.sqrMagnitude < 1e-10f) continue;
                    b.rotation = Quaternion.AngleAxis(w, n.normalized) * b.rotation;
                }
                else if (tr.Aim)
                {
                    var next = MotionBone(tr.Toward);
                    if (next == null) continue;
                    var cur = next.position - b.position;
                    if (cur.sqrMagnitude < 1e-6f) continue;
                    // (an arm held up is never quite still)
                    float a1 = Time.time * 1.7f + k * 1.3f, a2 = Time.time * 1.1f + k * 2.1f;
                    var want = body * (tr.DirAt(t) + new Vector3(Mathf.Sin(a2) * 0.012f, Mathf.Sin(a1) * 0.018f, Mathf.Sin(a2 * 1.3f) * 0.012f));
                    // (a little past it on arrival: the spring's give)
                    b.rotation = Quaternion.SlerpUnclamped(Quaternion.identity, Quaternion.FromToRotation(cur, want), Mathf.Clamp(w, -0.2f, 1.2f)) * b.rotation;
                }
                else b.rotation = Quaternion.AngleAxis(tr.Bone == "Hips" ? w * HipsMore : w, body * tr.Axis) * b.rotation;
            }
            if (play.LowerOnly) return;
            ApplyGrips(play, now);
            ApplyHands(play, now);
        }
    }
}
