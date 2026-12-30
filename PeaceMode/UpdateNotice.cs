using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.UI;

namespace MiSidePeaceMode
{
    // "A new version is out": one question to GitHub per game start (the public repo's latest release), off the game's
    // thread, and a card in the main menu when it is newer than this one: what changed in a few words, and
    // download (opens the release page in the browser) / later / skip this version. Nothing is ever downloaded or
    // installed by the mod. Without internet nothing happens at all. Off in Settings > 새 버전 알림.
    //
    // The few words come from a hidden block in the release's text (tools/make_release.py prints the form):
    //   <!-- ingame
    //   ko: 첫째 | 둘째
    //   en: first | second
    //   -->
    public static class UpdateNotice
    {
        const string Api = "https://api.github.com/repos/O3O-2022/MiSide-PeaceMode/releases/latest";
        // (always this page, never an address out of the answer)
        const string Page = "https://github.com/O3O-2022/MiSide-PeaceMode/releases/latest";

        class Release { public Version Version; public string Body; }

        static bool asked, dismissed;
        static volatile Release found;   // written by the worker, read by the menu

        static GameObject root;
        static CanvasGroup group;
        static float shown;
        static GameObject mainList;      // the main menu's own list: the card is only up together with it
        static readonly List<(RectTransform rt, Image bg, Color rest, Action act)> buttons = new List<(RectTransform, Image, Color, Action)>();

        public static bool Up => root != null && shown > 0.5f;

        // a menu came up
        public static void MenuStarted(GameObject list)
        {
            Close();
            mainList = list;
            if (asked || !PeaceMode.UpdateCheck.Value) return;
            asked = true;
            Ask(Api, Plugin.Version);
        }

        static void Ask(string url, string mine)
        {
            Task.Run(async () =>
            {
                try
                {
                    using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(10), MaxResponseContentBufferSize = 1 << 20 };
                    http.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", "MiSidePeaceMode");   // (GitHub wants one)
                    http.DefaultRequestHeaders.TryAddWithoutValidation("Accept", "application/vnd.github+json");
                    Take(await http.GetStringAsync(url).ConfigureAwait(false), mine);
                }
                catch (Exception e) { Plugin.Log.LogInfo("[update] could not ask: " + (e.InnerException ?? e).Message); }
            });
        }

        static void Take(string json, string mine)
        {
            using var doc = JsonDocument.Parse(json);
            var tag = doc.RootElement.GetProperty("tag_name").GetString();
            var body = doc.RootElement.TryGetProperty("body", out var b) && b.ValueKind == JsonValueKind.String ? b.GetString() : "";
            if (!Version.TryParse((tag ?? "").TrimStart('v', 'V'), out var v) || !Version.TryParse(mine, out var me)) { Plugin.Log.LogInfo("[update] odd version"); return; }
            Plugin.Log.LogInfo($"[update] latest {v}, this is {me}");
            if (v > me) found = new Release { Version = v, Body = body };
        }

        // the changes in the mod's language (else English): at most three, plain text
        static List<string> Changes(string body)
        {
            var list = new List<string>();
            var block = Regex.Match(body ?? "", @"<!--\s*ingame\s*\n(.*?)-->", RegexOptions.Singleline);
            if (!block.Success) return list;
            string Line(string lang)
            {
                var m = Regex.Match(block.Groups[1].Value, @"^\s*" + lang + @"\s*:\s*(.+?)\s*$", RegexOptions.Multiline);
                return m.Success ? m.Groups[1].Value : null;
            }
            foreach (var part in (Line(Loc.Lang) ?? Line("en") ?? "").Split('|'))
            {
                var s = part.Replace("<", "").Replace(">", "").Trim();
                if (s.Length == 0 || list.Count >= 3) continue;
                list.Add(s.Length > 110 ? s.Substring(0, 109).TrimEnd() + "…" : s);
            }
            return list;
        }

