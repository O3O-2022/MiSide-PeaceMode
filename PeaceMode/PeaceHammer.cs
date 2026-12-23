using Il2CppInterop.Runtime.Attributes;
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using HarmonyLib;
using Il2CppInterop.Runtime;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Events;
using UnityEngine.SceneManagement;
using Random = UnityEngine.Random;

namespace MiSidePeaceMode
{
    // Cappie's hammer game (Scene 7, the kitchen table): a big button between you, a timer counting down; when the
    // system says go, press it before she does - whoever's slower gets bopped with her toy hammer. Three hearts each.
    // Borrowed like the dance pad (PeaceDance), but set by the kitchen table: her kitchen there is ours turned half
    // way round, so the setup goes from her table's frame to ours. Her toy hammer (on her own model in the story) and
    // the chair she pulls out come along. Her clips' numbered events (take the hammer, put it down, press the button)
    // arrive through an Events_Animator we give our Mita. Her lines are the story's own (LocationDialogue Location7).
    [HarmonyPatch]
    public static class MitaClipEventHook
    {
        // our Mita's Events_Animator (see EnsureMitaEvents): her borrowed clips' numbered events come here
        [HarmonyPatch(typeof(Events_Animator), nameof(Events_Animator.EventAnim)), HarmonyPrefix]
        static bool MitaEventAnim(Events_Animator __instance, int _index)
        {
            if (__instance == null) return true;
            if (__instance.Pointer != PeaceDirector.mitaEventsPtr)
            {
                // a borrowed setup's clip calling an event number its Events_Animator doesn't have (the dance pad, about
                // 130 times a song): the game would throw IndexOutOfRange for each, so in peace mode such calls are dropped
                if (!PeaceMode.Active) return true;
                try { var ev = __instance.events; return ev != null && _index >= 0 && _index < ev.Length; } catch { return true; }
            }
            try { PeaceDirector.Instance?.OnMitaClipEvent(_index); } catch (Exception e) { Plugin.Log.LogWarning("[hammer] clip event: " + e.Message); }
            return false;
        }
    }

    public partial class PeaceDirector
    {
        GameObject hammerTemplate;       // the borrowed setup, off; a fresh copy per game
        GameObject hammerNow;
        Location7_HammerButton hb;
        int hammerStage;                 // 0 none, 1 sitting down / her intro, 2 a round, 3 talk after a hit, 4 over
        GameObject[] hammerYouWon, hammerSheWon;
        Transform hammerToy, hammerChairOurs;
        Vector3 hammerChairAt;
        bool hammerExplained;
        Events_Animator mitaEvents;      // ours, on her animator: the story Mitas' clips call EventAnim(n)
        public static IntPtr mitaEventsPtr;

        bool HammerReady => hammerTemplate != null && Pn.Id == "cap" && KitchenTable() != null;

        Transform KitchenTable()
        {
            var kitchen = Util.FindPath("HouseGame Tamagotchi>House>Kitchen");
            return kitchen != null ? kitchen.transform.Find("Kitchen Table") : null;
        }

