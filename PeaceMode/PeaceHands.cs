using System.Collections.Generic;
using Il2CppInterop.Runtime.Attributes;
using UnityEngine;

namespace MiSidePeaceMode
{
    // Hands that touch (2026-12). The arms of a motion were only pointed somewhere (Aim), and the hand hung on the end of them
    // however the clip had it: crossed arms with the hands in the air over them, a "finger on her chin" beside it.
    // A HandTrack puts the palm (or a fingertip) on a spot of her own body - it moves with that part - with the fingers and
    // the palm facing the way they should; the arm bends to it (shoulder, elbow), its elbow staying on the side Aim gave it.
    // A HandGrip sets every finger outright (a fist, a flat hand, one finger out), whatever the clip under it had.
    public class HandTrack
    {
        public string Side;               // "R" / "L"
        public string Anchor;             // the bone it is put on; null: only turned, the arm stays where Aim has it
        public Vector3 At;                // from that bone (m): x her right, y up, z front
        public Vector3 Fingers, Palm;     // where the fingers point and the palm faces (the anchor's axes; her body's without one)
        public string Tip;                // this finger's tip touches instead of the palm
        public float Delay, Freq = 3.2f, Damp = 0.85f;
        public readonly List<(float t, float w)> On = new List<(float, float)>();

        public float At01(float t) => Weight(On, t);

        public static float Weight(List<(float t, float w)> On, float t)
        {
            if (On.Count == 0) return 1f;
            if (t <= On[0].t) return On[0].w;
            for (int i = 1; i < On.Count; i++)
                if (t < On[i].t) { float x = (t - On[i - 1].t) / Mathf.Max(1e-4f, On[i].t - On[i - 1].t); return Mathf.Lerp(On[i - 1].w, On[i].w, x * x * (3f - 2f * x)); }
            return On[On.Count - 1].w;
        }
    }

    public class HandGrip
    {
        public string Side;
        public float[][] Bend;            // index .. little: how far each joint has bent by then (degrees from the flat hand)
        public float[] Splay;             // how far each finger points off to the little finger's side (degrees; null: as it grows)
        public Vector3[] Thumb;           // its three joints: x to the little finger, y along the fingers, z out of the palm; null: left alone
        public float Delay = 0.05f;
        public List<(float t, float w)> On;   // when (null: all along)
    }

    public static partial class Motions
    {
        // (properties: All is built before the fields of this file have their values)
        static float[] BFlat => new[] { 5f, 13f, 19f }; static float[] BSoft => new[] { 16f, 38f, 54f }; static float[] BClasp => new[] { 34f, 72f, 98f };
        static float[] BFist => new[] { 72f, 160f, 212f }; static float[] BPoint => new[] { 8f, 16f, 22f };
        static Vector3[] TFist => new[] { new Vector3(-0.15f, 0.75f, 0.65f), new Vector3(0.35f, 0.7f, 0.6f), new Vector3(0.85f, 0.45f, 0.1f) };
        static Vector3[] TSoft => new[] { new Vector3(-0.5f, 0.75f, 0.4f), new Vector3(-0.2f, 0.95f, 0.3f), new Vector3(-0.02f, 1f, 0.25f) };

        static void Grip(Motion m, string side, float[] index, float[] rest, Vector3[] thumb)
            => m.Grips.Add(new HandGrip { Side = side, Bend = new[] { index, rest, rest, rest }, Thumb = thumb, Delay = side == "R" ? 0.05f : 0.08f });

        // two fingers out and apart, the others folded under the thumb
        static void VSign(Motion m, string side)
            => m.Grips.Add(new HandGrip { Side = side, Bend = new[] { new[] { 2f, 5f, 8f }, new[] { 2f, 5f, 8f }, BFist, BFist }, Splay = new[] { -15f, 13f, 0f, 0f },
                                          Thumb = new[] { new Vector3(0.1f, 0.7f, 0.7f), new Vector3(0.75f, 0.45f, 0.55f), new Vector3(0.95f, 0.2f, 0.1f) } });
        static void FullFist(Motion m, string side) => Grip(m, side, BFist, BFist, TFist);
        static void FlatHand(Motion m, string side) => Grip(m, side, BFlat, BFlat, TSoft);
        static void SoftHand(Motion m, string side) => Grip(m, side, BSoft, BSoft, TSoft);

