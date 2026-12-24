#if DEVTOOLS
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

namespace MiSidePeaceMode
{
    // dev: `audit start <session> [nopics]` | `audit <label>` | `audit stop` - every frame where her drawn bones are, what she touches and
    // holds, and 2.5 times a second a picture: her from outside, and what you see. Read by _claude_build/audit.py.
    public partial class PeaceDirector
    {
        static StringBuilder auditCsv; static string auditDir, auditLabel = "-";
        static Camera auditCam; static RenderTexture auditRtA, auditRtB; static Texture2D auditTex, auditFaceTex;
        static float auditNext, auditAz; static int auditN, auditFrame; static string auditTouch = "", auditProps = "";
        static readonly string[] AuditBones = { "Hips", "Chest", "Head", "Right arm", "Left arm", "Right elbow", "Left elbow", "Right wrist", "Left wrist", "MiddleFinger1_R", "MiddleFinger1_L",
                                                "Right leg", "Left leg", "Right knee", "Left knee", "Right ankle", "Left ankle", "Right toe", "Left toe" };
        static readonly Transform[] auditT = new Transform[19];
        static Transform auditRoot; static bool auditPics = true;

        public void DevAudit(string arg)
        {
            var sp = arg.Split(' ', 2);
            if (sp[0] == "start")
            {
                auditPics = !sp[1].EndsWith(" nopics"); if (!auditPics) sp[1] = sp[1].Substring(0, sp[1].Length - 7);
                auditDir = Path.Combine(BepInEx.Paths.GameRootPath, "MiSide-KR-PeaceMode", "dev_output", "_claude_build", "audit", sp[1]);
                Directory.CreateDirectory(auditDir);
                auditCsv = new StringBuilder("n,t,dt,label,clip,motion,act,posed,fade,anim,camx,camy,camz,cfx,cfy,cfz,px,py,pz,phx,phy,phz,fx,fy,fz,diff,touch,props,look,shapes");
                foreach (var b in AuditBones) { var k = b.Replace(" ", ""); auditCsv.Append($",{k}_x,{k}_y,{k}_z"); }
                auditCsv.Append('\n');
                auditN = 0; auditFrame = 0; auditNext = 0f; auditLabel = "start";
                auditRtA = new RenderTexture(384, 384, 24); auditRtB = new RenderTexture(512, 288, 24);
                auditTex = new Texture2D(896, 384, TextureFormat.RGB24, false);
                auditFaceTex = new Texture2D(384, 384, TextureFormat.RGB24, false);
                var go = new GameObject("PeaceAuditCam"); UnityEngine.Object.DontDestroyOnLoad(go);
                auditCam = go.AddComponent<Camera>(); auditCam.enabled = false; auditCam.fieldOfView = 50f; auditCam.nearClipPlane = 0.05f;
                Plugin.Log.LogInfo("[audit] start " + auditDir);
                return;
            }
            if (arg == "stop")
            {
                if (auditCsv == null) return;
                File.WriteAllText(Path.Combine(auditDir, "frames.csv"), auditCsv.ToString());
                Plugin.Log.LogInfo($"[audit] stop: {auditFrame} frames, {auditN} pictures");
                auditCsv = null; if (auditCam != null) UnityEngine.Object.Destroy(auditCam.gameObject);
                return;
            }
            auditLabel = arg.Replace(',', ' ');
            Plugin.Log.LogInfo("[audit] == " + auditLabel);
        }

        bool AuditMine(Transform t) => t == null || t.IsChildOf(mitaBody) || (mita != null && t.IsChildOf(mita.transform)) || (pm != null && t.IsChildOf(pm.transform));

        bool AuditClear(Vector3 from, Vector3 to)
        {
            if (!Physics.Linecast(from, to, out var hit, ~0, QueryTriggerInteraction.Ignore)) return true;
            return AuditMine(hit.transform);
        }

