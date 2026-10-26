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
        public const string ShockZap = ProjectPaths.Audio + "/Placeholder/sfx_shock_zap.wav";
        public const string HornLoop = ProjectPaths.Audio + "/Placeholder/sfx_horn_loop.wav";
        public const string HornEmpty = ProjectPaths.Audio + "/Placeholder/sfx_horn_empty.wav";
        public const string PowerDown = ProjectPaths.Audio + "/Placeholder/sfx_power_down.wav";
        public const string CrawlerRustle = ProjectPaths.Audio + "/Placeholder/sfx_crawler_rustle_loop.wav";
        public const string CrawlerSteps = ProjectPaths.Audio + "/Placeholder/sfx_crawler_steps_loop.wav";
        public const string CrawlerLand = ProjectPaths.Audio + "/Placeholder/sfx_crawler_land.wav";
        public const string CrawlerShriek = ProjectPaths.Audio + "/Placeholder/sfx_crawler_shriek.wav";
        public const string RoofBreach = ProjectPaths.Audio + "/Placeholder/sfx_roof_breach.wav";
        public const string BruteRoar = ProjectPaths.Audio + "/Placeholder/sfx_brute_roar.wav";
        public const string BruteStunned = ProjectPaths.Audio + "/Placeholder/sfx_brute_stunned.wav";
        public const string BruteImpact = ProjectPaths.Audio + "/Placeholder/sfx_brute_impact.wav";
        public const string TunnelKnock = ProjectPaths.Audio + "/Placeholder/sfx_tunnel_knock.wav";
        public const string TunnelGrowl = ProjectPaths.Audio + "/Placeholder/sfx_tunnel_growl.wav";
        public const string TunnelScrape = ProjectPaths.Audio + "/Placeholder/sfx_tunnel_scrape.wav";
        public const string MenuMusic = ProjectPaths.Audio + "/Placeholder/music_menu_drone_loop.wav";
        public const string WheelsLoop = ProjectPaths.Audio + "/Placeholder/sfx_wheels_loop.wav";
        public const string RailJoint = ProjectPaths.Audio + "/Placeholder/sfx_rail_joint.wav";
        public const string BrakeSqueal = ProjectPaths.Audio + "/Placeholder/sfx_brake_squeal_loop.wav";
        public const string AlarmBeep = ProjectPaths.Audio + "/Placeholder/sfx_alarm_low_hull.wav";
        public const string ProximityTick = ProjectPaths.Audio + "/Placeholder/sfx_proximity_tick.wav";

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
            // Разряд: треск дуги с гулом 100 Гц.
            var crackle = 0f;
            Write(ShockZap, 0.9f, 12, (t, noise) =>
            {
                if (noise > 0.93f || noise < -0.93f)
                    crackle = noise;
                crackle *= 0.97f;
                var hum = 0.35f * Mathf.Sign(Mathf.Sin(2f * Mathf.PI * 100f * t)) * Decay(t, 0.35f);
                return (0.8f * crackle + 0.3f * noise * Decay(t, 0.08f) + hum) * Mathf.Clamp01((0.9f - t) / 0.15f);
            });
            // Гудок: аккорд 310 + 370 Гц с вибрато 5 Гц, ровно 1 с — бесшовная петля.
            Write(HornLoop, 1f, 13, (t, _) =>
            {
                var vibrato = 1f + 0.004f * Mathf.Sin(2f * Mathf.PI * 5f * t);
                var a = Mathf.Sin(2f * Mathf.PI * 310f * t * vibrato);
                var b = Mathf.Sin(2f * Mathf.PI * 370f * t * vibrato);
                return 0.32f * (float)Math.Tanh(2.5f * (a + 0.8f * b));
            }, loopable: true);
            // Воздух кончился: гудок захлёбывается.
            Write(HornEmpty, 0.5f, 14, (t, noise) =>
                0.3f * (float)Math.Tanh(2f * Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(300f, 120f, t / 0.5f) * t)) * Decay(t, 0.15f) + 0.15f * noise * Decay(t, 0.2f));
            // Обесточивание: удар, затем падающий вой двигателя.
            Write(PowerDown, 2.5f, 15, (t, noise) =>
            {
                var clunk = 0.6f * Mathf.Sin(2f * Mathf.PI * 60f * t) * Decay(t, 0.08f) + 0.3f * noise * Decay(t, 0.03f);
                var frequency = Mathf.Lerp(420f, 40f, Mathf.Sqrt(t / 2.5f));
                var whine = 0.25f * Mathf.Sin(2f * Mathf.PI * frequency * t) * Mathf.Clamp01((2.5f - t) / 1.5f);
                return clunk + whine;
            });
            // Ползун: шорох когтей по бетону (петля 2 с), шаги по крыше (петля 1 с, 5 ударов), удар о крышу, визг.
            var scrape = 0f;
            Write(CrawlerRustle, 2f, 16, (t, noise) =>
            {
                scrape += (noise - scrape) * 0.18f;
                var envelope = 0.5f + 0.5f * Mathf.Sin(2f * Mathf.PI * 3f * t) * Mathf.Sin(2f * Mathf.PI * 0.5f * t);
                return 0.5f * scrape * envelope;
            }, loopable: true);
            Write(CrawlerSteps, 1f, 17, (t, noise) =>
            {
                var local = t % 0.2f;
                return 0.55f * noise * Decay(local, 0.006f) + 0.4f * Mathf.Sin(2f * Mathf.PI * 140f * local) * Decay(local, 0.02f);
            }, loopable: true);
            Write(CrawlerLand, 0.9f, 18, (t, noise) =>
                0.9f * Mathf.Sin(2f * Mathf.PI * 55f * t) * Decay(t, 0.12f) + 0.5f * noise * Decay(t, 0.05f) + 0.2f * Mathf.Sin(2f * Mathf.PI * 410f * t) * Decay(t, 0.3f));
            Write(CrawlerShriek, 0.9f, 19, (t, noise) =>
            {
                var frequency = 900f + 500f * Mathf.Sin(2f * Mathf.PI * 7f * t) + 300f * t;
                return 0.35f * (float)Math.Tanh(3f * Mathf.Sin(2f * Mathf.PI * frequency * t)) * Mathf.Clamp01(t / 0.05f) * Mathf.Clamp01((0.9f - t) / 0.3f) + 0.1f * noise;
            });
            Write(RoofBreach, 1.4f, 20, (t, noise) =>
            {
                var tear = 0.4f * (float)Math.Tanh(4f * Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(260f, 90f, t / 1.4f) * t)) * Decay(t, 0.6f);
                return tear + 0.5f * noise * Decay(t, 0.15f) + 0.7f * Mathf.Sin(2f * Mathf.PI * 48f * t) * Decay(t, 0.1f);
            });
            // Громила: низкий рёв с хрипом, стон оглушения, лобовой удар.
            var rasp = 0f;
            Write(BruteRoar, 1.8f, 21, (t, noise) =>
            {
                rasp += (noise - rasp) * 0.3f;
                var frequency = 70f + 25f * Mathf.Sin(2f * Mathf.PI * 1.3f * t);
                var envelope = Mathf.Clamp01(t / 0.25f) * Mathf.Clamp01((1.8f - t) / 0.6f);
                return envelope * (0.5f * (float)Math.Tanh(3f * Mathf.Sin(2f * Mathf.PI * frequency * t)) + 0.35f * rasp);
            });
            Write(BruteStunned, 1.4f, 22, (t, noise) =>
                0.4f * Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(150f, 60f, t / 1.4f) * t) * Mathf.Clamp01(t / 0.1f) * Decay(t, 0.7f) + 0.1f * noise * Decay(t, 0.4f));
            Write(BruteImpact, 1.2f, 23, (t, noise) =>
                0.9f * Mathf.Sin(2f * Mathf.PI * 40f * t) * Decay(t, 0.2f) + 0.7f * noise * Decay(t, 0.08f) + 0.3f * Mathf.Sin(2f * Mathf.PI * 230f * t) * Decay(t, 0.45f));
            // Директор ужаса: стук по металлу, далёкий рык, скрежет.
            Write(TunnelKnock, 1.2f, 24, (t, noise) =>
            {
                var local = t % 0.4f;
                return t < 1.2f ? 0.5f * Mathf.Sin(2f * Mathf.PI * 180f * local) * Decay(local, 0.04f) + 0.3f * noise * Decay(local, 0.01f) : 0f;
            });
            var growl = 0f;
            Write(TunnelGrowl, 2.2f, 25, (t, noise) =>
            {
                growl += (noise - growl) * 0.05f;
                return 0.6f * growl * Mathf.Sin(Mathf.PI * t / 2.2f) + 0.15f * Mathf.Sin(2f * Mathf.PI * 55f * t) * Mathf.Sin(Mathf.PI * t / 2.2f);
            });
            var metal = 0f;
            Write(TunnelScrape, 1.6f, 26, (t, noise) =>
            {
                metal += (noise - metal) * 0.4f;
                return (0.3f * metal + 0.2f * Mathf.Sin(2f * Mathf.PI * (900f + 200f * Mathf.Sin(2f * Mathf.PI * 2f * t)) * t)) * Mathf.Sin(Mathf.PI * t / 1.6f);
            });
            // Гул колёс: низкочастотный шум и гармоники мотора, петля 2 с.
            var rumble = 0f;
            Write(WheelsLoop, 2f, 28, (t, noise) =>
            {
                rumble += (noise - rumble) * 0.04f;
                return 0.9f * rumble + 0.12f * Mathf.Sin(2f * Mathf.PI * 50f * t) + 0.06f * Mathf.Sin(2f * Mathf.PI * 150f * t);
            }, loopable: true);
            // Стык: глухой удар колеса и короткий металлический отзвук.
            Write(RailJoint, 0.18f, 29, (t, noise) => 0.7f * Mathf.Sin(2f * Mathf.PI * 65f * t) * Decay(t, 0.03f) + 0.25f * noise * Decay(t, 0.006f) + 0.15f * Mathf.Sin(2f * Mathf.PI * 900f * t) * Decay(t, 0.02f));
            // Визг тормозов: высокий тон с дрожанием.
            Write(BrakeSqueal, 2f, 30, (t, noise) => 0.22f * Mathf.Sin(2f * Mathf.PI * (2600f + 40f * Mathf.Sin(2f * Mathf.PI * 3f * t)) * t) + 0.05f * noise, loopable: true);
            // Сирена низкой прочности: два тона.
            Write(AlarmBeep, 0.8f, 31, (t, _) => 0.35f * Mathf.Sign(Mathf.Sin(2f * Mathf.PI * (t < 0.4f ? 880f : 620f) * t)) * Mathf.Clamp01((0.4f - t % 0.4f) / 0.03f) * Mathf.Clamp01(t % 0.4f / 0.01f));
            // Тикание приближения Громилы.
            Write(ProximityTick, 0.06f, 32, (t, _) => 0.5f * Mathf.Sin(2f * Mathf.PI * 1400f * t) * Decay(t, 0.015f));
            // Тревожный гул меню: два расстроенных низких тона с медленной пульсацией, период 8 с для бесшовной петли.
            Write(MenuMusic, 8f, 27, (t, _) =>
                0.22f * Mathf.Sin(2f * Mathf.PI * 55f * t) * (0.7f + 0.3f * Mathf.Sin(2f * Mathf.PI * 0.25f * t))
                + 0.12f * Mathf.Sin(2f * Mathf.PI * 82.5f * t) * (0.6f + 0.4f * Mathf.Sin(2f * Mathf.PI * 0.125f * t))
                + 0.05f * Mathf.Sin(2f * Mathf.PI * 220f * t) * Mathf.Max(0f, Mathf.Sin(2f * Mathf.PI * 0.5f * t)), loopable: true);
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

        /// <param name="loopable">Без затухания в конце: для бесшовной петли частоты должны давать целое число периодов.</param>
        static void Write(string assetPath, float duration, int seed, Func<float, float, float> synth, bool loopable = false)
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
                var fadeOut = loopable ? 1f : Mathf.Clamp01((count - i) / (SampleRate * 0.003f));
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
