using System.Collections.Generic;
using UnityEngine;

namespace MiSidePeaceMode
{
    // A face the story doesn't have: utter contempt ("contempt" as a line's emotion, and her look when she is cold
    // and you stare). Her "discontent" face with blend shapes pushed over it every frame, after the animator and
    // before her skin copies the face: lids half down, one brow up and the others down, the mouth pulled to one
    // side, the nose wrinkled.
    public partial class PeaceDirector
    {
        static readonly (string shape, float weight)[] ContemptFace =
        {
            ("CozyBlink", 55f), ("EyesSquints", 55f), ("EyesAngry", 35f),
            ("EyeBrowsDown", 55f), ("EyeBrowLeftUp", 90f),
            ("AnnoyToLeft", 100f), ("AnnoySmall", 35f), ("Sniff", 70f),
        };

        // The story's faces are quiet ones: with our motions she waved and hopped about with hardly a change in it. These go
        // over them while a motion plays (see Motion.Looks), the same way.
        static readonly Dictionary<string, (string shape, float weight)[]> Looks = new Dictionary<string, (string, float)[]>
        {
            ["smile2"]   = new[] { ("SmileMiddle", 75f), ("EyeBrowsUp", 35f), ("EyesSquints", 12f) },
            ["happy"]    = new[] { ("SmileBig", 45f), ("CozyBlink", 100f), ("EyeBrowsUp", 60f) },              // (eyes shut with smiling)
            ["joy"]      = new[] { ("SmileBig", 80f), ("EyeBrowsUp", 100f), ("EyesWonder", 25f) },
            ["laugh"]    = new[] { ("SmileBig", 85f), ("CozyBlink", 100f), ("EyeBrowsUp", 80f) },
            ["bright"]   = new[] { ("SmileMiddle", 60f), ("EyeBrowsUp", 90f) },
            ["shy"]      = new[] { ("AkwardSmile", 40f), ("EyesSquints", 38f), ("EyeBrowsUp", 80f) },
            ["curious"]  = new[] { ("O", 28f), ("EyeBrowLeftUp", 100f), ("EyesWonder", 45f) },
            ["startled"] = new[] { ("O", 45f), ("EyesWonder", 80f), ("EyeBrowsUp", 100f) },
            // (with the feelings of PeaceMotionMore.cs)
            ["glad"]     = new[] { ("SmileMiddle", 50f), ("EyeBrowsUp", 25f) },
            ["smirk"]    = new[] { ("SmileTricky", 65f), ("EyesSquints", 25f), ("EyeBrowLeftUp", 45f) },
            ["sad"]      = new[] { ("AnnoyMiddle", 85f), ("EyeBrowsUp", 100f), ("Blink", 28f) },   // (squinting, she looked cross)
            ["sulk"]     = new[] { ("PuffCheeks", 100f), ("AnnoySmall", 90f), ("EyesSquints", 35f), ("EyeBrowsDown", 60f) },
            ["cross"]    = new[] { ("AnnoyBig", 45f), ("EyesAngry", 90f), ("EyeBrowsDown", 100f) },
            ["yawn"]     = new[] { ("O", 75f), ("CozyBlink", 100f), ("EyeBrowsUp", 60f) },
            ["drowsy"]   = new[] { ("EyesSquints", 45f), ("EyeBrowsUp", 30f) },
            ["wink"]     = new[] { ("SmileMiddle", 70f), ("RightEyeBlink", 100f), ("EyeBrowsUp", 40f) },
            ["ponder"]   = new[] { ("AnnoyToLeft", 40f), ("EyeBrowLeftUp", 60f) },
            ["moved"]    = new[] { ("SmileMiddle", 40f), ("EyesWonder", 35f), ("EyeBrowsUp", 90f) },
            ["sigh"]     = new[] { ("O", 22f), ("CozyBlink", 100f), ("EyeBrowsUp", 50f) },
            ["afraid"]   = new[] { ("AnnoyMiddle", 60f), ("O", 14f), ("EyesWonder", 70f), ("EyeBrowsUp", 100f) },
            ["pout"]     = new[] { ("PuffCheeks", 100f), ("AnnoySmall", 70f), ("EyesAngry", 45f), ("EyeBrowsDown", 80f) },
        };
        // one mouth at a time: with a mouth of ours the others make way (her lips still move when she talks: A, O)
        static readonly string[] Mouths = { "SmileSmall", "SmileMiddle", "SmileBig", "SmileStrange", "SmileTricky", "AkwardSmile", "AkwardSmile2", "A Smile", "Smile :3",
                                            "AnnoySmall", "AnnoyMiddle", "AnnoyBig", "Annoy8", "AnnoyToLeft", "TongueA", "TongueSide", "TongueSmile", "TongueTricky", "w" };

