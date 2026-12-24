#if DEVTOOLS
using System;
using System.Text;
using UnityEngine;

namespace MiSidePeaceMode
{
    // dev: `probe <what>` - measurements for the reported bugs (table clicks, props left in her hand, glasses, the hammer chair)
    public partial class PeaceDirector
    {
        bool probeGlass, probeSeat;
        float probeGlassMin, probeGlassMax, probeNext;
        Vector3 probeGlassLocal; bool probeGlassFirst;
        float probeSeatMax; int probeSeatN;

        Transform ShownHead => skin != null && skin.Root != null ? Util.FindDeep(skin.Root.transform, "Head") : mitaBody != null ? Util.FindDeep(mitaBody, "Head") : null;

        static ObjectInteractive LiveInteractive(string name)
        {
            ObjectInteractive best = null;
            foreach (var o in Resources.FindObjectsOfTypeAll(Il2CppInterop.Runtime.Il2CppType.Of<ObjectInteractive>()))
            {
                var c = o.Cast<ObjectInteractive>();
                if (c == null || c.gameObject.name != name || !c.gameObject.scene.IsValid()) continue;
                if (best == null || c.gameObject.activeInHierarchy) best = c;
            }
            return best;
        }

        public static float DevFreeze = -1f;   // a motion held at this time of it
        static float Num(string s) => float.Parse(s, System.Globalization.CultureInfo.InvariantCulture);

        // hand @pout 0 at|fingers|palm x y z | hand @pout aim "Right arm" x y z (every key after the first): tried while the game runs
        public void DevHand(string arg)
        {
            var q = arg.Split('"');
            var a = q[0].Trim().Split(' ');
            if (!Motions.All.TryGetValue(a[0], out var m)) return;
            if (a[1] == "aim")
            {
                var v = q[2].Trim().Split(' '); var d = new Vector3(Num(v[0]), Num(v[1]), Num(v[2])).normalized;
                foreach (var tr in m.Tracks) if (tr.Aim && tr.Bone == q[1]) for (int i = 1; i < tr.Dirs.Count; i++) tr.Dirs[i] = (tr.Dirs[i].t, d);
                return;
            }
            var h = m.Hands[int.Parse(a[1])]; var x = new Vector3(Num(a[3]), Num(a[4]), Num(a[5]));
            if (a[2] == "at") h.At = x; else if (a[2] == "fingers") h.Fingers = x; else h.Palm = x;
        }

