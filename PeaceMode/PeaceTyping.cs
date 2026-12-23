using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using UnityEngine;

namespace MiSidePeaceMode
{
    // The keys for our text box when the game's own input field takes none (Nexus, v1.1.3: the box opened, the field was
    // never focused, and typing for it from Input.inputString gave nothing either). What Unity hears is used; when it
    // hears nothing while keys do go down, the keys are read from Windows itself (only with the game in front).
    static class PeaceTyping
    {
        [DllImport("user32.dll")] static extern short GetAsyncKeyState(int vk);
        [DllImport("user32.dll")] static extern short GetKeyState(int vk);
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
        [DllImport("user32.dll")] static extern IntPtr GetKeyboardLayout(uint thread);
        [DllImport("user32.dll")] static extern uint MapVirtualKeyEx(uint code, uint type, IntPtr layout);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int ToUnicodeEx(uint vk, uint scan, byte[] state, StringBuilder buf, int len, uint flags, IntPtr layout);
        [DllImport("user32.dll")] static extern bool OpenClipboard(IntPtr h);
        [DllImport("user32.dll")] static extern bool CloseClipboard();
        [DllImport("user32.dll")] static extern IntPtr GetClipboardData(uint format);
        [DllImport("kernel32.dll")] static extern IntPtr GlobalLock(IntPtr h);
        [DllImport("kernel32.dll")] static extern bool GlobalUnlock(IntPtr h);

        public static bool DevNoUnity;           // (dev: as if Unity heard nothing)
        public static bool FromWindows { get; private set; }
        public static bool Enter { get; private set; }
        public static bool Escape { get; private set; }
        public static bool Paste { get; private set; }

        static readonly bool[] down = new bool[256];
        static readonly StringBuilder pending = new StringBuilder();
        static float pendingSince = -1f;
        static readonly uint me = (uint)System.Diagnostics.Process.GetCurrentProcess().Id;
        static readonly int[] Keys = BuildKeys();

        static int[] BuildKeys()
        {
            var k = new List<int> { 0x08, 0x0D, 0x1B, 0x20, 0xE2 };
            for (int v = 0x30; v <= 0x39; v++) k.Add(v);
            for (int v = 0x41; v <= 0x5A; v++) k.Add(v);
            for (int v = 0x60; v <= 0x6F; v++) k.Add(v);
            for (int v = 0xBA; v <= 0xC0; v++) k.Add(v);
            for (int v = 0xDB; v <= 0xDF; v++) k.Add(v);
            return k.ToArray();
        }

        // the box opens: keys held right now are not typed into it
        public static void Begin()
        {
            foreach (var v in Keys) down[v] = (GetAsyncKeyState(v) & 0x8000) != 0;
            pending.Length = 0; pendingSince = -1f; Enter = Escape = Paste = false;
        }

        // what was typed this frame ('\b' for backspace)
        public static string Read()
        {
            Enter = Escape = Paste = false;
            var unity = DevNoUnity ? "" : Input.inputString ?? "";
            bool ctrl = !DevNoUnity && (Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl));
            Paste = ctrl && Input.GetKeyDown(KeyCode.V);
            var win = ReadWindows(out bool enter, out bool esc, out bool paste);
            if (unity.Length > 0 || Paste || (!DevNoUnity && (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))))
            {
                FromWindows = false; pending.Length = 0; pendingSince = -1f;
                return Paste ? "" : unity;
            }
            if (FromWindows) { Enter = enter; Escape = esc; Paste = paste; return win; }
            // not heard by Unity? it gets a moment (its characters can come a frame or two after the key)
            if (win.Length > 0) { if (pending.Length == 0) pendingSince = Time.unscaledTime; pending.Append(win); }
            if (paste) { FromWindows = true; Paste = true; }
            else if (pending.Length > 0 && Time.unscaledTime - pendingSince > 0.25f && Input.compositionString.Length == 0) FromWindows = true;
            if (!FromWindows) return "";
            Plugin.Log.LogWarning("[ui] input: Unity hears no keys, reading them from Windows");
            var all = pending.ToString(); pending.Length = 0;
            return all;
        }

        static string ReadWindows(out bool enter, out bool esc, out bool paste)
        {
            enter = esc = paste = false;
            uint thread = GetWindowThreadProcessId(GetForegroundWindow(), out var pid);
            bool front = pid == me;
            bool ctrl = Held(0x11), alt = Held(0x12), altGr = ctrl && alt;
            string s = "";
            foreach (var v in Keys)
            {
                bool now = Held(v), was = down[v];
                down[v] = now;
                if (!front || !now || was) continue;
                if (v == 0x0D) { enter = true; continue; }
                if (v == 0x1B) { esc = true; continue; }
                if (v == 0x08) { s += '\b'; continue; }
                if (ctrl && !altGr) { if (v == 0x56) paste = true; continue; }
                var layout = GetKeyboardLayout(thread);
                var state = new byte[256];
                if (Held(0x10)) state[0x10] = 0x80;
                if (altGr) state[0x11] = state[0x12] = 0x80;
                if ((GetKeyState(0x14) & 1) != 0) state[0x14] = 1;
                state[v] = 0x80;
                var buf = new StringBuilder(8);
                int n = ToUnicodeEx((uint)v, MapVirtualKeyEx((uint)v, 0, layout), state, buf, 8, 4, layout);
                if (n > 0) s += buf.ToString(0, Math.Min(n, buf.Length));
            }
            return s;
        }

        static bool Held(int vk) => (GetAsyncKeyState(vk) & 0x8000) != 0;

        public static string Clipboard()
        {
            string t = null;
            try { t = GUIUtility.systemCopyBuffer; } catch { }
            if (string.IsNullOrEmpty(t) && OpenClipboard(IntPtr.Zero))
            {
                try
                {
                    var h = GetClipboardData(13);
                    var p = h == IntPtr.Zero ? IntPtr.Zero : GlobalLock(h);
                    if (p != IntPtr.Zero) { t = Marshal.PtrToStringUni(p); GlobalUnlock(h); }
                }
                finally { CloseClipboard(); }
            }
            return (t ?? "").Replace("\r", "").Replace("\n", "").Trim();
        }
    }
}
