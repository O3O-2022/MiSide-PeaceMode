using System.Collections.Generic;
using UnityEngine;

namespace MiSidePeaceMode
{
    // More feelings (2026-12): being glad in four strengths (@cheer1 likes it ... @cheer4 jumps for joy, see CheerLevel), and
    // surprise, laughing, sad, sulking, angry, sleepy, teasing, thinking, touched, relieved, scared, a shrug, swaying to a song.
    // Her head never goes down far in these: a cap's peak hides her whole face from you.
    public static partial class Motions
    {
        // the feeling a motion's face shows (a line with the same one gets our stronger look as well)
        public static string FaceOf(string name) => name != null && All.TryGetValue(name, out var m) && m.Faces.Count > 0 ? m.Faces[0].face : null;

        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);
        static Vector3 Mir(Vector3 v) => new Vector3(-v.x, v.y, v.z);

        // both arms the same, the left one a moment later
        static void Arms(Motion m, float hz, float late, params (float t, Vector3 upper, Vector3 fore)[] k)
        {
            Arm(m, "R", hz, 0f, k);
            Arm(m, "L", hz, late, k);
        }

        static void Arm(Motion m, string side, float hz, float late, params (float t, Vector3 upper, Vector3 fore)[] k)
        {
            string s = side == "R" ? "Right" : "Left";
            var a = new (float, Vector3)[k.Length]; var b = new (float, Vector3)[k.Length];
            for (int i = 0; i < k.Length; i++) { a[i] = (k[i].t, side == "R" ? k[i].upper : Mir(k[i].upper)); b[i] = (k[i].t, side == "R" ? k[i].fore : Mir(k[i].fore)); }
            Aim(m, s + " arm", s + " elbow", a).Late(late).Spring(hz, 0.78f);
            Aim(m, s + " elbow", s + " wrist", b).Late(late + 0.05f).Spring(hz, 0.72f);
        }

        // shoulders up (+) or down, both
        static void Shrug(Motion m, params float[] tv)
        {
            Turn(m, "Right shoulder", F, tv).Late(0.03f);
            var n = (float[])tv.Clone(); for (int i = 1; i < n.Length; i += 2) n[i] = -n[i];
            Turn(m, "Left shoulder", F, n).Late(0.05f);
        }

        // (properties: All is built before the fields of this file have their values)
        static Vector3 DownU => V(0.32f, -0.92f, 0.12f); static Vector3 DownF => V(0.08f, -0.9f, 0.4f);          // hanging
        static Vector3 ChestU => V(0.27f, -0.9f, 0.3f); static Vector3 ChestF => V(-0.6f, 0.5f, 0.62f);         // hands before her chest
        static Vector3 MouthU => V(0.35f, -0.7f, 0.6f); static Vector3 MouthF => V(-0.56f, 0.78f, 0.28f);         // a hand by her mouth

