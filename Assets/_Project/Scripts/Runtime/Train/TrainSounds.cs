using UnityEngine;

namespace LastTrain.Train
{
    /// <summary>Разгон зависит от ускорения; ход, колёса и стоянка звучат отдельными слоями.</summary>
    public sealed class TrainSounds : MonoBehaviour
    {
        [SerializeField] TrainController train;
        [SerializeField] AudioSource wheels;
        [SerializeField] AudioSource departure;
        [SerializeField] AudioSource brakes;
        [SerializeField] AudioClip brakeStart;
        [SerializeField] AudioClip cruiseLoop;
        [SerializeField] AudioClip stationaryLoop;

        AudioSource _cruise;
        AudioSource _stationary;
        bool _accelerating;
        bool _braking;
        bool _cruiseEstablished;

        void Awake()
        {
            if (train == null)
                train = GetComponentInParent<TrainController>();
            _cruise = CreateLoop("Running motor", cruiseLoop, 0.55f);
            _stationary = CreateLoop("Stationary motor", stationaryLoop, 0.45f);
        }

        AudioSource CreateLoop(string label, AudioClip clip, float volume)
        {
            var child = new GameObject(label);
            child.transform.SetParent(transform, false);
            var source = child.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = true;
            source.clip = clip;
            source.volume = volume;
            if (wheels != null)
            {
                source.outputAudioMixerGroup = wheels.outputAudioMixerGroup;
                source.spatialBlend = wheels.spatialBlend;
                source.rolloffMode = wheels.rolloffMode;
                source.minDistance = wheels.minDistance;
                source.maxDistance = wheels.maxDistance;
            }
            return source;
        }

        void Update()
        {
            if (train == null || AudioListener.pause || Time.timeScale <= 0f)
                return;

            bool moving = !train.IsStopped;
            bool braking = moving && (train.Notch < ThrottleNotch.Neutral ||
                train.ProtectionBraking || train.DeadmanBraking || train.ForceBrake);
            // Hysteresis prevents repeated starts near zero acceleration.
            bool accelerating = moving && !braking && train.Notch > ThrottleNotch.Neutral
                && train.Acceleration > (_accelerating ? 0.03f : 0.08f);

            if (!moving)
                _cruiseEstablished = false;
            else if (!accelerating)
                _cruiseEstablished = true;

            SetLoop(wheels, moving);
            SetLoop(_stationary, !moving);
            // Once normal running begins, keep it under any subsequent acceleration.
            SetLoop(_cruise, moving && _cruiseEstablished);
            if (departure != null)
            {
                float fullAcceleration = 1.1f;
                if (train.Config != null && train.Config.tractionAccelerations != null)
                    foreach (float a in train.Config.tractionAccelerations)
                        fullAcceleration = Mathf.Max(fullAcceleration, a);
                float target = Mathf.Lerp(0.9f, 1.18f,
                    Mathf.Clamp01(train.Acceleration / fullAcceleration));
                departure.pitch = Mathf.Lerp(departure.pitch, target, 1f - Mathf.Exp(-Time.deltaTime / 0.3f));
                departure.loop = false;
                if (accelerating && !_accelerating)
                    departure.Play();
                else if (!accelerating)
                    Stop(departure);
            }

            if (brakes != null)
            {
                brakes.loop = false;
                brakes.pitch = 1f;
                if (braking && !_braking && brakeStart != null)
                {
                    brakes.clip = brakeStart;
                    brakes.Play();
                }
                else if (!braking)
                    Stop(brakes);
                // No restart when the recording ends during prolonged braking.
            }
            _accelerating = accelerating;
            _braking = braking;
        }

        static void SetLoop(AudioSource source, bool playing)
        {
            if (source == null) return;
            source.loop = true;
            source.pitch = 1f;
            if (!playing) Stop(source);
            else if (!source.isPlaying && source.clip != null) source.Play();
        }

        void OnDisable()
        {
            Stop(departure);
            Stop(wheels);
            Stop(brakes);
            Stop(_cruise);
            Stop(_stationary);
            _accelerating = _braking = _cruiseEstablished = false;
        }

        static void Stop(AudioSource source)
        {
            if (source != null && source.isPlaying) source.Stop();
        }
    }
}
