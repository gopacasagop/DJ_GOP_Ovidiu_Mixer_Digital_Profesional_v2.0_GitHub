using System;
using System.Collections.Generic;
using System.Drawing;

namespace DJGopMixer.Models
{
    public record ColorTheme(string Name, Color Primary, Color Glow);

    public static class MixerThemes
    {
        public static readonly ColorTheme[] All = new ColorTheme[]
        {
            new("01. Cyan Electric",      Color.FromArgb(34, 211, 238),  Color.FromArgb(6, 182, 212)),
            new("02. Verde Neon",         Color.FromArgb(34, 197, 94),   Color.FromArgb(22, 163, 74)),
            new("03. Albastru Royal",     Color.FromArgb(59, 130, 246),  Color.FromArgb(37, 99, 235)),
            new("04. Roșu Laser",         Color.FromArgb(239, 68, 68),   Color.FromArgb(220, 38, 38)),
            new("05. Mov Ultra",          Color.FromArgb(168, 85, 247),  Color.FromArgb(147, 51, 234)),
            new("06. Roz Hot Pink",       Color.FromArgb(236, 72, 153),  Color.FromArgb(219, 39, 119)),
            new("07. Portocaliu Foc",     Color.FromArgb(249, 115, 22),  Color.FromArgb(234, 88, 12)),
            new("08. Galben Solar",       Color.FromArgb(234, 179, 8),   Color.FromArgb(202, 138, 4)),
            new("09. Turcoaz Club",       Color.FromArgb(20, 184, 166),  Color.FromArgb(13, 148, 136)),
            new("10. Lime Acid",          Color.FromArgb(132, 204, 22),  Color.FromArgb(101, 163, 13)),
            new("11. Magenta Disco",      Color.FromArgb(217, 70, 239),  Color.FromArgb(192, 38, 211)),
            new("12. Indigo Noapte",      Color.FromArgb(99, 102, 241),  Color.FromArgb(79, 70, 229)),
            new("13. Auriu VIP",          Color.FromArgb(245, 158, 11),  Color.FromArgb(217, 119, 6)),
            new("14. Smarald Studio",     Color.FromArgb(16, 185, 129),  Color.FromArgb(5, 150, 105)),
            new("15. Cer Senin (Sky)",    Color.FromArgb(56, 189, 248),  Color.FromArgb(14, 165, 233)),
            new("16. Coral Aprins",       Color.FromArgb(251, 113, 133), Color.FromArgb(244, 63, 94)),
            new("17. Violet Lavandă",     Color.FromArgb(139, 92, 246),  Color.FromArgb(124, 58, 237)),
            new("18. Alb Gheață (Ice)",   Color.FromArgb(226, 232, 240), Color.FromArgb(148, 163, 184)),
            new("19. Mentă Fresh",        Color.FromArgb(52, 211, 153),  Color.FromArgb(16, 185, 129)),
            new("20. Rubin Intens",       Color.FromArgb(225, 29, 72),   Color.FromArgb(190, 18, 60))
        };

        public static ColorTheme Get(int index)
        {
            if (index < 0 || index >= All.Length) return All[0];
            return All[index];
        }
    }

    public class EqPreset
    {
        public string Name { get; set; } = "Preset";
        public float[] Bands { get; set; } = new float[10];
    }

    public class OutputCardSettings
    {
        public string? CustomName { get; set; }
        public bool EqEnabled { get; set; } = false;
        public float[] EqBands { get; set; } = new float[10];
        public int ActivePresetIndex { get; set; } = -1;
        public List<EqPreset> Presets { get; set; } = CreateDefaultPresets();

        public float Balance { get; set; } = 0f; // -1.0 (L) to +1.0 (R)
        public bool DuckingEnabled { get; set; } = false;
        public int DuckingTargetPercent { get; set; } = 15;

        public static List<EqPreset> CreateDefaultPresets()
        {
            return new List<EqPreset>
            {
                new EqPreset { Name = "Preset 1", Bands = new float[10] },
                new EqPreset { Name = "Preset 2", Bands = new float[] { 5, 4, 2, 0, 0, 0, 1, 2, 2, 2 } },
                new EqPreset { Name = "Preset 3", Bands = new float[] { 4, 3, 1, 0, -1, 1, 3, 4, 4, 3 } },
                new EqPreset { Name = "Preset 4", Bands = new float[] { -2, -1, 1, 3, 4, 3, 1, 0, -1, -2 } },
                new EqPreset { Name = "Preset 5", Bands = new float[] { 5, 4, 1, -2, -1, 2, 4, 5, 5, 4 } }
            };
        }
    }

    public class InputCardSettings
    {
        public string? CustomName { get; set; }
        public List<string> RoutedOutputIds { get; set; } = new List<string>();
        public float DigitalBoostDb { get; set; } = 0f;
    }

    public class MixerAppSettings
    {
        public bool ShowUnplugged { get; set; } = true;
        public float DuckingMicThreshold { get; set; } = 0.08f;
        public int ColorThemeIndex { get; set; } = 0;
        public bool ReactiveBorderGlow { get; set; } = true;
        public Dictionary<string, OutputCardSettings> Outputs { get; set; } = new();
        public Dictionary<string, InputCardSettings> Inputs { get; set; } = new();

        public OutputCardSettings GetOrCreateOutput(string deviceId)
        {
            if (!Outputs.TryGetValue(deviceId, out var cfg))
            {
                cfg = new OutputCardSettings();
                Outputs[deviceId] = cfg;
            }
            if (cfg.EqBands == null || cfg.EqBands.Length != 10)
                cfg.EqBands = new float[10];
            if (cfg.Presets == null || cfg.Presets.Count < 5)
                cfg.Presets = OutputCardSettings.CreateDefaultPresets();
            return cfg;
        }

        public InputCardSettings GetOrCreateInput(string deviceId)
        {
            if (!Inputs.TryGetValue(deviceId, out var cfg))
            {
                cfg = new InputCardSettings();
                Inputs[deviceId] = cfg;
            }
            cfg.RoutedOutputIds ??= new List<string>();
            return cfg;
        }
    }

    public enum InputDeviceCategory
    {
        Microphone,
        LineInAux,
        StereoMix,
        Other
    }

    public class AudioDeviceInfo
    {
        public string Id { get; set; } = "";
        public string Name { get; set; } = "";
        public bool IsActive { get; set; }
        public bool IsOutput { get; set; }
        public bool IsGpuHdmi { get; set; }
        public int SlotNumber { get; set; } // 1..10 for real cards, 1..N for HDMI
        public InputDeviceCategory Category { get; set; } = InputDeviceCategory.Other;
        public bool HasHardwareBoost { get; set; }
        public float HardwareBoostMinDb { get; set; }
        public float HardwareBoostMaxDb { get; set; }
        public float HardwareBoostStepDb { get; set; }
        public float HardwareBoostCurrentDb { get; set; }
    }

    public struct LiveMeterSnapshot
    {
        public float Left;
        public float Right;
        public bool Muted;
        public bool Ducked;
        public int AppCount;
        public string TopAppName;
    }

    public class AppSessionInfo
    {
        public int ProcessId { get; set; }
        public string DisplayName { get; set; } = "";
        public float Volume { get; set; }
        public bool Mute { get; set; }
        public bool IsSystemSounds { get; set; }
        public bool IsActive { get; set; }
    }
}