        static void BuildMore(Dictionary<string, Motion> d)
        {
            // glad 1: she likes it - a smile, her weight over to one side, her head with it
            var g1 = new Motion { Name = "@cheer1", Length = 2.2f, FadeIn = 0.3f, FadeOut = 0.6f };
            Turn(g1, "Chest", F, 0f, 0f, 0.6f, 2f, 1.6f, 1f).Spring(2.5f, 0.8f);
            Turn(g1, "Head", F, 0f, 0f, 0.6f, -7f, 1.6f, -5f).Late(0.08f).Spring(3f, 0.75f);
            Turn(g1, "Head", R, 0f, 0f, 0.35f, 2.5f, 0.7f, -2f, 1.6f, 0f).Late(0.05f);
            Shift(g1, "Hips", (0f, 0f, 0f, 0f), (0.6f, -2.2f, -0.8f, 0f), (1.6f, -1.4f, -0.4f, 0f)).Spring(2.4f, 0.8f);
            g1.Looks.AddRange(new[] { (0f, "glad") });
            d[g1.Name] = g1;

            // glad 2: her hands together before her chest, up on her toes once
            var g2 = new Motion { Name = "@cheer2", Length = 2.5f, FadeIn = 0.28f, FadeOut = 0.6f };
            Arms(g2, 3f, 0.04f, (0f, DownU, DownF), (0.5f, ChestU, ChestF), (1.9f, ChestU, ChestF));
            Fist(g2, "R", 12f); Fist(g2, "L", 12f);
            Shrug(g2, 0f, 0f, 0.5f, 5f, 0.9f, 2.5f, 1.9f, 2f);
            Turn(g2, "Head", F, 0f, 0f, 0.55f, -8f, 1.2f, -5f, 1.9f, -7f).Late(0.08f).Spring(3f, 0.7f);
            Shift(g2, "Hips", (0f, 0f, 0f, 0f), (0.25f, 0f, -1.8f, 0f), (0.55f, 0f, 2.2f, 0f), (0.95f, -0.8f, -0.6f, 0f), (1.9f, 0.6f, -0.3f, 0f));
            Heel(g2, "R", 0f, 0f, 0.25f, 0f, 0.55f, 15f, 0.95f, 0f);
            Heel(g2, "L", 0f, 0f, 0.27f, 0f, 0.57f, 15f, 0.97f, 0f);
            g2.Looks.AddRange(new[] { (0f, "glad"), (0.4f, "bright"), (1.4f, "smile2") });
            d[g2.Name] = g2;

            // glad 3: fists up before her, bobbing at the knees - her toes stay on the floor
            var g3 = new Motion { Name = "@cheer3", Length = 2.4f, FadeIn = 0.2f, FadeOut = 0.55f };
            var up = (V(0.42f, -0.8f, 0.42f), V(-0.12f, 0.92f, 0.45f)); var lo = (V(0.4f, -0.86f, 0.36f), V(-0.12f, 0.72f, 0.62f));
            Arms(g3, 4f, 0.05f, (0f, DownU, DownF), (0.36f, up.Item1, up.Item2), (0.6f, lo.Item1, lo.Item2), (0.84f, up.Item1, up.Item2), (1.08f, lo.Item1, lo.Item2), (1.32f, up.Item1, up.Item2), (1.8f, lo.Item1, lo.Item2));
            Fist(g3, "R", 27f); Fist(g3, "L", 27f);
            Shrug(g3, 0f, 0f, 0.36f, 6f, 0.6f, 2f, 0.84f, 5f, 1.08f, 2f, 1.8f, 2f);
            Turn(g3, "Head", F, 0f, 0f, 0.4f, -5f, 0.85f, 5f, 1.35f, -4f, 1.8f, 0f).Late(0.07f).Spring(3.5f, 0.7f);
            Shift(g3, "Hips", (0f, 0f, 0f, 0f), (0.16f, 0f, -3.5f, 0f), (0.38f, 0f, 2f, 0f), (0.6f, 0f, -3f, 0f), (0.86f, 0f, 1.6f, 0f), (1.1f, 0f, -2f, 0f), (1.5f, 0f, 0f, 0f));
            foreach (var s in new[] { "R", "L" }) Heel(g3, s, 0f, 0f, 0.16f, 0f, 0.38f, 14f, 0.6f, 0f, 0.86f, 12f, 1.1f, 0f);
            g3.Looks.AddRange(new[] { (0f, "smile2"), (0.3f, "joy"), (1.5f, "smile2") });
            d[g3.Name] = g3;

            d["@cheer4"] = d["@cheer"];   // glad 4: the jumps

            // oh! : back on her heels, her shoulders up, one hand to her mouth; then she breathes again
            var su = new Motion { Name = "@surprise", Length = 2.3f, FadeIn = 0.1f, FadeOut = 0.6f };
            Turn(su, "Spine", R, 0f, 0f, 0.18f, -5f, 1.1f, -3f, 1.7f, 0f).Spring(5f, 0.7f);
            Shrug(su, 0f, 0f, 0.16f, 9f, 1.0f, 6f, 1.6f, 0f);
            Arm(su, "R", 4.5f, 0.02f, (0f, DownU, DownF), (0.28f, MouthU, MouthF), (1.3f, MouthU, MouthF), (1.9f, ChestU, ChestF));
            Arm(su, "L", 4f, 0.05f, (0f, DownU, DownF), (0.3f, V(0.35f, -0.88f, 0.2f), V(0.15f, 0.1f, 0.9f)), (1.3f, V(0.33f, -0.9f, 0.16f), V(0.1f, -0.2f, 0.9f)), (1.9f, DownU, DownF));
            OpenHand(su, "R", 0.5f); OpenHand(su, "L", 0.6f);
            Turn(su, "Head", R, 0f, 0f, 0.16f, -6f, 1.0f, -3f, 1.6f, 1f).Spring(5f, 0.7f);
            Shift(su, "Hips", (0f, 0f, 0f, 0f), (0.2f, 0f, 0.4f, -3f), (1.1f, 0f, -0.6f, -2f), (1.8f, 0f, 0f, 0f)).Spring(4.5f, 0.75f);
            su.Faces.Add((0f, "surprise"));
            su.Looks.AddRange(new[] { (0f, "startled"), (1.4f, "bright") });
            d[su.Name] = su;

            // a laugh that shakes her, a hand before her mouth
            var la = new Motion { Name = "@laugh", Length = 2.7f, FadeIn = 0.22f, FadeOut = 0.6f };
            Turn(la, "Spine", R, 0f, 0f, 0.4f, 5f, 0.6f, 3f, 0.8f, 6f, 1.0f, 3.5f, 1.2f, 5.5f, 1.45f, 3f, 2.1f, 1f).Spring(4.5f, 0.7f);
            Shrug(la, 0f, 0f, 0.4f, 6f, 0.6f, 2f, 0.8f, 6f, 1.0f, 2f, 1.2f, 5f, 1.45f, 2f, 2.1f, 0f);
            Arm(la, "R", 3.5f, 0f, (0f, DownU, DownF), (0.45f, MouthU, MouthF), (1.7f, MouthU, MouthF), (2.2f, ChestU, ChestF));
            Arm(la, "L", 3f, 0.05f, (0f, DownU, DownF), (0.5f, V(0.2f, -0.94f, 0.22f), V(-0.8f, 0.02f, 0.6f)), (2f, V(0.2f, -0.94f, 0.22f), V(-0.76f, -0.06f, 0.62f)));
            Fist(la, "R", 16f);
            Turn(la, "Head", R, 0f, 0f, 0.4f, 2f, 0.8f, 4f, 1.2f, 1f, 1.8f, -1f).Late(0.05f);
            Turn(la, "Head", F, 0f, 0f, 0.5f, 6f, 1.6f, 4f, 2.2f, 0f).Late(0.07f);
            Shift(la, "Hips", (0f, 0f, 0f, 0f), (0.45f, 1.6f, -1.8f, -0.6f), (0.8f, 1.4f, -1f, -0.5f), (1.2f, 1.2f, -1.8f, -0.5f), (2.1f, 0f, 0f, 0f));
            la.Faces.Add((0f, "smiletonque"));
            la.Looks.AddRange(new[] { (0f, "smile2"), (0.3f, "laugh"), (1.8f, "smile2") });
            d[la.Name] = la;

            // sad: she sinks a little, her hands find each other low before her
            var sa = new Motion { Name = "@sad", Length = 3.4f, FadeIn = 0.5f, FadeOut = 0.8f };
            Turn(sa, "Spine", R, 0f, 0f, 0.9f, 4.5f, 2.6f, 3.5f).Spring(1.8f, 0.9f);
            Shrug(sa, 0f, 0f, 0.6f, 2f, 1.2f, -4f, 2.6f, -3f);
            Arms(sa, 2f, 0.06f, (0f, DownU, DownF), (0.9f, V(0.2f, -0.95f, 0.2f), V(-0.45f, -0.62f, 0.62f)), (2.6f, V(0.2f, -0.95f, 0.2f), V(-0.45f, -0.62f, 0.62f)));
            Turn(sa, "Head", R, 0f, 0f, 0.9f, 6f, 1.7f, 4f, 2.6f, 5f).Late(0.1f).Spring(2f, 0.85f);
            Turn(sa, "Head", F, 0f, 0f, 1.0f, 5f, 2.6f, 6f).Late(0.12f).Spring(2f, 0.85f);
            Shift(sa, "Hips", (0f, 0f, 0f, 0f), (0.9f, 1.4f, -1.4f, -0.4f), (2.6f, 1f, -1f, -0.3f)).Spring(1.8f, 0.9f);
            sa.Faces.Add((0f, "sad"));
            sa.Looks.Add((0.1f, "sad"));
            sa.Contact = new[] { (0.7f, 0f), (1.7f, 1f) };
            d[sa.Name] = sa;

            // sulking: her arms crossed, her face turned off, one look back to see if you noticed
            var po = new Motion { Name = "@pout", Length = 3.4f, FadeIn = 0.35f, FadeOut = 0.6f };
            Arm(po, "R", 3f, 0f, (0f, DownU, DownF), (0.55f, V(0.16f, -0.9f, 0.42f), V(-0.86f, 0.34f, 0.4f)), (2.8f, V(0.16f, -0.9f, 0.42f), V(-0.86f, 0.34f, 0.4f)));
            Arm(po, "L", 3f, 0.06f, (0f, DownU, DownF), (0.55f, V(0.16f, -0.93f, 0.34f), V(-0.9f, 0.16f, 0.42f)), (2.8f, V(0.16f, -0.93f, 0.34f), V(-0.9f, 0.16f, 0.42f)));
            Turn(po, "Chest", U, 0f, 0f, 0.5f, 6f, 1.7f, 4f, 2.7f, 5f).Spring(3f, 0.8f);
            Turn(po, "Head", U, 0f, 0f, 0.45f, 17f, 1.5f, 15f, 1.75f, 3f, 2.3f, 3f, 2.5f, 13f).Late(0.05f).Spring(4f, 0.75f);
            Turn(po, "Head", R, 0f, 0f, 0.45f, -5f, 1.6f, -3f, 2.7f, -4f).Late(0.05f);
            Shift(po, "Hips", (0f, 0f, 0f, 0f), (0.6f, 2.6f, -1.2f, 0f), (2.7f, 2.2f, -1f, 0f)).Spring(2.6f, 0.8f);
            po.Faces.Add((0f, "discontent"));
            po.Looks.Add((0.1f, "sulk"));
            po.Contact = new[] { (0.3f, 0f), (1.65f, 1f), (2.4f, 0f), (3f, 1f) };
            d[po.Name] = po;

            // angry: fists down by her sides, leaning in, a stamp of her foot
            var an = new Motion { Name = "@angry", Length = 2.5f, FadeIn = 0.18f, FadeOut = 0.6f };
            Arms(an, 4f, 0.03f, (0f, DownU, DownF), (0.35f, V(0.42f, -0.9f, -0.1f), V(0.12f, -0.9f, 0.4f)), (0.62f, V(0.4f, -0.9f, -0.02f), V(0.12f, -0.94f, 0.3f)), (1.9f, V(0.4f, -0.9f, -0.05f), V(0.12f, -0.9f, 0.4f)));
            Fist(an, "R", 32f); Fist(an, "L", 32f);
            Turn(an, "Spine", R, 0f, 0f, 0.35f, 2f, 0.65f, 6f, 1.9f, 4f).Spring(4f, 0.75f);
            Shrug(an, 0f, 0f, 0.35f, 6f, 0.65f, 3f, 1.9f, 3f);
            Turn(an, "Head", R, 0f, 0f, 0.35f, -3f, 0.66f, 2f, 1.9f, 0f).Late(0.04f).Spring(4f, 0.7f);
            Shift(an, "Hips", (0f, 0f, 0f, 0f), (0.38f, -2.6f, 0f, 0f), (0.62f, -1.4f, -1.4f, 0.8f), (1.9f, -0.6f, -0.4f, 0.4f)).Spring(4f, 0.75f);
            Shift(an, "FootR", (0f, 0f, 0f, 0f), (0.22f, 0f, 0f, 0f), (0.44f, 0f, 6f, 0f), (0.6f, 0f, 0f, 0f), (1.9f, 0f, 0f, 0f)).Spring(7f, 0.85f);
            an.Faces.Add((0f, "angry"));
            an.Looks.Add((0.1f, "cross"));
            d[an.Name] = an;

            // a yawn behind her hand, then blinking it away
            var sl = new Motion { Name = "@yawn", Length = 3.6f, FadeIn = 0.4f, FadeOut = 0.7f };
            Turn(sl, "Spine", R, 0f, 0f, 1.0f, -4f, 1.8f, -3f, 2.6f, 2f).Spring(2f, 0.85f);
            Shrug(sl, 0f, 0f, 1.0f, 6f, 1.7f, 5f, 2.4f, -2f);
            Arm(sl, "R", 2.4f, 0f, (0f, DownU, DownF), (0.8f, MouthU, MouthF), (1.9f, MouthU, MouthF), (2.7f, DownU, DownF));
            OpenHand(sl, "R", 0.4f);
            Turn(sl, "Head", R, 0f, 0f, 1.0f, -7f, 1.8f, -5f, 2.6f, 4f).Late(0.08f).Spring(2.2f, 0.85f);
            Turn(sl, "Head", F, 0f, 0f, 1.2f, 4f, 2.7f, -4f).Late(0.1f).Spring(2.2f, 0.85f);
            Shift(sl, "Hips", (0f, 0f, 0f, 0f), (1.0f, 1f, 0.6f, 0f), (2.6f, -1f, -1.2f, 0f)).Spring(2f, 0.85f);
            sl.Faces.Add((0f, "halfsleep"));
            sl.Looks.AddRange(new[] { (0.5f, "yawn"), (2.0f, "drowsy") });
            sl.Contact = new[] { (0.5f, 0f), (2.3f, 1f) };
            d[sl.Name] = sl;

            // teasing: her hands behind her, leaning in to you, a wink
            var te = new Motion { Name = "@tease", Length = 2.6f, FadeIn = 0.28f, FadeOut = 0.6f };
            Arms(te, 3f, 0.04f, (0f, DownU, DownF), (0.5f, V(0.3f, -0.82f, -0.48f), V(-0.42f, -0.8f, -0.42f)), (2f, V(0.3f, -0.82f, -0.48f), V(-0.42f, -0.8f, -0.42f)));
            Turn(te, "Spine", R, 0f, 0f, 0.55f, 9f, 1.7f, 7f, 2.2f, 2f).Spring(3f, 0.75f);
            Turn(te, "Head", R, 0f, 0f, 0.55f, -8f, 1.7f, -6f, 2.2f, -1f).Late(0.05f);
            Turn(te, "Head", F, 0f, 0f, 0.6f, 9f, 1.7f, 7f, 2.2f, 0f).Late(0.08f).Spring(3f, 0.7f);
            Shift(te, "Hips", (0f, 0f, 0f, 0f), (0.55f, 1.6f, -0.8f, -3f), (1.7f, 1.2f, -0.6f, -2.4f), (2.2f, 0f, 0f, 0f)).Spring(2.8f, 0.8f);
            te.Faces.Add((0f, "smiletonque"));
            te.Looks.AddRange(new[] { (0f, "smile2"), (0.6f, "wink"), (1.25f, "smile2") });
            d[te.Name] = te;

            // thinking: a finger to her chin, her eyes off to one side
            var th = new Motion { Name = "@think", Length = 3.0f, FadeIn = 0.35f, FadeOut = 0.6f };
            Arm(th, "R", 3f, 0f, (0f, DownU, DownF), (0.6f, V(0.2f, -0.84f, 0.5f), V(-0.42f, 0.86f, 0.3f)), (2.4f, V(0.2f, -0.84f, 0.5f), V(-0.42f, 0.86f, 0.3f)));
            Arm(th, "L", 2.6f, 0.08f, (0f, DownU, DownF), (0.65f, V(0.16f, -0.94f, 0.3f), V(-0.86f, 0f, 0.5f)), (2.4f, V(0.16f, -0.94f, 0.3f), V(-0.86f, 0f, 0.5f)));
            Fist(th, "R", 22f); Straighten(th, 0.8f, "IndexFinger2_R", "IndexFinger3_R");
            Turn(th, "Head", F, 0f, 0f, 0.6f, 8f, 2.2f, 7f).Late(0.06f).Spring(2.8f, 0.8f);
            Turn(th, "Head", U, 0f, 0f, 0.6f, -9f, 1.8f, -8f, 2.2f, 0f).Late(0.06f).Spring(2.8f, 0.8f);
            Turn(th, "Head", R, 0f, 0f, 0.6f, -5f, 1.8f, -4f, 2.2f, 0f).Late(0.06f);
            Shift(th, "Hips", (0f, 0f, 0f, 0f), (0.7f, 2.4f, -1f, 0f), (2.3f, 2f, -0.8f, 0f)).Spring(2.4f, 0.8f);
            th.Faces.Add((0f, "quest"));
            th.Looks.AddRange(new[] { (0.1f, "ponder"), (2.1f, "bright") });
            th.Contact = new[] { (0.3f, 0f), (1.95f, 1f) };
            d[th.Name] = th;

            // touched: both hands on her heart
            var mo = new Motion { Name = "@moved", Length = 3.2f, FadeIn = 0.4f, FadeOut = 0.7f };
            Arm(mo, "R", 2.4f, 0f, (0f, DownU, DownF), (0.75f, V(0.24f, -0.9f, 0.32f), V(-0.64f, 0.62f, 0.45f)), (2.5f, V(0.24f, -0.9f, 0.32f), V(-0.64f, 0.62f, 0.45f)));
            Arm(mo, "L", 2.4f, 0.1f, (0f, DownU, DownF), (0.8f, V(0.24f, -0.9f, 0.36f), V(-0.62f, 0.56f, 0.55f)), (2.5f, V(0.24f, -0.9f, 0.36f), V(-0.62f, 0.56f, 0.55f)));
            OpenHand(mo, "R", 0.5f); OpenHand(mo, "L", 0.5f);
            Turn(mo, "Spine", R, 0f, 0f, 0.8f, -2.5f, 1.6f, 1f, 2.5f, 0f).Spring(2f, 0.85f);
            Shrug(mo, 0f, 0f, 0.8f, 5f, 1.6f, 0f, 2.5f, 1f);
            Turn(mo, "Head", F, 0f, 0f, 0.9f, -9f, 2.5f, -7f).Late(0.1f).Spring(2.2f, 0.8f);
            Shift(mo, "Hips", (0f, 0f, 0f, 0f), (0.8f, -1.6f, 0.2f, 0f), (1.7f, -1.4f, -0.9f, 0f), (2.5f, -1f, -0.5f, 0f)).Spring(2f, 0.85f);
            mo.Faces.Add((0f, "smile"));
            mo.Looks.Add((0.1f, "moved"));
            d[mo.Name] = mo;

            // relieved: a breath in, a hand on her chest, and all of it out
            var re = new Motion { Name = "@relief", Length = 2.9f, FadeIn = 0.35f, FadeOut = 0.7f };
            Arm(re, "R", 2.6f, 0f, (0f, DownU, DownF), (0.6f, V(0.24f, -0.9f, 0.32f), V(-0.64f, 0.62f, 0.45f)), (2.1f, V(0.24f, -0.9f, 0.32f), V(-0.66f, 0.56f, 0.48f)));
            OpenHand(re, "R", 0.5f);
            Turn(re, "Spine", R, 0f, 0f, 0.6f, -3f, 1.35f, 4f, 2.1f, 1.5f).Spring(2.2f, 0.85f);
            Shrug(re, 0f, 0f, 0.6f, 7f, 1.35f, -4f, 2.1f, -1f);
            Turn(re, "Head", R, 0f, 0f, 0.6f, -3f, 1.35f, 5f, 2.1f, 0f).Late(0.08f).Spring(2.4f, 0.8f);
            Shift(re, "Hips", (0f, 0f, 0f, 0f), (0.6f, 0f, 0.6f, 0f), (1.35f, 0.8f, -1.8f, 0f), (2.1f, 0.4f, -0.6f, 0f)).Spring(2.2f, 0.85f);
            re.Faces.Add((0f, "smile"));
            re.Looks.AddRange(new[] { (0.5f, "sigh"), (1.8f, "smile2") });
            d[re.Name] = re;

            // scared: small, both fists up under her chin, a tremble
            var sc = new Motion { Name = "@scared", Length = 2.8f, FadeIn = 0.15f, FadeOut = 0.6f };
            var hu = V(0.2f, -0.86f, 0.46f); var hf = V(-0.38f, 0.84f, 0.36f);
            Arms(sc, 4f, 0.03f, (0f, DownU, DownF), (0.35f, hu, hf), (2.1f, hu, hf));
            Fist(sc, "R", 28f); Fist(sc, "L", 28f);
            var shake = new List<float> { 0f, 0f }; for (int i = 0; i < 16; i++) { shake.Add(0.35f + i * 0.09f); shake.Add(i % 2 == 0 ? 1.1f : -1.1f); } shake.Add(1.9f); shake.Add(0f);
            Turn(sc, "Chest", U, shake.ToArray()).Spring(8f, 0.6f);
            Turn(sc, "Spine", R, 0f, 0f, 0.3f, -4f, 2.0f, -2f).Spring(4f, 0.75f);
            Shrug(sc, 0f, 0f, 0.3f, 10f, 2.0f, 7f);
            Turn(sc, "Head", R, 0f, 0f, 0.3f, 2f, 2.0f, 1f);
            Shift(sc, "Hips", (0f, 0f, 0f, 0f), (0.3f, 0f, -2.2f, -2.6f), (2.0f, 0f, -1.6f, -1.8f)).Spring(4f, 0.8f);
            sc.Faces.Add((0f, "fear"));
            sc.Looks.Add((0.05f, "afraid"));
            d[sc.Name] = sc;

            // no idea: her shoulders up, both palms out
            var sh = new Motion { Name = "@shrug", Length = 2.1f, FadeIn = 0.22f, FadeOut = 0.55f };
            Arms(sh, 3.6f, 0.04f, (0f, DownU, DownF), (0.45f, V(0.36f, -0.9f, 0.16f), V(0.42f, 0.36f, 0.82f)), (1.2f, V(0.36f, -0.9f, 0.16f), V(0.42f, 0.32f, 0.82f)), (1.7f, DownU, DownF));
            Turn(sh, "Right wrist", F, 0f, 0f, 0.45f, -28f, 1.2f, -26f, 1.7f, 0f).Late(0.08f);
            Turn(sh, "Left wrist", F, 0f, 0f, 0.45f, 28f, 1.2f, 26f, 1.7f, 0f).Late(0.12f);
            OpenHand(sh, "R", 0.6f); OpenHand(sh, "L", 0.6f);
            Shrug(sh, 0f, 0f, 0.42f, 11f, 1.1f, 10f, 1.6f, 0f);
            Turn(sh, "Head", F, 0f, 0f, 0.45f, 9f, 1.2f, 8f, 1.7f, 0f).Late(0.06f).Spring(3.4f, 0.75f);
            Shift(sh, "Hips", (0f, 0f, 0f, 0f), (0.45f, 1.4f, -0.6f, 0f), (1.6f, 0f, 0f, 0f));
            sh.Looks.AddRange(new[] { (0.1f, "ponder"), (1.3f, "smile2") });
            d[sh.Name] = sh;

            // singing: swaying side to side, her hands together (as long as a song; the next thing she does ends it)
            var si = new Motion { Name = "@sing", Length = 30f, FadeIn = 0.8f, FadeOut = 1f };
            var hip = new List<(float, float, float, float)> { (0f, 0f, 0f, 0f) }; List<float> hd = new List<float> { 0f, 0f }, ch = new List<float> { 0f, 0f }, hr = new List<float> { 0f, 0f }, hl = new List<float> { 0f, 0f };
            for (int i = 0; i < 30; i++)
            {
                float t = 0.9f + i * 0.95f, s = i % 2 == 0 ? 1f : -1f, a = i % 8 >= 6 ? 0.6f : 1f;   // (a smaller sway now and then)
                hip.Add((t, 3.2f * s * a, -0.9f, 0f));
                hd.Add(t); hd.Add(6f * s * a); ch.Add(t); ch.Add(-2f * s * a);
                hr.Add(t); hr.Add(s < 0 ? 9f * a : 0f); hl.Add(t); hl.Add(s > 0 ? 9f * a : 0f);
            }
            Arms(si, 2f, 0.05f, (0f, DownU, DownF), (1.0f, V(0.22f, -0.94f, 0.24f), V(-0.55f, 0.2f, 0.8f)), (29f, V(0.22f, -0.94f, 0.24f), V(-0.55f, 0.2f, 0.8f)));
            Turn(si, "Head", F, hd.ToArray()).Late(0.12f).Spring(2f, 0.85f);
            Turn(si, "Chest", F, ch.ToArray()).Late(0.05f).Spring(2f, 0.85f);
            Heel(si, "R", hr.ToArray()); Heel(si, "L", hl.ToArray());
            Shift(si, "Hips", hip.ToArray()).Spring(2f, 0.85f);
            si.Looks.Add((0f, "glad"));
            d[si.Name] = si;
        }
    }
}