        public void DevProbe(string arg)
        {
            var sp = arg.Split(' ', 2);
            string rest = sp.Length > 1 ? sp[1] : "";
            switch (sp[0])
            {
                case "table":
                {
                    var sb = new StringBuilder($"[probe] table: held {addonHeld} play {addon?.play} interactiveNow {addon?.interactiveNow} activity {activity} follow {following}");
                    foreach (var n in new[] { "Interactive Cards >>", "Interactive Aihastion", "Interactive WallClock" })
                    {
                        var oi = LiveInteractive(n);
                        if (oi == null) { sb.Append($"\n   {n}: none"); continue; }
                        var box = oi.GetComponent<BoxCollider>();
                        sb.Append($"\n   {n}: shown {oi.gameObject.activeInHierarchy} enabled {oi.enabled} active {oi.active} cast {oi.castNow} box {(box != null ? box.enabled.ToString() : "-")} layer {oi.gameObject.layer}");
                    }
                    if (addon != null)
                    {
                        if (addon.otherInteractive != null) { sb.Append("\n   otherInteractive:"); foreach (var o in addon.otherInteractive) sb.Append(" " + (o != null ? o.name : "null")); }
                        if (addon.addonInteractive != null) { sb.Append("\n   addonInteractive:"); foreach (var o in addon.addonInteractive) sb.Append(" " + (o != null ? $"{o.name}({o.activeSelf})" : "null")); }
                        if (addon.addonOnStartActive != null) { sb.Append("\n   addonOnStartActive:"); foreach (var o in addon.addonOnStartActive) sb.Append(" " + (o != null ? $"{o.name}({o.activeSelf})" : "null")); }
                        if (addon.objectInHandsMita != null) { sb.Append("\n   inHands:"); foreach (var o in addon.objectInHandsMita) sb.Append(" " + (o != null ? $"{o.name}({o.activeSelf})" : "null")); }
                    }
                    Plugin.Log.LogInfo(sb.ToString());
                    break;
                }
                case "game":
                {
                    var g = UnityEngine.Object.FindObjectOfType<Location4TableCardGame>();
                    var tv = UnityEngine.Object.FindObjectOfType<MinigamesTelevisionController>();
                    Plugin.Log.LogInfo($"[probe] game: cards {cardGame} (at the table {(pm != null && pm.animationRun)}, her there {TableMitaUp}, play {g?.play}) | tv {tvGame} (activation {tv?.activation} menu {tv?.menuActive} player waits {tv?.playerWait}) her {mitaBody?.position} spot {Util.FindDeepAll("Position Animation For Mita")?.position} you {pm?.transform.position} agent {mita?.nma?.enabled} clip {ProbeClip()} addon other {addon?.playTypeOhterAnimation}/{addon?.indexSwitchAnimation} now {addon?.interactiveNow} needPoint {addon?.mitaNeedToPoint} canWalk {addon?.mitaCanWalk}");
                    break;
                }
                case "endcards": try { UnityEngine.Object.FindObjectOfType<Location4TableCardGame>()?.StopGame(); } catch (Exception e) { Plugin.Log.LogWarning("[probe] " + e.Message); } break;
                case "endtv":   // the TV menu's own "stop" key
                {
                    var tv = UnityEngine.Object.FindObjectOfType<MinigamesTelevisionController>();
                    if (tv == null) { Plugin.Log.LogInfo($"[probe] endtv: no TV (console kept {(console != null)})"); break; }
                    foreach (var k in tv.transform.parent.GetComponentsInChildren<Interface_KeyHint_Key>(true))
                        if (SceneDumper.EventString(k.eventKeyDown).Contains("MitaStop")) { k.eventKeyDown.Invoke(); Plugin.Log.LogInfo("[probe] endtv: stop key"); break; }
                    break;
                }
                case "hold": HoldAddon(rest != "off"); break;
                case "click":   // what a player's click can do: nothing while the interactive is off
                {
                    var oi = LiveInteractive(rest);
                    bool can = oi != null && oi.gameObject.activeInHierarchy && oi.enabled && oi.active;
                    Plugin.Log.LogInfo($"[probe] click {rest}: {(can ? "OK" : "BLOCKED")}");
                    if (can) oi.Click();
                    break;
                }
                case "cookie":
                {
                    var t = mitaBody != null ? Util.FindDeep(mitaBody, "Cookie") : null;
                    if (t != null) t.gameObject.SetActive(true);
                    Plugin.Log.LogInfo($"[probe] cookie {(t != null ? "in her hand" : "none")}");
                    break;
                }
                case "hands":
                {
                    var sb = new StringBuilder("[probe] hands:");
                    foreach (var n in new[] { "Cookie", "Juice", "Lolipop" }) { var t = mitaBody != null ? Util.FindDeep(mitaBody, n) : null; sb.Append($" {n} {(t == null ? "-" : t.gameObject.activeInHierarchy ? "SHOWN" : "off")}"); }
                    Plugin.Log.LogInfo(sb.Append($" (posed {posed} activity {activity})").ToString());
                    break;
                }
                case "glass": probeGlass = rest != "off"; probeGlassFirst = true; if (rest == "off") Plugin.Log.LogInfo("[probe] glasses watch off"); break;
                case "feet":   // feet <name> <s>: where her shown toes and ankles are, every frame, into dev_output (see tools: slide = cm along the floor)
                {
                    if (rest == "off") { probeFeet = null; break; }
                    var fp = rest.Split(' ');
                    probeFeet = new StringBuilder("t,dt,playing,bx,bz,yaw,rtx,rty,rtz,rax,ray,raz,ltx,lty,ltz,lax,lay,laz,srx,sry,srz,slx,sly,slz,irx,iry,irz,ilx,ily,ilz,hx,hy,hz,cx,cy,cz\n");
                    probeFeetName = fp[0]; probeFeetEnd = Time.time + (fp.Length > 1 ? float.Parse(fp[1], System.Globalization.CultureInfo.InvariantCulture) : 4f);
                    break;
                }
                case "gaze":   // gaze off|on | gaze <name> <s>: how far her face and eyes are off you, hers and the shown ones, every frame
                {
                    if (rest == "off" || rest == "on") { GazeOff = rest == "off"; break; }
                    if (rest.StartsWith("lift ")) { GazeLift = float.Parse(rest.Substring(5), System.Globalization.CultureInfo.InvariantCulture); break; }
                    var gp = rest.Split(' ');
                    try { Plugin.Log.LogInfo($"[probe] look {DevLookDump()} random {mitaLook.randomLook} head ik {mitaLook.head?.enabled} w {mitaLook.head?.solver?.IKPositionWeight} eyes w {mitaLook.eyes?.solver?.IKPositionWeight}"); } catch (Exception e) { Plugin.Log.LogWarning("[probe] " + e.Message); }
                    probeGaze = new StringBuilder("t,runs,play,active,at,body,face,facex,shown,shownx,eye,eyex,shake,hx,hy,hz\n");
                    probeGazeName = gp[0]; probeGazeEnd = Time.time + float.Parse(gp[1], System.Globalization.CultureInfo.InvariantCulture);
                    break;
                }
                case "seat": probeSeat = rest != "off"; probeSeatMax = 0f; probeSeatN = 0; break;
            }
        }

