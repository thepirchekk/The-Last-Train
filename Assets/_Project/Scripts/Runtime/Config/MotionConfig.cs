using UnityEngine;

namespace LastTrain.Config
{
    /// <summary>
    /// Параметры FutuRift V2 (GDD, раздел 16). Конкретные пределы уточняются по официальному SDK.
    /// </summary>
    [CreateAssetMenu(menuName = "Last Train/Config/Motion", fileName = "MotionConfig")]
    public sealed class MotionConfig : ScriptableObject
    {
        [Header("Пределы")]
        [Range(0f, 30f)] public float maxPitch = 10f;
        [Range(0f, 30f)] public float maxRoll = 8f;
        [Tooltip("Максимальная скорость изменения угла, град/с")]
        [Min(0.1f)] public float maxAngularSpeed = 20f;

        [Header("Отображение движения поезда")]
        [Tooltip("Градусов pitch на 1 м/с² продольного ускорения")]
        public float pitchPerAcceleration = 4f;
        [Tooltip("Градусов roll на 1 м/с² бокового ускорения")]
        public float rollPerLateralAcceleration = 5.3f;
        [Min(0f)] public float smoothingTime = 0.25f;
        [Tooltip("Скорость безопасного возврата в нейтраль, град/с")]
        [Min(0.1f)] public float returnToNeutralSpeed = 10f;

        [Header("Импульсы")]
        [Range(0f, 1f)] public float crawlerLandingImpulse = 0.6f;
        [Range(0f, 1f)] public float roofTremor = 0.1f;
        [Range(0f, 1f)] public float bruteImpactImpulse = 1f;
        [Range(0f, 1f)] public float emergencyBrakeImpulse = 0.5f;
        [Min(0.01f)] public float impulseDecayTime = 0.35f;
        [Tooltip("Ограничение скорости изменения угла для толчков, град/с: быстрее движения поезда, но без рывка")]
        [Min(0.1f)] public float impulseAngularSpeed = 90f;
    }
}