        string faceLook;
        // a line's own feeling, where the story's face for it says too little (sad, sulking and angry looked the same) or far
        // too much (smilestrange: a grin with every tooth in it)
        string lineLook;
        float lineLookUntil;
        static string LookForLine(string emo) => emo switch { "smilestrange" => "smirk", "sad" => "sad", "discontent" => "sulk", "angry" => "cross", "fear" => "afraid", "surprise" => "startled", _ => null };
        readonly Dictionary<string, (float w, float blend)> lookShapes = new Dictionary<string, (float, float)>();
        readonly Dictionary<string, int> shapeIdx = new Dictionary<string, int>();
        readonly List<string> lookKeys = new List<string>();

        int ShapeIndex(string n)
        {
            if (!shapeIdx.TryGetValue(n, out var k)) shapeIdx[n] = k = faceSmr.sharedMesh.GetBlendShapeIndex(n);
            return k;
        }

        void ApplyLook()
        {
#if DEVTOOLS
            if (devLook != null) faceLook = devLook == "off" ? null : devLook;
#endif
            var look = faceLook ?? (Time.time < lineLookUntil && !contempt && !sleepFace && !inBedTalk ? lineLook : null);
            if (look == null && lookShapes.Count == 0) return;
            if (mitaBody == null) return;
            if (faceSmr == null)
            {
                var head = mitaBody.Find("Head");
                faceSmr = head != null ? head.GetComponent<SkinnedMeshRenderer>() : null;
                contemptIdx = null; shapeIdx.Clear();
                if (faceSmr == null || faceSmr.sharedMesh == null) return;
            }
            Looks.TryGetValue(look ?? "", out var set);
            if (set != null) foreach (var (n, w) in set) if (!lookShapes.ContainsKey(n)) lookShapes[n] = (w, 0f);
            lookKeys.Clear(); lookKeys.AddRange(lookShapes.Keys);
            float mouth = 0f;
            foreach (var n in lookKeys)
            {
                var (w, b) = lookShapes[n];
                float want = -1f;
                if (set != null) foreach (var x in set) if (x.shape == n) want = x.weight;
                // (eyelids quicker than the rest)
                float speed = n == "CozyBlink" ? 11f : 6.5f;
                b = Mathf.MoveTowards(b, want >= 0f ? 1f : 0f, Time.deltaTime * speed);
                if (want >= 0f) w = Mathf.MoveTowards(w, want, Time.deltaTime * 400f);
                if (b <= 0f) { lookShapes.Remove(n); continue; }
                lookShapes[n] = (w, b);
                if (System.Array.IndexOf(Mouths, n) >= 0) mouth = Mathf.Max(mouth, b);
            }
            if (mouth > 0f)
                foreach (var n in Mouths)
                {
                    if (lookShapes.ContainsKey(n)) continue;
                    int k = ShapeIndex(n);
                    if (k >= 0) faceSmr.SetBlendShapeWeight(k, faceSmr.GetBlendShapeWeight(k) * (1f - Mathf.SmoothStep(0f, 1f, mouth)));
                }
            foreach (var kv in lookShapes)
            {
                int k = ShapeIndex(kv.Key);
                if (k >= 0) faceSmr.SetBlendShapeWeight(k, Mathf.Lerp(faceSmr.GetBlendShapeWeight(k), kv.Value.w, Mathf.SmoothStep(0f, 1f, kv.Value.blend)));
            }
        }

        bool contempt;
        float contemptBlend;
        SkinnedMeshRenderer faceSmr;
        int[] contemptIdx;

        // (every other emotion ends it)
        void Contempt(bool on)
        {
            if (on == contempt) return;
            contempt = on;
            if (on) try { mita?.FaceEmotion("discontent"); } catch { }
        }

        void ApplyFaceOverlay()
        {
            ApplyLook();
#if DEVTOOLS
            if (devShape != null) { if (faceSmr == null) { var hd = mitaBody != null ? mitaBody.Find("Head") : null; faceSmr = hd != null ? hd.GetComponent<SkinnedMeshRenderer>() : null; contemptIdx = null; } ApplyDevShape(); }
#endif
            contemptBlend = Mathf.MoveTowards(contemptBlend, contempt ? 1f : 0f, Time.deltaTime * 4f);
            if (contemptBlend <= 0f || mitaBody == null) return;
            if (faceSmr == null || contemptIdx == null)
            {
                var head = mitaBody.Find("Head");
                faceSmr = head != null ? head.GetComponent<SkinnedMeshRenderer>() : null;
                if (faceSmr == null || faceSmr.sharedMesh == null) return;
                contemptIdx = new int[ContemptFace.Length];
                for (int i = 0; i < ContemptFace.Length; i++) contemptIdx[i] = faceSmr.sharedMesh.GetBlendShapeIndex(ContemptFace[i].shape);
            }
            for (int i = 0; i < ContemptFace.Length; i++)
            {
                int k = contemptIdx[i];
                if (k < 0) continue;
                float now = faceSmr.GetBlendShapeWeight(k);
                faceSmr.SetBlendShapeWeight(k, Mathf.Lerp(now, ContemptFace[i].weight, contemptBlend));
            }
        }
    }
}