        void KeepHammerGame(Scene s)
        {
            Location7_HammerButton game = null;
            foreach (var r in s.GetRootGameObjects())
            {
                foreach (var g in r.GetComponentsInChildren<Location7_HammerButton>(true)) { game = g; break; }
                if (game != null) break;
            }
            if (game == null) { Plugin.Log.LogWarning("[hammer] no hammer game in " + s.name); return; }
            var group = game.transform;
            var button = Util.FindDeep(group, "Button");
            Transform Nearest(string name)
            {
                Transform best = null; float d = float.MaxValue;
                foreach (var r in s.GetRootGameObjects())
                    foreach (var t in r.GetComponentsInChildren<Transform>(true))
                        if (t != null && t.name == name && t.GetComponent<MeshRenderer>() != null)
                        {
                            float dd = (t.position - (button != null ? button.position : group.position)).sqrMagnitude;
                            if (dd < d) { d = dd; best = t; }
                        }
                return best;
            }
            var table = Nearest("Kitchen Table");
            var chair = Nearest("Kitchen Chair 2");
            Transform toy = null;
            foreach (var r in s.GetRootGameObjects())
                foreach (var t in r.GetComponentsInChildren<Transform_Magnet>(true))
                    if (t != null && t.name == "HammerToy") { toy = t.transform; break; }
            if (table == null || KitchenTable() == null) { Plugin.Log.LogWarning($"[hammer] her table {table != null}, ours {KitchenTable() != null}"); return; }

            // her toy hammer and the chair she pulls out: into the setup, so the calls on them stay
            if (toy != null) toy.SetParent(group, true);
            if (chair != null) chair.SetParent(group, true);
            var log = new StringBuilder();
            log.AppendLine($"hammer game, her table {table.position} {table.eulerAngles.y:0}, ours {KitchenTable().position} {KitchenTable().eulerAngles.y:0}, toy {toy != null}, chair {chair != null}");
            int moved = SceneImport.Retarget(group.gameObject, s, MapHammerTarget, log);

            group.gameObject.SetActive(false);
            hammerTemplate = new GameObject("PeaceHammerTemplate");
            SceneManager.MoveGameObjectToScene(hammerTemplate, KitchenTable().gameObject.scene);
            hammerTemplate.SetActive(false);
            hammerTemplate.transform.SetPositionAndRotation(table.position, table.rotation);
            group.SetParent(hammerTemplate.transform, true);
            group.gameObject.SetActive(true);
            Plugin.Log.LogInfo($"[hammer] Cappie's hammer game borrowed ({moved} calls now ours)");
            if (DevRunner.Active) File.WriteAllText(Path.Combine(BepInEx.Paths.ConfigPath, "hammer_events.txt"), log.ToString(), Encoding.UTF8);
        }

        UnityEngine.Object MapHammerTarget(UnityEngine.Object tgt)
        {
            var comp = tgt.TryCast<Component>();
            if (comp == null) return null;
            switch (comp.GetIl2CppType().Name)
            {
                case "Animator_FunctionsOverride": return mitaAnim;
                case "Character_Look": return mitaLook;
                case "MitaPerson": case "Achievement_function": case "Light_LightingColor": return null;
                // (her hips' sound: the chair scrape, "look, a chair")
                case "AudioSource": if (comp.gameObject.name == "Hips" && mitaBody != null) { var h = Util.FindDeep(mitaBody, "Hips"); return h != null ? h.GetComponent<AudioSource>() : null; } return null;
            }
            if (comp.gameObject.name == "World" && world != null) return world.gameObject.GetComponent(comp.GetIl2CppType());
            return null;
        }

        // her clips' numbered events: the story Cappie's Events_Animator (10 hammer to the table, 11 hammer to her
        // hand, 12 her press on the button, 23 look at you); she has no such component of her own
        void EnsureMitaEvents()
        {
            if (mitaEvents != null || mitaAnim == null) return;
            var go = mitaAnim.gameObject;
            mitaEvents = go.GetComponent<Events_Animator>() ?? go.AddComponent<Events_Animator>();
            if (mitaEvents.events == null) mitaEvents.events = new Il2CppReferenceArray<Events_AnimatorEvent>(0);
            mitaEventsPtr = mitaEvents.Pointer;
        }

        public void OnMitaClipEvent(int n)
        {
            if (DevRunner.Active && hammerStage != 0) Plugin.Log.LogInfo($"[peace] Mita clip event {n} (hammer {hammerStage})");
            if (hammerNow == null || hammerToy == null) return;
            var magnet = hammerToy.GetComponent<Transform_Magnet>();
            switch (n)
            {
                case 10: { var rest = HammerFind("HammerToy Table"); if (rest != null) try { magnet?.ReMagnetAndParent(rest); } catch { } break; }
                case 11:
                {
                    // (not out of your hand: you are the one holding it after you won)
                    if (ToyHeldByYou()) { Plugin.Log.LogInfo("[hammer] her take ignored: the hammer is yours this round"); break; }
                    var hand = mitaBody != null ? Util.FindDeep(mitaBody, "RightItem") : null;
                    if (hand != null) try { magnet?.ReMagnetAndParent(hand); } catch { }
                    break;
                }
                case 12:
                    // Her press counts only while a round is on and nobody has won it yet. Her clips carry this event
                    // late too (after you already won): taken then, it bopped you for a round you won, took the hammer
                    // out of your hand (the hammer went missing) and ran the hearts past zero (IndexOutOfRange).
                    if (hammerStage != 2 || HammerCueOn()) { Plugin.Log.LogInfo($"[hammer] her late press ignored (stage {hammerStage})"); break; }
                    try { hb?.ButtonDownMita(); } catch (Exception e) { Plugin.Log.LogWarning("[hammer] her press: " + e.Message); }
                    break;
                case 23: try { mitaLook?.Activation(true); mitaLook?.LookOnPlayer(); } catch { } break;
            }
        }

