using LastTrain.Core;
using LastTrain.Save;
using UnityEngine;

namespace LastTrain.Menu
{
    /// <summary>
    /// Главное меню (GDD, раздел 5): Play — новая поездка, Settings — громкости, Quit — выход.
    /// Две панели в мире перед игроком, переключаются без смены сцены.
    /// </summary>
    public sealed class MainMenuController : MonoBehaviour
    {
        [SerializeField] GameObject mainPanel;
        [SerializeField] GameObject settingsPanel;
        [SerializeField] MenuButton playButton;
        [SerializeField] MenuButton settingsButton;
        [SerializeField] MenuButton quitButton;
        [SerializeField] MenuButton backButton;
        [SerializeField] TextMesh recordLabel;

        public bool SettingsOpen => settingsPanel != null && settingsPanel.activeSelf;

        void OnEnable()
        {
            Subscribe(playButton, Play, true);
            Subscribe(settingsButton, OpenSettings, true);
            Subscribe(quitButton, Quit, true);
            Subscribe(backButton, CloseSettings, true);
        }

        void OnDisable()
        {
            Subscribe(playButton, Play, false);
            Subscribe(settingsButton, OpenSettings, false);
            Subscribe(quitButton, Quit, false);
            Subscribe(backButton, CloseSettings, false);
        }

        void Start()
        {
            CloseSettings();
            if (recordLabel != null)
                recordLabel.text = RecordText(GameManager.Instance != null ? GameManager.Instance.Save.Data.bestRun : null);
        }

        public void Play()
        {
            // Повторный клик во время загрузки игнорирует сам GameManager.
            if (playButton != null)
                playButton.Interactable = false;
            GameManager.Instance?.StartNewRun();
        }

        public void OpenSettings() => ShowSettings(true);

        public void CloseSettings() => ShowSettings(false);

        public void Quit() => GameManager.Instance?.QuitApplication();

        void ShowSettings(bool open)
        {
            if (mainPanel != null)
                mainPanel.SetActive(!open);
            if (settingsPanel != null)
                settingsPanel.SetActive(open);
        }

        public static string RecordText(BestRunRecord record)
        {
            if (record == null || !record.hasRecord)
                return "РЕКОРДА ПОКА НЕТ";
            var minutes = Mathf.FloorToInt(record.runTimeSeconds / 60f);
            var seconds = Mathf.FloorToInt(record.runTimeSeconds % 60f);
            string destination;
            if (record.victory)
                destination = "ДОЕХАЛИ";
            else if (record.stationReached == 0)
                destination = "ДЕПО";
            else
                destination = $"СТАНЦИЯ {record.stationReached}";
            return $"РЕКОРД: {destination}, " +
                   $"ПАССАЖИРОВ {record.passengersSaved}, {minutes}:{seconds:00}";
        }

        static void Subscribe(MenuButton button, System.Action handler, bool add)
        {
            if (button == null)
                return;
            if (add)
                button.Clicked += handler;
            else
                button.Clicked -= handler;
        }
    }
}
