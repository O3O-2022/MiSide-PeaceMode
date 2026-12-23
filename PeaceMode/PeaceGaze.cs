using System;
using RootMotion.FinalIK;
using UnityEngine;
using Random = UnityEngine.Random;

namespace MiSidePeaceMode
{
    // Where she looks (2026-12). The story's Character_Look still says at what (lookObject: you, the TV, a spot beside you),
    // but no longer moves her head and eyes: its IK runs after the skins have copied her bones, so the Mitas shown as a
    // model of their own never got it, and it was off while one of our motions played.
    // As people do it: the eyes jump there first, the head comes after them and most of the way, neck and chest give a
    // little; on you they go between your eyes and your mouth, and now and then they leave you for a moment - more while
    // she is the one talking. Her head is turned before our motions (a nod is a nod towards you), her eyes after them.
    public partial class PeaceDirector
    {
        public static bool GazeOff;      // (dev: the story's own look)
        public static float GazeLift = -1f;   // (dev: her chin up by this, deg; -1: her own)
        const float EyeYaw = 27f, EyeUp = 14f, EyeDown = 20f, HeadYaw = 58f, HeadUp = 28f, HeadDown = 38f;

        bool gazeRuns;                    // ours moves her head and eyes this frame
        float gazeW;                      // how far it has taken over (0-1)
        MotionSpring gazeYaw, gazePitch, gazeRoll;     // what her head is turned by
        Vector3 gazeEyeDir;               // where her eyes point now (world)
        Vector3 gazeBase;                 // her face's front without us (the clip's): what her body faces
        Transform gazeOf, gazeAt;         // (whose bones; what she looked at last)
        float gazeSince, gazeSpot, gazeAvert, gazeAvertEnd, gazeBlink, gazeLost;
        Vector3 gazeSpotOff; Vector2 gazeAvertBy, gazeWander; float gazeWanderNext, gazeTilt, gazeTiltNext;
        readonly Transform[] gazeEye = new Transform[2];
        readonly Vector3[] gazeEyeAx = new Vector3[2];
        readonly Quaternion[] gazeEyeRest = new Quaternion[2];

        bool GazeCan => !GazeOff && mitaBody != null && mitaLook != null && pm != null && pm.mainCamera != null && (skin == null || !skin.OwnAnimator)
                        && !hugging && !lying && !sleepFace && !cardGame && !tvGame && activity != MitaActivity.Sleeping;

        // the way her body faces, however her head is turned
        Vector3 BodyFront => gazeRuns && gazeBase != Vector3.zero ? gazeBase : FaceForward;

        static float Pitch(Vector3 d) => Mathf.Asin(Mathf.Clamp(d.normalized.y, -1f, 1f)) * Mathf.Rad2Deg;
        static float Yaw(Vector3 from, Vector3 to) { from.y = 0; to.y = 0; return Vector3.SignedAngle(from, to, Vector3.up); }

        // The story's IK on her head, eyes and body: with no weight on any bone it does nothing. (Switched off as components
        // it still ran - Character_Look works the solvers itself - after ours, and turned her head its own way again.)
        readonly LookAtIK[] gazeIk = new LookAtIK[3];
        readonly Vector3[] gazeIkW = new Vector3[3];
        bool gazeIkOff;
        void GazeIk(bool on)
        {
            if (on != gazeIkOff) return;
            try
            {
                if (!on) { gazeIk[0] = mitaLook.head; gazeIk[1] = mitaLook.eyes; gazeIk[2] = mitaLook.body; }
                for (int i = 0; i < 3; i++)
                {
                    if (gazeIk[i] == null) continue;
                    var so = gazeIk[i].solver;
                    if (!on) gazeIkW[i] = new Vector3(so.bodyWeight, so.headWeight, so.eyesWeight);
                    var w = on ? gazeIkW[i] : Vector3.zero;
                    so.bodyWeight = w.x; so.headWeight = w.y; so.eyesWeight = w.z;
                }
            }
            catch (Exception e) { Plugin.Log.LogWarning("[gaze] ik: " + e.Message); }
            gazeIkOff = !on;
        }

        // her eye bones: which way they look, and how they sit when they look straight ahead
        bool GazeBones(Vector3 fwd)
        {
            if (gazeOf == mitaBody && gazeEye[0] != null && gazeEye[1] != null) return true;
            gazeOf = mitaBody;
            var head = MotionBone("Head");
            if (head == null) return false;
            for (int i = 0; i < 2; i++)
            {
                var e = gazeEye[i] = Util.FindDeep(head, i == 0 ? "Right Eye" : "Left Eye");
                if (e == null) return false;
                var ax = Vector3.zero;
                try { var eyes = mitaLook.eyes.solver.eyes; for (int k = 0; k < eyes.Length; k++) if (eyes[k].transform == e) ax = eyes[k].axis; } catch { }
                if (ax.sqrMagnitude < 0.5f) ax = Quaternion.Inverse(e.rotation) * fwd;
                gazeEyeAx[i] = ax.normalized;
                var straight = Quaternion.FromToRotation(e.rotation * gazeEyeAx[i], fwd) * e.rotation;
                gazeEyeRest[i] = Quaternion.Inverse(e.parent.rotation) * straight;
            }
            gazeEyeDir = fwd;
            Plugin.Log.LogInfo($"[gaze] eyes of {mitaBody.name}: axis {gazeEyeAx[0]} {gazeEyeAx[1]}");
            return true;
        }