        Transform HammerFind(string name) => hammerNow != null ? Util.FindDeep(hammerNow.transform, name) : null;
        const string HammerFile = "LocationDialogue Location7";

        List<Line> HammerLines(params (bool mita, int idx, string emo)[] ls)
        {
            var list = new List<Line>();
            foreach (var (m, idx, emo) in ls) { var t = LineText(HammerFile, idx); if (t != null) list.Add(new Line(m ? Who.Mita : Who.Player, t, m ? emo : null)); }
            return list;
        }

        bool BuildHammer()
        {
            var ours = KitchenTable();
            var pivot = new GameObject("PeaceHammer");
            SceneManager.MoveGameObjectToScene(pivot, ours.gameObject.scene);
            pivot.SetActive(false);
            pivot.transform.SetPositionAndRotation(hammerTemplate.transform.position, hammerTemplate.transform.rotation);
            var src = hammerTemplate.transform.GetChild(0);
            var copy = UnityEngine.Object.Instantiate(src.gameObject, pivot.transform);
            copy.transform.localPosition = src.localPosition;
            copy.transform.localRotation = src.localRotation;
            pivot.transform.SetPositionAndRotation(ours.position, ours.rotation);
            hammerNow = pivot;
            hb = copy.GetComponent<Location7_HammerButton>();
            if (hb == null) { UnityEngine.Object.Destroy(pivot); hammerNow = null; return false; }

            // the story's lines go (we say them), the game's own "who won" spots get stand-ins we watch
            foreach (var d in copy.GetComponentsInChildren<Dialogue_3DText>(true)) if (d != null) UnityEngine.Object.Destroy(d.gameObject);
            var holder = new GameObject("PeaceHammerCues");
            holder.transform.SetParent(pivot.transform, false);
            GameObject[] Cues(string n)
            {
                var a = new GameObject[3];
                for (int i = 0; i < 3; i++) { a[i] = new GameObject(n + " " + i); a[i].transform.SetParent(holder.transform, false); a[i].SetActive(false); }
                return a;
            }
            hammerYouWon = Cues("you won"); hammerSheWon = Cues("she won");
            hb.playerDialogueWin = new Il2CppReferenceArray<GameObject>(hammerYouWon);
            hb.mitaDialogueWin = new Il2CppReferenceArray<GameObject>(hammerSheWon);

            hammerToy = HammerFind("HammerToy");
            // her chair: ours, the one nearest her seat, pulled back a little from the table (the story's own pulled-out
            // chair is animated in its old scene's space and lands far away: it goes)
            var theirs = HammerFind("Kitchen Chair 2");
            if (theirs != null) UnityEngine.Object.Destroy(theirs.gameObject);
            var herSeat = HammerFind("Mita Position Sit");
            hammerChairOurs = null;
            var kitchen = ours.parent;
            if (herSeat != null && kitchen != null)
            {
                float best = 1.5f;
                for (int i = 0; i < kitchen.childCount; i++)
                {
                    var c = kitchen.GetChild(i);
                    if (!c.name.StartsWith("Kitchen Chair")) continue;
                    float d = (c.position - herSeat.position).magnitude;
                    if (d < best) { best = d; hammerChairOurs = c; }
                }
                if (hammerChairOurs != null)
                {
                    hammerChairAt = hammerChairOurs.position;
                    var away = hammerChairOurs.position - ours.position; away.y = 0;
                    hammerChairOurs.position += away.normalized * 0.22f;
                }
            }
            EnsureMitaEvents();
            pivot.SetActive(true);
            Plugin.Log.LogInfo($"[hammer] set up at our table: button {HammerFind("Button")?.position}, her seat {HammerFind("Mita Position Sit")?.position}, toy {hammerToy != null}, her chair {hammerChairOurs?.name}");
            return true;
        }

