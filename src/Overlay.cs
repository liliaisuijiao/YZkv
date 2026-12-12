using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using UnityEngine;

namespace YZkv
{
    public sealed class NodeOverride
    {
        public float Dx;
        public float Dy;
        public string Key = "";
    }

    public sealed class Settings
    {
        public bool Visible = true;
        public string Layout = "";
        public float Scale = 1f;
        public float OffsetX = 0f;
        public float OffsetY = 360f;
        public bool IdleFallbackImage = false;
        public bool NoteEffect = true;
        public string PresetFile = "";
        public float ToggleKeyVk = 0x78; // F9
        public bool EditMode = false;
        public float EditKeyVk = 0x79; // F10
        public Dictionary<string, NodeOverride> Overrides = new Dictionary<string, NodeOverride>();
    }

    public sealed class RainNote
    {
        public float Start;
        public float End; // 0 while the key is held
    }

    public sealed class NodeRuntime
    {
        public KeyNode Node;
        public KeyCode Code = KeyCode.None;
        public int Vk;
        public bool Bound;
        public bool Down;
        public int Count;
        public readonly List<RainNote> Notes = new List<RainNote>();
    }

    public sealed class Overlay : MonoBehaviour
    {
        [DllImport("user32.dll")]
        private static extern short GetAsyncKeyState(int vKey);

        private bool _toggleHeld;

        private static bool KeyDown(int vk)
        {
            if (vk == 0) return false;
            return (GetAsyncKeyState(vk) & 0x8000) != 0;
        }

        private readonly List<NodeRuntime> _runtime = new List<NodeRuntime>();
        private string _builtLayout;
        private Preset _builtPreset;
        private readonly List<float> _pressTimes = new List<float>();
        private float _kps;
        private int _total;

        public void Rebuild()
        {
            _runtime.Clear();
            var preset = Main.Preset;
            if (preset == null) return;
            string layout = string.IsNullOrEmpty(Main.Config.Layout) ? preset.SelectedLayout : Main.Config.Layout;
            var nodes = preset.GetLayout(layout);
            foreach (var node in nodes)
            {
                var rt = new NodeRuntime { Node = node };
                if (!node.IsDecorative && !node.IsStat)
                {
                    var ov = Main.GetOverride(layout, node);
                    string binding = ov != null && !string.IsNullOrEmpty(ov.Key) ? ov.Key : node.KeyName;
                    rt.Code = Paint.ToKeyCode(binding);
                    rt.Bound = rt.Code != KeyCode.None;
                    rt.Vk = Paint.ToVirtualKey(rt.Code);
                }
                int existing;
                if (Main.Counts.TryGetValue(StorageKey(node, layout), out existing)) rt.Count = existing;
                _runtime.Add(rt);
            }
            _builtLayout = layout;
            _builtPreset = preset;
        }

        private static string StorageKey(KeyNode node, string layout)
        {
            return layout + "#" + node.Order + "#" + node.KeyName;
        }

        public void ResetCounters()
        {
            Main.Counts.Clear();
            foreach (var rt in _runtime) rt.Count = 0;
            _total = 0;
            _pressTimes.Clear();
        }

        private void Update()
        {
            if (Main.Preset == null) return;

            bool hotkey = KeyDown((int)Main.Config.ToggleKeyVk);
            if (hotkey && !_toggleHeld)
            {
                Main.Config.Visible = !Main.Config.Visible;
                Main.SaveConfig();
            }
            _toggleHeld = hotkey;

            bool editKey = KeyDown((int)Main.Config.EditKeyVk);
            if (editKey && !_editHeld)
            {
                Main.Config.EditMode = !Main.Config.EditMode;
                _dragIndex = -1;
                if (Main.RebindFromOverlay) Main.CancelRebind();
                Main.SaveConfig();
            }
            _editHeld = editKey;

            PollBindingCapture();

            var preset = Main.Preset;
            string layout = string.IsNullOrEmpty(Main.Config.Layout) ? preset.SelectedLayout : Main.Config.Layout;
            if (_builtPreset != preset || _builtLayout != layout || _runtime.Count == 0) Rebuild();

            if (Main.Config.EditMode) return; // no input/counters while positioning keys

            if (!Main.Config.Visible) return;

            float now = Time.unscaledTime;
            for (int i = 0; i < _runtime.Count; i++)
            {
                var rt = _runtime[i];
                if (!rt.Bound) continue;
                bool down = KeyDown(rt.Vk);
                if (down && !rt.Down)
                {
                    rt.Count++;
                    _total++;
                    _pressTimes.Add(now);
                    Main.Counts[StorageKey(rt.Node, _builtLayout)] = rt.Count;
                    rt.Notes.Add(new RainNote { Start = now });
                    if (rt.Notes.Count > 24) rt.Notes.RemoveAt(0);
                }
                if (!down && rt.Down && rt.Notes.Count > 0)
                {
                    var last = rt.Notes[rt.Notes.Count - 1];
                    if (last.End <= 0f) last.End = now;
                }
                rt.Down = down;

                float speed = Mathf.Max(1f, preset.Notes.Speed);
                float track = Mathf.Max(1f, preset.Notes.TrackHeight);
                for (int n = rt.Notes.Count - 1; n >= 0; n--)
                {
                    var note = rt.Notes[n];
                    if (note.End > 0f && (now - note.End) * speed >= track) rt.Notes.RemoveAt(n);
                }
            }

            while (_pressTimes.Count > 0 && now - _pressTimes[0] > 1f) _pressTimes.RemoveAt(0);
            _kps = _pressTimes.Count;
        }