        // before our motions: her head
        void TickGaze()
        {
            bool can = GazeCan;
            float dt = Time.deltaTime, now = Time.time;
            gazeRuns = false;
            if (mitaLook == null) return;
            if (!can && gazeW <= 0f) { GazeIk(true); gazeAt = null; return; }
            if (!FaceFrame(out var eyes, out var fwd, out _) || !GazeBones(fwd)) { GazeIk(true); return; }
            GazeIk(false);
            gazeRuns = true;
            gazeBase = fwd;

            // at what
            Transform at = null;
            try { if (can && mitaLook.active && !mitaLook.randomLook) at = mitaLook.lookObject; } catch { }
            // (the story drops what she looks at now and then - after a line, or when you step out of its angle: with you, in
            // front of her, that is still you)
            if (at == null && can && GazeWithYou) at = pm.mainCamera;
            bool you = at != null && (at.position - pm.mainCamera.position).sqrMagnitude < 0.25f;
            // (nothing given, or her look is off for this: the clip's own head)
            gazeW = Mathf.MoveTowards(gazeW, at != null || (can && GazeIdle) ? 1f : 0f, dt / 0.45f);
            if (at != gazeAt)
            {
                gazeAt = at; gazeSince = now; gazeSpot = 0f; gazeAvertEnd = 0f;
                gazeAvert = now + Random.Range(3.5f, 6f);
            }

            Vector3 to;
            if (at != null)
            {
                var p = at.position;
                if (you)
                {
                    // your face: one eye, the other, the mouth
                    if (now > gazeSpot)
                    {
                        gazeSpot = now + Random.Range(0.7f, 2.2f);
                        float r = Random.value;
                        gazeSpotOff = r < 0.4f ? new Vector3(-0.032f, 0f) : r < 0.8f ? new Vector3(0.032f, 0f) : new Vector3(0f, -0.065f);
                    }
                    p += pm.mainCamera.right * gazeSpotOff.x + Vector3.up * gazeSpotOff.y;
                }
                to = p - eyes;
                float off = Mathf.Abs(Yaw(fwd, to));
                // behind her: not with her neck. She looks ahead until her body has come round (see TickAttention)
                gazeLost = off > 100f ? gazeLost + dt : Mathf.Max(0f, gazeLost - dt * 3f);
                if (gazeLost > 0.7f) to = fwd;
            }
            else
            {
                // about the room: a look here and there
                if (now > gazeWanderNext) { gazeWanderNext = now + Random.Range(1.6f, 4.5f); gazeWander = new Vector2(Random.Range(-24f, 24f), Random.Range(-9f, 5f)); }
                to = Turned(fwd, gazeWander.x, gazeWander.y);
            }

            // her eyes leave you for a moment
            if (you)
            {
                bool speaks = current != null && currentIsMita;
                if (gazeAvertEnd <= 0f && now > gazeAvert)
                {
                    float side = Random.value < 0.5f ? -1f : 1f;
                    // (thinking of what to say: up and aside as often as down)
                    bool up = speaks && Random.value < 0.4f;
                    gazeAvertBy = new Vector2(side * Random.Range(9f, 19f), up ? Random.Range(4f, 9f) : -Random.Range(3f, 11f));
                    gazeAvertEnd = now + Random.Range(0.45f, speaks ? 1.3f : 0.9f);
                }
                else if (gazeAvertEnd > 0f && now > gazeAvertEnd)
                {
                    gazeAvertEnd = 0f;
                    gazeAvert = now + (speaks ? Random.Range(2.4f, 4.5f) : Random.Range(4f, 8f));
                }
            }
            bool away = gazeAvertEnd > 0f;
            gazeNear = you && !away ? to.magnitude : 0f;
            // (a place, not a direction: her eyes move with her head as it turns)
            gazeWant = eyes + (away ? Turned(to, gazeAvertBy.x, gazeAvertBy.y) : to.normalized) * Mathf.Max(0.3f, to.magnitude);

            // her head: most of the way (the eyes do the last bit), a moment behind the eyes, not for every glance
            var headTo = away ? Turned(to, gazeAvertBy.x * 0.3f, gazeAvertBy.y * 0.3f) : to;
            float y = Yaw(fwd, headTo), x = Pitch(headTo) - Pitch(fwd);
            y = Mathf.Sign(y) * Mathf.Max(0f, Mathf.Abs(y) - 2f) * 0.9f;
            // (up to you all the way, and a little more from under a cap: its peak would hide her eyes)
            x = x > 0f ? x : Mathf.Min(0f, x + 2f) * 0.8f;
            // (the shy glance aside is one of the eyes: her head goes only some of the way)
            if (at != null && lookAwayTarget != null && at == lookAwayTarget.transform) { y *= 0.5f; x *= 0.4f; }
            if (you) x += GazeLift >= 0f ? GazeLift : Pn.Id == "cap" ? 9f : 0f;
            if (now - gazeSince < 0.13f) { y = gazeYaw.X; x = gazePitch.X; }
            // (alive: never quite still)
            y += (Mathf.PerlinNoise(now * 0.35f, 3.1f) - 0.5f) * 2.4f;
            x += (Mathf.PerlinNoise(7.7f, now * 0.4f) - 0.5f) * 1.8f;
            if (now > gazeTiltNext) { gazeTiltNext = now + Random.Range(3f, 8f); gazeTilt = Random.Range(-4f, 4f); }
            float hz = you ? 1.25f : 0.9f;
            gazeYaw.Step(Mathf.Clamp(y, -HeadYaw, HeadYaw) * gazeW, hz, 0.95f, dt);
            gazePitch.Step(Mathf.Clamp(x, -HeadDown, HeadUp) * gazeW, hz, 0.95f, dt);
            gazeRoll.Step((gazeTilt - gazeYaw.X * 0.06f) * gazeW, 0.5f, 1f, dt);
            var right = Vector3.Cross(Vector3.up, fwd).normalized;
            TurnPart("Chest", 0.12f, right, fwd); TurnPart("Neck1", 0.33f, right, fwd); TurnPart("Head", 0.55f, right, fwd);
        }