        // ---- your chair ----
        // The story's sit put you half a metre beside the nearest chair of this kitchen, and the game's own poses 0.3 m: in
        // the air at the corner of the table. The sit comes over to where the game has you, and that chair goes under it.
        Transform hammerYourChair;
        Vector3 hammerYourChairAt;
        void SeatYou(Transform sitAnchor)
        {
            var kitchen = hammerChairOurs != null ? hammerChairOurs.parent : null;
            if (kitchen == null) return;
            var place = sitAnchor.position + new Vector3(-0.35f, 0f, 0.22f);   // (your hips in the game's poses)
            float best = 1.2f;
            hammerYourChair = null;
            for (int i = 0; i < kitchen.childCount; i++)
            {
                var c = kitchen.GetChild(i);
                if (!c.name.StartsWith("Kitchen Chair") || c == hammerChairOurs) continue;
                var d = c.position - place; d.y = 0;
                if (d.magnitude < best) { best = d.magnitude; hammerYourChair = c; }
            }
            if (hammerYourChair == null) return;
            hammerYourChairAt = hammerYourChair.position;
            hammerYourChair.position = new Vector3(place.x, hammerYourChairAt.y, place.z);
            sitAnchor.position += new Vector3(-0.26f, 0f, -0.09f);
            Plugin.Log.LogInfo($"[hammer] your chair {hammerYourChair.name} from {hammerYourChairAt} to {hammerYourChair.position}");
        }

        // ---- the game ----

        void StartHammer()
        {
            if (!HammerReady) { Plugin.Log.LogWarning("[hammer] not ready"); return; }
            Did("hammer");
            KeepAmbient();
            EndRoutine();
            StopFollow(false);
            hammerStage = 1;
            hammerSitAsked = false;
            hammerToyShowAt = Time.time + 9f;   // (she sits down a few seconds after the fade)
            hammerToyFarSince = -1f;
            hammerToyBadSince = -1f;
            fadeTarget = 1f;
            afterFade = () =>
            {
                ClearLeftoverText();
                ShowRoom("Kitchen");
                if (!BuildHammer()) { EndHammerNow(); fadeTarget = 0f; return; }
                // you: sat down at the table (the story's own sit); her: on her seat, taking the hammer and sitting
                var seat = HammerFind("Mita Position Sit");
                if (seat != null)
                {
                    PoseMitaUpright(seat.position, seat.forward);
                    try { mitaLook?.Activation(false); } catch { }
                }
                // (the sit keeps the way you were facing: turned to her side of the table first)
                if (pm != null && seat != null) MovePlayer(pm.transform.position, seat.position);
                // (your sit is played from its anchor, which came over turned away from her: it faces her seat now)
                var sitAnchor = HammerFind("AnimationPlayer Sit");
                if (sitAnchor != null && seat != null) SeatYou(sitAnchor);
                if (sitAnchor != null && seat != null)
                {
                    var to = seat.position - sitAnchor.position; to.y = 0;
                    var was = sitAnchor.forward; was.y = 0;
                    Plugin.Log.LogInfo($"[hammer] your sit anchor at {sitAnchor.position} faced {Vector3.SignedAngle(to, was, Vector3.up):0}° off her seat");
                    if (to.sqrMagnitude > 0.01f && DevHammerFaceHer) sitAnchor.rotation = Quaternion.LookRotation(to.normalized, Vector3.up);
                }
                try { HammerFind("AnimationPlayer Sit")?.GetComponent<ObjectAnimationPlayer>()?.AnimationPlay(); } catch (Exception e) { Plugin.Log.LogWarning("[hammer] sit: " + e.Message); }
                try { HammerFind("AnimationMita Sit")?.GetComponent<Time_Events>()?.YieldRestart(); } catch (Exception e) { Plugin.Log.LogWarning("[hammer] her sit: " + e.Message); }
                fadeTarget = 0f;
                hammerSeatLogged = false;
                // (the sit turns you on past her: all through her explaining you looked at the fridge, 45 degrees off her)
                After(2.5f, () => { if (hammerStage == 1) { hammerView = true; StageView(() => HeadPoint + Vector3.down * 0.15f); } });
                After(4.5f, HammerIntro);
            };
        }

        // "Next clips" wait in line, and what her roaming's stop asks for (its closing clip, her standing idle) was in it before her
        // sit: she sat down 7 s late, or shot up from her chair in the middle of the talk. Until she sits nothing else is
        // taken, and the sit is cut to straight away (the screen is dark).
        bool hammerSitAsked;
        public bool HammerTakesClip(Animator_FunctionsOverride who, AnimationClip clip)
        {
            if (hammerStage != 1 || hammerSitAsked || who == null || mitaAnim == null || who.Pointer != mitaAnim.Pointer) return false;
            if (clip.name == "Mita TakeHumerAndSit")
            {
                hammerSitAsked = true;
                CutToSit(clip, Time.time + 1.2f);
            }
            Plugin.Log.LogInfo($"[hammer] {clip.name} asked for before she sits: {(hammerSitAsked ? "cut to" : "refused")}");
            return true;
        }