        private void OnGUI()
        {
            if (Main.Preset == null || !Main.Config.Visible) return;

            var preset = Main.Preset;
            float k = Mathf.Min(Screen.width / 1920f, Screen.height / 1080f) * Mathf.Max(0.05f, Main.Config.Scale);
            float originX = (Screen.width - 1920f * k) * 0.5f + Main.Config.OffsetX * k;
            float originY = (Screen.height - 1080f * k) * 0.5f + Main.Config.OffsetY * k;
            float now = Time.unscaledTime;

            if (Main.Config.EditMode) HandleEditInput(k, originX, originY);

            if (Event.current == null || Event.current.type != EventType.Repaint) return;

            try
            {
                for (int i = 0; i < _runtime.Count; i++)
                {
                    var rt = _runtime[i];
                    var node = rt.Node;
                    if (node.Hidden) continue;
                    Rect box = NodeBox(node, k, originX, originY);

                    if (node.IsStat)
                    {
                        DrawStat(node, box, k);
                        continue;
                    }

                    if (!node.IsDecorative && Main.Config.NoteEffect && preset.NoteEffect
                        && preset.Notes.Enabled && node.NoteEffectEnabled)
                        DrawRain(rt, box, k, preset, now);

                    DrawKey(rt, box, k);
                }

                if (Main.Config.EditMode) DrawEditOverlay(k, originX, originY);
            }
            catch (Exception e)
            {
                Main.Error("render error: " + e);
                Main.Config.Visible = false;
            }
        }

        private Rect NodeBox(KeyNode node, float k, float ox, float oy)
        {
            var ov = Main.GetOverride(_builtLayout, node);
            float dx = node.Dx + (ov != null ? ov.Dx : 0f);
            float dy = node.Dy + (ov != null ? ov.Dy : 0f);
            return new Rect(ox + dx * k, oy + dy * k, node.Width * k, node.Height * k);
        }

        // ------------------------------------------------------------------ edit mode
        private readonly bool[] _vkPrev = new bool[256];
        private readonly HashSet<int> _captureIgnore = new HashSet<int>();

        private void StartCapture(NodeRuntime rt)
        {
            Main.ArmRebind(_builtLayout, rt.Node, true);
            SnapshotHeldKeys();
        }

        private KeyNode _armedSnapshot;

        /// <summary>Remember which keys are already held so arming does not bind a held modifier.</summary>
        private void SnapshotHeldKeys()
        {
            _captureIgnore.Clear();
            for (int vk = 7; vk < 255; vk++)
            {
                bool down = KeyDown(vk);
                _vkPrev[vk] = down;
                if (down) _captureIgnore.Add(vk);
            }
        }