        // (its own method, not a local one: those carry their captured values in a struct the game's runtime can't take, and
        // the whole mod fails to load)
        void TurnPart(string bone, float k, Vector3 right, Vector3 fwd)
        {
            var b = MotionBone(bone);
            if (b == null) return;
            b.rotation = Quaternion.AngleAxis(gazeYaw.X * k, Vector3.up) * Quaternion.AngleAxis(-gazePitch.X * k, right) * Quaternion.AngleAxis(gazeRoll.X * k, fwd) * b.rotation;
        }

        Vector3 gazeWant; float gazeNear;   // (how near what she looks at is; 0: far)
        // (free and about on her own: she looks round; busy with something, her clip knows best)
        bool GazeIdle => AttentionFree && Time.time > gestureUntil;

        bool GazeWithYou
        {
            get
            {
                try { if (!mitaLook.active) return false; } catch { return false; }
                if (Cold || hideStage != 0 || shyNow) return false;
                if (!(posed || following || attentiveHold || MenuOpen || (current != null && currentIsMita))) return false;
                return (pm.mainCamera.position - HeadPoint).sqrMagnitude < 3.5f * 3.5f;
            }
        }

        static Vector3 Turned(Vector3 d, float yaw, float up)
        {
            d = Quaternion.AngleAxis(yaw, Vector3.up) * d.normalized;
            return Quaternion.AngleAxis(-up, Vector3.Cross(Vector3.up, d).normalized) * d;
        }

        // after our motions: her eyes, from where her face has come to
        void TickGazeEyes()
        {
            if (!gazeRuns || !FaceFrame(out var eyesNow, out var fwd, out _)) return;
            float dt = Time.deltaTime;
            float keep = gazeW;
            // (a motion that looks away from you: her eyes go with her face)
            float contact = motionPlay != null ? motionPlay.M.ContactAt(Time.time - motionPlay.Start) : 1f;
            var want = Vector3.Slerp(Turned(fwd, 0f, -6f), (gazeWant - eyesNow).normalized, contact * keep);
            // no further than eyes go
            float y = Mathf.Clamp(Yaw(fwd, want), -EyeYaw, EyeYaw), x = Mathf.Clamp(Pitch(want) - Pitch(fwd), -EyeDown, EyeUp);
            want = Turned(fwd, y, x);
            // a jump, then held on it while the head comes after
            float gap = Vector3.Angle(gazeEyeDir, want);
            if (gap > 16f && Time.time > gazeBlink) { gazeBlink = Time.time + 2.5f; try { mitaLook.Blink(); } catch { } }
            gazeEyeDir = Vector3.RotateTowards(gazeEyeDir, want, (120f + gap * 22f) * Mathf.Deg2Rad * dt, 1f).normalized;
            var mid = gazeEye[0] != null && gazeEye[1] != null ? (gazeEye[0].position + gazeEye[1].position) * 0.5f : Vector3.zero;
            for (int i = 0; i < 2; i++)
            {
                var e = gazeEye[i];
                if (e == null) continue;
                e.rotation = e.parent.rotation * gazeEyeRest[i];
                // (both eyes meet on you)
                var dir = gazeNear > 0.25f && contact > 0.5f ? mid + gazeEyeDir * gazeNear - e.position : gazeEyeDir;
                e.rotation = Quaternion.FromToRotation(e.rotation * gazeEyeAx[i], dir) * e.rotation;
            }
        }
    }
}