        // cut to, and looked after for a second: a clip that had been on its way
        // in (her roaming's closing one, 8 s long) took over from it
        [HideFromIl2Cpp] void CutToSit(AnimationClip clip, float until)
        {
            void Cut()
            {
                mitaAnim.ResetOrder();
                mitaAnim.AnimationClipSimple(clip);
            }
            void Watch()
            {
                if (hammerStage != 1 || Time.time > until || mitaAnim == null) return;
                try
                {
                    var an = mitaBody != null ? mitaBody.GetComponent<Animator>() : null;
                    string other = null;
                    if (an != null)
                    {
                        if (an.IsInTransition(0)) { foreach (var ci in an.GetNextAnimatorClipInfo(0)) if (ci.clip != null && ci.clip.name != clip.name) other = ci.clip.name; }
                        else foreach (var ci in an.GetCurrentAnimatorClipInfo(0)) if (ci.clip != null && ci.clip.name != clip.name) other = ci.clip.name;
                    }
                    if (other != null) { Plugin.Log.LogInfo($"[hammer] {other} came in over her sit: cut back"); Cut(); }
                }
                catch (Exception e) { Plugin.Log.LogWarning("[hammer] sit watch: " + e.Message); return; }
                After(0.1f, Watch);
            }
            Cut();
            After(0.1f, Watch);
        }

        // Her sit clip carries her hips off her feet's spot, and every clip after it (idle, the button) a little elsewhere:
        // while she sits, her hips stay over the chair she pulled out (called every frame from KeepPose). Set once, half way
        // down, she ended up 0.2 m beside it. Standing (the bop, getting up) she is left alone: her hips' height tells.
        bool hammerSeatLogged;
        void KeepOnHammerChair()
        {
            if (hammerStage < 1 || hammerStage > 3 || !posed || poseHips == null || hammerChairOurs == null) return;
            float down = Mathf.InverseLerp(0.92f, 0.66f, poseHips.position.y - posePos.y);
            if (down <= 0f) return;
            var d = hammerChairOurs.position - poseHips.position; d.y = 0;
            const float free = 0.03f;   // (she may lean a little)
            float off = d.magnitude;
            if (off > free && off < 1.6f)
            {
                var step = d * ((off - free) / off) * (1f - Mathf.Exp(-Time.deltaTime * 8f * down));
                posePos += step;
                mitaBody.position += step;
            }
            if (!hammerSeatLogged && down >= 1f && off < 0.06f)
            {
                hammerSeatLogged = true;
                Plugin.Log.LogInfo($"[hammer] she sits: hips {poseHips.position}, the chair {hammerChairOurs.position}, {off:0.00} m apart");
            }
        }

        bool hammerView;   // (your eyes held on her until the game takes over)
        void HammerIntro()
        {
            if (hammerStage != 1) return;
            try { mitaLook?.Activation(true); mitaLook?.LookOnPlayer(); } catch { }
            var lines = HammerLines((true, 363, "smile"), (true, 364, "smile"));
            lines.AddRange(HammerLines((true, 387, "smile")));
            Play(lines, () =>
            {
                try { HammerFind("AnimationMita ShowButton")?.GetComponent<Time_Events>()?.YieldRestart(); } catch { }
                if (!hammerExplained)
                {
                    hammerExplained = true;
                    // how it goes (the first time)
                    var how = HammerLines((true, 392, null), (true, 393, "smile"), (true, 394, null), (true, 395, null), (true, 396, null),
                                          (true, 397, null), (true, 398, null), (true, 399, "smile"), (false, 401, null), (true, 403, "smile"), (true, 404, "smile"));
                    After(1.5f, () => Play(how, HammerFirstRound));
                }
                else After(1.5f, HammerFirstRound);
            });
        }

        void HammerFirstRound()
        {
            if (hammerStage != 1) return;
            try { HammerFind("AnimationMita OnButton")?.GetComponent<Time_Events>()?.YieldRestart(); } catch { }
            var anims = HammerFind("Анимации игры");
            if (anims != null) anims.gameObject.SetActive(true);
            HammerRound();
        }

