using UnityEngine;
using System;

namespace LastTrain.Config
{
    /// <summary>
    /// Параметры поезда (GDD, разделы 8, 14, 20.3). Скорости в м/с, ускорения в м/с².
    /// </summary>
    [CreateAssetMenu(menuName = "Last Train/Config/Train", fileName = "TrainConfig")]
    public sealed class TrainConfig : ScriptableObject
    {
        public const int NotchCount = 3;

        [Header("Скорость")]
        [Min(0f)] public float maxSpeed = 22f;
        [Tooltip("Целевая скорость для ступеней тяги 1–3")]
        public float[] tractionTargetSpeeds = { 6f, 13f, 22f };
        [Tooltip("Ускорение для ступеней тяги 1–3")]
        public float[] tractionAccelerations = { 0.6f, 0.9f, 1.1f };

        [Header("Торможение")]
        [Tooltip("Замедление для ступеней торможения 1–3")]
        public float[] brakeDecelerations = { 0.6f, 1.0f, 1.4f };
        [Min(0f)] public float emergencyDeceleration = 2.5f;
        [Tooltip("Выбег в нейтрали: замедление от трения")]
        [Min(0f)] public float coastDeceleration = 0.08f;
        [Tooltip("Плавность изменения ускорения (рывок), м/с³ — комфорт VR")]
        [Min(0.01f)] public float maxJerk = 1.5f;
        [Tooltip("Во сколько раз быстрее нарастает экстренное торможение")]
        [Min(1f)] public float emergencyJerkMultiplier = 4f;
        [Tooltip("За сколько м/с до целевой скорости ступени ускорение начинает плавно спадать")]
        [Min(0.1f)] public float tractionApproachBand = 1.5f;

        [Header("Рукоятка бдительности")]
        [Min(0f)] public float deadmanTimeout = 3f;
        [Min(0f)] public float serviceBrakeDeceleration = 1.0f;
        [Tooltip("Скорость подъезда малым ходом к зоне остановки")]
        [Min(0f)] public float creepSpeed = 1.5f;

        [Header("Прочность")]
        [Min(1f)] public float maxHull = 100f;
        [Tooltip("Доля прочности, восстанавливаемая на каждой станции (0 — без ремонта)")]
        [Range(0f, 1f)] public float stationRepairFraction = 0.1f;

        void OnValidate()
        {
            ConfigValidation.EnsureLength(ref tractionTargetSpeeds, NotchCount);
            ConfigValidation.EnsureLength(ref tractionAccelerations, NotchCount);
            ConfigValidation.EnsureLength(ref brakeDecelerations, NotchCount);
        }
    }
}

namespace LastTrain.Config
{
    static class ConfigValidation
    {
        public static void EnsureLength(ref float[] values, int length)
        {
            if (values == null)
                values = new float[length];
            else if (values.Length != length)
                Array.Resize(ref values, length);
        }
    }
}
