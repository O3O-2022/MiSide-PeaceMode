using System;
using UnityEngine;
using UnityEngine.UI;

namespace MiSidePeaceMode
{
    // "평화 모드 v1.1.9 적용됨" in the bottom right corner of the main menu: the sign that the mod is really running
    // (people wondered whether it had been installed at all) and which version it is.
    public static class MenuBadge
    {
        public const float Height = 46f, Edge = 28f;
        static GameObject root;
        static CanvasGroup group;
        static GameObject mainList;

        public static Font MenuFont()
        {
            if (GlobalGame.fontUse != null) return GlobalGame.fontUse;
            foreach (var t in UnityEngine.Object.FindObjectsOfType<Text>()) if (t.font != null) return t.font;
            return null;
        }

        // a canvas over the menu, laid out for 1920x1080, that takes no clicks away from it
        public static GameObject Canvas(string name, int order, out CanvasGroup group)
        {
            var go = new GameObject(name);
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = order;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            group = go.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            group.alpha = 0f;
            return go;
        }

        public static void MenuStarted(GameObject list)
        {
            mainList = list;
            if (root != null) UnityEngine.Object.Destroy(root);
            root = Canvas("PeaceModeBadge", 49, out group);
            var pill = PeaceSkin.Box(root.transform, "Pill", new Color(PeaceSkin.Panel.r, PeaceSkin.Panel.g, PeaceSkin.Panel.b, 0.78f));
            var text = PeaceSkin.Label(pill.transform, "Text", MenuFont(), 22, Color.white, TextAnchor.MiddleCenter);
            PeaceSkin.Fill(text.rectTransform);
            text.text = Loc.Display(Loc.F("평화 모드 v{0} 적용됨", Plugin.Version));
            PeaceSkin.At(pill.rectTransform, new Vector2(1, 0), new Vector2(1, 0), new Vector2(-Edge, Edge), new Vector2(PeaceSkin.Width(text, text.text) + 40f, Height));
            Plugin.Log.LogInfo($"[peace] menu badge: {text.text}");
        }

        // with the main list only: the other pages have things of their own there
        public static void Tick()
        {
            if (group == null) return;
            bool on = (mainList == null || mainList.activeInHierarchy) && !PeaceMode.Launching;
            group.alpha = Mathf.MoveTowards(group.alpha, on ? 1f : 0f, Time.unscaledDeltaTime / 0.25f);
        }
    }
}