        /// <summary>
        /// Jipper-style capture: the armed slot is bound by the next physical key press. The
        /// settings window must be on screen (or the capture was armed from the overlay), the
        /// window must be focused, Esc cancels, mouse buttons never bind.
        /// </summary>
        private void PollBindingCapture()
        {
            if (Main.RebindNode == null)
            {
                _armedSnapshot = null;
                return;
            }

            if (!Main.RebindFromOverlay)
            {
                if (!Application.isFocused || Time.frameCount - Main.SettingsGuiFrame > 2)
                {
                    Main.CancelRebind();
                    _armedSnapshot = null;
                    return;
                }
            }

            if (!ReferenceEquals(_armedSnapshot, Main.RebindNode))
            {
                _armedSnapshot = Main.RebindNode;
                SnapshotHeldKeys();
            }

            int pressedVk = 0;
            for (int vk = 7; vk < 255; vk++)
            {
                bool down = KeyDown(vk);
                if (down && !_vkPrev[vk] && !_captureIgnore.Contains(vk)) pressedVk = vk;
                _vkPrev[vk] = down;
            }
            if (pressedVk == 0) return;

            if (pressedVk == 0x1B)
            {
                Main.CancelRebind();
                return;
            }

            KeyCode code = Paint.FromVirtualKey(pressedVk);
            if (code == KeyCode.None || (code >= KeyCode.Mouse0 && code <= KeyCode.Mouse6))
            {
                Main.CancelRebind();
                return;
            }

            var node = Main.RebindNode;
            string layout = Main.RebindLayout ?? _builtLayout;
            Main.ApplyBinding(layout, node, code);
            Main.CancelRebind();
            Rebuild();
            // swallow the binding press so it does not register as a hit
            foreach (var rt in _runtime)
                if (rt.Node == node) rt.Down = true;
        }

        private int _dragIndex = -1;
        private Vector2 _dragStart;
        private float _dragDx, _dragDy;
        private bool _editHeld;

        private void HandleEditInput(float k, float ox, float oy)
        {
            var e = Event.current;
            if (e == null) return;

            if (Main.RebindNode != null && Main.RebindFromOverlay) return;

            if (e.type == EventType.MouseDown && e.button == 0)
            {
                var hit = HitTest(e.mousePosition, k, ox, oy);
                if (hit >= 0)
                {
                    var rt = _runtime[hit];
                    if (e.control)
                    {
                        StartCapture(rt);
                    }
                    else
                    {
                        var ov = Main.EnsureOverride(_builtLayout, rt.Node);
                        _dragIndex = hit;
                        _dragStart = e.mousePosition;
                        _dragDx = ov.Dx;
                        _dragDy = ov.Dy;
                    }
                    e.Use();
                }
            }
            else if (e.type == EventType.MouseDrag && _dragIndex >= 0 && _dragIndex < _runtime.Count)
            {
                var rt = _runtime[_dragIndex];
                var ov = Main.EnsureOverride(_builtLayout, rt.Node);
                Vector2 delta = e.mousePosition - _dragStart;
                ov.Dx = Mathf.Round(_dragDx + delta.x / Mathf.Max(0.01f, k));
                ov.Dy = Mathf.Round(_dragDy + delta.y / Mathf.Max(0.01f, k));
                e.Use();
            }
            else if (e.type == EventType.MouseUp && e.button == 0 && _dragIndex >= 0)
            {
                _dragIndex = -1;
                Main.SaveConfig();
                e.Use();
            }
            else if (e.type == EventType.MouseDown && e.button == 1)
            {
                var hit = HitTest(e.mousePosition, k, ox, oy);
                if (hit >= 0)
                {
                    var rt = _runtime[hit];
                    Main.RemoveOverride(_builtLayout, rt.Node);
                    Main.SaveConfig();
                    Rebuild();
                    e.Use();
                }
            }
        }

        private int HitTest(Vector2 mouse, float k, float ox, float oy)
        {
            for (int i = _runtime.Count - 1; i >= 0; i--)
            {
                var node = _runtime[i].Node;
                if (node.Hidden) continue;
                if (NodeBox(node, k, ox, oy).Contains(mouse)) return i;
            }
            return -1;
        }

