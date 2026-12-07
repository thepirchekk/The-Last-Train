using System.Text;
using LastTrain.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace LastTrain.DebugTools
{
    /// <summary>
    /// Временная навигация Фазы 1 до появления настоящего меню (Фаза 13):
    /// A / Space — следующая сцена, B / Esc — назад в меню (или выход из меню).
    /// Выводит состояние GameManager и тестовое значение сохранения в мировой текст.
    /// </summary>
    public sealed class DebugSceneNavigator : MonoBehaviour
    {
        public enum Mode
        {
            MainMenu,
            Metro
        }

        [SerializeField] Mode mode;
        [SerializeField] TextMesh label;
        [SerializeField, Min(0.05f)] float labelRefreshInterval = 0.25f;

        InputAction _confirm;
        InputAction _back;
        float _nextRefresh;
        readonly StringBuilder _text = new StringBuilder();

        void Awake()
        {
            _confirm = new InputAction("DebugConfirm", InputActionType.Button);
            _confirm.AddBinding("<Keyboard>/space");
            _confirm.AddBinding("<XRController>{RightHand}/{PrimaryButton}");

            _back = new InputAction("DebugBack", InputActionType.Button);
            _back.AddBinding("<Keyboard>/escape");
            _back.AddBinding("<XRController>{RightHand}/{SecondaryButton}");
        }

        void OnEnable()
        {
            _confirm.performed += OnConfirm;
            _back.performed += OnBack;
            _confirm.Enable();
            _back.Enable();
        }

        void OnDisable()
        {
            _confirm.performed -= OnConfirm;
            _back.performed -= OnBack;
            _confirm.Disable();
            _back.Disable();
        }

        void OnDestroy()
        {
            _confirm.Dispose();
            _back.Dispose();
        }

        void Update()
        {
            if (label == null || Time.unscaledTime < _nextRefresh)
                return;
            _nextRefresh = Time.unscaledTime + labelRefreshInterval;
            RefreshLabel();
        }

        void OnConfirm(InputAction.CallbackContext _)
        {
            var game = GameManager.Instance;
            if (game != null && mode == Mode.MainMenu)
                game.StartNewRun();
        }

        void OnBack(InputAction.CallbackContext _)
        {
            var game = GameManager.Instance;
            if (game == null)
                return;
            if (mode == Mode.Metro)
                game.ReturnToMenu();
            else
                game.QuitApplication();
        }

        void RefreshLabel()
        {
            var game = GameManager.Instance;
            _text.Clear();
            _text.AppendLine(mode == Mode.MainMenu ? "MOSCOW UNDERGROUND HORROR" : "METRO (PHASE 1 STUB)");
            _text.AppendLine();
            if (game != null)
            {
                _text.Append("State: ").AppendLine(game.State.ToString());
                _text.Append("Launch #").AppendLine(game.Save.Data.launchCount.ToString());
            }
            _text.AppendLine();
            _text.AppendLine(mode == Mode.MainMenu ? "[A] / Space - Play" : "[B] / Esc - Main menu");
            if (mode == Mode.MainMenu)
                _text.AppendLine("[B] / Esc - Quit");
            label.text = _text.ToString();
        }
    }
}