        void HammerRound()
        {
            // (the hammer back on the table between rounds, wherever the last one left it)
            if (!ToyHeldByYou()) HammerToTable();
            hammerStage = 2;
            hammerAutoPressed = false;
            try { mitaLook?.Activation(false); } catch { }
            try { hb.PlayGame(); } catch (Exception e) { Plugin.Log.LogWarning("[hammer] round: " + e.Message); }
            Plugin.Log.LogInfo($"[hammer] a round: you {hb.hpPlayer}, her {hb.hpMita}");
        }

        void TickHammer()
        {
            if (hammerView && hammerStage != 1) { hammerView = false; StageView(null); }
            if (hammerStage == 0 || hammerNow == null) return;
            KeepHammerToy();
            // (the game switches a cue on and waits while it stays on - the story's lines playing: off once ours are said)
            if (hammerStage == 2)
                for (int i = 0; i < 3; i++)
                {
                    if (hammerYouWon[i].activeSelf) { HammerAfterHit(true, i, hammerYouWon[i]); break; }
                    if (hammerSheWon[i].activeSelf) { HammerAfterHit(false, i, hammerSheWon[i]); break; }
                }
            if (DevHammerAuto && hammerStage == 2 && hb.imgCanButton != null && hb.imgCanButton.gameObject.activeInHierarchy && !hammerAutoPressed)
            {
                hammerAutoPressed = true;
                After(Random.Range(0.1f, 0.5f), () => { try { hb.KeyButtonPlayer(); } catch { } });
            }
            if (!hb.canButtonDown && hammerStage != 2) hammerAutoPressed = false;
            // (you won: soft or hard - the auto test goes soft)
            if (DevHammerAuto && Time.time > hammerAutoKickAt)
            {
                var soft = HammerFind("3D HintKey Soft");
                if (soft != null && soft.gameObject.activeInHierarchy)
                {
                    hammerAutoKickAt = Time.time + 6f;
                    After(1.2f, () => { try { soft.GetComponent<Interface_KeyHint_Key>()?.eventKeyDown?.Invoke(); } catch { } });
                }
            }
        }

        float hammerAutoKickAt;

        // ---- the toy hammer: always somewhere you can see it ----
        // It goes table -> her hand -> table, or table -> your hand -> table; the moves come from the borrowed clips'
        // events and the game's own calls, and when one of them is missed (or arrives late) it stayed in a hand that
        // put it down long ago or hung on nothing. Checked every frame of the game: switched on once she has sat down,
        // and put back on the table when it has been anywhere else for a moment.
        float hammerToyBadSince = -1f, hammerToyShowAt;

        bool HammerCueOn()
        {
            if (hammerYouWon == null || hammerSheWon == null) return false;
            for (int i = 0; i < 3; i++) if ((hammerYouWon[i] != null && hammerYouWon[i].activeSelf) || (hammerSheWon[i] != null && hammerSheWon[i].activeSelf)) return true;
            return false;
        }

        bool ToyHeldByYou()
        {
            if (hammerToy == null || pm == null) return false;
            if ((hammerNow != null && hammerToy.IsChildOf(hammerNow.transform)) || (mitaBody != null && hammerToy.IsChildOf(mitaBody))) return false;
            var r = hammerToy.root;
            if (r == pm.transform.root) return true;
            if (pm.mainCamera != null && r == pm.mainCamera.root) return true;
            var cam = Camera.main;
            return cam != null && r == cam.transform.root;
        }

        bool ToyHeldByHer() => hammerToy != null && mitaBody != null && hammerToy.IsChildOf(mitaBody);

        void HammerToTable()
        {
            if (hammerToy == null) return;
            var rest = HammerFind("HammerToy Table");
            if (rest == null) return;
            if (!hammerToy.gameObject.activeSelf) hammerToy.gameObject.SetActive(true);
            var magnet = hammerToy.GetComponent<Transform_Magnet>();
            try { magnet?.ReMagnetAndParent(rest); } catch { }
            if (magnet == null) { hammerToy.SetParent(rest, false); hammerToy.localPosition = Vector3.zero; hammerToy.localRotation = Quaternion.identity; }
            // (the magnet glides it over: if it didn't get there, put it there)
            var toy = hammerToy;
            After(1.2f, () =>
            {
                if (toy == null || rest == null || hammerToy != toy || ToyHeldByYou() || ToyHeldByHer()) return;
                if ((toy.position - rest.position).magnitude > 0.35f)
                {
                    try { if (magnet != null) magnet.active = false; } catch { }
                    toy.SetParent(rest, false); toy.localPosition = Vector3.zero; toy.localRotation = Quaternion.identity;
                    Plugin.Log.LogInfo("[hammer] toy put on the table by hand");
                }
            });
        }

