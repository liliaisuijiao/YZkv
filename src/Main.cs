using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using UnityModManagerNet;
using UnityEngine;

namespace YZkv
{
    public static class Main
    {
        public static UnityModManager.ModEntry Entry;
        public static Settings Config = new Settings();
        public static Preset Preset;
        public static Overlay Overlay;
        public static readonly Dictionary<string, int> Counts = new Dictionary<string, int>();

        // ---- key rebinding (Jipper-style: arm a slot, then press the new key) ----
        public static KeyNode RebindNode;
        public static string RebindLayout;
        public static bool RebindFromOverlay;
        public static int SettingsGuiFrame = -1000;

        public static void ArmRebind(string layout, KeyNode node, bool fromOverlay)
        {
            RebindLayout = layout;
            RebindNode = node;
            RebindFromOverlay = fromOverlay;
        }

        public static void CancelRebind()
        {
            RebindNode = null;
            RebindLayout = null;
            RebindFromOverlay = false;
        }

        public static string BindingFor(string layout, KeyNode node)
        {
            var ov = GetOverride(layout, node);
            if (ov != null && !string.IsNullOrEmpty(ov.Key)) return ov.Key;
            return node.KeyName;
        }

        public static string BindingDisplay(string layout, KeyNode node)
        {
            string raw = BindingFor(layout, node);
            if (string.IsNullOrEmpty(raw)) return "-";
            KeyCode code = Paint.ToKeyCode(raw);
            return code == KeyCode.None ? raw : Paint.KeyDisplay(code);
        }

        public static void ApplyBinding(string layout, KeyNode node, KeyCode code)
        {
            var ov = EnsureOverride(layout, node);
            ov.Key = code.ToString();
            SaveConfig();
        }
        private static List<string> _presetFiles = new List<string>();
        private static GameObject _host;
        private static bool _enabled = true;

        public static string ModDir
        {
            get { return Entry != null ? Path.GetDirectoryName(Entry.Path) : AppDomain.CurrentDomain.BaseDirectory; }
        }

        public static string PresetsDir
        {
            get { return Path.Combine(ModDir, "Presets"); }
        }

        public static bool Load(UnityModManager.ModEntry modEntry)
        {
            Entry = modEntry;
            try
            {
                Directory.CreateDirectory(PresetsDir);
                LoadConfig();
                ScanPresets();
                LoadPreset(Config.PresetFile);
                CreateHost();
                modEntry.OnToggle = OnToggle;
                modEntry.OnGUI = DrawSettings;
                modEntry.OnSaveGUI = (e) => SaveConfig();
                Log("YZkv loaded. Preset: " + (Preset != null ? Preset.Name : "(none)"));
                return true;
            }
            catch (Exception e)
            {
                Error("load failed: " + e);
                return false;
            }
        }

        private static void CreateHost()
        {
            if (_host != null) return;
            _host = new GameObject("YZkvOverlay");
            UnityEngine.Object.DontDestroyOnLoad(_host);
            Overlay = _host.AddComponent<Overlay>();
            Overlay.Rebuild();
        }

        private static bool OnToggle(UnityModManager.ModEntry entry, bool value)
        {
            _enabled = value;
            if (_host != null) _host.SetActive(value);
            return true;
        }

        // ------------------------------------------------------------------ presets
        public static void ScanPresets()
        {
            _presetFiles = new List<string>();
            try
            {
                if (Directory.Exists(PresetsDir))
                    _presetFiles.AddRange(Directory.GetFiles(PresetsDir, "*.json").OrderBy(f => f, StringComparer.OrdinalIgnoreCase));
            }
            catch (Exception e) { Warn("scan presets failed: " + e.Message); }
            if (_presetFiles.Count == 0) Warn("no .json preset found in " + PresetsDir);
        }

        public static List<string> PresetFiles { get { return _presetFiles; } }

        public static void LoadPreset(string path)
        {
            try
            {
                ScanPresets();
                if (_presetFiles.Count == 0) { Preset = null; return; }
                if (string.IsNullOrEmpty(path) || !File.Exists(path)) path = _presetFiles[0];
                Preset = SkinLoader.Load(path);
                Config.PresetFile = path;
                if (string.IsNullOrEmpty(Config.Layout) || !Preset.Nodes.ContainsKey(Config.Layout))
                    Config.Layout = Preset.SelectedLayout;
                if (Overlay != null) Overlay.Rebuild();
                Log("preset: " + Preset.Name + " / layout: " + Config.Layout
                    + " / nodes: " + Preset.GetLayout(Config.Layout).Count
                    + " / images: " + Preset.Images.Count);
                SaveConfig();
            }
            catch (Exception e)
            {
                Error("load preset failed: " + e);
            }
        }

