using System;
using UnityEngine;

namespace LastTrain.Train
{
    /// <summary>
    /// Дрожание предметов кабины при толчках вагона (GDD, раздел 25): трясутся пульты и мелочи, камера игрока — нет.
    /// Подписан на TrainImpulses, поэтому толчок любого источника виден в кабине.
    /// </summary>
    public sealed class CabShaker : MonoBehaviour
    {
        [SerializeField] Transform[] shaken = Array.Empty<Transform>();
        [Tooltip("Амплитуда смещения при силе толчка 1, м")]
        [SerializeField, Min(0f)] float amplitude = 0.006f;
        [SerializeField, Min(0.05f)] float decayTime = 0.35f;
        [SerializeField, Min(1f)] float frequency = 28f;
        [Tooltip("Свет, который на мгновение мигает при сильном толчке")]
        [SerializeField] Light flickerLight;

        Vector3[] _rest = Array.Empty<Vector3>();
        float _intensity;
        float _flickerUntil;
        float _seed;

        public float Intensity => _intensity;

        void Awake()
        {
            _rest = new Vector3[shaken.Length];
            for (var i = 0; i < shaken.Length; i++)
                _rest[i] = shaken[i] != null ? shaken[i].localPosition : Vector3.zero;
            _seed = UnityEngine.Random.value * 100f;
        }

        void OnEnable()
        {
            TrainImpulses.Emitted += OnImpulse;
        }

        void OnDisable()
        {
            TrainImpulses.Emitted -= OnImpulse;
            _intensity = 0f;
            Apply();
        }

        void OnImpulse(ImpulseKind kind, float strength)
        {
            Shake(strength);
            // Мигаем только включённым светом: в обесточенной кабине толчок свет не зажигает.
            if (strength >= 0.5f && flickerLight != null && flickerLight.enabled)
                _flickerUntil = Time.time + 0.12f * strength;
        }

        /// <summary>Мигание света кабины (директор ужаса); выключенный свет не трогает.</summary>
        public void Flicker(float duration)
        {
            if (flickerLight != null && flickerLight.enabled)
                _flickerUntil = Mathf.Max(_flickerUntil, Time.time + duration);
        }

        public void Shake(float strength)
        {
            _intensity = Mathf.Max(_intensity, Mathf.Clamp01(strength));
        }

        void Update()
        {
            if (flickerLight != null && Time.time < _flickerUntil)
                flickerLight.enabled = Mathf.Repeat(Time.time * 30f, 1f) > 0.5f;
            else if (flickerLight != null && _flickerUntil > 0f)
            {
                flickerLight.enabled = true;
                _flickerUntil = 0f;
            }
            if (_intensity <= 0f)
                return;
            _intensity = Mathf.Max(0f, _intensity - Time.deltaTime / decayTime);
            Apply();
        }

        void Apply()
        {
            var t = Time.time * frequency;
            for (var i = 0; i < shaken.Length; i++)
            {
                if (shaken[i] == null)
                    continue;
                var offset = new Vector3(Mathf.PerlinNoise(_seed + i, t) - 0.5f, Mathf.PerlinNoise(t, _seed - i) - 0.5f, Mathf.PerlinNoise(_seed * 2f + i, t * 0.7f) - 0.5f);
                shaken[i].localPosition = _rest[i] + offset * (2f * amplitude * _intensity);
            }
        }
    }
}