        // her hands clasped before her chest: the right one a loose fist, the left one round it
        static void Clasp(Motion m, float up, params float[] on)
        {
            Hand(m, "R", "Chest", V(0.022f, -0.02f + up, 0.16f), V(-0.55f, 0.8f, 0.15f), V(-0.75f, -0.35f, -0.55f), on);
            Hand(m, "L", "Chest", V(0.012f, -0.005f + up, 0.19f), V(-0.6f, 0.75f, 0.05f), V(-0.6f, -0.2f, -0.8f), on);
            foreach (var x in new[] { "R", "L" }) m.Grips.Add(new HandGrip { Side = x, Bend = new[] { BClasp, BClasp, BClasp, BClasp }, Thumb = TSoft, On = m.Hands[m.Hands.Count - 1].On });
        }

        // (given for the right hand; the left one is its mirror image)
        static HandTrack Hand(Motion m, string side, string anchor, Vector3 at, Vector3 fingers, Vector3 palm, params float[] on)
        {
            bool r = side == "R";
            var h = new HandTrack { Side = side, Anchor = anchor, At = r ? at : Mir(at), Fingers = r ? fingers : Mir(fingers), Palm = r ? palm : Mir(palm), Delay = r ? 0.03f : 0.07f };
            for (int i = 0; i + 1 < on.Length; i += 2) h.On.Add((on[i], on[i + 1]));
            m.Hands.Add(h);
            return h;
        }
    }

    public partial class PeaceDirector
    {
        // (bones no clip moves would keep what we turned them by, and turn on every frame)
        readonly Dictionary<string, (Quaternion raw, Quaternion set)> twistWas = new Dictionary<string, (Quaternion, Quaternion)>();

        static string Arm(string side, string joint) => (side == "R" ? "Right " : "Left ") + joint;

        // the hand's own axes: along the fingers, towards the little finger, out of the palm
        bool HandAxes(string side, out Vector3 along, out Vector3 across, out Vector3 palm)
        {
            along = across = palm = Vector3.zero;
            var w = MotionBone(Arm(side, "wrist")); var i = MotionBone("IndexFinger1_" + side); var l = MotionBone("LittleFinger1_" + side); var mid = MotionBone("MiddleFinger1_" + side);
            if (w == null || i == null || l == null || mid == null) return false;
            along = (mid.position - w.position).normalized;
            across = Vector3.ProjectOnPlane(l.position - i.position, along).normalized;
            palm = Vector3.Cross(i.position - w.position, l.position - w.position).normalized * (side == "R" ? -1f : 1f);
            return palm.sqrMagnitude > 0.5f && across.sqrMagnitude > 0.5f;
        }