        // ------------------------------------------------------------------ textures
        public static Texture2D GetTexture(string imageId)
        {
            if (Preset == null || string.IsNullOrEmpty(imageId)) return null;
            const string prefix = "dmnote-local-image://";
            if (imageId.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) imageId = imageId.Substring(prefix.Length);
            if (imageId.StartsWith("file://", StringComparison.OrdinalIgnoreCase)) imageId = imageId.Substring(7);
            int query = imageId.IndexOf('?');
            if (query >= 0) imageId = imageId.Substring(0, query);

            SkinImage image;
            if (!Preset.Images.TryGetValue(imageId, out image)) return null;
            if (image.Texture != null) return image.Texture;
            try
            {
                var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                tex.hideFlags = HideFlags.HideAndDontSave;
                if (!tex.LoadImage(image.Data))
                {
                    UnityEngine.Object.Destroy(tex);
                    Warn("image decode failed: " + imageId);
                    return null;
                }
                tex.wrapMode = TextureWrapMode.Clamp;
                tex.filterMode = FilterMode.Bilinear;
                image.Texture = tex;
                return tex;
            }
            catch (Exception e)
            {
                Warn("image load failed " + imageId + ": " + e.Message);
                return null;
            }
        }

        // ------------------------------------------------------------------ per-node overrides
        public static string OverrideKeyFor(string layout, KeyNode node)
        {
            return layout + "#" + node.Order;
        }

        public static NodeOverride GetOverride(string layout, KeyNode node)
        {
            NodeOverride ov;
            if (Config.Overrides == null) return null;
            if (Config.Overrides.TryGetValue(OverrideKeyFor(layout, node), out ov)) return ov;
            return null;
        }

        public static NodeOverride EnsureOverride(string layout, KeyNode node)
        {
            if (Config.Overrides == null) Config.Overrides = new Dictionary<string, NodeOverride>();
            string key = OverrideKeyFor(layout, node);
            NodeOverride ov;
            if (!Config.Overrides.TryGetValue(key, out ov) || ov == null)
            {
                ov = new NodeOverride();
                Config.Overrides[key] = ov;
            }
            return ov;
        }

        public static void RemoveOverride(string layout, KeyNode node)
        {
            if (Config.Overrides != null) Config.Overrides.Remove(OverrideKeyFor(layout, node));
        }

        public static void ClearLayoutOverrides()
        {
            string layout = Config.Layout;
            if (Config.Overrides == null || string.IsNullOrEmpty(layout)) return;
            var keys = new List<string>();
            foreach (var pair in Config.Overrides)
                if (pair.Key.StartsWith(layout + "#", StringComparison.Ordinal)) keys.Add(pair.Key);
            foreach (var key in keys) Config.Overrides.Remove(key);
            if (Overlay != null) Overlay.Rebuild();
            SaveConfig();
        }

        // ------------------------------------------------------------------ config
        public static void LoadConfig()
        {
            try
            {
                string path = Path.Combine(ModDir, "config.json");
                if (!File.Exists(path)) return;
                Config = JsonConvert.DeserializeObject<Settings>(File.ReadAllText(path)) ?? new Settings();
            }
            catch (Exception e)
            {
                Warn("read config.json failed: " + e.Message);
                Config = new Settings();
            }
        }

        public static void SaveConfig()
        {
            try
            {
                File.WriteAllText(Path.Combine(ModDir, "config.json"), JsonConvert.SerializeObject(Config, Formatting.Indented));
            }
            catch (Exception e) { Warn("save config.json failed: " + e.Message); }
        }

        // ------------------------------------------------------------------ key bindings (Jipper-style)
        private static List<List<KeyNode>> BuildBindingRows(List<KeyNode> nodes)
        {
            var sorted = new List<KeyNode>();
            foreach (var n in nodes) if (!n.IsStat && !n.IsDecorative) sorted.Add(n);
            sorted.Sort((a, b) =>
            {
                int ra = Mathf.RoundToInt(a.Dy / 10f);
                int rb = Mathf.RoundToInt(b.Dy / 10f);
                if (ra != rb) return ra.CompareTo(rb);
                return a.Dx.CompareTo(b.Dx);
            });

            var rows = new List<List<KeyNode>>();
            int current = int.MinValue;
            foreach (var node in sorted)
            {
                int r = Mathf.RoundToInt(node.Dy / 10f);
                if (rows.Count == 0 || r != current)
                {
                    rows.Add(new List<KeyNode>());
                    current = r;
                }
                rows[rows.Count - 1].Add(node);
            }
            return rows;
        }

        private static void DrawBindingSection()
        {
            GUILayout.Space(6f);
            GUILayout.Label("按键绑定 / Key bindings（点击按键 → 按你要绑的新键，Esc 取消）");
            GUILayout.BeginVertical("box");

            var rows = BuildBindingRows(Preset.GetLayout(Config.Layout));
            for (int r = 0; r < rows.Count; r++)
            {
                GUILayout.Label("第 " + (r + 1) + " 排 / row " + (r + 1) + ":");
                GUILayout.BeginHorizontal();
                foreach (var node in rows[r])
                {
                    bool armed = RebindNode == node && RebindLayout == Config.Layout;
                    string label = armed ? "[ 按新键… ]" : BindingDisplay(Config.Layout, node);
                    if (GUILayout.Button(label, GUILayout.Width(82f)) && !armed)
                        ArmRebind(Config.Layout, node, false);
                }
                GUILayout.EndHorizontal();
            }

            if (RebindNode != null && !RebindFromOverlay)
            {
                GUILayout.Space(2f);
                GUILayout.Label("请按新键…（Esc 取消） / Press a new key… (Esc cancels)");
            }
            GUILayout.EndVertical();
        }

