using System.Collections.Generic;
using LastTrain.Config;
using UnityEngine;

namespace LastTrain.Motion
{
    /// <summary>
    /// Чистая математика платформы без MonoBehaviour: движение поезда → сглаживание → ограничение скорости
    /// изменения угла → лимит угла; толчки — отдельный слой с затуханием и своим ограничением скорости.
    /// </summary>
    public sealed class MotionFilter
    {
        struct Impulse
        {
            public float amplitude;
            public float rollShare;
            public float age;
        }

        const float ImpulseFrequency = 7f;
        const float ImpulseLifetimeInDecays = 4f;

        readonly MotionConfig _config;
        readonly List<Impulse> _impulses = new();

        float _smoothPitch;
        float _smoothRoll;
        float _basePitch;
        float _baseRoll;
        float _impulsePitch;
        float _impulseRoll;

        public float Pitch { get; private set; }
        public float Roll { get; private set; }
        public int ActiveImpulses => _impulses.Count;
        public bool IsNeutral => Mathf.Approximately(Pitch, 0f) && Mathf.Approximately(Roll, 0f);

        public MotionFilter(MotionConfig config)
        {
            _config = config;
        }

        /// <summary>Толчок силой 0..1 от максимального угла. rollShare — доля крена (−1..1), чтобы удары были не только вперёд.</summary>
        public void AddImpulse(float strength, float rollShare)
        {
            if (strength <= 0f)
                return;
            _impulses.Add(new Impulse { amplitude = Mathf.Clamp01(strength), rollShare = Mathf.Clamp(rollShare, -1f, 1f) });
        }

        /// <summary>Мгновенный сброс в ноль: платформа переподключилась и стоит в нейтрали физически.</summary>
        public void Reset()
        {
            _impulses.Clear();
            _smoothPitch = _smoothRoll = _basePitch = _baseRoll = _impulsePitch = _impulseRoll = 0f;
            Pitch = Roll = 0f;
        }

        public void Step(float dt, float longitudinalAcceleration, float lateralAcceleration, bool neutral)
        {
            if (dt <= 0f)
                return;

            var targetPitch = 0f;
            var targetRoll = 0f;
            if (neutral)
            {
                _impulses.Clear();
            }
            else
            {
                // Торможение — вперёд, разгон — назад.
                targetPitch = Mathf.Clamp(-longitudinalAcceleration * _config.pitchPerAcceleration, -_config.maxPitch, _config.maxPitch);
                targetRoll = Mathf.Clamp(lateralAcceleration * _config.rollPerLateralAcceleration, -_config.maxRoll, _config.maxRoll);
            }

            var k = _config.smoothingTime > 0f ? 1f - Mathf.Exp(-dt / _config.smoothingTime) : 1f;
            _smoothPitch += (targetPitch - _smoothPitch) * k;
            _smoothRoll += (targetRoll - _smoothRoll) * k;
            if (neutral)
            {
                // Возврат не должен отставать от сглаживания: цель сразу ноль, скорость задаёт returnToNeutralSpeed.
                _smoothPitch = _smoothRoll = 0f;
            }

            var baseRate = (neutral ? Mathf.Min(_config.returnToNeutralSpeed, _config.maxAngularSpeed) : _config.maxAngularSpeed) * dt;
            _basePitch = Mathf.MoveTowards(_basePitch, _smoothPitch, baseRate);
            _baseRoll = Mathf.MoveTowards(_baseRoll, _smoothRoll, baseRate);

            SampleImpulses(dt, out var impulsePitchTarget, out var impulseRollTarget);
            var impulseRate = (neutral ? _config.returnToNeutralSpeed : _config.impulseAngularSpeed) * dt;
            _impulsePitch = Mathf.MoveTowards(_impulsePitch, impulsePitchTarget, impulseRate);
            _impulseRoll = Mathf.MoveTowards(_impulseRoll, impulseRollTarget, impulseRate);

            Pitch = Mathf.Clamp(_basePitch + _impulsePitch, -_config.maxPitch, _config.maxPitch);
            Roll = Mathf.Clamp(_baseRoll + _impulseRoll, -_config.maxRoll, _config.maxRoll);
        }

        void SampleImpulses(float dt, out float pitch, out float roll)
        {
            pitch = 0f;
            roll = 0f;
            var decay = Mathf.Max(0.01f, _config.impulseDecayTime);
            for (var i = _impulses.Count - 1; i >= 0; i--)
            {
                var impulse = _impulses[i];
                impulse.age += dt;
                if (impulse.age > decay * ImpulseLifetimeInDecays)
                {
                    _impulses.RemoveAt(i);
                    continue;
                }
                _impulses[i] = impulse;

                // Затухающее колебание: первый полупериод — удар вперёд, дальше раскачка к нулю.
                var wave = Mathf.Exp(-impulse.age / decay) * Mathf.Sin(2f * Mathf.PI * ImpulseFrequency * impulse.age);
                pitch += wave * impulse.amplitude * _config.maxPitch * (1f - Mathf.Abs(impulse.rollShare) * 0.5f);
                roll += wave * impulse.amplitude * _config.maxRoll * impulse.rollShare;
            }
        }
    }
}
