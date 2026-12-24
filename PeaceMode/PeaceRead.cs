using System.Collections.Generic;
using Il2CppInterop.Runtime.Attributes;
using UnityEngine;

namespace MiSidePeaceMode
{
    // Reading on the sofa (2026-12): an open book held in both hands over her lap, her eyes going along the lines, a page
    // turned now and then and a look up from it. It runs over her sitting clip (the other motions only play while she stands).
    public static partial class Motions
    {
        public const float ReadPage = 9f, ReadTurn = 0.9f;     // a page every so often; how long it takes to go over
        public static Vector3 BookAt => new Vector3(0f, -0.13f, 0.27f);     // its spine's middle, from her chest
        public static Vector3 BookFace => new Vector3(0f, 0.8f, -0.6f);
        public static Vector3 BookUp => new Vector3(0f, 0.6f, 0.8f);   // (properties, as in PeaceHands: All is built before the fields have their values)

        static void BuildRead(Dictionary<string, Motion> d)
        {
            var m = new Motion { Name = "@read", Length = 1f, FadeIn = 0.4f, FadeOut = 0.4f, Hold = true };
            Arms(m, 3f, 0.04f, (0f, V(0.22f, -0.93f, 0.25f), V(-0.3f, 0.05f, 0.95f)));
            foreach (var x in new[] { "R", "L" })
            {
                Hand(m, x, "Chest", BookAt + V(0.1f, 0f, 0f) - BookFace * 0.016f - BookUp * 0.035f, V(-0.55f, 0.5f, 0.67f), BookFace);
                SoftHand(m, x);
            }
            // (her right hand takes the page over)
            var turn = new List<float> { 0f, 0f };
            var pitch = new List<float> { 0f, 3f }; var lines = new List<float> { 0f, -3f };
            for (int i = 1; i <= 70; i++)
            {
                float t = i * ReadPage;
                turn.AddRange(new[] { t - 0.45f, 0f, t + 0.1f, 1f, t + ReadTurn - 0.25f, 1f, t + ReadTurn + 0.45f, 0f });
                for (int l = 0; l < 3; l++) { float a = t - ReadPage + 1.4f + l * 2.3f; lines.AddRange(new[] { a, -3f, a + 1.9f, 3.5f }); }
                // every third page she looks up from it for a moment
                if (i % 3 == 0) pitch.AddRange(new[] { t + 1.4f, 3f, t + 1.9f, -8f, t + 3.4f, -7f, t + 4f, 3f }); else pitch.AddRange(new[] { t, 3f, t + 0.4f, 1f, t + 1.2f, 3f });
            }
            Hand(m, "R", "Chest", BookAt + BookFace * 0.075f + BookUp * 0.01f + V(0.01f, 0f, 0f), V(-0.75f, 0.2f, 0.6f), V(-0.55f, -0.65f, 0.3f), turn.ToArray());
            Turn(m, "Neck1", R, 0f, 3f);
            Turn(m, "Head", R, pitch.ToArray()).Spring(2.4f, 0.85f);
            Turn(m, "Head", U, lines.ToArray()).Spring(2f, 0.9f);
            d[m.Name] = m;

            // the TV: a hand on each thigh (the sitting clip holds them out beside her, in the air); dozing: one on the other in her lap
            var tv = new Motion { Name = "@sit", Length = 1f, FadeIn = 0.4f, FadeOut = 0.4f, Hold = true };
            var doze = new Motion { Name = "@doze", Length = 1f, FadeIn = 0.4f, FadeOut = 0.4f, Hold = true };
            foreach (var x in new[] { "R", "L" })
            {
                Hand(tv, x, "Hips", V(0.095f, 0.165f, x == "R" ? 0.2f : 0.18f), V(-0.3f, -0.05f, 0.95f), V(0.05f, -1f, -0.05f));
                SoftHand(tv, x); SoftHand(doze, x);
            }
            Arms(tv, 3f, 0.04f, (0f, V(0.3f, -0.9f, 0.2f), V(-0.2f, -0.4f, 0.9f)));
            Arms(doze, 3f, 0.04f, (0f, V(0.28f, -0.92f, 0.2f), V(-0.5f, -0.4f, 0.75f)));
            Hand(doze, "R", "Hips", V(0.01f, 0.155f, 0.17f), V(-0.85f, -0.1f, 0.5f), V(0f, -1f, -0.1f));
            Hand(doze, "L", "Hips", V(0.01f, 0.185f, 0.18f), V(-0.85f, -0.15f, 0.5f), V(0f, -1f, -0.1f));
            d[tv.Name] = tv; d[doze.Name] = doze;
        }
    }