        float hammerToyFarSince = -1f;

        // on its place on the table at once
        void PutToyDown()
        {
            var rest = HammerFind("HammerToy Table");
            if (rest == null || hammerToy == null) return;
            var was = hammerToy.position;
            try { var m = hammerToy.GetComponent<Transform_Magnet>(); if (m != null) m.active = false; } catch { }
            hammerToy.SetParent(rest, false);
            hammerToy.localPosition = Vector3.zero;
            hammerToy.localRotation = Quaternion.identity;
            Plugin.Log.LogInfo($"[hammer] toy was at {was}: on the table");
        }

        void KeepHammerToy()
        {
            if (hammerToy == null) { hammerToy = HammerFind("HammerToy"); if (hammerToy == null) return; }
            // (the game switches it on when she sits down; if that call never came, it comes out anyway)
            if (!hammerToy.gameObject.activeSelf)
            {
                if (Time.time > hammerToyShowAt) { Plugin.Log.LogInfo("[hammer] toy was still off: on the table"); HammerToTable(); }
                return;
            }
            var table = KitchenTable();
            bool held = ToyHeldByYou() || ToyHeldByHer();
            bool inGame = hammerToy.parent != null && hammerToy.IsChildOf(hammerNow.transform);
            bool far = table != null && (hammerToy.position - table.position).magnitude > 2.6f;
            // (it comes over from its old scene far outside the house: straight onto the table, not after 3 s of being gone)
            if (far && !held)
            {
                if (hammerToyFarSince < 0f) hammerToyFarSince = Time.time;
                else if (Time.time - hammerToyFarSince > 0.15f) { hammerToyFarSince = -1f; PutToyDown(); return; }
            }
            else hammerToyFarSince = -1f;
            bool bad = !hammerToy.gameObject.activeInHierarchy || (!held && !inGame) || far;
            if (!bad) { hammerToyBadSince = -1f; return; }
            if (hammerToyBadSince < 0f) { hammerToyBadSince = Time.time; return; }
            if (Time.time - hammerToyBadSince < 3f) return;
            Plugin.Log.LogWarning($"[hammer] toy lost (parent {(hammerToy.parent != null ? Util.PathOf(hammerToy.parent) : "-")}, at {hammerToy.position}): back on the table");
            hammerToyBadSince = -1f;
            HammerToTable();
        }

        public static bool DevHammerAuto;
        public static bool DevHammerFaceHer = true;   // dev: `hammer face off` keeps the sit anchor as it came
        bool hammerAutoPressed;

        // after a bop: what the story says there (by who won and how many times), then the next round or the end
        void HammerAfterHit(bool youWon, int i, GameObject cue)
        {
            hammerStage = 3;
            Plugin.Log.LogInfo($"[hammer] {(youWon ? "you" : "she")} won round: you {hb.hpPlayer}, her {hb.hpMita} (#{i})");
            List<Line> lines = youWon
                ? (i == 0 ? HammerLines((true, 427, "surprise"), (true, 428, "smile"), (true, 429, "discontent"))
                  : i == 1 ? HammerLines((true, 432, "surprise"), (false, 433, null), (true, 434, "smile"), (true, 435, "sad"))
                  : HammerLines((false, 438, null), (true, 439, "shy"), (true, 440, "smile"), (true, 441, "smile")))
                : (i == 0 ? HammerLines((false, 407, null), (false, 408, null), (true, 409, "surprise"), (false, 410, null), (true, 411, "smile"))
                  : i == 1 ? HammerLines((false, 414, null), (false, 415, null), (true, 416, "smile"), (true, 417, "smile"))
                  : HammerLines((false, 420, null), (true, 421, "smile"), (true, 422, "smile"), (true, 423, "smile"), (true, 424, "smile")));
            AddAff(youWon ? 1 : 2);
            bool last = i >= 2;
            try { mitaLook?.Activation(true); mitaLook?.LookOnPlayer(); } catch { }
            After(1.4f, () => Play(lines, () => { cue.SetActive(false); if (last) EndHammer(); else HammerRound(); }));
        }

