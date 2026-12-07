using System.Text;
using LastTrain.Cockpit;
using LastTrain.XR;
using UnityEngine;

namespace LastTrain.DebugTools
{
    /// <summary>
    /// Табло тестовой сцены Фазы 2: число нажатий каждой кнопки, удержание и состояние захвата рукоятки.
    /// По нему проверяется критерий «событие ровно один раз за нажатие».
    /// </summary>
    public sealed class CockpitTestReport : MonoBehaviour
    {
        [SerializeField] TextMesh label;
        [SerializeField] CockpitButton[] buttons;
        [SerializeField] GrabHandle[] handles;
        [SerializeField, Min(0.05f)] float refreshInterval = 0.1f;

        int[] _eventCounts;
        float _nextRefresh;
        readonly StringBuilder _text = new StringBuilder();

        public int GetEventCount(string buttonId)
        {
            for (var i = 0; i < buttons.Length; i++)
            {
                if (buttons[i] != null && buttons[i].Id == buttonId)
                    return _eventCounts[i];
            }
            return -1;
        }

        void Awake()
        {
            _eventCounts = new int[buttons.Length];
        }

        void OnEnable()
        {
            foreach (var button in buttons)
            {
                if (button != null)
                    button.Pressed += OnPressed;
            }
        }

        void OnDisable()
        {
            foreach (var button in buttons)
            {
                if (button != null)
                    button.Pressed -= OnPressed;
            }
        }

        void OnPressed(CockpitButton button, HandSide hand)
        {
            var index = System.Array.IndexOf(buttons, button);
            if (index >= 0)
                _eventCounts[index]++;
            Debug.Log($"[CockpitTest] {button.Id} нажата ({hand}), всего {(index >= 0 ? _eventCounts[index] : 0)}");
        }

        void Update()
        {
            if (label == null || Time.unscaledTime < _nextRefresh)
                return;
            _nextRefresh = Time.unscaledTime + refreshInterval;

            _text.Clear();
            _text.AppendLine("PHASE 2 - COCKPIT TEST");
            _text.AppendLine();
            for (var i = 0; i < buttons.Length; i++)
            {
                var button = buttons[i];
                if (button == null)
                    continue;
                _text.Append(button.Id.ToUpperInvariant()).Append(": ").Append(_eventCounts[i]);
                if (button.IsHeld)
                    _text.Append("  HOLD ").Append(button.HeldTime.ToString("0.0")).Append('s');
                else if (button.IsPressed)
                    _text.Append("  PRESSED");
                else if (button.IsHovered)
                    _text.Append("  hover");
                _text.AppendLine();
            }
            foreach (var handle in handles)
            {
                if (handle == null)
                    continue;
                _text.Append(handle.name.ToUpperInvariant()).Append(": ")
                    .AppendLine(handle.IsHeld ? $"GRABBED ({handle.Holder.Side})" : "free");
            }
            label.text = _text.ToString();
        }
    }
}
