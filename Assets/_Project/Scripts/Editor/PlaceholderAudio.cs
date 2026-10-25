using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace LastTrain.EditorTools
{
    /// <summary>
    /// Синтезирует временные WAV-звуки механики кабины до финального саунд-дизайна (Фаза 16).
    /// </summary>
    static class PlaceholderAudio
    {
        const int SampleRate = 44100;

        public const string ButtonPress = ProjectPaths.Audio + "/Placeholder/sfx_button_press.wav";
        public const string ButtonRelease = ProjectPaths.Audio + "/Placeholder/sfx_button_release.wav";
        public const string LeverGrab = ProjectPaths.Audio + "/Placeholder/sfx_lever_grab.wav";
        public const string StartupStep = ProjectPaths.Audio + "/Placeholder/sfx_startup_step.wav";
        public const string StartupReady = ProjectPaths.Audio + "/Placeholder/sfx_startup_ready.wav";
        public const string ErrorBuzz = ProjectPaths.Audio + "/Placeholder/sfx_error_buzz.wav";
        public const string GateOpen = ProjectPaths.Audio + "/Placeholder/sfx_depot_gate_open.wav";
        public const string LeverNotch = ProjectPaths.Audio + "/Placeholder/sfx_lever_notch.wav";
        public const string EmergencyBrake = ProjectPaths.Audio + "/Placeholder/sfx_emergency_brake.wav";
        public const string DoorOpen = ProjectPaths.Audio + "/Placeholder/sfx_doors_open.wav";
        public const string DoorClose = ProjectPaths.Audio + "/Placeholder/sfx_doors_close.wav";

        public static void CreateAll()
        {
            if (!AssetDatabase.IsValidFolder(ProjectPaths.Audio + "/Placeholder"))
                AssetDatabase.CreateFolder(ProjectPaths.Audio, "Placeholder");

            Write(ButtonPress, 0.05f, 1, (t, noise) => 0.6f * noise * Decay(t, 0.002f) + 0.5f * Mathf.Sin(2f * Mathf.PI * 1800f * t) * Decay(t, 0.008f));
            Write(ButtonRelease, 0.035f, 2, (t, noise) => 0.25f * noise * Decay(t, 0.0015f) + 0.3f * Mathf.Sin(2f * Mathf.PI * 2600f * t) * Decay(t, 0.006f));
            Write(LeverGrab, 0.12f, 3, (t, noise) => 0.3f * noise * Decay(t, 0.006f) + 0.6f * Mathf.Sin(2f * Mathf.PI * 180f * t) * Decay(t, 0.035f));
            Write(StartupStep, 0.22f, 4, (t, _) => 0.35f * Mathf.Sin(2f * Mathf.PI * 880f * t) * (t < 0.08f || t > 0.12f ? 1f : 0f) * Decay(t % 0.12f, 0.05f));
            Write(StartupReady, 0.6f, 5, (t, _) => 0.35f * Mathf.Sin(2f * Mathf.PI * (t < 0.2f ? 660f : t < 0.4f ? 830f : 990f) * t) * Decay(t % 0.2f, 0.12f));
            Write(ErrorBuzz, 0.25f, 6, (t, _) => 0.3f * Mathf.Sign(Mathf.Sin(2f * Mathf.PI * 140f * t)) * Mathf.Clamp01((0.25f - t) / 0.05f));
            // Щелчок фиксатора ступени: короткий металлический удар.
            Write(LeverNotch, 0.06f, 8, (t, noise) => 0.4f * noise * Decay(t, 0.003f) + 0.45f * Mathf.Sin(2f * Mathf.PI * 1250f * t) * Decay(t, 0.012f) + 0.25f * Mathf.Sin(2f * Mathf.PI * 3100f * t) * Decay(t, 0.006f));
            // Экстренное: удар крана и шипение сбрасываемого воздуха.
            var hiss = 0f;
            Write(EmergencyBrake, 1.2f, 9, (t, noise) =>
            {
                hiss += (noise - hiss) * 0.35f;
                var thump = 0.6f * Mathf.Sin(2f * Mathf.PI * 70f * t) * Decay(t, 0.06f);
                return thump + 0.45f * hiss * Mathf.Clamp01(t / 0.05f) * Decay(t, 0.5f);
            });
            // Пневматика дверей; закрытие предваряет двухтоновый сигнал «Осторожно, двери закрываются».
            var doorHiss = 0f;
            Write(DoorOpen, 1.4f, 10, (t, noise) =>
            {
                doorHiss += (noise - doorHiss) * 0.25f;
                return 0.35f * doorHiss * Mathf.Clamp01(t / 0.05f) * Decay(t, 0.45f) + (t > 1.25f ? 0.4f * Mathf.Sin(2f * Mathf.PI * 90f * t) * Decay(t - 1.25f, 0.04f) : 0f);
            });
            var closeHiss = 0f;
            Write(DoorClose, 2.4f, 11, (t, noise) =>
            {
                closeHiss += (noise - closeHiss) * 0.25f;
                var chime = t < 0.7f ? 0.25f * Mathf.Sin(2f * Mathf.PI * (t < 0.35f ? 740f : 587f) * t) * Decay(t % 0.35f, 0.25f) : 0f;
                var hissPart = t > 0.7f ? 0.3f * closeHiss * Decay(t - 0.7f, 0.5f) : 0f;
                var slam = t > 2.2f ? 0.5f * Mathf.Sin(2f * Mathf.PI * 80f * t) * Decay(t - 2.2f, 0.04f) : 0f;
                return chime + hissPart + slam;
            });
            var lowpass = 0f;
            Write(GateOpen, 3.5f, 7, (t, noise) =>
            {
                lowpass += (noise - lowpass) * 0.02f;
                var clank = t < 0.15f ? 0.5f * Mathf.Sin(2f * Mathf.PI * 95f * t) * Decay(t, 0.05f) : 0f;
                var envelope = Mathf.Clamp01(t / 0.3f) * Mathf.Clamp01((3.5f - t) / 0.6f);
                return 2.5f * lowpass * envelope + clank;
            });
        }

        public static AudioClip Load(string path) => AssetDatabase.LoadAssetAtPath<AudioClip>(path);

        static float Decay(float t, float tau) => Mathf.Exp(-t / tau);

        static void Write(string assetPath, float duration, int seed, Func<float, float, float> synth)
        {
            if (File.Exists(assetPath))
                return;

            var random = new System.Random(seed);
            var count = Mathf.CeilToInt(duration * SampleRate);
            var samples = new short[count];
            for (var i = 0; i < count; i++)
            {
                var t = i / (float)SampleRate;
                var noise = (float)(random.NextDouble() * 2.0 - 1.0);
                var fadeOut = Mathf.Clamp01((count - i) / (SampleRate * 0.003f));
                samples[i] = (short)(Mathf.Clamp(synth(t, noise) * fadeOut, -1f, 1f) * short.MaxValue);
            }

            using (var stream = new FileStream(assetPath, FileMode.Create))
            using (var writer = new BinaryWriter(stream))
            {
                var dataSize = count * sizeof(short);
                writer.Write(new[] { 'R', 'I', 'F', 'F' });
                writer.Write(36 + dataSize);
                writer.Write(new[] { 'W', 'A', 'V', 'E', 'f', 'm', 't', ' ' });
                writer.Write(16);
                writer.Write((short)1);
                writer.Write((short)1);
                writer.Write(SampleRate);
                writer.Write(SampleRate * sizeof(short));
                writer.Write((short)sizeof(short));
                writer.Write((short)16);
                writer.Write(new[] { 'd', 'a', 't', 'a' });
                writer.Write(dataSize);
                foreach (var sample in samples)
                    writer.Write(sample);
            }

            AssetDatabase.ImportAsset(assetPath);
        }
    }
}