        void AuditTick()
        {
            if (auditCsv == null || mitaBody == null || pm == null || pm.mainCamera == null) return;
            var root = skin != null && skin.Root != null ? skin.Root.transform : mitaBody;
            if (Util.FindDeep(root, "Hips") == null || Util.FindDeep(root, "Head") == null) root = mitaBody;   // (Mini Mita's own bones have other names)
            if (root != auditRoot || auditT[0] == null)
            {
                auditRoot = root;
                for (int i = 0; i < AuditBones.Length; i++) auditT[i] = Util.FindDeep(root, AuditBones[i]);
            }
            if (auditT[0] == null || auditT[2] == null) return;
            var ci = System.Globalization.CultureInfo.InvariantCulture;
            if (auditFrame % 6 == 0) AuditTouch();
            FrontOf(root, out _, out var face);
            float diff = 0f;
            foreach (var n in new[] { "Hips", "Head", "Right wrist", "Left wrist", "Right ankle" })
            {
                var a = MotionBone(n); var b = Util.FindDeep(root, n);
                if (a != null && b != null) diff = Mathf.Max(diff, (a.position - b.position).magnitude * 100f);
            }
            var cam = pm.mainCamera; var ph = Util.FindDeep(pm.transform, "Hips");
            var phv = ph != null ? ph.position : pm.transform.position;
            auditCsv.Append(string.Format(ci, "{0},{1:0.000},{2:0.0000},{3},{4},{5},{6},{7},{8:0.00},{9}", auditFrame, Time.time, Time.deltaTime, auditLabel, ProbeClip().Replace(',', ' '), motionPlay != null ? motionPlay.M.Name : "-", activity, posed ? 1 : 0, fadeVal, pm.animationRun ? 1 : 0));
            AuditV(cam.position); AuditV(cam.forward); AuditV(pm.transform.position); AuditV(phv); AuditV(face);
            auditCsv.Append(string.Format(ci, ",{0:0.0},{1},{2},{3},{4}", diff, auditTouch, auditProps, contempt ? "contempt" : faceLook ?? "-", AuditShapes()));
            foreach (var t in auditT) AuditV(t != null ? t.position : Vector3.zero);
            auditCsv.Append('\n');
            auditFrame++;
            if (auditPics && Time.time >= auditNext && fadeVal < 0.9f) { auditNext = Time.time + 0.4f; AuditPicture(); }
        }

        string devLook;
        public void DevLook(string n) { devLook = n == "auto" ? null : n; if (devLook == null) faceLook = null; }

        // every blend shape of her face that is on: name=weight
        string AuditShapes()
        {
            var hd = faceSmr; if (hd == null) { var h = mitaBody.Find("Head"); hd = h != null ? h.GetComponent<SkinnedMeshRenderer>() : null; }
            if (hd == null || hd.sharedMesh == null) return "";
            var sb = new StringBuilder();
            for (int i = 0; i < hd.sharedMesh.blendShapeCount; i++) { float w = hd.GetBlendShapeWeight(i); if (w > 4f) sb.Append(hd.sharedMesh.GetBlendShapeName(i).Replace(',', ' ')).Append('=').Append((int)w).Append('|'); }
            return sb.ToString();
        }

        [Il2CppInterop.Runtime.Attributes.HideFromIl2Cpp] public static List<string> DevFaceSheet(string session)
        {
            var q = new List<string>();
            foreach (var e in new[] { "smile", "smiletonque", "smileteeth", "smilestrange", "shy", "surprise", "sad", "quest", "emptiness", "discontent", "angry", "sleep", "halfsleep", "fear", "crazy" })
            { q.Add("audit face " + e); q.Add("emotion " + e); q.Add("wait 1.7"); }
            q.Add("emotion smile"); q.Add("wait 0.6");
            foreach (var k in Looks.Keys) { q.Add("audit look " + k); q.Add("facelook " + k); q.Add("wait 1.7"); q.Add("facelook off"); q.Add("wait 0.5"); }
            q.Add("facelook auto"); q.Add("audit look contempt"); q.Add("contempt"); q.Add("wait 1.7"); q.Add("contempt off"); q.Add("emotion smile"); q.Add("wait 0.6");
            return q;
        }

