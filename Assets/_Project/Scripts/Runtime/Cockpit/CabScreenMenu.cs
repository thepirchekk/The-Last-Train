using System;
using System.Text;
using LastTrain.Core;
using LastTrain.Save;
using LastTrain.Score;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.InputSystem;

namespace LastTrain.Cockpit
{
    /// <summary>
    /// Меню на центральном экране пульта: пауза, настройки громкости и экран итога поездки.
    /// Пока меню открыто, остальные экраны гаснут. Пункты выбираются стиком любого контроллера
    /// (или стрелками), подтверждение — кнопка A (Enter/пробел), назад — B (Esc).
    /// Пауза открывается кнопкой меню левого контроллера, B или Esc.
    /// </summary>
    public sealed class CabScreenMenu : MonoBehaviour
    {
        public enum Page
        {
            Closed,
            Pause,
            Settings,
            Results,
            Main,
            Loading
        }

        [SerializeField] TextMesh label;
        [Header("Главное меню (кабина в сцене MainMenu)")]
        [Tooltip("Кабина в главном меню: сразу открыт пункт «ИГРАТЬ», паузы нет")]
        [SerializeField] bool mainMenuMode;
        [Tooltip("Левый экран: название игры")]
        [SerializeField] TextMesh titleScreen;
        [Tooltip("Правый экран: рекорд, а без него — тоже название")]
        [SerializeField] TextMesh recordScreen;
        [Tooltip("Песочные часы на центральном экране во время загрузки: вращаются вокруг своей оси Z, наклон экрана — у родителя")]
        [SerializeField] Transform hourglass;
        [SerializeField, Min(0.1f)] float hourglassFlipPeriod = 1.4f;
        [Tooltip("Тексты остальных экранов: гаснут, пока открыто меню")]
        [SerializeField] GameObject[] hideWhileOpen = Array.Empty<GameObject>();
        [SerializeField] Color titleColor = new Color(0.25f, 1f, 0.4f);
        [SerializeField] Color selectedColor = new Color(0.85f, 1f, 0.55f);
        [SerializeField] Color optionColor = new Color(0.12f, 0.55f, 0.2f);
        [SerializeField] Color defeatColor = new Color(1f, 0.35f, 0.25f);
        [SerializeField, Range(0.01f, 0.5f)] float volumeStep = 0.1f;
        [Tooltip("Отклонение стика, после которого засчитывается шаг; повтор — после возврата ниже половины")]
        [SerializeField, Range(0.2f, 0.95f)] float stickThreshold = 0.6f;
        [SerializeField] AudioClip[] radioTracks = Array.Empty<AudioClip>();
        [SerializeField] AudioMixerGroup radioMixer;
        [SerializeField] AudioSource informantSpeaker;

        static readonly string[] MainOptions = { "ИГРАТЬ", "НАСТРОЙКИ", "ВЫЙТИ" };
        const int RadioRow = 3;
        static readonly string[] ResultOptions = { "ГЛАВНОЕ МЕНЮ", "ЗАНОВО" };
        static readonly string[] VictoryOptions = { "ВЫЙТИ" };
        const int SettingsBack = 3;

        InputAction _navigate;
        InputAction _submit;
        InputAction _back;
        bool _stickArmed = true;
        int _selected;
        RunStats _results;
        AudioSource _radio;
        int _radioTrack;

        /// <summary>Итог — победа: другой экран и единственный пункт «ВЫЙТИ».</summary>
        bool Victory => _results != null && _results.victory;
        readonly StringBuilder _text = new StringBuilder();

        public static CabScreenMenu Instance { get; private set; }

        /// <summary>Меню открыто: кнопки пульта не нажимаются, поезд стоит на паузе.</summary>
        public static bool IsOpen => Instance != null && Instance.Current != Page.Closed;

        public Page Current { get; private set; } = Page.Closed;
        public int Selected => _selected;
        public string Text => label != null ? label.text : null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Instance = null;
        }

