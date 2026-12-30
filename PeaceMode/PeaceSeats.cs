using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace MiSidePeaceMode
{
    // Sitting down (2026-12): the kitchen chairs pulled out for a meal and pushed back in after it, her straight into her sitting
    // clip (she stood through her chair for four seconds), and her legs on a sofa: over its front edge, not down through it.
    public partial class PeaceDirector
    {
        Transform mealChairYou, mealChairHer;
        Vector3 mealChairYouAt, mealChairHerAt;
        float mealSatAt = -1f;
        const float HerPlateGap = 0.41f;      // her hips from the middle of her plate

        // where she sits: on her chair, pulled out as far as her plate needs
        Vector3 PullOutHerChair(Vector3 tucked)
        {
            RestoreMealChairs();
            var c = Util.FindPath("Kitchen Chair 2");
            var mp = mealSet != null ? Util.FindDeep(mealSet.transform, "Plate Mita") : null;
            if (c == null || mp == null || mealPlayerPlate == Vector3.zero) return tucked;
            var away = mp.position - mealPlayerPlate; away.y = 0; away.Normalize();
            float gap = Vector3.Dot(tucked - mp.position, away);
            var seat = tucked + away * Mathf.Clamp(HerPlateGap - gap, 0f, 0.35f);
            mealChairHer = c.transform; mealChairHerAt = mealChairHer.position;
            mealChairHer.position = new Vector3(seat.x, mealChairHerAt.y, seat.z);
            var y = Util.FindPath("Kitchen Chair 4");
            if (y != null) { mealChairYou = y.transform; mealChairYouAt = mealChairYou.position; mealSatAt = Time.time; }
            Plugin.Log.LogInfo($"[meal] her chair out {(seat - tucked).magnitude:0.00} m, to {seat}");
            return seat;
        }

        // your chair goes with your hand (the story's sit-down: the hand on its back from about 1 s, on it at 3.4 s)
        void TickMealChairs()
        {
            if (mealSatAt < 0f || mealChairYou == null) return;
            float t = Time.time - mealSatAt;
            float d = t < 1.8f ? 0.42f * Mathf.SmoothStep(0f, 1f, (t - 1.1f) / 0.7f) : Mathf.Lerp(0.42f, 0.2f, Mathf.SmoothStep(0f, 1f, (t - 3.3f) / 0.5f));
            var away = mealPlayerPlate - (mealChairHer != null ? mealChairHerAt : mealMitaSpot); away.y = 0;
            mealChairYou.position = mealChairYouAt + away.normalized * d;
        }

        void RestoreMealChairs()
        {
            if (mealChairYou != null) mealChairYou.position = mealChairYouAt;
            if (mealChairHer != null) mealChairHer.position = mealChairHerAt;
            mealChairYou = mealChairHer = null; mealSatAt = -1f;
        }

        // straight into a held clip (the screen is black): asked for as the game does, then run on past its blend
        // (played in her idle state it did not come: she stood in her idle for a second and a half until the hold noticed)
        void CutToHeld(int tries = 0)
        {
            var clip = heldClip;
            if (clip == null || mitaAnim == null) return;
            try { mitaAnim.ResetOrder(); mitaAnim.AnimationClipSimpleNext(clip); } catch (Exception e) { Plugin.Log.LogWarning("[anim] cut: " + e.Message); }
            After(0.05f, () =>
            {
                if (heldClip != clip || mitaBody == null) return;
                try
                {
                    var an = mitaBody.GetComponent<Animator>();
                    bool root = an.applyRootMotion; an.applyRootMotion = false;
                    int n = 0;
                    while (n < 15 && (n < 3 || an.IsInTransition(0) || !Playing(an, clip.name))) { an.Update(0.1f); n++; }
                    an.applyRootMotion = root;
                    KeepPose();
                    bool on = Playing(an, clip.name);
                    Plugin.Log.LogInfo($"[anim] cut to {clip.name} in {n} steps: {(on ? "on" : "NOT on")}");
                    // (asked for in the middle of another blend it is dropped: again, the screen kept black meanwhile)
                    if (!on && tries < 5) { if (fadeTarget <= 0f) fadeHoldUntil = Mathf.Max(fadeHoldUntil, Time.time + 0.4f); After(0.1f, () => { if (heldClip == clip) CutToHeld(tries + 1); }); }
                }
                catch (Exception e) { Plugin.Log.LogWarning("[anim] cut: " + e.Message); }
            });
        }

        // her legs on the sofa: her thighs along the seat, her shins down in front of it (the story's clips were made for other
        // seats: they hung straight down, through the cushion and the floor)
        bool sofaLegs;
        void KeepSofaLegs()
        {
            if (!sofaLegs || seatHips == Vector3.zero || poseHips == null) return;
            var front = ToTv; var her = Vector3.Cross(Vector3.up, front);   // (her right)
            LevelPelvis(front, her);
            SofaLeg(MotionBone, "Right", front, her);
            SofaLeg(MotionBone, "Left", front, -her);
            // (still short of the cushion's edge: all of her a little forward)
            if (sofaEdge == 0f)
            {
                var r = sofaT.GetComponentInChildren<MeshRenderer>();
                sofaEdge = r != null ? Vector3.Dot(r.bounds.center, front) + Vector3.Dot(r.bounds.extents, new Vector3(Mathf.Abs(front.x), 0f, Mathf.Abs(front.z))) : -999f;
            }
            var rk = MotionBone("Right knee"); var lk = MotionBone("Left knee");
            if (rk == null || lk == null) return;
            float kneeR = Vector3.Dot(rk.position, front), kneeL = Vector3.Dot(lk.position, front);
            float lack = Mathf.Clamp(sofaEdge + SofaKneeOut - Mathf.Min(kneeR, kneeL), 0f, 0.2f);
            if (sofaEdge > -900f && lack > 0f) mitaBody.position += front * lack;
            if (sofaLegsLog != heldClip) { sofaLegsLog = heldClip; Plugin.Log.LogInfo($"[lounge] knees {kneeR - sofaEdge:0.00} / {kneeL - sofaEdge:0.00} m past the sofa's edge, moved {lack:0.00} m, pelvis turned {pelvisTurn:0}"); }
        }

        // yours too, once you have sat down (the story's chair clip folds them back under you)
        readonly Dictionary<string, Transform> yourBones = new Dictionary<string, Transform>();
        Transform YourBone(string n)
        {
            if (!yourBones.TryGetValue(n, out var t) || t == null) yourBones[n] = t = Util.FindDeep(pm.transform, n);
            return t;
        }
        void KeepYourSofaLegs()
        {
            if (!lounging || pm == null || loungeSit == null || !pm.animationRun) return;
            var hips = YourBone("Hips");
            if (hips == null || hips.position.y > 0.75f) return;
            var front = ToTv; var right = Vector3.Cross(Vector3.up, front);
            SofaLeg(YourBone, "Right", front, right * 2f);
            SofaLeg(YourBone, "Left", front, -right * 2f);
        }

        public static float SofaKneeOut = 0.02f;
        float sofaEdge, pelvisTurn;
        AnimationClip sofaLegsLog;
        // her face is turned to the TV by turning all of her, and the clip's pelvis is turned against it: one hip was further back, and
        // that knee was inside the cushion. The pelvis square to the seat, her back and head as they were.
        void LevelPelvis(Vector3 front, Vector3 her)
        {
            var hips = poseHips; var l = MotionBone("Left leg"); var r = MotionBone("Right leg"); var spine = MotionBone("Spine");
            if (hips == null || l == null || r == null || spine == null) return;
            var across = r.position - l.position; across.y = 0;
            pelvisTurn = Mathf.Clamp(Vector3.SignedAngle(across, her, Vector3.up), -50f, 50f);
            var keep = spine.rotation; var at = hips.position;
            hips.rotation = Quaternion.AngleAxis(pelvisTurn, Vector3.up) * hips.rotation;
            hips.position = at;
            spine.rotation = keep;
        }

        void SofaLeg(Func<string, Transform> bone, string side, Vector3 front, Vector3 outward)
        {
            var leg = bone(side + " leg"); var knee = bone(side + " knee"); var ankle = bone(side + " ankle"); var toe = bone(side + " toe");
            if (leg == null || knee == null || ankle == null) return;
            AimBone(leg, knee, front + Vector3.down * 0.07f + outward * 0.05f);
            AimBone(knee, ankle, Vector3.down + front * 0.16f - outward * 0.03f);
            if (toe != null) AimBone(ankle, toe, front + Vector3.down * 0.55f + outward * 0.08f);
        }

        static void AimBone(Transform t, Transform to, Vector3 dir) => t.rotation = Quaternion.FromToRotation(to.position - t.position, dir) * t.rotation;

        // up from the TV game: the story left her a hand's breadth from you, and your eyes on the table
        float apartUntil;
        void StepApartAfterTv()
        {
            if (Time.time > apartUntil) return;
            if (pm == null || mitaBody == null) return;
            // (she may still be saying the game's last line)
            if (busy || fadeTarget > 0f || pm.animationRun) { After(0.5f, StepApartAfterTv); return; }
            var you = pm.transform.position;
            var d = mitaBody.position - you; d.y = 0;
            Plugin.Log.LogInfo($"[peace] TV game: she is {d.magnitude:0.00} m from you");
            if (d.magnitude > 0.9f) return;
            fadeTarget = 1f;
            afterFade = () =>
            {
                ClearLeftoverText();
                var dir = d.sqrMagnitude > 0.0004f ? d.normalized : ToTv;
                var spot = ClearSpot(you + dir * 1.15f);
                if ((spot - you).magnitude < 0.8f) spot = ClearSpot(you - dir * 1.15f);
                ReleasePose(spot, you);
                SetIdle(skin != null && !skin.OwnAnimator ? skin.IdleClip : null);
                try { mitaAnim.ResetOrder(); } catch { }
                ReIdle();
                MovePlayer(you, spot + Vector3.up * 1.4f);
                try { mitaLook?.Activation(true); mitaLook?.LookOnPlayer(); } catch { }
                After(0.15f, AimAtMita);
                fadeHoldUntil = Time.time + 0.5f;
                fadeTarget = 0f;
                Plugin.Log.LogInfo($"[peace] TV game: she steps back to {spot}");
            };
        }

        // The game's own stop ends your seated animation but leaves your body in it: up from the sofa you stood there with your
        // body still sitting in the air, until something else moved it. Its animator starts afresh (standing).
        internal static bool DevStillBody;
        void StandYourBody()
        {
            After(0.05f, () =>
            {
                var an = pm != null ? pm.animPerson : null;
                if (an == null || pm.animationRun) return;
                try
                {
                    string Now() => string.Join("+", an.GetCurrentAnimatorClipInfo(0).Where(c => c.clip != null).Select(c => c.clip.name));
                    var was = Now(); float speed = an.speed;
                    // (cutting the carrot holds your body's clips still between the strokes: ended in the middle, they stayed
                    // still - you bent over the board without a head, and stood through the next sofa or meal)
                    if (!DevStillBody) an.speed = 1f;
                    an.Rebind(); an.Update(0f);
                    Plugin.Log.LogInfo($"[peace] your body: {was} -> {Now()} (speed {speed:0.##})");
                }
                catch (Exception e) { Plugin.Log.LogWarning("[peace] your body: " + e.Message); }
            });
        }

        // the plate the story's stand-up hands you came along from the sofa too (you walked about with it)
        Transform handFix;
        void DropPlate()
        {
            if (pm == null) return;
            if (handFix == null) handFix = Util.FindDeep(pm.transform, "RightItem FixPosition");
            if (handFix == null) return;
            for (int i = handFix.childCount - 1; i >= 0; i--)
            {
                var c = handFix.GetChild(i);
                if (c.name != "Plate Player" && c.name != "Fork Player") continue;
                c.gameObject.SetActive(false); Destroy(c.gameObject);
            }
        }

        // a clip of the two of you left in the slot her walk ends in: she stopped with her arms still round you, for seconds
        float nextStuckCheck; int stuckSeen;
        // Her animator plays one-off clips from two slots in turn, and a slot keeps its clip until the next one is put in it:
        // whenever it went to the slot with the old one, she sat down for the TV game again (while you talked, cooked,
        // walked), or stood with the end of a hug in her arms. Clips that are over are taken out of their slots.
        void ClearOldSlots(params string[] over)
        {
            if (mitaAnim == null || mitaAnim.animOver == null) return;
            try
            {
                var idle = (skin != null && !skin.OwnAnimator ? skin.IdleClip : null) ?? Clip("Mita Idle") ?? originalIdle;
                var ctrl = mitaAnim.animOver.runtimeAnimatorController;
                if (idle == null || ctrl == null) return;
                foreach (var c in ctrl.animationClips)
                {
                    if (c == null || !c.name.StartsWith("Simple")) continue;
                    var now = mitaAnim.animOver[c];
                    if (now == null || Array.IndexOf(over, now.name) < 0) continue;
                    mitaAnim.ReAnimationClip(c.name, idle);
                    Plugin.Log.LogInfo($"[anim] slot {c.name}: {now.name} is over, taken out");
                }
            }
            catch (Exception e) { Plugin.Log.LogWarning("[anim] slots: " + e.Message); }
        }

        // the sitting clip is one still pose: with her eyes shut or on the TV she sat there like a doll
        int breathFrame;
        void KeepBreathing()
        {
            if (seatHips == Vector3.zero || heldClip == null || heldClip.name != "Mita Sit Idle" || breathFrame == Time.frameCount) return;
            breathFrame = Time.frameCount;
            float b = Mathf.Sin(Time.time * 1.6f);
            var right = mitaBody.right;
            MotionBone("Chest")?.Rotate(right, 1.3f * b, Space.World);
            MotionBone("Head")?.Rotate(right, -0.9f * b, Space.World);
        }

        // Unity decides whether a mesh is on screen from where the animator put her bones, before our gestures move them: with you close
        // to her and her hips below the picture, her raised hands were "still down there" and not drawn (empty sleeves). Every
        // mesh of hers counts as big as she can reach.
        float nextWide;
        void TickWideBounds()
        {
            if (mitaBody == null || Time.time < nextWide) return;
            nextWide = Time.time + 1f;
            int n = 0;
            foreach (var r in mitaBody.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (r == null) continue;
                var t = r.rootBone != null ? r.rootBone : r.transform;
                var ls = t.lossyScale;
                float scale = Mathf.Max(0.0001f, Mathf.Min(Mathf.Abs(ls.x), Mathf.Min(Mathf.Abs(ls.y), Mathf.Abs(ls.z))));
                if (!r.updateWhenOffscreen && r.localBounds.extents.x * scale > 1.9f) continue;
                r.updateWhenOffscreen = false;
                r.localBounds = new Bounds(Vector3.zero, Vector3.one * (4f / scale));
                n++;
            }
            if (n > 0) Plugin.Log.LogInfo($"[skin] {n} of her meshes are drawn whenever she is near the picture");
        }

        void TickStuckClip()
        {
            if (Time.time < nextStuckCheck) return;
            nextStuckCheck = Time.time + 0.1f;
            if (hugging || heldClip != null || posed || (!ClipOn("Mita StopHug") && !ClipOn("Mita HugIdle") && !ClipOn("Mita StartHug"))) { stuckSeen = 0; return; }
            if (++stuckSeen < 2) return;
            stuckSeen = 0;
            try
            {
                var an = mitaBody.GetComponent<Animator>();
                SetIdle(skin != null && !skin.OwnAnimator ? skin.IdleClip : null);
                ClearOldSlots("Mita StopHug", "Mita HugIdle", "Mita StartHug");
                an.CrossFadeInFixedTime(IdleState, 0.2f, 0, 0f);
                nextStuckCheck = Time.time + 0.5f;
                Plugin.Log.LogInfo("[anim] a leftover hug clip: back to her idle");
            }
            catch (Exception e) { Plugin.Log.LogWarning("[anim] leftover: " + e.Message); }
        }
    }
}