        // the furniture you both sit on: every chair and the table with their boxes, the height of what is under her and you
        // every 5 cm from the hips to the front, and both your legs
        public void DevSeats()
        {
            var ci = System.Globalization.CultureInfo.InvariantCulture;
            string P(Vector3 v) => string.Format(ci, "({0:0.00}, {1:0.00}, {2:0.00})", v.x, v.y, v.z);
            foreach (var r in FindObjectsOfType<MeshRenderer>())
            {
                var n = r.name; if (n.IndexOf("Chair", StringComparison.OrdinalIgnoreCase) < 0 && n.IndexOf("Table", StringComparison.OrdinalIgnoreCase) < 0 && n.IndexOf("Sofa", StringComparison.OrdinalIgnoreCase) < 0 && n.IndexOf("Plate", StringComparison.OrdinalIgnoreCase) < 0 && n.IndexOf("Pillow", StringComparison.OrdinalIgnoreCase) < 0) continue;
                if ((r.bounds.center - auditT[0].position).magnitude > 3f) continue;
                Plugin.Log.LogInfo($"[seats] {Util.PathOf(r.transform)} at {P(r.transform.position)} rot {P(r.transform.eulerAngles)} box {P(r.bounds.min)} - {P(r.bounds.max)}");
            }
            DevSeatLine("her", auditRoot); DevSeatLine("you", pm.transform);
        }

        static string P2(Vector3 v) => v.ToString("F2");
        void DevSeatLine(string who, Transform root)
        {
            var ci = System.Globalization.CultureInfo.InvariantCulture;
            var h = Util.FindDeep(root, "Hips"); var kr = Util.FindDeep(root, "Right knee"); var kl = Util.FindDeep(root, "Left knee"); var ar = Util.FindDeep(root, "Right ankle"); var al = Util.FindDeep(root, "Left ankle"); var hd = Util.FindDeep(root, "Head");
            if (h == null || kr == null || kl == null || ar == null || al == null || hd == null) { Plugin.Log.LogInfo("[seats] " + who + ": no legs"); return; }
            Plugin.Log.LogInfo($"[seats] {who}: hips {P2(h.position)} knees {P2(kr.position)} {P2(kl.position)} ankles {P2(ar.position)} {P2(al.position)} head {P2(hd.position)}");
            var dir = (kr.position + kl.position) * 0.5f - h.position; dir.y = 0; dir.Normalize();
            var sb = new StringBuilder();
            for (int i = -4; i <= 16; i++)
            {
                var from = h.position + dir * (i * 0.05f); from.y = 1.1f; float y = 0f; string on = "-";
                foreach (var hit in Physics.RaycastAll(from, Vector3.down, 1.2f, ~0, QueryTriggerInteraction.Ignore))
                    if (!AuditMine(hit.transform) && hit.point.y > y) { y = hit.point.y; on = hit.transform.name; }
                sb.Append(string.Format(ci, " {0}:{1:0.00}{2}", i * 5, y, i % 4 == 0 ? "(" + on + ")" : ""));
            }
            Plugin.Log.LogInfo($"[seats] {who}: under the line hips-knees{sb}");
        }

        static void AuditV(Vector3 v) => auditCsv.Append(string.Format(System.Globalization.CultureInfo.InvariantCulture, ",{0:0.0000},{1:0.0000},{2:0.0000}", v.x, v.y, v.z));

        void AuditTouch()
        {
            var sb = new StringBuilder();
            foreach (int i in new[] { 0, 1, 2, 5, 6, 7, 8, 13, 14, 15, 16 })
            {
                if (auditT[i] == null) continue;
                foreach (var c in Physics.OverlapSphere(auditT[i].position, 0.03f, ~0, QueryTriggerInteraction.Ignore))
                    if (c != null && !AuditMine(c.transform)) sb.Append(AuditBones[i].Replace(" ", "")).Append(':').Append(c.name.Replace(',', ' ').Replace('|', ' ')).Append('|');
            }
            auditTouch = sb.ToString();
            sb.Clear();
            foreach (var r in mitaBody.GetComponentsInChildren<Renderer>(false))
            {
                if (r == null || !r.enabled || (skin != null && skin.Root != null && r.transform.IsChildOf(skin.Root.transform))) continue;
                if (r.transform.parent == mitaBody) continue;   // (her own body meshes)
                sb.Append(r.name.Replace(',', ' ').Replace('|', ' ')).Append('|');
            }
            auditProps = sb.ToString();
        }

