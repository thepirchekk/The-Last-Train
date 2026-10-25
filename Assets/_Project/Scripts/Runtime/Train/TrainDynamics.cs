using LastTrain.Config;
using UnityEngine;

namespace LastTrain.Train
{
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
            return deceleration <= 0f ? float.PositiveInfinity : Speed * Speed / (2f * deceleration);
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
                return Speed > 0f ? -brake : 0f;

            if (ThrottleNotch.IsTraction(command.notch) && command.tractionAllowed)
            {
                var index = command.notch - 1;
                var gap = Mathf.Min(_config.tractionTargetSpeeds[index], limit) - Speed;
                if (gap > 0f)
                    return _config.tractionAccelerations[index] * Mathf.Clamp01(gap / _config.tractionApproachBand);
            }

            // Нейтраль, заблокированная тяга или скорость выше целевой — выбег.
            return Speed > 0f ? -_config.coastDeceleration : 0f;
        }
    }
}