        // from Menu.Update
        public static void Tick()
        {
            var r = found;
            if (r == null || dismissed) return;
            if (!PeaceMode.UpdateCheck.Value || PeaceMode.SkippedVersion.Value == r.Version.ToString()) { Close(); return; }
            bool want = mainList != null && mainList.activeInHierarchy && !PeaceMode.Launching;
            if (root == null)
            {
                if (!want) return;
                Build(r);
            }
            shown = Mathf.MoveTowards(shown, want ? 1f : 0f, Time.unscaledDeltaTime / 0.25f);
            group.alpha = PeaceFx.Out(shown);
            if (shown < 1f) return;
            var mouse = Input.mousePosition;
            for (int i = 0; i < buttons.Count; i++)
            {
                var b = buttons[i];
                bool over = Over(i, mouse);
                b.bg.color = over ? Color.Lerp(b.rest, Color.white, 0.25f) : b.rest;
                if (over && Input.GetMouseButtonDown(0)) { b.act(); return; }
            }
        }

        static bool Over(int i, Vector2 screen) => RectTransformUtility.RectangleContainsScreenPoint(buttons[i].rt, screen, null);

        static void Close()
        {
            buttons.Clear();
            if (root != null) UnityEngine.Object.Destroy(root);
            root = null;
            group = null;
            shown = 0f;
        }

        // (something in the game's menu it can't live with: no card, rather than an error every frame)
        public static void Stop(Exception e) { Plugin.Log.LogWarning("[update] notice off: " + e); dismissed = true; try { Close(); } catch { } }

        static void Download()
        {
            Plugin.Log.LogInfo("[update] opening the download page");
            dismissed = true;
            Close();
            Application.OpenURL(Page);
        }

        static void Later()
        {
            Plugin.Log.LogInfo("[update] later");
            dismissed = true;   // (until the game is started again)
            Close();
        }

        static void Skip()
        {
            var v = found.Version.ToString();
            Plugin.Log.LogInfo("[update] skipping " + v);
            PeaceMode.SkippedVersion.Value = v;
            dismissed = true;
            Close();
        }