        void AuditPicture()
        {
            var hips = auditT[0].position; var head = auditT[2].position;
            var mid = (hips + head) * 0.5f + Vector3.down * 0.12f;
            var front = BodyFront; front.y = 0; if (front.sqrMagnitude < 0.01f) front = Vector3.forward;
            float baseAz = Quaternion.LookRotation(front.normalized).eulerAngles.y;
            var at = Vector3.zero; bool ok = false;
            foreach (float dist in new[] { 2.5f, 1.8f, 1.3f })
            {
                foreach (float a in new[] { 999f, 40f, -40f, 70f, -70f, 15f, 100f, -100f, 135f, -135f, 180f })
                {
                    float az = a == 999f ? auditAz : baseAz + a;
                    var p = mid + Quaternion.Euler(0f, az, 0f) * Vector3.forward * dist + Vector3.up * 0.45f;
                    if ((seatHips == Vector3.zero && !mitaSeated && !AuditClear(hips + Vector3.up * 0.05f, p)) || !AuditClear(head, p)) continue;   // (sitting: her hips are in the seat's collider)
                    if (a == 999f && Mathf.Abs(Mathf.DeltaAngle(az, baseAz)) > 110f) continue;
                    auditAz = az; at = p; ok = true; break;
                }
                if (ok) break;
            }
            if (!ok) at = mid + Vector3.up * 1.6f + front.normalized * 0.8f;
            var cams = DevRunner.ScreenCameras();
            var main = cams.Count > 0 ? cams[0] : null;
            if (main != null) { auditCam.cullingMask = ~(1 << 5); auditCam.clearFlags = CameraClearFlags.SolidColor; auditCam.backgroundColor = Color.gray; }
            auditCam.transform.position = at; auditCam.transform.LookAt(mid);
            auditCam.targetTexture = auditRtA; auditCam.Render(); auditCam.targetTexture = null;
            var was = RenderTexture.active;
            RenderTexture.active = auditRtB; UnityEngine.GL.Clear(true, true, Color.black);
            foreach (var c in cams) { var prev = c.targetTexture; c.targetTexture = auditRtB; c.Render(); c.targetTexture = prev; }
            RenderTexture.active = auditRtA; auditTex.ReadPixels(new Rect(0, 0, 384, 384), 0, 0);
            RenderTexture.active = auditRtB; auditTex.ReadPixels(new Rect(0, 0, 512, 288), 384, 48);
            auditTex.Apply();
            RenderTexture.active = was;
            File.WriteAllBytes(Path.Combine(auditDir, $"{auditFrame:000000}.jpg"), ImageConversion.EncodeToJPG(auditTex, 82));
            // her face, from the front, whatever way she looks
            if (FaceFrame(out var eyes, out var ff, out var fu))
            {
                auditCam.fieldOfView = 26f; auditCam.nearClipPlane = 0.02f;
                auditCam.transform.position = eyes + ff.normalized * 0.62f - fu.normalized * 0.03f; auditCam.transform.LookAt(eyes - fu.normalized * 0.03f, fu);
                auditCam.targetTexture = auditRtA; auditCam.Render(); auditCam.targetTexture = null;
                auditCam.fieldOfView = 50f; auditCam.nearClipPlane = 0.05f;
                was = RenderTexture.active; RenderTexture.active = auditRtA;
                auditFaceTex.ReadPixels(new Rect(0, 0, 384, 384), 0, 0); auditFaceTex.Apply(); RenderTexture.active = was;
                File.WriteAllBytes(Path.Combine(auditDir, $"{auditFrame:000000}_f.jpg"), ImageConversion.EncodeToJPG(auditFaceTex, 85));
            }
            auditN++;
        }
    }
}
#endif
