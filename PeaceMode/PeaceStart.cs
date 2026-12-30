using System;
using Il2CppInterop.Runtime.Attributes;
using UnityEngine;

namespace MiSidePeaceMode
{
    // How a session begins (2026-12): beside the bed, not in the bathroom where the story's own day starts, and her hello
    // once she has turned round to you.
    public partial class PeaceDirector
    {
        float startUntil = -1f;
        Vector3 startAt;
        bool introEnded;

        // the story's opening holds you at the bathroom mirror and puts you back there when it ends: it is stopped (the screen is
        // still black), and you are put by the bed, looking to the door. Watched for a second, in case it pulls you back.
        // Not before the scene has got her going: moved in its first frames, the part that plays her clips never started - she stood in
        // her first idle for good, slid about in it, and no clip of hers ever came in.
        void StartInBedroom()
        {
            if (pm == null || DevOldStart) return;
            fadeVal = fadeTarget = 1f; fadeHoldUntil = Time.time + 6f;
            float t0 = Time.time; int frames = 0;
            void Wait()
            {
                bool on = false;
                try { on = mitaAnim == null || mitaAnim.animOver != null; } catch { }
                if (on) frames++;
                if ((frames < 20 || Time.time - t0 < 0.4f) && Time.time - t0 < 4f) { After(0.001f, Wait); return; }
                GoToBedroom(on, Time.time - t0);
            }
            After(0.001f, Wait);
        }

        void GoToBedroom(bool on, float after)
        {
            try
            {
                ShowRoom("Bedroom");
                var door = Util.FindPath("DoorPhysic Main-Bedroom");
                startAt = BedsidePlayer;
                PutAtStart(door != null ? door.transform.position : startAt + Vector3.forward);
                startUntil = Time.time + 1f;
                // (her own idle and her walk from the start: asked for in Init they went nowhere, and all but Cappie slid along in an
                // empty walk until something changed their idle again, some time after the greeting)
                if (on && !posed && heldClip == null) { SetIdle(skin != null && !skin.OwnAnimator ? skin.IdleClip : null); ReIdle(); }
                Plugin.Log.LogInfo($"[peace] the day starts in the bedroom: {pm.transform.position}, after {after:0.0} s, her clips {(on ? "on" : "NOT on")}");
            }
            catch (Exception e) { Plugin.Log.LogWarning("[peace] bedroom start: " + e.Message); }
            fadeHoldUntil = Time.time + 0.5f; fadeTarget = 0f;
        }

        void PutAtStart(Vector3 look)
        {
            var intro = Util.FindDeepAll("AnimationPlayer Start");
            var anim = intro != null ? intro.GetComponent<ObjectAnimationPlayer>() : null;
            if (anim != null)
            {
                try { anim.AnimationStop(); } catch { }
                if (!introEnded)
                {
                    introEnded = true;
                    if (DevRunner.Active) try { Plugin.Log.LogInfo("[peace] the opening's end: " + SceneDumper.EventString(anim.eventFinish)); } catch { }
                    try { anim.eventFinish?.Invoke(); } catch (Exception e) { Plugin.Log.LogWarning("[peace] opening's end: " + e.Message); }
                }
            }
            var d = look - startAt; d.y = 0;
            float yaw = Quaternion.LookRotation(d.sqrMagnitude > 0.01f ? d : Vector3.forward).eulerAngles.y;
            // (pm.fixHead stays: it is the point in your head the camera sits on whenever you are in a clip. Cleared here in v1.1.7,
            // meals, cards, cooking and bed left the camera hanging in the room and PlayerMove failing on every frame.)
            if (DevRunner.Active) Plugin.Log.LogInfo("[peace] start: fixHead " + (pm.fixHead != null ? Util.PathOf(pm.fixHead) : "-"));
            if (DevHeadNull) pm.fixHead = null;
            pm.positionPlayerSave = startAt; pm.rotationPlayerSave = Quaternion.Euler(0f, yaw, 0f);
            try { if (pm.animationRun) pm.AnimationStopFull(); } catch { }
            try { pm.LookStop(); } catch { }
            pm.dontMove = false; pm.stopMouseMove = false;
            pm.TeleportPlayer(startAt, yaw);
        }

        void TickStart()
        {
            if (startUntil < 0f) return;
            if (Time.time > startUntil) { startUntil = -1f; return; }
            var off = pm.transform.position - startAt; off.y = 0;
            if (off.magnitude < 1.5f && !pm.animationRun) return;
            var door = Util.FindPath("DoorPhysic Main-Bedroom");
            Plugin.Log.LogInfo($"[peace] pulled back to {pm.transform.position}: to the bedroom again");
            PutAtStart(door != null ? door.transform.position : startAt + Vector3.forward);
        }

        // As you come into the kitchen the story has her up from leaning on the stove ("Mita Stop Something"). She stands there in
        // her idle here: she was in that clip from one frame to the next, bent over, with her hello laid on top. Its event
        // switches her look on: so the call stays, with her idle for the clip, and the event now.
        public bool StoveClip(Animator_FunctionsOverride who, string clip)
        {
            if (DevOldStove || freeMode || who != mitaAnim || clip != "Mita Stop Something") return false;
            var idle = (skin != null && !skin.OwnAnimator ? skin.IdleClip : null) ?? Clip("Mita Idle") ?? originalIdle;
            if (idle == null) return false;
            try
            {
                if (DevRunner.Active && who.eventAnimation != null && who.eventAnimation.Count > 1) Plugin.Log.LogInfo("[peace] the stove clip's event: " + SceneDumper.EventString(who.eventAnimation[1]));
                who.AnimationClipSimpleNext(idle);
                who.EventKey(1);
                Plugin.Log.LogInfo("[peace] at the stove: her idle for " + clip);
            }
            catch (Exception e) { Plugin.Log.LogWarning("[peace] stove clip: " + e.Message); }
            return true;
        }

        // One of our motions on a line of hers: not with her back to you. She waved at the stove while she was still turning round.
        [HideFromIl2Cpp] void PlayMotionFacing(string name, bool faces)
        {
            if (posed || holdCam != null || FacesYou(22f)) { PlayMotion(name, faces); return; }
            int token = ++gestureToken;
            GameObject line = null;   // (hers is up from the next frame on)
            float until = Time.time + 2.2f;
            void Tick()
            {
                if (line == null) line = current;
                if (token != gestureToken || motion != null || current == null || current != line) return;
                if (!FacesYou(15f) && Time.time < until) { After(0.001f, Tick); return; }
                if (FacesYou(80f)) PlayMotion(name, faces);
            }
            After(0.001f, Tick);
        }

        bool FacesYou(float angle)
        {
            if (mitaBody == null || pm == null) return true;
            var to = pm.transform.position - mitaBody.position; to.y = 0;
            var f = BodyFront; f.y = 0;
            return to.sqrMagnitude < 0.01f || f.sqrMagnitude < 0.01f || Vector3.Angle(f, to) < angle;
        }
    }
}
