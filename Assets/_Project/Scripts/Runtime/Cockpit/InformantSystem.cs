using LastTrain.World;
using LastTrain.XR;
using UnityEngine;

namespace LastTrain.Cockpit
{
    /// <summary>
    /// Информатор: кнопка в кабине проигрывает подходящее объявление. В пути — «Станция …» следующей станции,
    /// на стоянке с открытыми дверями — «Осторожно, двери закрываются. Следующая станция …».
    /// Повторное нажатие во время объявления запускает его заново.
    /// </summary>
    public sealed class InformantSystem : MonoBehaviour
    {
        [SerializeField] CockpitButton informButton;
        [SerializeField] AudioSource speaker;
        [SerializeField] IndicatorLamp playingLamp;
        [SerializeField] RouteManager route;
        [SerializeField] AudioSource sfxSource;
        [SerializeField] AudioClip unavailableClip;

        public AudioClip LastPlayed { get; private set; }
        public bool IsPlaying => speaker != null && speaker.isPlaying;

        void OnEnable()
        {
            if (informButton != null)
                informButton.Pressed += OnPressed;
        }

        void OnDisable()
        {
            if (informButton != null)
                informButton.Pressed -= OnPressed;
        }

        void Start()
        {
            // Маршрут — объект сцены, кабина — префаб: находим один раз.
            if (route == null)
                route = FindAnyObjectByType<RouteManager>();
        }

        void Update()
        {
            if (playingLamp != null)
                playingLamp.SetMode(IsPlaying ? LampMode.On : LampMode.Off);
        }

        void OnPressed(CockpitButton button, HandSide hand) => PlayCurrent();

        /// <summary>Объявление для текущего момента поездки или null, если записи нет.</summary>
        public AudioClip SelectClip()
        {
            if (route == null || route.Current == null || route.Current.Config == null)
                return null;
            var config = route.Current.Config;
            if (route.Phase == StationPhase.Boarding)
                return config.departureAnnouncement;
            if (route.Phase == StationPhase.Completed)
                return null;
            return config.arrivalAnnouncement;
        }

        public bool PlayCurrent()
        {
            var clip = SelectClip();
            if (clip == null || speaker == null)
            {
                if (sfxSource != null && unavailableClip != null)
                    sfxSource.PlayOneShot(unavailableClip);
                return false;
            }

            speaker.Stop();
            speaker.clip = clip;
            speaker.Play();
            LastPlayed = clip;
            return true;
        }
    }
}