        void EndHammer()
        {
            hammerStage = 4;
            if (!ToyHeldByYou()) HammerToTable();
            var lines = HammerLines((false, 444, null), (true, 445, "smile"), (true, 446, "smile"));
            Play(lines, () =>
            {
                var end = HammerFind("Анимации конечные");
                if (end != null) end.gameObject.SetActive(true);
                try { HammerFind("AnimationPlayer StandUp")?.GetComponent<ObjectAnimationPlayer>()?.AnimationPlay(); } catch { }
                try { HammerFind("AnimationMita Standup")?.GetComponent<Time_Events>()?.YieldRestart(); } catch { }
                After(2.5f, () =>
                {
                    fadeTarget = 1f;
                    afterFade = () => { ClearLeftoverText(); EndHammerNow(); fadeTarget = 0f; };
                });
            });
        }

        // (screen black) everything back
        void EndHammerNow()
        {
            // (the toy too, wherever it is: left in her hand it went on with her through the house)
            if (hammerToy != null && (hammerNow == null || !hammerToy.IsChildOf(hammerNow.transform))) UnityEngine.Object.Destroy(hammerToy.gameObject);
            // (your stand-up plays from the setup about to go: destroyed mid-clip it left you in the animation for good -
            // the view wouldn't turn and her menu never came back, as it waits for your animation to end)
            try { if (pm != null && pm.animationRun) pm.AnimationStopFull(); } catch (Exception e) { Plugin.Log.LogWarning("[hammer] stand up: " + e.Message); }
            if (pm != null && mitaBody != null) try { MovePlayer(pm.transform.position, mitaBody.position); } catch { }
            if (hammerNow != null) UnityEngine.Object.Destroy(hammerNow);
            hammerNow = null; hb = null; hammerToy = null;
            RestoreAmbient();
            if (hammerChairOurs != null) hammerChairOurs.position = hammerChairAt;
            hammerChairOurs = null;
            if (hammerYourChair != null) hammerYourChair.position = hammerYourChairAt;
            hammerYourChair = null;
            if (posed && mitaBody != null && pm != null)
            {
                var at = mitaBody.position;
                // (she stood up from the table right into you once, 0.3 m away: a step back first)
                var away = at - pm.transform.position; away.y = 0;
                if (away.magnitude < 0.9f) at = pm.transform.position + (away.sqrMagnitude > 0.0001f ? away.normalized : pm.transform.forward) * 1.0f;
                if (NavMesh.SamplePosition(at, out var hit, 1.5f, -1)) at = hit.position;
                ReleasePose(at, pm.transform.position);
            }
            SetIdle(skin != null && !skin.OwnAnimator ? skin.IdleClip : null);
            try { mitaLook?.Activation(true); } catch { }
            hammerStage = 0;
            Plugin.Log.LogInfo("[hammer] over");
        }

        public void DevHammer(string what)
        {
            var sp = what.Split(' ');
            switch (sp[0])
            {
                case "start": StartHammer(); break;
                case "auto": DevHammerAuto = sp.Length < 2 || sp[1] != "off"; break;
                case "face": DevHammerFaceHer = sp.Length < 2 || sp[1] != "off"; break;
                case "press": try { hb?.KeyButtonPlayer(); } catch (Exception e) { Plugin.Log.LogWarning("[hammer] " + e.Message); } break;
                case "state":
                    if (hb == null) { Plugin.Log.LogInfo($"[hammer] no game (template {hammerTemplate != null})"); break; }
                    Plugin.Log.LogInfo($"[hammer] stage {hammerStage} you {hb.hpPlayer} her {hb.hpMita} can {hb.canButtonDown} timer {hb.timeTimer}/{hb.timeTimerMili:0.0} reaction {hb.reactionTimeMita:0.00} " +
                                       $"want {hb.playerWantButtonDown}/{hb.playerWantButtonDownBed} started {hb.timeStartPlay:0.0} youWin {hb.timePlayerWin:0.0} herWin {hb.timeMitaWin:0.0} dlg {hb.playerDialogueActive}/{hb.MitaDialogueActive}");
                    break;
                case "lines":   // hammer lines <from> <to>: the story's lines there, to check the numbering
                    for (int i = int.Parse(sp[1]); i <= int.Parse(sp[2]); i++) Plugin.Log.LogInfo($"[hammer] line {i}: {LineText(HammerFile, i)}");
                    break;
            }
        }
    }
}
