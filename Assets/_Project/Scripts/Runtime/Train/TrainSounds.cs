using UnityEngine;

namespace LastTrain.Train
{
    /// <summary>Записи разгона, хода и торможения по состоянию поезда.</summary>
    public sealed class TrainSounds : MonoBehaviour
    {
        const float WheelMinSpeedKmh = 15f;

        [SerializeField] TrainController train;
        [SerializeField] AudioSource wheels;
        [SerializeField] AudioSource departure;
        [SerializeField] AudioSource brakes;
        [SerializeField] AudioClip brakeStart;
        [SerializeField] AudioClip brakeLoop;
        [SerializeField, Min(0f)] float wheelDelay = 2f;

        bool _moving;
        bool _braking;
        float _movingTime;
        AudioClip _smoothedBrakeLoop;

        void Awake()
        {
            if (train == null)
                train = GetComponentInParent<TrainController>();
        }

        void Update()
        {
            if (train == null || AudioListener.pause)
                return;

            var moving = !train.IsStopped;
            var braking = moving && (train.Notch < ThrottleNotch.Neutral ||
                train.ProtectionBraking || train.DeadmanBraking || train.ForceBrake);

            _movingTime = moving ? _movingTime + Time.deltaTime : 0f;
            if (departure != null)
            {
                if (moving && !_moving && !braking)
                    departure.Play();
                else if (!moving || braking)
                    Stop(departure);
            }

            SetWheelLoop(moving && train.SpeedKmh >= WheelMinSpeedKmh && _movingTime >= wheelDelay);
            UpdateBrakes(braking);
            _moving = moving;
            _braking = braking;
        }

        void SetWheelLoop(bool playing)
        {
            if (wheels == null)
                return;
            if (!playing)
                Stop(wheels);
            else if (!wheels.isPlaying && wheels.clip != null)
            {
                wheels.loop = true;
                wheels.Play();
            }
        }

        void UpdateBrakes(bool braking)
        {
            if (brakes == null)
                return;
            if (!braking)
            {
                Stop(brakes);
                return;
            }

            if (!_braking && brakeStart != null)
            {
                brakes.clip = brakeStart;
                brakes.pitch = 1f;
                brakes.loop = false;
                brakes.Play();
            }
            else if (!brakes.isPlaying && brakeLoop != null)
            {
                if (_smoothedBrakeLoop == null)
                    _smoothedBrakeLoop = CreateSmoothedBrakeLoop(brakeLoop);
                brakes.clip = _smoothedBrakeLoop != null ? _smoothedBrakeLoop : brakeLoop;
                brakes.loop = true;
                brakes.Play();
            }

            if (brakes.loop)
                brakes.pitch = Mathf.Lerp(0.92f, 1.04f, Mathf.Clamp01(train.SpeedKmh / 70f));
        }

        static AudioClip CreateSmoothedBrakeLoop(AudioClip clip)
        {
            int channels = clip.channels;
            int overlap = Mathf.Min(Mathf.RoundToInt(0.12f * clip.frequency), clip.samples / 4);
            if (overlap < 2)
                return null;

            var samples = new float[clip.samples * channels];
            if (!clip.GetData(samples, 0))
                return null;

            // Overlap the tail with the head. At the wrap, playback continues
            // with the very next frame after the faded-in head.
            int loopFrames = clip.samples - overlap;
            int bodyFrames = loopFrames - overlap;
            var loop = new float[loopFrames * channels];
            System.Array.Copy(samples, overlap * channels, loop, 0, bodyFrames * channels);
            for (int frame = 0; frame < overlap; frame++)
            {
                float blend = Mathf.SmoothStep(0f, 1f, frame / (float)(overlap - 1));
                for (int channel = 0; channel < channels; channel++)
                {
                    int head = frame * channels + channel;
                    int tail = loopFrames * channels + head;
                    loop[bodyFrames * channels + head] = Mathf.Lerp(samples[tail], samples[head], blend);
                }
            }

            var smoothed = AudioClip.Create(clip.name + " (smoothed)", loopFrames, channels, clip.frequency, false);
            smoothed.SetData(loop, 0);
            return smoothed;
        }

        void OnDestroy()
        {
            if (_smoothedBrakeLoop != null)
                Destroy(_smoothedBrakeLoop);
        }

        void OnDisable()
        {
            Stop(departure);
            Stop(wheels);
            Stop(brakes);
            _moving = false;
            _braking = false;
            _movingTime = 0f;
        }

        static void Stop(AudioSource source)
        {
            if (source != null && source.isPlaying)
                source.Stop();
        }
    }
}