        // bottom right, over the version badge: clear of the menu's list and of her face
        static void Build(Release r)
        {
            const float W = 640f, Pad = 30f;
            var font = MenuBadge.MenuFont();
            root = MenuBadge.Canvas("PeaceModeUpdate", 50, out group);

            var card = PeaceSkin.Rect(root.transform, "Card");
            PeaceSkin.At(card, new Vector2(1, 0), new Vector2(1, 0), new Vector2(-MenuBadge.Edge, MenuBadge.Edge + MenuBadge.Height + 14f), new Vector2(W, 300));
            PeaceSkin.Fill(PeaceSkin.Box(card, "Shadow", PeaceSkin.Shadow, PeaceSkin.Glow).rectTransform, -20, -26, -20, -14);
            var body = PeaceSkin.Box(card, "Body", new Color(PeaceSkin.Panel.r, PeaceSkin.Panel.g, PeaceSkin.Panel.b, 0.95f));
            PeaceSkin.Fill(body.rectTransform);

            var title = PeaceSkin.Label(card, "Title", font, 30, PeaceSkin.Gold, TextAnchor.UpperLeft, true);
            title.text = Loc.Display(Loc.T("평화 모드 새 버전이 나왔어요"));
            PeaceSkin.At(title.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(Pad, -22), new Vector2(W - Pad * 2, 40));
            PeaceSkin.Fit(title, W - Pad * 2);
            var ver = PeaceSkin.Label(card, "Version", font, 22, PeaceSkin.Soft, TextAnchor.UpperLeft);
            ver.text = $"v{Plugin.Version}  >  v{r.Version}";
            PeaceSkin.At(ver.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(Pad, -66), new Vector2(W - Pad * 2, 30));

            float y = 108f;
            foreach (var c in Changes(r.Body))
            {
                var dot = PeaceSkin.Label(card, "Dot", font, 22, PeaceSkin.Pink, TextAnchor.UpperLeft);
                dot.text = "·";
                PeaceSkin.At(dot.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(Pad, -y), new Vector2(20, 28));
                var t = PeaceSkin.Label(card, "Change", font, 22, Color.white, TextAnchor.UpperLeft);
                t.horizontalOverflow = HorizontalWrapMode.Wrap;
                t.text = Loc.Display(c);
                PeaceSkin.At(t.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(Pad + 20, -y), new Vector2(W - Pad * 2 - 20, 28));
                float h = Mathf.Max(28f, t.preferredHeight);
                t.rectTransform.sizeDelta = new Vector2(W - Pad * 2 - 20, h);
                y += h + 8f;
            }
            y += 14f;

            const float Gap = 12f, H = 54f;
            float w = (W - Pad * 2 - Gap * 2) / 3f;
            void Button(int i, string ko, bool main, Action act)
            {
                var rest = main ? PeaceSkin.PinkA : new Color(1f, 1f, 1f, 0.14f);
                var bg = PeaceSkin.Box(card, "Button " + i, rest);
                PeaceSkin.At(bg.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(Pad + i * (w + Gap), -y), new Vector2(w, H));
                var t = PeaceSkin.Label(bg.transform, "Text", font, 24, Color.white, TextAnchor.MiddleCenter, main);
                PeaceSkin.Fill(t.rectTransform, 8, 0, 8, 0);
                t.text = Loc.Display(Loc.T(ko));
                PeaceSkin.Fit(t, w - 20f);
                buttons.Add((bg.rectTransform, bg, rest, act));
            }
            Button(0, "받으러 가기", true, Download);
            Button(1, "나중에", false, Later);
            Button(2, "이 버전 건너뛰기", false, Skip);
            y += H + 26f;
            card.sizeDelta = new Vector2(W, y);
            Plugin.Log.LogInfo($"[update] notice up: v{r.Version}, card {W:0}x{y:0}, language {Loc.Lang}");
        }

#if DEVTOOLS
        // update ask <my version> [url] : ask again as if this were an older version (an address that isn't there: no internet)
        // update json <file>            : take this answer instead
        // update click <0-2>            : a click in the middle of that button, by the same hit test
        // update lang <code> | state
        // update reset                  : forget "later" and "skip"
        public static void Dev(string arg)
        {
            var sp = arg.Split(new[] { ' ' }, 3);
            switch (sp[0])
            {
                case "reset": dismissed = false; found = null; PeaceMode.SkippedVersion.Value = ""; Close(); break;
                case "ask": Ask(sp.Length > 2 ? sp[2] : Api, sp[1]); break;
                case "json": Take(System.IO.File.ReadAllText(System.IO.Path.Combine(BepInEx.Paths.ConfigPath, sp[1])), Plugin.Version); break;
                case "click":
                {
                    int n = int.Parse(sp[1]);
                    if (n >= buttons.Count) { Plugin.Log.LogInfo("[update] no card to click"); break; }
                    var at = RectTransformUtility.WorldToScreenPoint(null, buttons[n].rt.TransformPoint(buttons[n].rt.rect.center));
                    for (int i = 0; i < buttons.Count; i++) if (Over(i, at)) { Plugin.Log.LogInfo($"[update] click at {at} hits button {i}"); buttons[i].act(); break; }
                    break;
                }
                case "lang": Loc.Init(sp[1]); MenuBadge.MenuStarted(mainList); Close(); break;   // the menu's cards in another language
                case "canvases":   // is the game's pointer drawn over the cards?
                    foreach (var c in UnityEngine.Object.FindObjectsOfType<Canvas>()) if (c.isRootCanvas) Plugin.Log.LogInfo($"[update] canvas {c.name} {c.renderMode} order {c.sortingOrder}");
                    Plugin.Log.LogInfo($"[update] cursor visible {Cursor.visible} lock {Cursor.lockState} at {Input.mousePosition}");
                    break;
                case "state": Plugin.Log.LogInfo($"[update] state: found {(found != null ? found.Version.ToString() : "-")} up {Up} dismissed {dismissed} skipped '{PeaceMode.SkippedVersion.Value}' check {PeaceMode.UpdateCheck.Value}"); break;
            }
        }
#endif
    }
}
