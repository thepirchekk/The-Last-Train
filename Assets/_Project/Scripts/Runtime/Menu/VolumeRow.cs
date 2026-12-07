using LastTrain.Core;
using LastTrain.Save;
using UnityEngine;

namespace LastTrain.Menu
{
    /// <summary>Строка громкости в настройках: «−», значение в процентах, «+». Шаг 10 %.</summary>
    public sealed class VolumeRow : MonoBehaviour
    {
        public enum Channel
        {
            Master,
            Sfx,
            Music
        }

        [SerializeField] Channel channel;
        [SerializeField] MenuButton minus;
        [SerializeField] MenuButton plus;
        [SerializeField] TextMesh valueLabel;
        [SerializeField, Range(0.01f, 0.5f)] float step = 0.1f;

        public Channel Kind => channel;

        void OnEnable()
        {
            if (minus != null)
                minus.Clicked += Decrease;
            if (plus != null)
                plus.Clicked += Increase;
            Refresh();
        }

        void OnDisable()
        {
            if (minus != null)
                minus.Clicked -= Decrease;
            if (plus != null)
                plus.Clicked -= Increase;
        }

        public void Increase() => Change(step);

        public void Decrease() => Change(-step);

        void Change(float delta)
        {
            var game = GameManager.Instance;
            if (game == null)
                return;
            // Округление до шага, чтобы 0.1 + 0.2 не превращалось в 29 %.
            game.ChangeSettings(settings =>
            {
                var value = Get(settings) + delta;
                var roundedValue = Mathf.Round(value / step) * step;
                Set(settings, roundedValue);
            });
            Refresh();
        }

        public float Value => GameManager.Instance != null ? Get(GameManager.Instance.Save.Data.settings) : 1f;

        void Refresh()
        {
            if (valueLabel != null)
                valueLabel.text = Mathf.RoundToInt(Value * 100f) + "%";
        }

        float Get(SettingsData settings)
        {
            switch (channel)
            {
                case Channel.Sfx:
                    return settings.sfxVolume;
                case Channel.Music:
                    return settings.musicVolume;
                default:
                    return settings.masterVolume;
            }
        }

        void Set(SettingsData settings, float value)
        {
            switch (channel)
            {
                case Channel.Sfx:
                    settings.sfxVolume = value;
                    break;
                case Channel.Music:
                    settings.musicVolume = value;
                    break;
                default:
                    settings.masterVolume = value;
                    break;
            }
        }
    }
}
