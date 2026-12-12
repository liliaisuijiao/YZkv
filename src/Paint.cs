using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace YZkv
{
    public static class Paint
    {
        // ---------------------------------------------------------------- colours
        public static Color ParseColor(string input, Color fallback)
        {
            if (string.IsNullOrEmpty(input)) return fallback;
            string s = input.Trim();
            if (s.Equals("transparent", StringComparison.OrdinalIgnoreCase)) return new Color(0f, 0f, 0f, 0f);
            if (s.Equals("none", StringComparison.OrdinalIgnoreCase)) return new Color(0f, 0f, 0f, 0f);
            try
            {
                if (s[0] == '#')
                {
                    string h = s.Substring(1);
                    if (h.Length == 3 || h.Length == 4)
                    {
                        float r = Convert.ToInt32(new string(h[0], 2), 16) / 255f;
                        float g = Convert.ToInt32(new string(h[1], 2), 16) / 255f;
                        float b = Convert.ToInt32(new string(h[2], 2), 16) / 255f;
                        float a = h.Length == 4 ? Convert.ToInt32(new string(h[3], 2), 16) / 255f : 1f;
                        return new Color(r, g, b, a);
                    }
                    if (h.Length == 6 || h.Length == 8)
                    {
                        float r = Convert.ToInt32(h.Substring(0, 2), 16) / 255f;
                        float g = Convert.ToInt32(h.Substring(2, 2), 16) / 255f;
                        float b = Convert.ToInt32(h.Substring(4, 2), 16) / 255f;
                        float a = h.Length == 8 ? Convert.ToInt32(h.Substring(6, 2), 16) / 255f : 1f;
                        return new Color(r, g, b, a);
                    }
                    return fallback;
                }
                int open = s.IndexOf('(');
                if (open > 0 && s.EndsWith(")", StringComparison.Ordinal))
                {
                    string inner = s.Substring(open + 1, s.Length - open - 2);
                    string[] parts = inner.Split(new[] { ',', '/', ' ' }, StringSplitOptions.RemoveEmptyEntries);
                    if (parts.Length >= 3)
                    {
                        float r = ParseChannel(parts[0]);
                        float g = ParseChannel(parts[1]);
                        float b = ParseChannel(parts[2]);
                        float a = 1f;
                        if (parts.Length >= 4)
                        {
                            string last = parts[3].Trim();
                            a = last.EndsWith("%", StringComparison.Ordinal)
                                ? float.Parse(last.TrimEnd('%'), CultureInfo.InvariantCulture) / 100f
                                : float.Parse(last, CultureInfo.InvariantCulture);
                        }
                        return new Color(Mathf.Clamp01(r), Mathf.Clamp01(g), Mathf.Clamp01(b), Mathf.Clamp01(a));
                    }
                }
            }
            catch
            {
                // ignore malformed colour and use the fallback
            }
            return fallback;
        }

        private static float ParseChannel(string token)
        {
            string t = token.Trim();
            if (t.EndsWith("%", StringComparison.Ordinal))
                return float.Parse(t.TrimEnd('%'), CultureInfo.InvariantCulture) / 100f;
            return float.Parse(t, CultureInfo.InvariantCulture) / 255f;
        }

        public static Color WithAlpha(Color c, float alpha)
        {
            c.a = Mathf.Clamp01(c.a * alpha);
            return c;
        }

        // ---------------------------------------------------------------- textures
        private static readonly Dictionary<int, Texture2D> Masks = new Dictionary<int, Texture2D>();
        private static readonly List<Texture2D> Owned = new List<Texture2D>();

        public static void ClearCache()
        {
            foreach (var t in Owned) if (t != null) UnityEngine.Object.Destroy(t);
            Owned.Clear();
            Masks.Clear();
            Styles.Clear();
        }

        public static Texture2D RoundedMask(int w, int h, float radius)
        {
            w = Mathf.Clamp(w, 1, 1024);
            h = Mathf.Clamp(h, 1, 1024);
            float r = Mathf.Clamp(radius, 0f, Mathf.Min(w, h) * 0.5f);
            int key = (w * 73856093) ^ (h * 19349663) ^ (Mathf.RoundToInt(r * 4f) * 83492791);
            Texture2D cached;
            if (Masks.TryGetValue(key, out cached) && cached != null) return cached;

            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.hideFlags = HideFlags.HideAndDontSave;
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            var pixels = new Color32[w * h];
            float halfW = w * 0.5f, halfH = h * 0.5f;
            float bx = halfW - r, by = halfH - r;
            for (int y = 0; y < h; y++)
            {
                float py = y + 0.5f - halfH;
                for (int x = 0; x < w; x++)
                {
                    float px = x + 0.5f - halfW;
                    float qx = Mathf.Abs(px) - bx;
                    float qy = Mathf.Abs(py) - by;
                    float ox = Mathf.Max(qx, 0f), oy = Mathf.Max(qy, 0f);
                    float d = Mathf.Sqrt(ox * ox + oy * oy) + Mathf.Min(Mathf.Max(qx, qy), 0f) - r;
                    float a = Mathf.Clamp01(0.5f - d);
                    pixels[y * w + x] = new Color32(255, 255, 255, (byte)(a * 255f));
                }
            }
            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            Masks[key] = tex;
            Owned.Add(tex);
            return tex;
        }

        // ---------------------------------------------------------------- drawing
        public static void FillRect(Rect rect, Color color)
        {
            if (color.a <= 0.001f || rect.width <= 0f || rect.height <= 0f) return;
            var prev = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(rect, Texture2D.whiteTexture, ScaleMode.StretchToFill, true);
            GUI.color = prev;
        }

        public static void FillRounded(Rect rect, float radius, Color color)
        {
            if (color.a <= 0.001f || rect.width <= 0f || rect.height <= 0f) return;
            int w = Mathf.Max(1, Mathf.RoundToInt(rect.width));
            int h = Mathf.Max(1, Mathf.RoundToInt(rect.height));
            var prev = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(rect, RoundedMask(w, h, radius), ScaleMode.StretchToFill, true);
            GUI.color = prev;
        }

        public static void Box(Rect rect, float scale, float radius, float borderWidth, Color border, Color background)
        {
            float r = radius * scale;
            float bw = borderWidth * scale;
            if (border.a > 0.001f && bw > 0.01f) FillRounded(rect, r, border);
            if (background.a > 0.001f)
            {
                Rect inner = bw > 0.01f
                    ? new Rect(rect.x + bw, rect.y + bw, rect.width - bw * 2f, rect.height - bw * 2f)
                    : rect;
                if (inner.width > 0f && inner.height > 0f) FillRounded(inner, Mathf.Max(0f, r - bw), background);
            }
        }

        public static void DrawImage(Texture2D tex, Rect box, string fit)
        {
            if (tex == null || box.width <= 0f || box.height <= 0f) return;
            float texAspect = (float)tex.width / Mathf.Max(1, tex.height);
            float boxAspect = box.width / box.height;
            Rect dst = box;
            if (string.Equals(fit, "fill", StringComparison.OrdinalIgnoreCase))
            {
                dst = box;
            }
            else if (string.Equals(fit, "contain", StringComparison.OrdinalIgnoreCase))
            {
                if (texAspect > boxAspect) dst = new Rect(box.x, box.y + (box.height - box.width / texAspect) * 0.5f, box.width, box.width / texAspect);
                else dst = new Rect(box.x + (box.width - box.height * texAspect) * 0.5f, box.y, box.height * texAspect, box.height);
            }
            else
            {
                if (texAspect > boxAspect) dst = new Rect(box.x + (box.width - box.height * texAspect) * 0.5f, box.y, box.height * texAspect, box.height);
                else dst = new Rect(box.x, box.y + (box.height - box.width / texAspect) * 0.5f, box.width, box.width / texAspect);
            }
            var prev = GUI.color;
            GUI.color = Color.white;
            GUI.DrawTexture(dst, tex, ScaleMode.StretchToFill, true);
            GUI.color = prev;
        }

        private static Texture2D _trackFade;

        /// <summary>White 1x256 ramp: opaque near s=0 (the key) and fading out towards s=trackHeight.</summary>
        public static Texture2D TrackFade
        {
            get
            {
                if (_trackFade != null) return _trackFade;
                const int h = 256;
                var tex = new Texture2D(1, h, TextureFormat.RGBA32, false);
                tex.hideFlags = HideFlags.HideAndDontSave;
                tex.wrapMode = TextureWrapMode.Clamp;
                tex.filterMode = FilterMode.Bilinear;
                var pixels = new Color32[h];
                for (int i = 0; i < h; i++)
                {
                    float v = i / (float)(h - 1);
                    float a = v <= 0.7f ? 1f : Mathf.Clamp01(1f - (v - 0.7f) / 0.3f);
                    pixels[i] = new Color32(255, 255, 255, (byte)(a * 255f));
                }
                tex.SetPixels32(pixels);
                tex.Apply(false, true);
                _trackFade = tex;
                Owned.Add(tex);
                return tex;
            }
        }

        public static void FillGradient(Rect rect, float sLo, float sHi, float track, bool up, Color color)
        {
            if (color.a <= 0.001f || rect.height <= 0f) return;
            Texture2D tex = TrackFade;
            float vLo = Mathf.Clamp01(sLo / track);
            float vHi = Mathf.Clamp01(sHi / track);
            if (vHi - vLo <= 0.0001f) return;
            // IMGUI maps texture v=0 to the bottom edge of the rect
            Rect coords = up
                ? new Rect(0f, vLo, 1f, vHi - vLo)
                : new Rect(0f, 1f - vHi, 1f, vHi - vLo);
            var prev = GUI.color;
            GUI.color = color;
            GUI.DrawTextureWithTexCoords(rect, tex, coords, true);
            GUI.color = prev;
        }

        // ---------------------------------------------------------------- text
        private static readonly Dictionary<string, GUIStyle> Styles = new Dictionary<string, GUIStyle>();
        private static Font _font;

        public static Font UIFont
        {
            get
            {
                if (_font == null)
                {
                    try { _font = UnityEngine.Font.CreateDynamicFontFromOSFont(new[] { "Microsoft YaHei", "Segoe UI", "Arial" }, 24); }
                    catch { _font = null; }
                    if (_font == null) _font = GUI.skin.font;
                }
                return _font;
            }
        }

        public static GUIStyle Style(int size, bool bold, bool italic, Color color, TextAnchor anchor)
        {
            size = Mathf.Clamp(size, 6, 200);
            string key = size + "|" + (bold ? 1 : 0) + (italic ? 1 : 0) + "|" + (int)anchor;
            GUIStyle style;
            if (Styles.TryGetValue(key, out style) && style != null)
            {
                style.normal.textColor = color;
                return style;
            }
            style = new GUIStyle(GUI.skin.label);
            style.font = UIFont;
            style.fontSize = size;
            style.fontStyle = bold && italic ? FontStyle.BoldAndItalic : bold ? FontStyle.Bold : italic ? FontStyle.Italic : FontStyle.Normal;
            style.alignment = anchor;
            style.richText = false;
            style.wordWrap = false;
            style.clipping = TextClipping.Overflow;
            style.padding = new RectOffset(0, 0, 0, 0);
            style.margin = new RectOffset(0, 0, 0, 0);
            style.normal.textColor = color;
            Styles[key] = style;
            return style;
        }

        public static GUIStyle FitStyle(string text, float maxWidth, int size, bool bold, bool italic, Color color, TextAnchor anchor)
        {
            var style = Style(size, bold, italic, color, anchor);
            if (maxWidth <= 4f || string.IsNullOrEmpty(text)) return style;
            float width = style.CalcSize(new GUIContent(text)).x;
            if (width > maxWidth)
            {
                int shrunk = Mathf.Max(6, Mathf.FloorToInt(size * maxWidth / width));
                if (shrunk < size) style = Style(shrunk, bold, italic, color, anchor);
            }
            return style;
        }

        public static void Label(Rect rect, string text, GUIStyle style, Color color)
        {
            if (string.IsNullOrEmpty(text)) return;
            style.normal.textColor = color;
            GUI.Label(rect, text, style);
        }

        public static TextAnchor Anchor(string align, string mode)
        {
            bool top = string.Equals(align, "top", StringComparison.OrdinalIgnoreCase);
            bool left = string.Equals(mode, "left", StringComparison.OrdinalIgnoreCase);
            bool right = string.Equals(mode, "right", StringComparison.OrdinalIgnoreCase);
            if (top) return left ? TextAnchor.UpperLeft : right ? TextAnchor.UpperRight : TextAnchor.UpperCenter;
            return left ? TextAnchor.LowerLeft : right ? TextAnchor.LowerRight : TextAnchor.LowerCenter;
        }

        // ---------------------------------------------------------------- key names
        private static readonly Dictionary<string, KeyCode> Special = new Dictionary<string, KeyCode>(StringComparer.OrdinalIgnoreCase)
        {
            { "LEFT SHIFT", KeyCode.LeftShift }, { "LSHIFT", KeyCode.LeftShift }, { "SHIFT", KeyCode.LeftShift },
            { "RIGHT SHIFT", KeyCode.RightShift }, { "RSHIFT", KeyCode.RightShift },
            { "LEFT CTRL", KeyCode.LeftControl }, { "LEFT CONTROL", KeyCode.LeftControl }, { "CTRL", KeyCode.LeftControl }, { "LCTRL", KeyCode.LeftControl },
            { "RIGHT CTRL", KeyCode.RightControl }, { "RIGHT CONTROL", KeyCode.RightControl }, { "RCTRL", KeyCode.RightControl },
            { "LEFT ALT", KeyCode.LeftAlt }, { "ALT", KeyCode.LeftAlt }, { "RIGHT ALT", KeyCode.RightAlt },
            { "SPACE", KeyCode.Space }, { "SPACEBAR", KeyCode.Space },
            { "TAB", KeyCode.Tab }, { "CAPS LOCK", KeyCode.CapsLock }, { "CAPSLOCK", KeyCode.CapsLock },
            { "ENTER", KeyCode.Return }, { "RETURN", KeyCode.Return }, { "BACKSPACE", KeyCode.Backspace }, { "ESCAPE", KeyCode.Escape }, { "ESC", KeyCode.Escape },
            { "UP ARROW", KeyCode.UpArrow }, { "UP", KeyCode.UpArrow }, { "DOWN ARROW", KeyCode.DownArrow }, { "DOWN", KeyCode.DownArrow },
            { "LEFT ARROW", KeyCode.LeftArrow }, { "LEFT", KeyCode.LeftArrow }, { "RIGHT ARROW", KeyCode.RightArrow }, { "RIGHT", KeyCode.RightArrow },
            { "PAGE UP", KeyCode.PageUp }, { "PAGE DOWN", KeyCode.PageDown }, { "HOME", KeyCode.Home }, { "END", KeyCode.End },
            { "INSERT", KeyCode.Insert }, { "DELETE", KeyCode.Delete },
            { "COMMA", KeyCode.Comma }, { "DOT", KeyCode.Period }, { "PERIOD", KeyCode.Period },
            { "FORWARD SLASH", KeyCode.Slash }, { "SLASH", KeyCode.Slash }, { "BACKSLASH", KeyCode.Backslash },
            { "SEMICOLON", KeyCode.Semicolon }, { "APOSTROPHE", KeyCode.Quote }, { "QUOTE", KeyCode.Quote },
            { "BACKQUOTE", KeyCode.BackQuote }, { "GRAVE", KeyCode.BackQuote },
            { "MINUS", KeyCode.Minus }, { "EQUALS", KeyCode.Equals },
            { "LEFT BRACKET", KeyCode.LeftBracket }, { "RIGHT BRACKET", KeyCode.RightBracket },
            { "NUMPAD DIVIDE", KeyCode.KeypadDivide }, { "NUMPAD MULTIPLY", KeyCode.KeypadMultiply },
            { "NUMPAD MINUS", KeyCode.KeypadMinus }, { "NUMPAD PLUS", KeyCode.KeypadPlus },
            { "NUMPAD ENTER", KeyCode.KeypadEnter }, { "NUMPAD DECIMAL", KeyCode.KeypadPeriod },
            { "NUMPAD 0", KeyCode.Keypad0 }, { "NUMPAD 1", KeyCode.Keypad1 }, { "NUMPAD 2", KeyCode.Keypad2 }, { "NUMPAD 3", KeyCode.Keypad3 },
            { "NUMPAD 4", KeyCode.Keypad4 }, { "NUMPAD 5", KeyCode.Keypad5 }, { "NUMPAD 6", KeyCode.Keypad6 }, { "NUMPAD 7", KeyCode.Keypad7 },
            { "NUMPAD 8", KeyCode.Keypad8 }, { "NUMPAD 9", KeyCode.Keypad9 },
        };

        public static KeyCode ToKeyCode(string name)
        {
            if (string.IsNullOrEmpty(name)) return KeyCode.None;
            string s = name.Trim().ToUpperInvariant().Replace("_", " ").Replace("-", " ");
            while (s.Contains("  ")) s = s.Replace("  ", " ");
            KeyCode code;
            if (Special.TryGetValue(s, out code)) return code;
            if (s.Length == 1)
            {
                char ch = s[0];
                if (ch >= 'A' && ch <= 'Z') return (KeyCode)((int)KeyCode.A + (ch - 'A'));
                if (ch >= '0' && ch <= '9') return (KeyCode)((int)KeyCode.Alpha0 + (ch - '0'));
            }
            if (s.Length == 2 && s[0] == 'F' && s[1] >= '1' && s[1] <= '9') return (KeyCode)((int)KeyCode.F1 + (s[1] - '1'));
            if (s.Length == 3 && s[0] == 'F' && s[1] == '1' && s[2] >= '0' && s[2] <= '2') return (KeyCode)((int)KeyCode.F1 + 9 + (s[2] - '0'));
            int raw;
            if (int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out raw)) return (KeyCode)raw;
            try { return (KeyCode)Enum.Parse(typeof(KeyCode), s, true); } catch { }
            return KeyCode.None;
        }

        private static Dictionary<int, KeyCode> _vkMap;

        public static KeyCode FromVirtualKey(int vk)
        {
            if (vk <= 0) return KeyCode.None;
            if (_vkMap == null)
            {
                _vkMap = new Dictionary<int, KeyCode>();
                foreach (KeyCode kc in Enum.GetValues(typeof(KeyCode)))
                {
                    int v = ToVirtualKey(kc);
                    if (v > 0 && !_vkMap.ContainsKey(v)) _vkMap[v] = kc;
                }
            }
            KeyCode result;
            if (_vkMap.TryGetValue(vk, out result)) return result;
            return KeyCode.None;
        }

        /// <summary>Jipper-style short display name for a bound key ("LShift ⇧", "Num 1", "M0", ...).</summary>
        public static string KeyDisplay(KeyCode kc)
        {
            if (kc == KeyCode.None) return "-";
            string s = kc.ToString();
            if (s.StartsWith("Alpha", StringComparison.Ordinal)) s = s.Substring(5);
            else if (s.StartsWith("Keypad", StringComparison.Ordinal)) s = "Num " + s.Substring(6);
            else if (s.StartsWith("Left", StringComparison.Ordinal)) s = "L" + s.Substring(4);
            else if (s.StartsWith("Right", StringComparison.Ordinal)) s = "R" + s.Substring(5);
            else if (s.StartsWith("Mouse", StringComparison.Ordinal)) s = "M" + s.Substring(5);

            if (s.EndsWith("Control", StringComparison.Ordinal)) s = s.Substring(0, s.Length - 7) + "Ctrl";

            switch (s)
            {
                case "Plus": return "+";
                case "Minus": return "-";
                case "Period": return ".";
                case "Comma": return ",";
                case "Slash": return "/";
                case "Backslash": return "\\";
                case "Semicolon": return ";";
                case "Quote": return "'";
                case "BackQuote": return "`";
                case "Equals": return "=";
                case "LeftBracket": return "[";
                case "RightBracket": return "]";
                case "Return": return "Enter";
                case "Space": return "Space";
                case "Escape": return "Esc";
                case "Backspace": return "Bksp";
                case "Delete": return "Del";
                case "Insert": return "Ins";
                case "PageUp": return "PgUp";
                case "PageDown": return "PgDn";
                case "UpArrow": return "\u2191";
                case "DownArrow": return "\u2193";
                case "LeftArrow": return "\u2190";
                case "RightArrow": return "\u2192";
            }
            return s;
        }

        public static int ToVirtualKey(KeyCode code)
        {
            int c = (int)code;
            if (c >= (int)KeyCode.A && c <= (int)KeyCode.Z) return 65 + (c - (int)KeyCode.A);
            if (c >= (int)KeyCode.Alpha0 && c <= (int)KeyCode.Alpha9) return 48 + (c - (int)KeyCode.Alpha0);
            if (c >= (int)KeyCode.Keypad0 && c <= (int)KeyCode.Keypad9) return 0x60 + (c - (int)KeyCode.Keypad0);
            if (c >= (int)KeyCode.F1 && c <= (int)KeyCode.F12) return 0x70 + (c - (int)KeyCode.F1);
            switch (code)
            {
                case KeyCode.LeftShift: return 0xA0;
                case KeyCode.RightShift: return 0xA1;
                case KeyCode.LeftControl: return 0xA2;
                case KeyCode.RightControl: return 0xA3;
                case KeyCode.LeftAlt: return 0xA4;
                case KeyCode.RightAlt: return 0xA5;
                case KeyCode.Space: return 0x20;
                case KeyCode.Tab: return 0x09;
                case KeyCode.CapsLock: return 0x14;
                case KeyCode.Return: return 0x0D;
                case KeyCode.KeypadEnter: return 0x0D;
                case KeyCode.Backspace: return 0x08;
                case KeyCode.Escape: return 0x1B;
                case KeyCode.UpArrow: return 0x26;
                case KeyCode.DownArrow: return 0x28;
                case KeyCode.LeftArrow: return 0x25;
                case KeyCode.RightArrow: return 0x27;
                case KeyCode.PageUp: return 0x21;
                case KeyCode.PageDown: return 0x22;
                case KeyCode.Home: return 0x24;
                case KeyCode.End: return 0x23;
                case KeyCode.Insert: return 0x2D;
                case KeyCode.Delete: return 0x2E;
                case KeyCode.Comma: return 0xBC;
                case KeyCode.Period: return 0xBE;
                case KeyCode.Slash: return 0xBF;
                case KeyCode.Backslash: return 0xDC;
                case KeyCode.Semicolon: return 0xBA;
                case KeyCode.Quote: return 0xDE;
                case KeyCode.BackQuote: return 0xC0;
                case KeyCode.Minus: return 0xBD;
                case KeyCode.Equals: return 0xBB;
                case KeyCode.LeftBracket: return 0xDB;
                case KeyCode.RightBracket: return 0xDD;
                case KeyCode.KeypadDivide: return 0x6F;
                case KeyCode.KeypadMultiply: return 0x6A;
                case KeyCode.KeypadMinus: return 0x6D;
                case KeyCode.KeypadPlus: return 0x6B;
                case KeyCode.KeypadPeriod: return 0x6E;
                default: return c;
            }
        }
    }
}