        // an open piece of floor for a full-length picture: her here, nothing between her and a camera that far away
        public bool DevStage(float dist, Vector3 lo, Vector3 hi, out Vector3 her, out Vector3 dir)
        {
            her = dir = Vector3.zero;
            float best = -1f;
            for (float x = lo.x; x <= hi.x; x += 0.4f)
                for (float z = lo.z; z <= hi.z; z += 0.4f)
                {
                    if (!UnityEngine.AI.NavMesh.SamplePosition(new Vector3(x, 0f, z), out var h, 0.15f, -1)) continue;
                    for (int a = 0; a < 360; a += 30)
                    {
                        var d = Quaternion.Euler(0, a, 0) * Vector3.forward;
                        if (UnityEngine.AI.NavMesh.Raycast(h.position, h.position + d * dist, out _, -1)) continue;
                        // room at her sides and behind too
                        float room = UnityEngine.AI.NavMesh.FindClosestEdge(h.position, out var e, -1) ? e.distance : 0f;
                        if (room > best) { best = room; her = h.position; dir = d; }
                    }
                }
            Plugin.Log.LogInfo($"[probe] stage: her {her} camera towards {dir}, room {best:0.00}");
            return best > 0f;
        }

        string devShape; float devShapeW;
        public void DevShape(string n, float w) { devShape = n; devShapeW = w; }
        void ApplyDevShape()
        {
            if (devShape == null || faceSmr == null) return;
            int k = faceSmr.sharedMesh.GetBlendShapeIndex(devShape);
            if (k >= 0) faceSmr.SetBlendShapeWeight(k, devShapeW);
        }

        string ProbeClip()
        {
            try { var ci = mitaBody.GetComponent<Animator>().GetCurrentAnimatorClipInfo(0); return ci.Length > 0 ? ci[0].clip.name : "-"; } catch { return "?"; }
        }