        void Awake()
        {
            Instance = this;
            _navigate = new InputAction("MenuNavigate", InputActionType.Value, expectedControlType: "Vector2");
            _navigate.AddBinding("<XRController>{LeftHand}/{Primary2DAxis}");
            _navigate.AddBinding("<XRController>{RightHand}/{Primary2DAxis}");
            _navigate.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/upArrow").With("Down", "<Keyboard>/downArrow")
                .With("Left", "<Keyboard>/leftArrow").With("Right", "<Keyboard>/rightArrow");

            _submit = new InputAction("MenuSubmit", InputActionType.Button);
            _submit.AddBinding("<XRController>{RightHand}/{PrimaryButton}");
            _submit.AddBinding("<Keyboard>/enter");
            _submit.AddBinding("<Keyboard>/space");

            _back = new InputAction("MenuBack", InputActionType.Button);
            _back.AddBinding("<XRController>{RightHand}/{SecondaryButton}");
            _back.AddBinding("<XRController>{LeftHand}/{MenuButton}");
            _back.AddBinding("<Keyboard>/escape");

            if (label != null)
                label.gameObject.SetActive(false);
            if (hourglass != null)
                hourglass.gameObject.SetActive(false);
        }

        void Start()
        {
            if (!mainMenuMode)
            {
                if (radioTracks.Length > 0 && informantSpeaker != null)
                {
                    _radio = informantSpeaker.gameObject.AddComponent<AudioSource>();
                    _radio.playOnAwake = false;
                    _radio.loop = true;
                    _radio.volume = 0.25f;
                    _radio.spatialBlend = informantSpeaker.spatialBlend;
                    _radio.rolloffMode = informantSpeaker.rolloffMode;
                    _radio.minDistance = informantSpeaker.minDistance;
                    _radio.maxDistance = informantSpeaker.maxDistance;
                    _radio.dopplerLevel = 0f;
                    _radio.outputAudioMixerGroup = radioMixer;
                    _radio.ignoreListenerPause = true;
                    PlayRadio(UnityEngine.Random.Range(0, radioTracks.Length));
                }
                return;
            }
            var record = GameManager.Instance != null ? GameManager.Instance.Save.Data.bestRun : null;
            if (titleScreen != null)
                titleScreen.text = "THE LAST\nTRAIN";
            if (recordScreen != null)
                recordScreen.text = RecordText(record);
            Open(Page.Main);
        }

        /// <summary>Правый экран главного меню: лучшая поездка построчно, без неё — название игры.</summary>
        public static string RecordText(BestRunRecord record)
        {
            if (record == null || !record.hasRecord)
                return "THE LAST\nTRAIN";
            var minutes = Mathf.FloorToInt(record.runTimeSeconds / 60f);
            var seconds = Mathf.FloorToInt(record.runTimeSeconds % 60f);
            string reached;
            if (record.victory)
                reached = "ДОЕХАЛИ";
            else if (record.stationReached == 0)
                reached = "ДЕПО";
            else
                reached = $"СТАНЦИЯ {record.stationReached}";
            return $"РЕКОРД\n{reached}\nПАССАЖИРОВ {record.passengersSaved}\nВРЕМЯ {minutes}:{seconds:00}";
        }

        void OnEnable()
        {
            _submit.performed += OnSubmit;
            _back.performed += OnBack;
            _navigate.Enable();
            _submit.Enable();
            _back.Enable();
        }

        void OnDisable()
        {
            _submit.performed -= OnSubmit;
            _back.performed -= OnBack;
            _navigate.Disable();
            _submit.Disable();
            _back.Disable();
        }

        void OnDestroy()
        {
            // Сцена выгружается во время паузы (выход в меню): время не должно остаться остановленным.
            if (Current == Page.Pause || Current == Page.Settings)
                SetPaused(false);
            _navigate.Dispose();
            _submit.Dispose();
            _back.Dispose();
            if (Instance == this)
                Instance = null;
        }

        void Update()
        {
            if (Current == Page.Loading)
                SpinHourglass();
            if (Current == Page.Closed)
                return;
            var stick = _navigate.ReadValue<Vector2>();
            var strongest = Mathf.Max(Mathf.Abs(stick.x), Mathf.Abs(stick.y));
            if (strongest < stickThreshold * 0.5f)
            {
                _stickArmed = true;
                return;
            }
            if (!_stickArmed || strongest < stickThreshold)
                return;
            _stickArmed = false;
            if (Mathf.Abs(stick.y) >= Mathf.Abs(stick.x))
                Move(stick.y > 0f ? -1 : 1);
            else
                Adjust(stick.x > 0f ? 1 : -1);
        }