        private void DrawEditOverlay(float k, float ox, float oy)
        {
            var e = Event.current;
            Vector2 mouse = e != null ? e.mousePosition : Vector2.zero;
            int hover = HitTest(mouse, k, ox, oy);

            for (int i = 0; i < _runtime.Count; i++)
            {
                var node = _runtime[i].Node;
                if (node.Hidden) continue;
                Rect box = NodeBox(node, k, ox, oy);
                bool selected = i == _dragIndex || i == hover;
                bool capturing = Main.RebindNode == node && Main.RebindLayout == _builtLayout;
                Color edge = capturing ? new Color(1f, 0.85f, 0.2f, 0.95f)
                    : selected ? new Color(0.3f, 1f, 0.9f, 0.95f)
                    : new Color(1f, 1f, 1f, 0.35f);
                float t = Mathf.Max(1f, 1.5f * k);
                Paint.FillRect(new Rect(box.x, box.y, box.width, t), edge);
                Paint.FillRect(new Rect(box.x, box.yMax - t, box.width, t), edge);
                Paint.FillRect(new Rect(box.x, box.y, t, box.height), edge);
                Paint.FillRect(new Rect(box.xMax - t, box.y, t, box.height), edge);

                string binding = Main.BindingDisplay(_builtLayout, node);
                string caption = node.IsStat ? node.StatType : binding;
                if (string.IsNullOrEmpty(caption)) caption = "-";
                if (capturing) caption = "按一个键… (Esc 取消)";
                int captionSize = Mathf.Max(9, Mathf.RoundToInt(11f * k));
                var style = Paint.Style(captionSize, false, false,
                    new Color(1f, 1f, 1f, 0.92f), TextAnchor.MiddleCenter);
                Rect captionRect = new Rect(box.x - 20f * k, box.yMax + 1f, Mathf.Max(box.width, 90f * k) + 40f * k, captionSize * 1.6f);
                Paint.FillRect(captionRect, new Color(0f, 0f, 0f, 0.55f));
                Paint.Label(captionRect, caption, style, new Color(1f, 1f, 1f, 0.92f));
            }

            string help = "键位编辑模式：拖动 = 移动　Ctrl+左键 = 改绑定（再按目标键）　右键 = 重置该键　F10 = 退出";
            var helpStyle = Paint.Style(Mathf.Max(11, Mathf.RoundToInt(16f * k)), true, false, Color.white, TextAnchor.MiddleCenter);
            Paint.FillRect(new Rect(Screen.width * 0.5f - 520f * k, 8f, 1040f * k, 30f * k), new Color(0f, 0f, 0f, 0.55f));
            Paint.Label(new Rect(Screen.width * 0.5f - 520f * k, 10f, 1040f * k, 26f * k), help, helpStyle, Color.white);
        }

