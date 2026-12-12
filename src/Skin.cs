using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace YZkv
{
    public sealed class SkinImage
    {
        public string Id;
        public string Extension;
        public byte[] Data;
        public Texture2D Texture; // lazily created
    }

    public sealed class CounterStyle
    {
        public bool Enabled = true;
        public string Placement = "inside"; // inside | outside
        public string Align = "bottom";     // top | bottom
        public string AlignMode = "center"; // center | left | right
        public Color FillIdle = new Color(0.929f, 0.933f, 0.949f, 0.78f);
        public Color FillActive = new Color(0.078f, 0.078f, 0.094f, 0.9f);
        public float Gap = 4f;
        public float FontSize = 11f;
        public int FontWeight = 500;
        public string FontFamily;
        public bool FontBold;
        public bool FontItalic;
        public bool FontUnderline;
        public bool FontStrikethrough;
    }

    public sealed class KeyNode
    {
        public string KeyName = "";
        public float Dx, Dy, Width, Height;
        public int ZIndex;
        public int Order;
        public bool Hidden;

        public string ActiveImage;
        public string InactiveImage;
        public bool ActiveTransparent;
        public bool IdleTransparent;
        public string ImageFit, IdleImageFit, ActiveImageFit;
        public string ImageMode = "replace";

        public Color Background;
        public Color ActiveBackground;
        public Color Border;
        public Color ActiveBorder;
        public float BorderWidth = 1f;
        public float BorderRadius = 4f;
        public float FontSize;
        public Color Font;
        public Color ActiveFont;
        public string FontFamily;
        public string DisplayText;
        public int FontWeight = 400;
        public bool FontBold = true;
        public bool FontItalic;
        public bool FontUnderline;
        public bool FontStrikethrough;

        public Color NoteColor;
        public float NoteOpacity = 100f;
        public float NoteBorderRadius;
        public float NoteWidth;
        public bool NoteEffectEnabled = true;
        public bool NoteGlowEnabled;
        public float NoteGlowSize = 20f;
        public float NoteGlowOpacity = 70f;
        public Color NoteGlowColor;

        public CounterStyle Counter = new CounterStyle();
        public string StatType; // null for keys

        public bool IsStat { get { return !string.IsNullOrEmpty(StatType); } }
        public bool IsDecorative { get { return !IsStat && string.IsNullOrEmpty(KeyName); } }

        public Color StateBackground(bool active) { return active ? ActiveBackground : Background; }
        public Color StateBorder(bool active) { return active ? ActiveBorder : Border; }
        public Color StateFont(bool active) { return active ? ActiveFont : Font; }
        public string StateImage(bool active)
        {
            string a = string.IsNullOrEmpty(ActiveImage) ? null : ActiveImage;
            string i = string.IsNullOrEmpty(InactiveImage) ? null : InactiveImage;
            if (active && a != null) return a;
            return i;
        }
        public string StateImageFit(bool active)
        {
            string a = string.IsNullOrEmpty(ActiveImage) ? null : ActiveImage;
            if (active && a != null) return ActiveImageFit ?? ImageFit ?? "cover";
            return IdleImageFit ?? ImageFit ?? "cover";
        }
    }

    public sealed class NoteSettings
    {
        public float Speed = 450f;
        public float TrackHeight = 222f;
        public bool Reverse;
        public bool Enabled = true;
        public string FadePosition = "auto";
    }

    public sealed class Preset
    {
        public string Name = "preset";
        public string FilePath;
        public string SelectedLayout = "4key";
        public Color BackgroundColor = new Color(0, 0, 0, 0);
        public NoteSettings Notes = new NoteSettings();
        public bool NoteEffect = true;
        public readonly Dictionary<string, List<KeyNode>> Nodes = new Dictionary<string, List<KeyNode>>(StringComparer.OrdinalIgnoreCase);
        public readonly Dictionary<string, SkinImage> Images = new Dictionary<string, SkinImage>(StringComparer.Ordinal);

        public List<string> LayoutNames { get { return Nodes.Keys.ToList(); } }

        public List<KeyNode> GetLayout(string layout)
        {
            List<KeyNode> list;
            if (layout != null && Nodes.TryGetValue(layout, out list) && list != null) return list;
            foreach (var pair in Nodes) if (pair.Value != null && pair.Value.Count > 0) return pair.Value;
            return new List<KeyNode>();
        }
    }

    public static class SkinLoader
    {
        public static Preset Load(string path)
        {
            var preset = new Preset();
            preset.FilePath = path;
            preset.Name = Path.GetFileNameWithoutExtension(path);
            var root = JObject.Parse(File.ReadAllText(path, System.Text.Encoding.UTF8));

            // --- embedded images -------------------------------------------------
            // Always parsed: the release (no-image) build still renders decorative/background
            // nodes, it only skips the per-key images.
            var images = root["embeddedLocalImages"] as JArray;
            if (images != null)
            {
                foreach (var item in images.OfType<JObject>())
                {
                    string id = (string)item["imageId"];
                    string b64 = (string)item["dataBase64"];
                    if (string.IsNullOrEmpty(id) || string.IsNullOrEmpty(b64)) continue;
                    try
                    {
                        preset.Images[id] = new SkinImage
                        {
                            Id = id,
                            Extension = (string)item["extension"] ?? "png",
                            Data = Convert.FromBase64String(b64)
                        };
                    }
                    catch (Exception e)
                    {
                        Main.Warn("无法解码内嵌图片 " + id + ": " + e.Message);
                    }
                }
            }

            // --- settings --------------------------------------------------------
            string bg = (string)root["backgroundColor"];
            preset.BackgroundColor = Paint.ParseColor(bg, new Color(0, 0, 0, 0));
            preset.NoteEffect = Bool(root, "noteEffect", true);
            string selected = (string)root["selectedKeyType"];
            if (!string.IsNullOrEmpty(selected)) preset.SelectedLayout = selected;

            var note = root["noteSettings"] as JObject;
            if (note != null)
            {
                preset.Notes.Speed = Num(note, "speed", 450f);
                preset.Notes.TrackHeight = Num(note, "trackHeight", 222f);
                preset.Notes.Reverse = Bool(note, "reverse", false);
                string fade = (string)note["fadePosition"];
                if (!string.IsNullOrEmpty(fade)) preset.Notes.FadePosition = fade;
            }

            // --- layouts ---------------------------------------------------------
            var keysRoot = root["keys"] as JObject;
            var posRoot = root["keyPositions"] as JObject;
            var statRoot = root["statPositions"] as JObject;
            var names = new List<string>();
            if (posRoot != null) foreach (var p in posRoot.Properties()) names.Add(p.Name);
            if (keysRoot != null) foreach (var p in keysRoot.Properties()) if (!names.Contains(p.Name)) names.Add(p.Name);
            if (statRoot != null) foreach (var p in statRoot.Properties()) if (!names.Contains(p.Name)) names.Add(p.Name);

            foreach (string layout in names)
            {
                var list = new List<KeyNode>();
                var keys = keysRoot != null ? keysRoot[layout] as JArray : null;
                var positions = posRoot != null ? posRoot[layout] as JArray : null;
                if (positions != null)
                {
                    for (int i = 0; i < positions.Count; i++)
                    {
                        var obj = positions[i] as JObject;
                        if (obj == null) continue;
                        var node = ParseNode(obj, i);
                        if (keys != null && i < keys.Count) node.KeyName = ((string)keys[i] ?? "").Trim();
                        list.Add(node);
                    }
                }
                // keys without a matching position are not rendered
                var stats = statRoot != null ? statRoot[layout] as JArray : null;
                if (stats != null)
                {
                    for (int i = 0; i < stats.Count; i++)
                    {
                        var obj = stats[i] as JObject;
                        if (obj == null) continue;
                        var node = ParseNode(obj, positions != null ? positions.Count + i : i);
                        node.StatType = (string)obj["statType"] ?? "kps";
                        list.Add(node);
                    }
                }
                list.Sort((a, b) => a.ZIndex != b.ZIndex ? a.ZIndex.CompareTo(b.ZIndex) : a.Order.CompareTo(b.Order));
                preset.Nodes[layout] = list;
            }

            if (preset.Nodes.Count == 0) throw new InvalidDataException("预设里没有任何键位布局 (keys/keyPositions)");
            if (!preset.Nodes.ContainsKey(preset.SelectedLayout))
                preset.SelectedLayout = preset.Nodes.Keys.First();
            return preset;
        }

        private static KeyNode ParseNode(JObject o, int order)
        {
            var n = new KeyNode();
            n.Order = order;
            n.Dx = Num(o, "dx", 0f);
            n.Dy = Num(o, "dy", 0f);
            n.Width = Mathf.Max(1f, Num(o, "width", 60f));
            n.Height = Mathf.Max(1f, Num(o, "height", 60f));
            n.ZIndex = (int)Num(o, "zIndex", 0f);
            n.Hidden = Bool(o, "hidden", false);

            n.ActiveImage = (string)o["activeImage"];
            n.InactiveImage = (string)o["inactiveImage"];
            n.ActiveTransparent = Bool(o, "activeTransparent", false);
            n.IdleTransparent = Bool(o, "idleTransparent", false);
            n.ImageFit = (string)o["imageFit"];
            n.IdleImageFit = (string)o["idleImageFit"];
            n.ActiveImageFit = (string)o["activeImageFit"];
            n.ImageMode = (string)o["imageMode"] ?? "replace";

            // DmNote defaults (elementDefaults.ts)
            n.Background = Paint.ParseColor((string)o["backgroundColor"], new Color(0.055f, 0.055f, 0.067f, 0.72f));
            n.ActiveBackground = Paint.ParseColor((string)o["activeBackgroundColor"], new Color(1f, 1f, 1f, 0.88f));
            n.Border = Paint.ParseColor((string)o["borderColor"], new Color(1f, 1f, 1f, 0.14f));
            n.ActiveBorder = Paint.ParseColor((string)o["activeBorderColor"], new Color(1f, 1f, 1f, 0.14f));
            n.BorderWidth = Num(o, "borderWidth", 1f);
            n.BorderRadius = Num(o, "borderRadius", 4f);
            n.FontSize = Num(o, "fontSize", 0f);
            n.Font = Paint.ParseColor((string)o["fontColor"], new Color(0.929f, 0.933f, 0.949f, 0.78f));
            n.ActiveFont = Paint.ParseColor((string)o["activeFontColor"], new Color(0.078f, 0.078f, 0.094f, 0.9f));
            n.FontFamily = (string)o["fontFamily"];
            n.DisplayText = (string)o["displayText"];
            n.FontWeight = (int)Num(o, "fontWeight", 700f);
            n.FontBold = n.FontWeight >= 600;
            n.FontItalic = Bool(o, "fontItalic", false);
            n.FontUnderline = Bool(o, "fontUnderline", false);
            n.FontStrikethrough = Bool(o, "fontStrikethrough", false);

            n.NoteColor = Paint.ParseColor((string)o["noteColor"], new Color(1f, 1f, 1f, 1f));
            n.NoteOpacity = Num(o, "noteOpacity", 80f);
            n.NoteBorderRadius = Num(o, "noteBorderRadius", 0f);
            n.NoteWidth = Num(o, "noteWidth", 0f);
            n.NoteEffectEnabled = Bool(o, "noteEffectEnabled", true);
            n.NoteGlowEnabled = Bool(o, "noteGlowEnabled", false);
            n.NoteGlowSize = Num(o, "noteGlowSize", 20f);
            n.NoteGlowOpacity = Num(o, "noteGlowOpacity", 70f);
            n.NoteGlowColor = Paint.ParseColor((string)o["noteGlowColor"], n.NoteColor);

            var c = o["counter"] as JObject;
            var counter = new CounterStyle();
            if (c != null)
            {
                counter.Enabled = Bool(c, "enabled", true);
                counter.Placement = (string)c["placement"] ?? "inside";
                counter.Align = (string)c["align"] ?? "bottom";
                counter.AlignMode = (string)c["alignMode"] ?? "center";
                var fill = c["fill"] as JObject;
                if (fill != null)
                {
                    counter.FillIdle = Paint.ParseColor((string)fill["idle"], counter.FillIdle);
                    counter.FillActive = Paint.ParseColor((string)fill["active"], counter.FillActive);
                }
                counter.Gap = Num(c, "gap", 4f);
                counter.FontSize = Num(c, "fontSize", 11f);
                counter.FontWeight = (int)Num(c, "fontWeight", 500f);
                counter.FontFamily = (string)c["fontFamily"];
                counter.FontBold = counter.FontWeight >= 600;
                counter.FontItalic = Bool(c, "fontItalic", false);
                counter.FontUnderline = Bool(c, "fontUnderline", false);
                counter.FontStrikethrough = Bool(c, "fontStrikethrough", false);
            }
            n.Counter = counter;
            return n;
        }

        private static float Num(JObject o, string name, float fallback)
        {
            var t = o[name];
            if (t == null || t.Type == JTokenType.Null) return fallback;
            try { return (float)t; } catch { return fallback; }
        }

        private static bool Bool(JObject o, string name, bool fallback)
        {
            var t = o[name];
            if (t == null || t.Type == JTokenType.Null) return fallback;
            try { return (bool)t; } catch { return fallback; }
        }
    }
}