        [HideFromIl2Cpp] void ApplyGrips(MotionPlay play, float now)
        {
            for (int g = 0; g < play.M.Grips.Count; g++)
            {
                var grip = play.M.Grips[g];
                float t = Mathf.Max(0f, now - grip.Delay);
                play.Gs[g].Step(play.Env(t) * (grip.On != null ? HandTrack.Weight(grip.On, t) : 1f), 4f, 0.85f, Mathf.Min(Time.deltaTime, 0.04f));
                float w = Mathf.Clamp01(play.Gs[g].X);
                if (w <= 0.001f || !HandAxes(grip.Side, out var along, out var across, out var palm)) continue;
                for (int f = 0; f < 4; f++)
                {
                    // (never quite still)
                    float alive = 1f + 0.05f * Mathf.Sin(Time.time * (1.3f + 0.17f * f) + f * 1.1f + g);
                    var root = MotionBone(Fingers4[f] + "1_" + grip.Side); var wrist = MotionBone(Arm(grip.Side, "wrist"));
                    if (root == null || wrist == null) continue;
                    // each finger a little out of the palm's middle line, as it grows; bent ones come together
                    float bent = Mathf.Clamp01(grip.Bend[f][1] / 120f);
                    var flat = Vector3.ProjectOnPlane(Vector3.Lerp((root.position - wrist.position).normalized, along, grip.Splay != null ? 1f : 0.55f + 0.45f * bent), palm).normalized;
                    if (grip.Splay != null) { float sp = grip.Splay[f] * Mathf.Deg2Rad; flat = (flat * Mathf.Cos(sp) + across * Mathf.Sin(sp)).normalized; }
                    for (int j = 0; j < 3; j++)
                    {
                        var b = MotionBone(Fingers4[f] + (j + 1) + "_" + grip.Side);
                        if (b == null) continue;
                        float a = grip.Bend[f][j] * alive * (1f + (grip.Bend[f][1] < 100f ? 0.07f * f : 0f)) * Mathf.Deg2Rad;
                        var want = flat * Mathf.Cos(a) + palm * Mathf.Sin(a);
                        TurnBone(b, want, w);
                    }
                }
                if (grip.Thumb == null) continue;
                for (int j = 0; j < 3; j++)
                {
                    var b = MotionBone("Thumb" + j + "_" + grip.Side);
                    if (b == null) continue;
                    var d = grip.Thumb[j];
                    TurnBone(b, (across * d.x + along * d.y + palm * d.z).normalized, w);
                }
            }
        }

        static readonly string[] Fingers4 = { "IndexFinger", "MiddleFinger", "RingFinger", "LittleFinger" };

        // (every bone of the hand lies along its own y)
        static void TurnBone(Transform b, Vector3 want, float w)
        {
            var cur = b.rotation * Vector3.up;
            b.rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(cur, want), w) * b.rotation;
        }

        [HideFromIl2Cpp] void ApplyHands(MotionPlay play, float now)
        {
            var body = mitaBody.rotation;
            for (int k = 0; k < play.M.Hands.Count; k++)
            {
                var h = play.M.Hands[k];
                float t = Mathf.Max(0f, now - h.Delay);
                play.Hs[k].Step(play.Env(t) * h.At01(t), h.Freq, h.Damp, Mathf.Min(Time.deltaTime, 0.04f));
                float w = Mathf.Clamp01(play.Hs[k].X);
                if (w <= 0.001f) continue;
                var arm = MotionBone(Arm(h.Side, "arm")); var elbow = MotionBone(Arm(h.Side, "elbow")); var wrist = MotionBone(Arm(h.Side, "wrist"));
                if (arm == null || elbow == null || wrist == null || !HandAxes(h.Side, out var along, out _, out var palm)) continue;
                var anchor = h.Anchor != null ? MotionBone(h.Anchor) : null;
                if (h.Anchor != null && anchor == null) continue;
                // her trunk and head: their own axes (they are x right, y up, z front); an arm: her body's
                var frame = anchor == null || h.Anchor.EndsWith("arm") || h.Anchor.EndsWith("elbow") || h.Anchor.EndsWith("wrist") ? body : anchor.rotation;

                var handRot = wrist.rotation;
                if (h.Fingers != Vector3.zero)
                {
                    var goal = Quaternion.LookRotation(frame * h.Fingers, frame * h.Palm) * Quaternion.Inverse(Quaternion.LookRotation(along, palm));
                    // (the hand turns once the arm is on its way: nearly half a turn from how it hung, the shorter way round changed
                    // sides early on, and her hand jumped over with it)
                    float tw = w * w * w * (3f - 2f * w);
                    // (and once it is well on its way it keeps to the way round it took)
                    var way = play.HandTurn[k];
                    bool set = way.x != 0f || way.y != 0f || way.z != 0f || way.w != 0f;
                    if (tw > 0.03f && set ? way.x * goal.x + way.y * goal.y + way.z * goal.z + way.w * goal.w < 0f : goal.w < 0f) goal = new Quaternion(-goal.x, -goal.y, -goal.z, -goal.w);
                    play.HandTurn[k] = goal;
                    var ax = new Vector3(goal.x, goal.y, goal.z); float sn = ax.magnitude;
                    handRot = sn > 1e-5f ? FromVec(ax * (2f * Mathf.Atan2(sn, goal.w) * tw / sn)) * wrist.rotation : wrist.rotation;
                }
                if (anchor != null)
                {
                    var touch = (MotionBone("MiddleFinger1_" + h.Side).position - wrist.position) * 0.8f + palm * 0.016f;
                    if (h.Tip != null) { var tip = MotionBone(h.Tip + "_" + h.Side); if (tip != null) touch = tip.position + tip.rotation * Vector3.up * 0.018f - wrist.position; }
                    var from = wrist.position + touch;
                    // (Mila is rounder in front than the others: her hands lay inside her)
                    var at = h.At;
                    if (Pn.Id == "mila") { if (h.Anchor == "Chest") at.z += 0.022f; else if (h.Anchor == "Spine") at.z += 0.045f; }
                    var grip = handRot * Quaternion.Inverse(wrist.rotation) * touch;
                    var to = Vector3.Lerp(from, anchor.position + frame * at, w);
                    BendArm(arm, elbow, wrist, to - grip);
                }
                TurnWrist(h.Side, elbow, wrist, handRot);
            }
        }