        private void DrawKey(NodeRuntime rt, Rect box, float k)
        {
            var node = rt.Node;
            bool active = rt.Down;
            bool transparent = active ? node.ActiveTransparent : node.IdleTransparent;

#if DMNV_NO_IMAGES
            // Release build: per-key images are compiled out, but decorative background
            // nodes (no key bound) still render their image.
            Texture2D tex = null;
            bool imageReplaces = false;
            if (node.IsDecorative)
            {
                string bgId = node.StateImage(active);
                tex = bgId != null ? Main.GetTexture(bgId) : null;
                imageReplaces = tex != null && string.Equals(node.ImageMode, "replace", StringComparison.OrdinalIgnoreCase);
            }
#else
            string imageId = node.StateImage(active);
            if (imageId == null && !active && Main.Config.IdleFallbackImage && !string.IsNullOrEmpty(node.ActiveImage))
                imageId = node.ActiveImage;
            Texture2D tex = imageId != null ? Main.GetTexture(imageId) : null;
            bool imageReplaces = tex != null && string.Equals(node.ImageMode, "replace", StringComparison.OrdinalIgnoreCase);
#endif

            if (!transparent && !imageReplaces)
                Paint.Box(box, k, node.BorderRadius, node.BorderWidth, node.StateBorder(active), node.StateBackground(active));

            if (tex != null) Paint.DrawImage(tex, box, node.StateImageFit(active));

            var counter = node.Counter;
            bool counterEnabled = counter != null && counter.Enabled;
            bool inside = counterEnabled && string.Equals(counter.Placement, "inside", StringComparison.OrdinalIgnoreCase);

            float cSize = counterEnabled ? Mathf.Max(6f, counter.FontSize * k) : 0f;
            float cGap = counterEnabled ? Mathf.Max(1f, counter.Gap * k) : 0f;
            float cLine = cSize * 1.25f;

            string label = null;
            if (!imageReplaces && !node.IsDecorative)
            {
                // A rebound key shows its new binding; otherwise DmNote's rule applies:
                // labelText = displayText || keyLabel, and a whitespace displayText hides it.
                var bindingOverride = Main.GetOverride(_builtLayout, node);
                if (bindingOverride != null && !string.IsNullOrEmpty(bindingOverride.Key))
                {
                    KeyCode bound = Paint.ToKeyCode(bindingOverride.Key);
                    label = bound == KeyCode.None ? bindingOverride.Key : Paint.KeyDisplay(bound);
                }
                else
                {
                    label = node.DisplayText ?? KeyLabel(node.KeyName);
                }
                if (label != null && label.Trim().Length == 0) label = null;
            }

            float labelSize = Mathf.Max(6f, (node.FontSize > 0f ? node.FontSize : 14f) * k);
            float labelLine = label != null ? labelSize * 1.25f : 0f;
            bool counterTop = counterEnabled && string.Equals(counter.Align, "top", StringComparison.OrdinalIgnoreCase);

            if (inside && (label != null || counterEnabled))
            {
                float content = label != null ? cLine + cGap + labelLine : cLine;
                float start = box.center.y - content * 0.5f;
                float counterY = counterTop ? start : start + content - cLine;
                float labelY = counterTop ? start + cLine + cGap : start;

                if (label != null)
                {
                    var labelStyle = Paint.FitStyle(label, box.width - 4f * k, Mathf.RoundToInt(labelSize),
                        node.FontBold, node.FontItalic, node.StateFont(active), TextAnchor.MiddleCenter);
                    Paint.Label(new Rect(box.x, labelY, box.width, labelLine), label, labelStyle, node.StateFont(active));
                }
                if (counterEnabled)
                {
                    var color = active ? counter.FillActive : counter.FillIdle;
                    var style = Paint.Style(Mathf.RoundToInt(cSize), counter.FontBold, counter.FontItalic, color,
                        Paint.Anchor(counter.Align, counter.AlignMode));
                    Paint.Label(new Rect(box.x, counterY, box.width, cLine), rt.Count.ToString(), style, color);
                }
            }
            else
            {
                if (label != null)
                {
                    var labelStyle = Paint.FitStyle(label, box.width - 4f * k, Mathf.RoundToInt(labelSize),
                        node.FontBold, node.FontItalic, node.StateFont(active), TextAnchor.MiddleCenter);
                    Paint.Label(new Rect(box.x, box.center.y - labelLine * 0.5f, box.width, labelLine),
                        label, labelStyle, node.StateFont(active));
                }
                if (counterEnabled)
                {
                    var color = active ? counter.FillActive : counter.FillIdle;
                    var style = Paint.Style(Mathf.RoundToInt(cSize), counter.FontBold, counter.FontItalic, color,
                        Paint.Anchor(counter.Align, counter.AlignMode));
                    Rect rect = counterTop
                        ? new Rect(box.x, box.y - cGap - cLine, box.width, cLine)
                        : new Rect(box.x, box.yMax + cGap, box.width, cLine);
                    Paint.Label(rect, rt.Count.ToString(), style, color);
                }
            }
        }

        private void DrawStat(KeyNode node, Rect box, float k)
        {
            Paint.Box(box, k, node.BorderRadius, node.BorderWidth, node.Border, node.Background);
            var counter = node.Counter;
            string text;
            if (string.Equals(node.StatType, "total", StringComparison.OrdinalIgnoreCase)) text = _total.ToString();
            else text = _kps.ToString("0.00");

            if (counter != null && counter.Enabled)
            {
                float sizePx = Mathf.Max(6f, counter.FontSize * k);
                float lineH = sizePx * 1.35f;
                float gap = counter.Gap * k;
                bool top = string.Equals(counter.Align, "top", StringComparison.OrdinalIgnoreCase);
                var align = Paint.Anchor(counter.Align, counter.AlignMode);
                var color = counter.FillIdle;
                var style = Paint.Style(Mathf.RoundToInt(sizePx), counter.FontBold, counter.FontItalic, color, align);
                Rect rect;
                if (string.Equals(counter.Placement, "outside", StringComparison.OrdinalIgnoreCase))
                    rect = new Rect(box.x, top ? box.y - gap - lineH : box.yMax + gap, box.width, lineH);
                else
                    rect = new Rect(box.x + gap, top ? box.y + gap : box.yMax - gap - lineH, box.width - gap * 2f, lineH);
                Paint.Label(rect, text, style, color);
            }
            else
            {
                var style = Paint.Style(Mathf.RoundToInt(18f * k), true, false, Color.white, TextAnchor.MiddleCenter);
                Paint.Label(box, text, style, Color.white);
            }
        }

