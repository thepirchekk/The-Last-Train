using LastTrain.Save;
using UnityEngine;
using UnityEngine.Audio;

namespace LastTrain.Core
{
    /// <summary>
    /// Переносит громкости из настроек в MainMixer (MasterVolume, SFXVolume, MusicVolume).
    /// Живёт в каждой сцене со звуком: GameManager создаётся кодом и не держит ссылок на ассеты.
    /// </summary>
    public sealed class AudioVolumeApplier : MonoBehaviour
    {
        public const string MasterParameter = "MasterVolume";
        public const string SfxParameter = "SFXVolume";
        public const string MusicParameter = "MusicVolume";
        const float MinDecibels = -80f;

        [SerializeField] AudioMixer mixer;

        void OnEnable()
        {
            if (GameManager.Instance != null)
                GameManager.Instance.SettingsChanged += Apply;
        }

        void OnDisable()
        {
            if (GameManager.Instance != null)
                GameManager.Instance.SettingsChanged -= Apply;
        }

        // Не в Awake: до первого кадра AudioMixer.SetFloat может не примениться.
        void Start()
        {
            if (GameManager.Instance != null)
                Apply(GameManager.Instance.Save.Data.settings);
        }

        public void Apply(SettingsData settings)
        {
            if (mixer == null || settings == null)
                return;
            mixer.SetFloat(MasterParameter, ToDecibels(settings.masterVolume));
            mixer.SetFloat(SfxParameter, ToDecibels(settings.sfxVolume));
            mixer.SetFloat(MusicParameter, ToDecibels(settings.musicVolume));
        }

        /// <summary>Линейная громкость 0..1 → дБ микшера; 0 — полная тишина.</summary>
        public static float ToDecibels(float volume) => volume <= 0.0001f ? MinDecibels : Mathf.Max(MinDecibels, 20f * Mathf.Log10(volume));
    }
}