        static StringBuilder probeFeet; string probeFeetName; float probeFeetEnd;
        void ProbeFeet()
        {
            if (probeFeet == null || mitaBody == null) return;
            var ci = System.Globalization.CultureInfo.InvariantCulture;
            var shown = skin != null && skin.Root != null ? skin.Root.transform : mitaBody;
            void P(Transform t) { var v = t != null ? t.position * 100f : Vector3.zero; probeFeet.Append(string.Format(ci, ",{0:0.000},{1:0.000},{2:0.000}", v.x, v.y, v.z)); }
            void V(Vector3 v) { v *= 100f; probeFeet.Append(string.Format(ci, ",{0:0.000},{1:0.000},{2:0.000}", v.x, v.y, v.z)); }
            var bp = mitaBody.position * 100f;
            probeFeet.Append(string.Format(ci, "{0:0.0000},{1:0.0000},{2},{3:0.000},{4:0.000},{5:0.000}", Time.time, Time.deltaTime, motionPlay != null ? motionPlay.M.Name : (motionFading.Count > 0 ? "fade" : "-") + (feetOn ? " held " : " free ") + feetW.ToString("0.0", ci), bp.x, bp.z, mitaBody.eulerAngles.y));
            P(Util.FindDeep(shown, "Right toe")); P(Util.FindDeep(shown, "Right ankle")); P(Util.FindDeep(shown, "Left toe")); P(Util.FindDeep(shown, "Left ankle"));
            P(MotionBone("Right toe")); P(MotionBone("Left toe"));
            V(footAt[0] + toeVec[0]); V(footAt[1] + toeVec[1]); P(Util.FindDeep(shown, "Hips")); P(Util.FindDeep(shown, "Head"));   // (her own pose's, before the motion)
            probeFeet.Append('\n');
            if (Time.time < probeFeetEnd) return;
            var dir = System.IO.Path.Combine(BepInEx.Paths.GameRootPath, "MiSide-KR-PeaceMode", "dev_output", "_claude_build", "feet");
            System.IO.Directory.CreateDirectory(dir);
            System.IO.File.WriteAllText(System.IO.Path.Combine(dir, probeFeetName + ".csv"), probeFeet.ToString());
            Plugin.Log.LogInfo("[probe] feet written: " + probeFeetName);
            probeFeet = null;
        }

        void GazeStage(string at)
        {
            if (probeGaze == null || Time.frameCount % 60 != 0) return;
            FrontOf(mitaBody, out var a, out var f); FrontOf(skin.Root.transform, out var b, out var g);
            var c = pm.mainCamera.position;
            Plugin.Log.LogInfo($"[stage] {at}: own {Yaw(f, c - a):0.0} shown {Yaw(g, c - b):0.0} turn {gazeYaw.X:0.0} roots {mitaBody.eulerAngles.y:0.0} {skin.Root.transform.eulerAngles.y:0.0} head {Util.PathOf(MotionBone("Head"))} shown {Util.PathOf(Util.FindDeep(skin.Root.transform, "Head"))}");
        }
        static StringBuilder probeGaze; string probeGazeName; float probeGazeEnd;
        // (a face's front from its own bones, like FaceFrame, for the model that is drawn)
        static bool FrontOf(Transform root, out Vector3 eyes, out Vector3 fwd)
        {
            eyes = fwd = Vector3.zero;
            var h = Util.FindDeep(root, "Head"); if (h == null) return false;
            var l = Util.FindDeep(h, "Left Eye"); var r = Util.FindDeep(h, "Right Eye"); if (l == null || r == null) return false;
            var right = (r.position - l.position).normalized;
            eyes = (l.position + r.position) * 0.5f;
            fwd = Vector3.Cross(right, Vector3.ProjectOnPlane(h.position - h.parent.position, right).normalized).normalized;
            return true;
        }
        void ProbeGaze()
        {
            if (probeGaze == null || mitaBody == null) return;
            var ci = System.Globalization.CultureInfo.InvariantCulture;
            var cam = pm.mainCamera.position;
            if (!FaceFrame(out var eyes, out var fwd, out _)) return;
            FrontOf(skin != null && skin.Root != null ? skin.Root.transform : mitaBody, out var sEyes, out var sFwd);
            var to = cam - eyes; var sTo = cam - sEyes; var eTo = gazeEye[0] != null ? cam - gazeEye[0].position : to;
            var ed = fwd;
            if (gazeEye[0] != null) ed = gazeEye[0].rotation * gazeEyeAx[0];
            string at = "-"; bool act = false; try { act = mitaLook.active; at = mitaLook.lookObject != null ? mitaLook.lookObject.name : "-"; } catch { }
            probeGaze.Append(string.Format(ci, "{0:0.000},{1},{2},{3},{4},{5:0.0},{6:0.0},{7:0.0},{8:0.0},{9:0.0},{10:0.0},{11:0.0},{12:0.00},{13:0.00},{14:0.00},{15:0.00}\n", Time.time, gazeRuns, motionPlay != null ? motionPlay.M.Name : "-", act, at.Replace(',', ' '),
                Yaw(BodyFront, to), Yaw(fwd, to), Pitch(to) - Pitch(fwd), Yaw(sFwd, sTo), Pitch(sTo) - Pitch(sFwd), Yaw(ed, eTo), Pitch(eTo) - Pitch(ed), gazeW, sEyes.x * 100, sEyes.y * 100, sEyes.z * 100));
            if (Time.time < probeGazeEnd) return;
            var dir = System.IO.Path.Combine(BepInEx.Paths.GameRootPath, "MiSide-KR-PeaceMode", "dev_output", "_claude_build", "gaze");
            System.IO.Directory.CreateDirectory(dir);
            System.IO.File.WriteAllText(System.IO.Path.Combine(dir, probeGazeName + ".csv"), probeGaze.ToString());
            Plugin.Log.LogInfo("[probe] gaze written: " + probeGazeName);
            probeGaze = null;
        }