        private void DrawRain(NodeRuntime rt, Rect box, float k, Preset preset, float now)
        {
            var node = rt.Node;
            if (rt.Notes.Count == 0) return;

            // DM Note rain: a note starts at the key when pressed, grows out of the key at
            // `speed` px/s up to `trackHeight`, then keeps its length and travels away after
            // the key is released (noteShaders.ts: rawNoteLength / travel / uTrackHeight).
            float track = Mathf.Max(1f, preset.Notes.TrackHeight);
            float speed = Mathf.Max(1f, preset.Notes.Speed);
            float width = node.NoteWidth > 0f ? node.NoteWidth : node.Width * 0.9f;
            float x = box.x + (box.width - width * k) * 0.5f;
            float alphaBase = Mathf.Clamp01(node.NoteOpacity / 100f);
            bool up = !preset.Notes.Reverse;
            float radius = Mathf.Max(0f, node.NoteBorderRadius) * k;
            float glowSize = Mathf.Max(0f, node.NoteGlowSize) * k;
            bool fadeEnabled = !string.Equals(preset.Notes.FadePosition, "none", StringComparison.OrdinalIgnoreCase);

            for (int i = 0; i < rt.Notes.Count; i++)
            {
                var note = rt.Notes[i];
                bool active = note.End <= 0f;
                float life = (active ? now : note.End) - note.Start;
                if (life <= 0f) continue;

                float len = Mathf.Min(life * speed, track);
                float lo, hi;
                if (active)
                {
                    lo = 0f;
                    hi = len;
                }
                else
                {
                    float travel = (now - note.End) * speed;
                    lo = travel;
                    hi = travel + len;
                }
                if (lo >= track) continue;

                float sLo = Mathf.Clamp(lo, 0f, track);
                float sHi = Mathf.Clamp(hi, 0f, track);
                float thickness = sHi - sLo;
                if (thickness <= 0.05f) continue;

                float yTop = up ? box.y - sHi * k : box.yMax + sLo * k;
                Rect r = new Rect(x, yTop, width * k, thickness * k);

                float alpha = alphaBase;
                if (alpha <= 0.004f) continue;

                var color = node.NoteColor;
                color.a = 1f;

                if (node.NoteGlowEnabled && glowSize > 0.5f)
                {
                    var gc = node.NoteGlowColor;
                    gc.a = 1f;
                    Rect glow = new Rect(r.x - glowSize * 0.5f, r.y - glowSize * 0.5f, r.width + glowSize, r.height + glowSize);
                    float ga = alpha * Mathf.Clamp01(node.NoteGlowOpacity / 100f) * 0.4f;
                    if (radius > 0.1f) Paint.FillRounded(glow, radius + glowSize * 0.5f, Paint.WithAlpha(gc, ga));
                    else Paint.FillRect(glow, Paint.WithAlpha(gc, ga));
                }

                if (radius > 1.5f)
                {
                    // rounded notes keep a flat fill; the scale fade is only applied to square notes
                    float rr = Mathf.Min(radius, Mathf.Min(r.width, r.height) * 0.5f);
                    Paint.FillRounded(r, rr, Paint.WithAlpha(color, alpha));
                }
                else if (fadeEnabled)
                {
                    Paint.FillGradient(r, sLo, sHi, track, up, Paint.WithAlpha(color, alpha));
                }
                else
                {
                    Paint.FillRect(r, Paint.WithAlpha(color, alpha));
                }
            }
        }

        private static string KeyLabel(string keyName)
        {
            if (string.IsNullOrEmpty(keyName)) return "";
            switch (keyName.Trim().ToUpperInvariant())
            {
                case "LEFT SHIFT": return "LShift";
                case "RIGHT SHIFT": return "RShift";
                case "LEFT CTRL": return "LCtrl";
                case "RIGHT CTRL": return "RCtrl";
                case "LEFT ALT": return "LAlt";
                case "RIGHT ALT": return "RAlt";
                case "PAGE UP": return "PgUp";
                case "PAGE DOWN": return "PgDn";
                case "FORWARD SLASH": return "/";
                case "BACKSLASH": return "\\";
                case "COMMA": return ",";
                case "DOT": return ".";
                case "CAPS LOCK": return "Caps";
                case "NUMPAD DIVIDE": return "N/";
                case "NUMPAD MULTIPLY": return "N*";
                case "NUMPAD MINUS": return "N-";
                case "NUMPAD PLUS": return "N+";
                case "UP ARROW": return "Up";
                case "DOWN ARROW": return "Down";
                case "LEFT ARROW": return "Left";
                case "RIGHT ARROW": return "Right";
            }
            return keyName;
        }
    }
}
