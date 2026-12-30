using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;

namespace MemoryWeaver.Game
{
    public enum Detail { Low, Medium, High }
    public enum Smoothing { Off, Low, High }
    public enum DisplayMode { Fullscreen, Window }

    /// <summary>
    /// What the player set, kept in gamesetting.ini so it can also be changed in a text editor.
    /// A missing or wrong value falls back to its default, and the rest of the file still counts.
    /// </summary>
    public sealed class GameSettings
    {
        public const int LeastWidth = 640, LeastHeight = 360, MostPixels = 16384;
        public const int LeastScale = 50, LeastFrames = 30, MostFrames = 500, LeastMouse = 10, MostMouse = 200;

        /// <summary>The size of the screen or window. Zero follows the display.</summary>
        public Vector2Int Resolution;
        public DisplayMode Mode = DisplayMode.Fullscreen;
        public bool VSync = true;
        /// <summary>Most frames a second without VSync. Zero is no limit.</summary>
        public int FrameLimit;
        /// <summary>Share of the full size at which the 3D picture is drawn, in percent.</summary>
        public int RenderScale = 100;
        public Detail Shadows = Detail.Medium;
        public Smoothing AntiAliasing = Smoothing.High;
        public bool Bloom = true;
        public int MouseSpeed = 100;
        readonly int[] _volumes = { 100, 100, 100, 100, 100 };

        string _onDisk;

        public int this[Bus bus]
        {
            get => _volumes[(int)bus];
            set => _volumes[(int)bus] = Mathf.Clamp(value, 0, 100);
        }

        /// <summary>Next to the game, where the player finds it. The Editor keeps a file of its own, so tests never touch the player's.</summary>
        public static string FilePath =>
            Path.Combine(Application.isEditor ? Application.temporaryCachePath : Path.GetDirectoryName(Application.dataPath), "gamesetting.ini");

        /// <summary>Reads the file, and writes one with the defaults when there is none.</summary>
        public static GameSettings Load()
        {
            var settings = new GameSettings();
            try
            {
                if (File.Exists(FilePath)) settings = Parse(File.ReadAllText(FilePath));
                else settings.Save();
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                Debug.LogWarning($"Settings were not read: {error.Message}");
            }
            // Only a change in the game rewrites the file, so an edit made meanwhile in a text editor survives.
            settings._onDisk = settings.ToIni();
            return settings;
        }

        public void Save()
        {
            string text = ToIni();
            if (text == _onDisk) return;
            try
            {
                File.WriteAllText(FilePath, text, new UTF8Encoding(true));
                _onDisk = text;
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                Debug.LogWarning($"Settings were not saved: {error.Message}");
            }
        }

        public string ToIni()
        {
            var ini = new StringBuilder();
            void Line(string text) => ini.Append(text).Append("\r\n");
            void Value(string key, object value, string help)
            {
                Line("; " + help);
                Line($"{key}={value}");
            }
            string OnOff(bool on) => on ? "On" : "Off";

            Line("; Memory Weaver: ค่าที่ตั้งไว้ แก้ตอนปิดเกม แล้วเปิดเกมใหม่");
            Line("; ค่าที่ผิดจะกลับเป็นค่าเริ่มต้น ลบไฟล์นี้เพื่อเริ่มใหม่ทั้งหมด");
            Line("");
            Line("[Graphics]");
            Value("Resolution", Resolution == Vector2Int.zero ? "Auto" : $"{Resolution.x}x{Resolution.y}", "Auto หรือ กว้างxสูง เช่น 1920x1080");
            Value("DisplayMode", Mode, "Fullscreen, Window");
            Value("VSync", OnOff(VSync), "On, Off");
            Value("FrameLimit", FrameLimit, $"0 = ไม่จำกัด หรือ {LeastFrames}-{MostFrames} (มีผลเมื่อ VSync=Off)");
            Value("RenderScale", RenderScale, $"{LeastScale}-100 ความคมของภาพ 3D เป็นเปอร์เซ็นต์ ยิ่งน้อยยิ่งลื่น");
            Value("Shadows", Shadows, "Low, Medium, High");
            Value("AntiAliasing", AntiAliasing, "Off, Low, High");
            Value("Bloom", OnOff(Bloom), "On, Off แสงฟุ้ง");
            Line("");
            Line("[Sound]");
            Line("; 0-100");
            foreach (Bus bus in Enum.GetValues(typeof(Bus))) Line($"{bus}={this[bus]}");
            Line("");
            Line("[Mouse]");
            Value("MouseSpeed", MouseSpeed, $"{LeastMouse}-{MostMouse}");
            return ini.ToString();
        }

        public static GameSettings Parse(string text)
        {
            var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (string raw in text.Split('\n'))
            {
                string line = raw.Trim().TrimStart('\uFEFF');
                int equals = line.IndexOf('=');
                if (equals < 1 || line[0] is ';' or '#') continue;
                values[line[..equals].Trim()] = line[(equals + 1)..].Trim();
            }

            var settings = new GameSettings();
            if (values.TryGetValue(nameof(Resolution), out string size)) settings.Resolution = ReadSize(size);
            settings.Mode = ReadName(values, "DisplayMode", settings.Mode);
            settings.VSync = ReadSwitch(values, nameof(VSync), settings.VSync);
            int limit = ReadNumber(values, nameof(FrameLimit), settings.FrameLimit);
            settings.FrameLimit = limit <= 0 ? 0 : Mathf.Clamp(limit, LeastFrames, MostFrames);
            settings.RenderScale = Mathf.Clamp(ReadNumber(values, nameof(RenderScale), settings.RenderScale), LeastScale, 100);
            settings.Shadows = ReadName(values, nameof(Shadows), settings.Shadows);
            settings.AntiAliasing = ReadName(values, nameof(AntiAliasing), settings.AntiAliasing);
            settings.Bloom = ReadSwitch(values, nameof(Bloom), settings.Bloom);
            foreach (Bus bus in Enum.GetValues(typeof(Bus))) settings[bus] = ReadNumber(values, bus.ToString(), settings[bus]);
            settings.MouseSpeed = Mathf.Clamp(ReadNumber(values, nameof(MouseSpeed), settings.MouseSpeed), LeastMouse, MostMouse);
            return settings;
        }

        static bool TryNumber(string text, out int number) =>
            int.TryParse(text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out number);

        static int ReadNumber(Dictionary<string, string> values, string key, int fallback) =>
            values.TryGetValue(key, out string text) && TryNumber(text, out int number) ? number : fallback;

        static bool ReadSwitch(Dictionary<string, string> values, string key, bool fallback) =>
            !values.TryGetValue(key, out string text) ? fallback
            : text.Equals("On", StringComparison.OrdinalIgnoreCase) || fallback && !text.Equals("Off", StringComparison.OrdinalIgnoreCase);

        static T ReadName<T>(Dictionary<string, string> values, string key, T fallback) where T : struct, Enum
        {
            if (values.TryGetValue(key, out string text))
                foreach (T value in Enum.GetValues(typeof(T)))
                    if (value.ToString().Equals(text, StringComparison.OrdinalIgnoreCase)) return value;
            return fallback;
        }

        static Vector2Int ReadSize(string text)
        {
            string[] parts = text.ToLowerInvariant().Split('x');
            if (parts.Length != 2 || !TryNumber(parts[0].Trim(), out int width) || !TryNumber(parts[1].Trim(), out int height)) return Vector2Int.zero;
            bool fits = width is >= LeastWidth and <= MostPixels && height is >= LeastHeight and <= MostPixels;
            return fits ? new Vector2Int(width, height) : Vector2Int.zero;
        }
    }
}