        // what is drawn: called at the end of the frame, before anything is synced again
        void ProbeFrame()
        {
            ProbeFeet();
            ProbeGaze();
            try { AuditTick(); } catch (Exception e) { if (auditFrame++ % 200 == 0) Plugin.Log.LogError("[audit] " + e); }
            if (probeGlass && glassesOn != null)
            {
                var h = ShownHead;
                if (h != null)
                {
                    var local = Quaternion.Inverse(h.rotation) * (glassesOn.transform.position - h.position);
                    if (probeGlassFirst) { probeGlassFirst = false; probeGlassLocal = local; probeGlassMax = 0f; }
                    probeGlassMax = Mathf.Max(probeGlassMax, (local - probeGlassLocal).magnitude);
                }
            }
            if (probeSeat && hammerStage != 0 && poseHips != null && hammerChairOurs != null)
            {
                var d = hammerChairOurs.position - poseHips.position; d.y = 0;
                probeSeatMax = Mathf.Max(probeSeatMax, d.magnitude); probeSeatN++;
            }
            if (Time.time < probeNext) return;
            probeNext = Time.time + 1f;
            if (probeGlass && glassesOn != null) Plugin.Log.LogInfo($"[probe] glasses moved on her shown head: max {probeGlassMax * 1000f:0.0} mm");
            if (probeSeat && probeSeatN > 0)
            {
                var an = mitaBody.GetComponent<Animator>();
                string clip = "-";
                try { var ci = an.GetCurrentAnimatorClipInfo(0); if (ci.Length > 0) clip = ci[0].clip.name; } catch { }
                var cam = pm != null && pm.mainCamera != null ? pm.mainCamera.position : Vector3.zero;
                float near = 99f; string nearName = "-";
                var kitchen = hammerChairOurs.parent;
                for (int i = 0; i < kitchen.childCount; i++)
                {
                    var c = kitchen.GetChild(i);
                    if (!c.name.StartsWith("Kitchen Chair") || c == hammerChairOurs) continue;
                    var dd = c.position - cam; dd.y = 0;
                    if (dd.magnitude < near) { near = dd.magnitude; nearName = $"{c.name} {c.position}"; }
                }
                Plugin.Log.LogInfo($"[probe] seat: stage {hammerStage} hips off chair {probeSeatMax:0.00} m, hips y {poseHips.position.y:0.00}, clip {clip}; you {cam} hips {(pm != null ? Util.FindDeep(pm.transform, "Hips")?.position.ToString("F2") : "-")} body {pm?.transform.position.ToString("F2")} {near:0.00} m from {nearName}; toy {(hammerToy != null ? hammerToy.position.ToString() : "-")}");
                probeSeatMax = 0f; probeSeatN = 0;
            }
        }
    }
}
#endif