        // shoulder and elbow so that the wrist is there; the elbow stays on the side it is on
        static void BendArm(Transform arm, Transform elbow, Transform wrist, Vector3 goal)
        {
            float a = (elbow.position - arm.position).magnitude, b = (wrist.position - elbow.position).magnitude;
            var to = goal - arm.position;
            if (a < 0.01f || b < 0.01f || to.sqrMagnitude < 1e-6f) return;
            float reach = Mathf.Clamp(to.magnitude, Mathf.Abs(a - b) + 0.03f, (a + b) * 0.995f);
            var line = to.normalized;
            var pole = Vector3.ProjectOnPlane(elbow.position - arm.position, line);
            if (pole.sqrMagnitude < 1e-6f) pole = Vector3.ProjectOnPlane(Vector3.down, line);
            float along = (a * a - b * b + reach * reach) / (2f * reach);
            var bend = arm.position + line * along + pole.normalized * Mathf.Sqrt(Mathf.Max(0f, a * a - along * along));
            arm.rotation = Quaternion.FromToRotation(elbow.position - arm.position, bend - arm.position) * arm.rotation;
            elbow.rotation = Quaternion.FromToRotation(wrist.position - elbow.position, arm.position + line * reach - elbow.position) * elbow.rotation;
        }

        // the wrist turned; what of it is a twist goes into the forearm too, as a real one does (else the sleeve wrings at the wrist)
        void TurnWrist(string side, Transform elbow, Transform wrist, Quaternion rot)
        {
            var q = rot * Quaternion.Inverse(wrist.rotation);
            if (q.w < 0f) q = new Quaternion(-q.x, -q.y, -q.z, -q.w);
            var axis = (wrist.position - elbow.position).normalized;
            float twist = 2f * Mathf.Atan2(q.x * axis.x + q.y * axis.y + q.z * axis.z, q.w) * Mathf.Rad2Deg;
            for (int i = 1; i <= 2; i++)
            {
                string n = "TwistForearm" + i + "." + side;
                var b = MotionBone(n);
                if (b == null) continue;
                var raw = b.localRotation;
                if (twistWas.TryGetValue(n, out var was) && Quaternion.Angle(raw, was.set) < 0.01f) { raw = was.raw; b.localRotation = raw; }
                b.rotation = Quaternion.AngleAxis(twist * i / 3f, axis) * b.rotation;
                twistWas[n] = (raw, b.localRotation);
            }
            wrist.rotation = rot;
        }
    }
}
