using System;
using LastTrain.Train;
using UnityEngine;

namespace LastTrain.Monsters
{
    /// <summary>
    /// Директор ужаса (GDD, раздел 13): в паузах между атаками мигает свет в кабине и звучат шорохи,
    /// стуки и рык в тоннеле с разных сторон. Темнота окружения зависит от перегона.
    /// </summary>
    public sealed class HorrorDirector : MonoBehaviour
    {
        [SerializeField] SegmentManager segments;
        [SerializeField] TrainController train;
        [Tooltip("Источники звука, которые директор переставляет в тоннеле вокруг поезда")]
        [SerializeField] AudioSource[] emitters = Array.Empty<AudioSource>();
        [SerializeField] AudioClip[] clips = Array.Empty<AudioClip>();
        [Tooltip("Сколько секунд после последнего монстра держится пауза без событий")]
        [SerializeField, Min(0f)] float calmAfterMonster = 6f;
        [SerializeField] Color brightAmbient = new Color(0.045f, 0.045f, 0.055f);
        [SerializeField] Color darkAmbient = new Color(0.01f, 0.01f, 0.014f);

        CabShaker _cabShaker;
        float _nextEventAt;
        int _emitterIndex;

        public int EventsFired { get; private set; }

        void Start()
        {
            _cabShaker = train.GetComponentInChildren<CabShaker>(true);
            Schedule(10f, 20f);
        }

        void Update()
        {
            var config = segments != null ? segments.Current : null;
            if (config == null || !segments.SegmentActive)
                return;

            // Плавно уводим окружение к освещённости перегона: тёмные участки темнее.
            var target = Color.Lerp(darkAmbient, brightAmbient, Mathf.InverseLerp(0.05f, 0.35f, config.tunnelLightLevel));
            RenderSettings.ambientLight = Color.Lerp(RenderSettings.ambientLight, target, Time.deltaTime * 0.5f);

            if (Time.time < _nextEventAt)
                return;
            var calm = MonsterController.Active.Count == 0 && Time.time - segments.LastMonsterTime > calmAfterMonster;
            var interval = config.flickeringLights ? 0.6f : 1f;
            Schedule(config.scareEventIntervalMin * interval, config.scareEventIntervalMax * interval);
            if (!calm)
                return;

            EventsFired++;
            if (_cabShaker != null && (config.flickeringLights || UnityEngine.Random.value < 0.35f))
                _cabShaker.Flicker(UnityEngine.Random.Range(0.3f, 0.9f));
            PlaySoundInTunnel();
        }

        void PlaySoundInTunnel()
        {
            if (emitters.Length == 0 || clips.Length == 0)
                return;
            var emitter = emitters[_emitterIndex++ % emitters.Length];
            if (emitter == null)
                return;

            // Звук у стены тоннеля впереди или позади, то слева, то справа.
            var ahead = UnityEngine.Random.Range(-25f, 45f);
            var side = UnityEngine.Random.value < 0.5f ? -2.4f : 2.4f;
            var pose = train.Track.EvaluatePose(Mathf.Clamp(train.Distance + ahead, 0f, train.Track.Length));
            emitter.transform.position = pose.position + pose.rotation * new Vector3(side, UnityEngine.Random.Range(0.5f, 3.5f), 0f);
            emitter.PlayOneShot(clips[UnityEngine.Random.Range(0, clips.Length)], UnityEngine.Random.Range(0.6f, 1f));
        }

        void Schedule(float min, float max)
        {
            _nextEventAt = Time.time + UnityEngine.Random.Range(min, Mathf.Max(min, max));
        }
    }
}
