using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace MiSidePeaceMode
{
    // What an AI answer can do besides words (2026-12): a face and a gesture for each sentence, all of her own motions,
    // and - when you asked for it or said yes - one thing to do together: [do:hug]. The things offered to the model are
    // the ones her menu would let you pick right now, so it can't open what is still locked.
    public partial class PeaceDirector
    {
        // tag -> face, motion (either may be missing)
        static readonly Dictionary<string, (string emo, string act)> ChatTags = new Dictionary<string, (string, string)>
        {
            ["nod"] = (null, "@nod"), ["shake"] = (null, "@shake"), ["tilt"] = (null, "@tilt"), ["wave"] = (null, "@wave"),
            ["explain"] = (null, "@explain"), ["lookaway"] = (null, "@lookaway"), ["shrug"] = (null, "@shrug"),
            ["cheer"] = ("smileteeth", "@cheer2"), ["like"] = ("smile", "@cheer1"), ["happy"] = ("smileteeth", "@cheer2"),
            ["excited"] = ("smileteeth", "@cheer3"), ["jump"] = ("smileteeth", "@cheer4"), ["laugh"] = ("smileteeth", "@laugh"),
            ["wink"] = ("smiletonque", "@tease"), ["tease"] = ("smiletonque", "@tease"), ["think"] = ("quest", "@think"),
            ["moved"] = ("smile", "@moved"), ["relief"] = ("smile", "@relief"), ["yawn"] = ("halfsleep", "@yawn"), ["sleepy"] = ("halfsleep", "@yawn"),
            ["pout"] = ("discontent", "@pout"), ["scared"] = ("fear", "@scared"), ["fear"] = ("fear", "@scared"),
            ["surprise"] = ("surprise", "@surprise"), ["surprised"] = ("surprise", "@surprise"), ["sad"] = ("sad", "@sad"), ["angry"] = ("angry", "@angry"),
            ["shy"] = ("shy", null),
        };
        const string ChatFaceList = " [smile] [smileteeth] [shy] [sad] [surprise] [angry] [discontent] [scared] [halfsleep] [quest] [arrogance] [smilestrange]";
        const string ChatMotionList = " [nod] [shake] [tilt] [wave] [explain] [lookaway] [shrug] [think] [laugh] [wink] [pout] [yawn] [moved] [relief] [like] [happy] [excited] [jump]";

        static readonly Dictionary<string, string> ChatEventNames = new Dictionary<string, string>
        {
            ["hug"] = "hug the player", ["pat"] = "let the player pat your head", ["walk"] = "walk around the house with the player", ["stay"] = "stop following and wait here",
            ["rps"] = "rock-paper-scissors", ["cham"] = "look-away game", ["hide"] = "hide and seek", ["words"] = "word chain", ["riddle"] = "riddles",
            ["cards"] = "card game", ["tvgame"] = "video game on the TV", ["dance"] = "dance battle", ["hammer"] = "hammer game",
            ["photo"] = "take a photo together", ["window"] = "look out of the window together", ["music"] = "listen to music together",
            ["lap"] = "let the player rest on your lap", ["song"] = "sing a song", ["heart"] = "tell what is in your heart",
            ["tv"] = "watch TV on the sofa", ["read"] = "read on the sofa", ["rest"] = "rest on the sofa",
            ["cook"] = "cook together", ["meal"] = "eat together", ["sleep"] = "go to bed", ["special"] = "your own special thing", ["present"] = "give the player your present",
        };

        // what she may start right now (the menu's own conditions)
        List<(string id, Action go)> ChatEvents()
        {
            var list = new List<(string id, Action go)>();
            if (activity == MitaActivity.Sleeping || cooking || GameRunning || tvGame || lounging) return list;
            if (following) list.Add(("stay", () => StopFollow(true)));
            if (Cold) return list;
            list.Add(("hug", DoHug)); list.Add(("pat", DoPat));
            if (activity == MitaActivity.Free) list.AddRange(OpenProposals().Where(p => p.id != "talk"));
            list.Add(("cards", () => StartStoryGame(true))); list.Add(("tvgame", () => StartStoryGame(false)));
            if (MealTime() && S.LastMeal != MealKey()) list.Add(("meal", DoMeal));
            if (S.Affection >= 20) list.Add(("music", DoMusic));
            if (S.Affection >= 30) list.Add(("lap", DoLap));
            if (S.Affection >= 45) list.Add(("song", DoSong));
            if (S.Affection >= 70) list.Add(("heart", DoHeart));
            return list.Where(e => ChatEventNames.ContainsKey(e.id)).GroupBy(e => e.id).Select(g => g.First()).ToList();
        }

        string ChatEventPrompt()
        {
            var open = ChatEvents();
            if (open.Count == 0) return "";
            return Loc.T("- 플레이어가 부탁했거나 네 제안에 좋다고 했을 때만, 대답 맨 끝에 아래 중 하나를 붙이면 그 일을 정말로 시작한다. 먼저 하자고 할 때는 붙이지 말고 말로만 물어본다:")
                 + " " + string.Join(", ", open.Select(e => $"[do:{e.id}] = {(e.id == "special" ? Loc.T(Pn.SpecialName) : ChatEventNames[e.id])}"));
        }

        string chatEvent;   // what this answer starts once she has said it

        static readonly Regex ChatTagRx = new Regex(@"\[\s*(do\s*[:：]\s*)?([a-zA-Z0-9_]+)\s*\]");

        // "[smile] 첫 문장. [laugh] 둘째 문장! [do:hug]" -> lines, each with its own face and gesture
        List<Line> ChatTaggedLines(string t, out string clean)
        {
            var lines = new List<Line>();
            string emo = "smile", act = null;
            chatEvent = null;
            int at = 0;
            var kept = new List<string>();
            void Words(string s)
            {
                s = s.Trim().Trim('"', '“', '”', '\'').Trim();
                s = Regex.Replace(s, @"\[[^\]]{0,40}\]", "").Trim();   // (a tag of its own making)
                if (s.Length == 0) return;
                kept.Add(s);
                // sentences, joined while they stay short
                var cur = "";
                void Flush() { if (cur.Length == 0) return; lines.Add(new Line(Who.Mita, cur, emo, act)); act = null; cur = ""; }
                foreach (Match m in Regex.Matches(s, @"[^.!?…~]+[.!?…~]*"))
                {
                    var p = m.Value.Trim();
                    if (p.Length == 0) continue;
                    if (cur.Length > 0 && cur.Length + p.Length > 38) Flush();
                    cur = cur.Length == 0 ? p : cur + " " + p;
                }
                Flush();
                if (lines.Count == 0) lines.Add(new Line(Who.Mita, s, emo, act));
            }
            foreach (Match m in ChatTagRx.Matches(t))
            {
                Words(t.Substring(at, m.Index - at));
                at = m.Index + m.Length;
                var tag = m.Groups[2].Value.ToLowerInvariant();
                bool isDo = m.Groups[1].Length > 0;
                if (!isDo && ChatTags.TryGetValue(tag, out var c)) { if (c.emo != null) emo = c.emo; if (c.act != null) act = c.act; kept.Add($"[{tag}]"); }
                else if (!isDo && ChatEmotions.Contains(tag)) { emo = tag; kept.Add($"[{tag}]"); }
                else if (ChatEventNames.ContainsKey(tag)) { chatEvent = tag; kept.Add($"[do:{tag}]"); }
            }
            Words(t.Substring(at));
            if (lines.Count == 0) { lines.Add(new Line(Who.Mita, "…", emo, act)); kept.Add("…"); }
            if (lines.Count > 5) lines = lines.Take(5).ToList();
            clean = string.Join(" ", kept);
            return lines;
        }

        // she has said it: the box closes and it begins
        void RunChatEvent(string id)
        {
            if (id == null || !chatOpen) return;
            var ev = ChatEvents().FirstOrDefault(e => e.id == id);
            if (ev.go == null) { Plugin.Log.LogInfo($"[chat] wanted to start {id}: not open now"); return; }
            Plugin.Log.LogInfo($"[chat] starts {id}");
            CloseChat();
            After(0.3f, () => { if (!busy || id == "stay") ev.go(); else After(1.5f, ev.go); });
        }

        // dev: an answer as if the model had given it
        public void DevChatAnswer(string answer)
        {
            LoadChat();
            if (!chatOpen) { chatOpen = true; BeginInteraction(); HoldControls(true); }
            var lines = ChatLines(answer, out var clean);
            foreach (var l in lines) Plugin.Log.LogInfo($"[chat] line emo={l.emo} act={l.clip} '{l.text}'");
            Plugin.Log.LogInfo($"[chat] kept: {clean} | event {chatEvent ?? "-"} | open: {string.Join(" ", ChatEvents().Select(e => e.id))}");
            var ev = chatEvent;
            Play(lines, () => RunChatEvent(ev));
        }
    }
}