        /// <summary>Часы стоят, потом быстро переворачиваются — как настоящие песочные часы.</summary>
        void SpinHourglass()
        {
            if (hourglass == null)
                return;
            var phase = Time.unscaledTime / hourglassFlipPeriod;
            var turn = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((phase - Mathf.Floor(phase) - 0.7f) / 0.3f));
            hourglass.localRotation = Quaternion.Euler(0f, 0f, (Mathf.Floor(phase) + turn) * 180f);
        }

        /// <summary>Пауза доступна только во время поездки: не в депо до загрузки, не после конца.</summary>
        public static bool CanPause(GameState state) => state is GameState.DepotStartup or GameState.Driving or GameState.StationStop;

        public void OpenPause()
        {
            var game = GameManager.Instance;
            if (Current != Page.Closed || game != null && !CanPause(game.State))
                return;
            SetPaused(true);
            Open(Page.Pause);
        }

        public void Resume()
        {
            if (Current != Page.Pause && Current != Page.Settings)
                return;
            SetPaused(false);
            Close();
        }

        public void ShowResults(RunStats stats)
        {
            if (Current == Page.Pause || Current == Page.Settings)
                SetPaused(false);
            _results = stats;
            Open(Page.Results);
        }

        /// <summary>Сдвиг выделения на шаг: −1 вверх, +1 вниз, по кругу.</summary>
        public void Move(int direction)
        {
            var count = OptionCount();
            if (count == 0)
                return;
            _selected = (_selected + direction + count) % count;
            Redraw();
        }

        /// <summary>Влево/вправо: громкость на странице настроек.</summary>
        public void Adjust(int direction)
        {
            if (Current != Page.Settings || _selected >= SettingsBack)
                return;
            var game = GameManager.Instance;
            if (game == null)
                return;
            game.ChangeSettings(settings =>
            {
                var volume = GetVolume(settings, _selected) + direction * volumeStep;
                volume = Mathf.Round(volume / volumeStep) * volumeStep;
                SetVolume(settings, _selected, volume);
            });
            Redraw();
        }

        public void Choose()
        {
            switch (Current)
            {
                case Page.Main:
                    if (_selected == 0)
                    {
                        Open(Page.Loading);
                        GameManager.Instance?.StartNewRun();
                    }
                    else if (_selected == 1)
                    {
                        Open(Page.Settings);
                    }
                    else
                    {
                        GameManager.Instance?.QuitApplication();
                    }
                    break;
                case Page.Pause:
                    if (_selected == 0)
                        Resume();
                    else if (_selected == 1)
                        Open(Page.Settings);
                    else if (_selected == RadioRow && _radio != null)
                        PlayRadio((_radioTrack + 1) % radioTracks.Length);
                    else
                        Leave(() => GameManager.Instance?.ReturnToMenu());
                    break;
                case Page.Settings:
                    if (_selected == SettingsBack)
                        Open(mainMenuMode ? Page.Main : Page.Pause, 1);
                    break;
                case Page.Results:
                    if (_selected == 0 || Victory)
                        Leave(() => GameManager.Instance?.ReturnToMenu());
                    else
                        Leave(() => GameManager.Instance?.RestartRun());
                    break;
            }
        }

        void OnSubmit(InputAction.CallbackContext _)
        {
            if (Current != Page.Closed)
                Choose();
        }

        void OnBack(InputAction.CallbackContext _)
        {
            switch (Current)
            {
                case Page.Closed:
                    OpenPause();
                    break;
                case Page.Pause:
                    Resume();
                    break;
                case Page.Settings:
                    Open(mainMenuMode ? Page.Main : Page.Pause, 1);
                    break;
            }
        }

        void Leave(Action action)
        {
            if (_radio != null)
                _radio.Stop();
            SetPaused(false);
            action();
        }

        void PlayRadio(int index)
        {
            _radioTrack = index;
            _radio.clip = radioTracks[index];
            _radio.Play();
        }

        void Open(Page page, int selected = 0)
        {
            Current = page;
            _selected = selected;
            _stickArmed = false;
            foreach (var screen in hideWhileOpen)
            {
                if (screen != null)
                    screen.SetActive(false);
            }
            if (label != null)
            {
                label.gameObject.SetActive(page != Page.Loading);
                var renderer = label.GetComponent<MeshRenderer>();
                if (renderer != null)
                    renderer.enabled = true;
            }
            if (hourglass != null)
                hourglass.gameObject.SetActive(page == Page.Loading);
            // Пока грузится поездка, на пульте только песочные часы: боковые экраны пустые.
            if (titleScreen != null)
                titleScreen.gameObject.SetActive(page != Page.Loading);
            if (recordScreen != null)
                recordScreen.gameObject.SetActive(page != Page.Loading);
            Redraw();
        }

        void Close()
        {
            Current = Page.Closed;
            foreach (var screen in hideWhileOpen)
            {
                if (screen != null)
                    screen.SetActive(true);
            }
            if (label != null)
                label.gameObject.SetActive(false);
        }

        static void SetPaused(bool paused)
        {
            Time.timeScale = paused ? 0f : 1f;
            AudioListener.pause = paused;
        }

        int OptionCount()
        {
            switch (Current)
            {
                case Page.Main:
                    return MainOptions.Length;
                case Page.Pause:
                    if (_radio != null)
                        return RadioRow + 1;
                    return RadioRow;
                case Page.Settings:
                    return SettingsBack + 1;
                case Page.Results:
                    if (Victory)
                        return VictoryOptions.Length;
                    return ResultOptions.Length;
                default:
                    return 0;
            }
        }

        void Redraw()
        {
            if (label == null)
                return;
            _text.Clear();
            switch (Current)
            {
                case Page.Main:
                    Title("ГЛАВНОЕ МЕНЮ", titleColor);
                    Options(MainOptions);
                    break;
                case Page.Pause:
                    Line("ПАУЗА", titleColor);
                    Option(0, "ПРОДОЛЖИТЬ");
                    Option(1, "НАСТРОЙКИ");
                    Option(2, "ВЫЙТИ");
                    if (_radio != null)
                        Option(RadioRow, "ПЕРЕКЛЮЧИТЬ");
                    break;
                case Page.Settings:
                    Title("НАСТРОЙКИ", titleColor);
                    var settings = GameManager.Instance != null ? GameManager.Instance.Save.Data.settings : new SettingsData();
                    Option(0, $"ОБЩАЯ    < {Percent(settings.masterVolume)} >");
                    Option(1, $"ЭФФЕКТЫ  < {Percent(settings.sfxVolume)} >");
                    Option(2, $"МУЗЫКА   < {Percent(settings.musicVolume)} >");
                    Option(SettingsBack, "НАЗАД");
                    break;
                case Page.Results when Victory:
                    // Концовка: доехали до «Парка культуры» — итог поездки и выход в главное меню.
                    // Без пустых строк: семь строк — столько, сколько помещается на экране.
                    Line("ПРИБЫЛИ: ПАРК КУЛЬТУРЫ", titleColor);
                    Line($"ПАССАЖИРЫ {_results.passengersSaved} ИЗ {_results.passengersTotal}", optionColor);
                    Line($"ПОЛЗУНЫ {_results.crawlersKilled}   ГРОМИЛЫ {_results.brutesStunned}", optionColor);
                    Line($"РАЗРЯДЫ {_results.shocksUsed}   ГУДКИ {_results.hornsUsed}", optionColor);
                    Line($"ВРЕМЯ {RunStats.FormatTime(_results.timeSeconds)}   ПРОЧНОСТЬ {Mathf.CeilToInt(_results.hullFraction * 100f)}%", optionColor);
                    if (_results.newRecord)
                        Line("НОВЫЙ РЕКОРД!", selectedColor);
                    Options(VictoryOptions);
                    break;
                case Page.Results:
                    Title("ПОРАЖЕНИЕ", defeatColor);
                    if (_results != null)
                    {
                        Line($"ПАССАЖИРЫ {_results.passengersSaved} ИЗ {_results.passengersTotal}", optionColor);
                        Line($"ВРЕМЯ {RunStats.FormatTime(_results.timeSeconds)}", optionColor);
                    }
                    Options(ResultOptions);
                    break;
            }
            label.text = _text.ToString().TrimEnd('\n');
        }

        void Title(string text, Color color)
        {
            Line(text, color);
            _text.Append('\n');
        }

        void Options(string[] options)
        {
            for (var i = 0; i < options.Length; i++)
                Option(i, options[i]);
        }

        void Option(int index, string text)
        {
            if (index == _selected)
                Line("> " + text, selectedColor);
            else
                Line("  " + text, optionColor);
        }

        void Line(string text, Color color)
        {
            _text.Append("<color=#").Append(ColorUtility.ToHtmlStringRGB(color)).Append('>').Append(text).Append("</color>\n");
        }

        static string Percent(float value) => Mathf.RoundToInt(value * 100f) + "%";

        static float GetVolume(SettingsData settings, int row)
        {
            if (row == 1)
                return settings.sfxVolume;
            if (row == 2)
                return settings.musicVolume;
            return settings.masterVolume;
        }

        static void SetVolume(SettingsData settings, int row, float value)
        {
            switch (row)
            {
                case 1:
                    settings.sfxVolume = value;
                    break;
                case 2:
                    settings.musicVolume = value;
                    break;
                default:
                    settings.masterVolume = value;
                    break;
            }
        }
    }
}
