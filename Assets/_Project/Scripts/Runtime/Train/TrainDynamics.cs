using LastTrain.Config;
using UnityEngine;

namespace LastTrain.Train
{
    /// <summary>
    /// Положения рукоятки машиниста (GDD, раздел 7.2): тяга 1–3, нейтраль, торможение 1–3, экстренное.
    /// </summary>
    public static class ThrottleNotch
    {
        public const int Emergency = -4;
        public const int MaxBrake = -3;
        public const int Neutral = 0;
        public const int MaxTraction = 3;

        public static bool IsTraction(int notch) => notch > Neutral;
        public static bool IsBrake(int notch) => notch < Neutral && notch > Emergency;

        public static string Label(int notch)
        {
            if (notch == Emergency)
                return "EMERG";
            if (notch < Neutral)
                return "B" + -notch;
            if (notch > Neutral)
                return "T" + notch;
            return "N";
        }
    }

    /// <summary>Источник команд машиниста для TrainController (рукоятка, отладочная клавиатура, тесты).</summary>
    public interface IThrottleInput
    {
        int Notch { get; }
        bool DeadmanActive { get; }
    }

    public struct TrainCommand
    {
        public int notch;
        public bool tractionAllowed;
        /// <summary>Рукоятка бдительности: служебное торможение.</summary>
        public bool deadmanBrake;
        /// <summary>Защита конца пути и прочие принудительные остановки: экстренное торможение.</summary>
        public bool protectionBrake;
        /// <summary>Ограничение скорости (подъезд малым ходом), м/с; null — без ограничения.</summary>
        public float? speedLimit;
    }

    /// <summary>
    /// Продольная динамика поезда без MonoBehaviour: скорость и ускорение с ограничением рывка (комфорт VR).
    /// Понятность важнее симуляции (GDD, раздел 8).
    /// </summary>
    public sealed class TrainDynamics
    {
        readonly TrainConfig _config;

        public float Speed { get; private set; }
        public float Acceleration { get; private set; }
        public float DesiredAcceleration { get; private set; }

        public TrainDynamics(TrainConfig config)
        {
            _config = config;
        }

        public void Reset(float speed = 0f)
        {
            Speed = Mathf.Max(0f, speed);
            Acceleration = 0f;
            DesiredAcceleration = 0f;
        }

        public void Step(float deltaTime, in TrainCommand command)
        {
            if (deltaTime <= 0f)
                return;

            DesiredAcceleration = ComputeDesired(command);
            var hardBrake = command.notch == ThrottleNotch.Emergency || command.protectionBrake;
            var jerk = _config.maxJerk * (hardBrake ? _config.emergencyJerkMultiplier : 1f);
            Acceleration = Mathf.MoveTowards(Acceleration, DesiredAcceleration, jerk * deltaTime);

            Speed = Mathf.Clamp(Speed + Acceleration * deltaTime, 0f, _config.maxSpeed);
            // Стоящий поезд не катится назад и не копит отрицательное ускорение.
            if (Speed <= 0f && Acceleration < 0f)
                Acceleration = 0f;
        }

        /// <summary>Тормозной путь при заданном замедлении, м.</summary>
        public float StoppingDistance(float deceleration)
        {
            if (deceleration <= 0f)
                return float.PositiveInfinity;
            return Speed * Speed / (2f * deceleration);
        }

        float ComputeDesired(in TrainCommand command)
        {
            if (command.notch == ThrottleNotch.Emergency)
                return -_config.emergencyDeceleration;

            var brake = 0f;
            if (ThrottleNotch.IsBrake(command.notch))
                brake = _config.brakeDecelerations[-command.notch - 1];
            if (command.deadmanBrake)
                brake = Mathf.Max(brake, _config.serviceBrakeDeceleration);
            if (command.protectionBrake)
                brake = Mathf.Max(brake, _config.emergencyDeceleration);
            var limit = command.speedLimit ?? float.PositiveInfinity;
            if (Speed > limit + 0.3f)
                brake = Mathf.Max(brake, _config.serviceBrakeDeceleration);
            if (brake > 0f)
            {
                if (Speed > 0f)
                    return -brake;
                return 0f;
            }

            if (ThrottleNotch.IsTraction(command.notch) && command.tractionAllowed)
            {
                var index = command.notch - 1;
                var gap = Mathf.Min(_config.tractionTargetSpeeds[index], limit) - Speed;
                if (gap > 0f)
                    return _config.tractionAccelerations[index] * Mathf.Clamp01(gap / _config.tractionApproachBand);
            }

            // Нейтраль, заблокированная тяга или скорость выше целевой — выбег.
            if (Speed > 0f)
                return -_config.coastDeceleration;
            return 0f;
        }
    }
}
