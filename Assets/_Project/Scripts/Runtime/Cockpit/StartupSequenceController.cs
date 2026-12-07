using System;
using LastTrain.Core;
using LastTrain.Train;
using LastTrain.XR;
using UnityEngine;
using UnityEngine.Events;

namespace LastTrain.Cockpit
{
    /// <summary>
    /// Процедура запуска в депо (GDD, раздел 6): Main Power → Цепи управления → Отпуск тормозов / Готов.
    /// Ошибочные нажатия игнорируются, мигающая лампа подсказывает следующий шаг.
    /// До завершения тяга заблокирована, рукоятка недоступна.
    /// </summary>
    public sealed class StartupSequenceController : MonoBehaviour
    {
        [Serializable]
        public struct Step
        {
            public string title;
            public CockpitButton button;
            public IndicatorLamp lamp;
        }

        [SerializeField] Step[] steps = Array.Empty<Step>();
        [SerializeField] IndicatorLamp readyLamp;
        [SerializeField] TractionInterlock tractionInterlock;
        [SerializeField] GrabHandle throttleHandle;
        [SerializeField] TextMesh hintLabel;

        [Header("Отклик")]
        [SerializeField] AudioSource audioSource;
        [SerializeField] AudioClip stepClip;
        [SerializeField] AudioClip readyClip;
        [SerializeField] AudioClip errorClip;
        [SerializeField, Min(0f)] float errorFlashDuration = 0.6f;
        [SerializeField, Range(0f, 1f)] float errorHapticAmplitude = 0.25f;

        [Header("Состояние игры")]
        [Tooltip("После готовности перевести GameManager из DepotStartup в Driving")]
        [SerializeField] bool advanceGameState = true;

        /// <summary>TrainReadyForDeparture: открыть ворота, разблокировать тягу и т.д.</summary>
        public UnityEvent onTrainReadyForDeparture = new UnityEvent();

        public event Action<int, Step> StepCompleted;
        public event Action TrainReadyForDeparture;
        /// <summary>Нажата не та кнопка; передаётся индекс ожидаемого шага.</summary>
        public event Action<CockpitButton, int> WrongButtonPressed;

        public int CurrentStepIndex { get; private set; }
        public int StepCount => steps.Length;
        public bool IsComplete => CurrentStepIndex >= steps.Length;

        /// <summary>Кнопка текущего шага; null, когда запуск завершён (для отладочного бота баланса).</summary>
        public CockpitButton CurrentButton => IsComplete ? null : steps[CurrentStepIndex].button;
        public int WrongPressCount { get; private set; }

        void Awake()
        {
            if (tractionInterlock != null)
                tractionInterlock.SetLock(TractionInterlock.StartupReason, true);
            if (throttleHandle != null)
                throttleHandle.Interactable = false;
        }

        void OnEnable()
        {
            foreach (var step in steps)
            {
                if (step.button != null)
                    step.button.Pressed += OnButtonPressed;
            }
            RefreshIndicators();
        }

        void OnDisable()
        {
            foreach (var step in steps)
            {
                if (step.button != null)
                    step.button.Pressed -= OnButtonPressed;
            }
        }

        void OnButtonPressed(CockpitButton button, HandSide hand)
        {
            if (IsComplete)
                return;

            if (button != steps[CurrentStepIndex].button)
            {
                // Уже включённая система или кнопка не по порядку: ничего не ломаем, только подсказываем.
                WrongPressCount++;
                var hintLamp = steps[CurrentStepIndex].lamp;
                if (hintLamp != null)
                    hintLamp.FlashError(errorFlashDuration);
                Play(errorClip);
                Haptics.Pulse(hand, errorHapticAmplitude, 0.12f);
                WrongButtonPressed?.Invoke(button, CurrentStepIndex);
                return;
            }

            var completed = steps[CurrentStepIndex];
            CurrentStepIndex++;
            StepCompleted?.Invoke(CurrentStepIndex - 1, completed);

            if (IsComplete)
                CompleteSequence();
            else
                Play(stepClip);
            RefreshIndicators();
        }

        void CompleteSequence()
        {
            Play(readyClip != null ? readyClip : stepClip);
            if (tractionInterlock != null)
                tractionInterlock.SetLock(TractionInterlock.StartupReason, false);
            if (throttleHandle != null)
                throttleHandle.Interactable = true;

            var game = GameManager.Instance;
            if (advanceGameState && game != null && game.State == GameState.DepotStartup)
                game.TrySetState(GameState.Driving);

            Debug.Log("[Startup] TrainReadyForDeparture");
            TrainReadyForDeparture?.Invoke();
            onTrainReadyForDeparture.Invoke();
        }

        void RefreshIndicators()
        {
            for (var i = 0; i < steps.Length; i++)
            {
                if (steps[i].lamp == null)
                    continue;
                // Завершённые шаги горят, текущий мигает, остальные выключены.
                var mode = LampMode.Off;
                if (i < CurrentStepIndex)
                    mode = LampMode.On;
                else if (i == CurrentStepIndex)
                    mode = LampMode.Blink;
                steps[i].lamp.SetMode(mode);
            }

            if (readyLamp != null)
                readyLamp.SetMode(IsComplete ? LampMode.On : LampMode.Off);

            if (hintLabel != null)
                hintLabel.text = IsComplete ? "ГОТОВ - ТЯГА РАЗБЛОКИРОВАНА" : $"ЗАПУСК {CurrentStepIndex + 1}/{steps.Length}: {steps[CurrentStepIndex].title}";
        }

        void Play(AudioClip clip)
        {
            if (audioSource != null && clip != null)
                audioSource.PlayOneShot(clip);
        }
    }
}