        // ------------------------------------------------------------------ settings GUI
        private static void DrawSettings(UnityModManager.ModEntry entry)
        {
            SettingsGuiFrame = Time.frameCount;
            if (Preset == null)
            {
                GUILayout.Label("No preset loaded. Put a DM Note preset (.json) into:");
                GUILayout.Label(PresetsDir);
                if (GUILayout.Button("Rescan presets")) LoadPreset(null);
                return;
            }

            GUILayout.BeginHorizontal();
            GUILayout.Label("Preset: " + Preset.Name, GUILayout.Width(260f));
            if (GUILayout.Button("Reload", GUILayout.Width(90f))) LoadPreset(Preset.FilePath);
            if (GUILayout.Button("刷新画面 / Refresh", GUILayout.Width(150f)) && Overlay != null) Overlay.Rebuild();
            GUILayout.EndHorizontal();
            GUILayout.Label("File: " + Path.GetFileName(Preset.FilePath) + "   Images: " + Preset.Images.Count);

            GUILayout.Space(4f);
            GUILayout.Label("Key layout");
            GUILayout.BeginHorizontal();
            foreach (string layout in Preset.Nodes.Keys)
            {
                bool selected = string.Equals(layout, Config.Layout, StringComparison.OrdinalIgnoreCase);
                if (GUILayout.Button((selected ? "[x] " : "[ ] ") + layout, GUILayout.Width(80f)) && !selected)
                {
                    Config.Layout = layout;
                    if (Overlay != null) Overlay.Rebuild();
                    SaveConfig();
                }
            }
            GUILayout.EndHorizontal();

            DrawBindingSection();

            GUILayout.Space(6f);
            GUILayout.BeginHorizontal();
            Config.Visible = GUILayout.Toggle(Config.Visible, " Show overlay", GUILayout.Width(150f));
            Config.NoteEffect = GUILayout.Toggle(Config.NoteEffect, " Note effect (rain)", GUILayout.Width(190f));
            GUILayout.EndHorizontal();
            Config.IdleFallbackImage = GUILayout.Toggle(Config.IdleFallbackImage,
                " Show active image while idle (this skin hides keys when idle by default)");

            GUILayout.Space(4f);
            bool edit = GUILayout.Toggle(Config.EditMode, " 键位编辑模式 / Key position edit (F10)");
            if (edit != Config.EditMode)
            {
                Config.EditMode = edit;
                SaveConfig();
            }
            GUILayout.Label("拖动 = 移动按键 / drag to move    Ctrl+左键 = 改绑定 / rebind");
            GUILayout.Label("右键 = 重置该键 / right click resets one key    F10 = 退出编辑 / exit edit");
            if (GUILayout.Button("清除本布局的全部位置/绑定调整", GUILayout.Width(280f))) ClearLayoutOverrides();

            GUILayout.Space(6f);
            GUILayout.Label("Scale: " + Config.Scale.ToString("0.00"));
            Config.Scale = GUILayout.HorizontalSlider(Config.Scale, 0.3f, 2.5f);

            GUILayout.BeginHorizontal();
            GUILayout.Label("X offset", GUILayout.Width(60f));
            Config.OffsetX = GUILayout.HorizontalSlider(Config.OffsetX, -840f, 840f);
            GUILayout.Label(Mathf.RoundToInt(Config.OffsetX).ToString(), GUILayout.Width(50f));
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            GUILayout.Label("Y offset", GUILayout.Width(60f));
            Config.OffsetY = GUILayout.HorizontalSlider(Config.OffsetY, -840f, 840f);
            GUILayout.Label(Mathf.RoundToInt(Config.OffsetY).ToString(), GUILayout.Width(50f));
            GUILayout.EndHorizontal();

            GUILayout.Space(6f);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Reset counters", GUILayout.Width(120f)) && Overlay != null) Overlay.ResetCounters();
            if (GUILayout.Button("Reset scale/offset", GUILayout.Width(150f)))
            {
                Config.Scale = 1f;
                Config.OffsetX = 0f;
                Config.OffsetY = 0f;
                SaveConfig();
            }
            GUILayout.EndHorizontal();

            GUILayout.Space(4f);
            GUILayout.Label("Toggle overlay: F9 (ToggleKeyVk in config.json)");
        }

        // ------------------------------------------------------------------ logging
        public static void Log(string msg) { if (Entry != null) Entry.Logger.Log(msg); }
        public static void Warn(string msg) { if (Entry != null) Entry.Logger.Warning(msg); }
        public static void Error(string msg) { if (Entry != null) Entry.Logger.Error(msg); }
    }
}