    public partial class PeaceDirector
    {
        MotionPlay seated;       // what she does with her hands on the sofa
        GameObject book;
        Transform bookPage;

        [HideFromIl2Cpp] void StartSeated(LoungeKind kind)
        {
            StopSeated();
            if (mitaBody == null || skin != null && skin.OwnAnimator) return;   // (Mini Mita: other bones)
            seated = new MotionPlay(Motions.All[kind == LoungeKind.Read ? "@read" : kind == LoungeKind.Rest ? "@doze" : "@sit"], Time.time);
            if (kind == LoungeKind.Read) book = MakeBook();
        }

        void StopSeated()
        {
            seated = null;
            if (book != null) UnityEngine.Object.Destroy(book);
            book = null; bookPage = null;
        }

        // an open book: x to her right, y up the page, z away from her eyes
        GameObject MakeBook()
        {
            var root = new GameObject("PeaceBook");
            Material cover = null;
            // (a cover from the house's own books)
            var shelf = Util.FindPath("HouseGame Tamagotchi>House>Main>Books1");
            var sr = shelf != null ? shelf.GetComponent<MeshRenderer>() : null;
            if (sr != null) cover = sr.sharedMaterial;
            Transform Part(Transform under, Vector3 at, Vector3 size, bool paper)
            {
                var c = GameObject.CreatePrimitive(PrimitiveType.Cube);
                UnityEngine.Object.Destroy(c.GetComponent<Collider>());
                c.transform.SetParent(under, false);
                c.transform.localPosition = at; c.transform.localScale = size;
                var r = c.GetComponent<MeshRenderer>();
                if (cover != null) r.material = cover;
                if (paper) { r.material.mainTexture = null; r.material.color = new Color(0.95f, 0.92f, 0.85f); }
                return c.transform;
            }
            Transform Half(string name, float x, bool leaf)
            {
                var h = new GameObject(name).transform;
                h.SetParent(root.transform, false);
                if (!leaf) Part(h, new Vector3(x * 0.068f, 0f, 0.004f), new Vector3(0.136f, 0.196f, 0.004f), false);
                Part(h, new Vector3(x * 0.063f, 0f, leaf ? 0f : -0.003f), new Vector3(0.126f, 0.184f, leaf ? 0.0012f : 0.01f), true);
                return h;
            }
            Half("Right", 1f, false).localRotation = Quaternion.Euler(0f, BookOpen, 0f);
            Half("Left", -1f, false).localRotation = Quaternion.Euler(0f, -BookOpen, 0f);
            bookPage = Half("Page", 1f, true);
            bookPage.localPosition = new Vector3(0f, 0f, -0.009f);
            bookPage.gameObject.SetActive(false);
            return root;
        }
        const float BookOpen = 12f;    // each half up from flat, towards her

        // LateUpdate, with the motions
        void TickSeated()
        {
            if (seated == null) return;
            var chest = MotionBone("Chest");
            if (!posed || seatHips == Vector3.zero || chest == null) { StopSeated(); return; }   // (up, some other way)
            ApplyMotion(seated);
            if (book == null) return;
            book.SetActive(mitaBody.gameObject.activeInHierarchy);
            float more = Pn.Id == "mila" ? 0.022f : 0f;
            book.transform.SetPositionAndRotation(chest.position + chest.rotation * (Motions.BookAt + new Vector3(0f, 0f, more)),
                                                  chest.rotation * Quaternion.LookRotation(-Motions.BookFace, Motions.BookUp));
            float t = Time.time - seated.Start, x = (t % Motions.ReadPage) / Motions.ReadTurn;
            bool turns = t > Motions.ReadPage && x < 1f;
            if (bookPage.gameObject.activeSelf != turns) bookPage.gameObject.SetActive(turns);
            if (turns) bookPage.localRotation = Quaternion.Euler(0f, Mathf.Lerp(BookOpen, 180f - BookOpen, x * x * (3f - 2f * x)), 0f);
        }
    }
}
