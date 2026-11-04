using System;
using System.Collections;
using LastTrain.Save;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LastTrain.Core
{
    /// <summary>
    /// Глобальное состояние приложения и переходы меню / поездка / результаты.
    /// Создаётся автоматически до загрузки первой сцены, поэтому Play Mode можно запускать с любой сцены.
    /// </summary>
    [DefaultExecutionOrder(-1000)]
    public sealed class GameManager : MonoBehaviour
    {
        public static GameManager Instance { get; private set; }

        GameStateMachine _states;

        public GameState State => _states.Current;
        public SaveService Save { get; private set; }
        public bool IsLoadingScene { get; private set; }

        /// <summary>Старое и новое состояние.</summary>
        public event Action<GameState, GameState> StateChanged;

        /// <summary>Сцена Metro загружена для новой поездки, временные данные прошлой попытки сброшены.</summary>
        public event Action RunStarted;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Instance = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void CreateInstance()
        {
            if (Instance != null)
                return;
            var go = new GameObject("[GameManager]");
            go.AddComponent<GameManager>();
        }

        void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            DontDestroyOnLoad(gameObject);

            // FutuRift V2 по официальному SDK, если включена в Resources/FutuRiftSettings; иначе Mock — игра работает и без платформы.
            var futuRift = LastTrain.Motion.FutuRiftSettings.Load();
            var useFutuRift = futuRift != null && futuRift.enabled;
            var platform = new GameObject(useFutuRift ? "Motion Platform (FutuRift)" : "Motion Platform (Mock)");
            platform.SetActive(false);
            platform.transform.SetParent(transform, false);
            if (useFutuRift)
                platform.AddComponent<LastTrain.Motion.FutuRiftPlatform>().Configure(futuRift);
            else
                platform.AddComponent<LastTrain.Motion.MockMotionPlatform>();
            platform.SetActive(true);

            Fader = gameObject.AddComponent<ScreenFader>();

            Save = new SaveService();
            Save.Load();
            Save.Data.launchCount++;
            Save.Save();

            _states = new GameStateMachine(InitialStateFor(SceneManager.GetActiveScene().name));
            _states.Changed += OnStateChanged;
            Debug.Log($"[GameManager] Старт в состоянии {State}, запуск №{Save.Data.launchCount}, сохранение: {Save.FilePath}");
        }

        void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        void OnApplicationPause(bool paused)
        {
            if (paused)
                Save?.Save();
        }

        void OnApplicationQuit()
        {
            Save?.Save();
        }

        /// <summary>Смена состояния игровыми системами (запуск, станции, поражение и т.д.).</summary>
        public bool TrySetState(GameState next)
        {
            if (_states.TryTransitionTo(next))
                return true;
            Debug.LogWarning($"[GameManager] Недопустимый переход {State} → {next}");
            return false;
        }

        /// <summary>Настройки изменились и уже сохранены на диск.</summary>
        public event Action<SettingsData> SettingsChanged;

        /// <summary>Меняет настройки, ограничивает значения, сразу сохраняет и оповещает слушателей (громкость микшера).</summary>
        public void ChangeSettings(Action<SettingsData> change)
        {
            var settings = Save.Data.settings;
            change(settings);
            settings.Clamp();
            Save.Save();
            SettingsChanged?.Invoke(settings);
        }

        public void GoToMainMenu()
        {
            if (IsLoadingScene || !TrySetState(GameState.MainMenu))
                return;
            StartCoroutine(LoadScene(SceneNames.MainMenu, null));
        }

        /// <summary>Play: новая чистая поездка. Рекорд и настройки сохраняются, временные данные сбрасываются перезагрузкой сцены.</summary>
        public void StartNewRun()
        {
            if (IsLoadingScene || !TrySetState(GameState.LoadingMetro))
                return;
            StartCoroutine(LoadScene(SceneNames.Metro, () =>
            {
                TrySetState(GameState.DepotStartup);
                RunStarted?.Invoke();
            }));
        }

        /// <summary>«Заново» с экрана итога: та же новая поездка, что и из главного меню.</summary>
        public void RestartRun()
        {
            Save.Save();
            StartNewRun();
        }

        public void ReturnToMenu()
        {
            if (IsLoadingScene || !TrySetState(GameState.ReturningToMenu))
                return;
            Save.Save();
            StartCoroutine(LoadScene(SceneNames.MainMenu, () => TrySetState(GameState.MainMenu)));
        }

        public void QuitApplication()
        {
            Save.Save();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        IEnumerator LoadScene(string sceneName, Action onLoaded)
        {
            IsLoadingScene = true;
            var operation = SceneManager.LoadSceneAsync(sceneName, LoadSceneMode.Single);
            if (operation == null)
            {
                Debug.LogError($"[GameManager] Сцена {sceneName} не добавлена в Build Settings");
                IsLoadingScene = false;
                yield break;
            }

            // Сцена грузится в фоне, пока виден экран загрузки; затем затемнение, переключение и проявление.
            operation.allowSceneActivation = false;
            while (operation.progress < 0.9f)
                yield return null;
            yield return Fader.FadeTo(1f, FadeOutTime);
            Time.timeScale = 1f;
            AudioListener.pause = false;
            operation.allowSceneActivation = true;
            while (!operation.isDone)
                yield return null;

            IsLoadingScene = false;
            onLoaded?.Invoke();
            yield return Fader.FadeTo(0f, FadeInTime);
        }

        /// <summary>Затемнение при смене сцен.</summary>
        public ScreenFader Fader { get; private set; }

        const float FadeOutTime = 0.6f;
        const float FadeInTime = 0.8f;

        void OnStateChanged(GameState previous, GameState next)
        {
            Debug.Log($"[GameManager] {previous} → {next}");
            StateChanged?.Invoke(previous, next);
        }

        static GameState InitialStateFor(string sceneName)
        {
            return sceneName switch
            {
                SceneNames.MainMenu => GameState.MainMenu,
                SceneNames.Metro => GameState.DepotStartup,
                _ => GameState.Boot
            };
        }
    }
}
