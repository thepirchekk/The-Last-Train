using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;

namespace LastTrain.DebugTools
{
    /// <summary>Подсказка по управлению без гарнитуры в углу Game view. F1 — скрыть/показать.</summary>
    public sealed class DebugControlsHelp : MonoBehaviour
    {
        const string Help =
            "DESKTOP CONTROLS (F1 - hide)\n" +
            "RMB drag - look around\n" +
            "LMB - press cockpit button (hold for HORN)\n" +
            "W / S - throttle notch +/-   X - emergency\n" +
            "Q - release throttle (deadman test)\n" +
            "F - shock   H (hold) - horn\n" +
            "J - damage train   Shift+J - destroy\n" +
            "Esc - back to menu";

        [SerializeField] bool visible = true;

        GUIStyle _style;

        void Update()
        {
            var keyboard = Keyboard.current;
            if (keyboard != null && keyboard.f1Key.wasPressedThisFrame)
                visible = !visible;
        }

        void OnGUI()
        {
            if (!visible || XRSettings.isDeviceActive)
                return;
            _style ??= new GUIStyle(GUI.skin.box) { alignment = TextAnchor.UpperLeft, fontSize = 13, padding = new RectOffset(8, 8, 6, 6) };
            GUI.Box(new Rect(10f, 10f, 330f, 140f), Help, _style);
        }
    }
}
