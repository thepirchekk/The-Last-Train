using LastTrain.Combat;
using LastTrain.Cockpit;
using LastTrain.Train;
using UnityEngine;
using UnityEngine.InputSystem;

namespace LastTrain.DebugTools
{
    /// <summary>Отладка прочности: J — 10 урона поезду, Shift+J — уничтожить поезд.</summary>
    public sealed class DebugDamageKeyboard : MonoBehaviour
    {
        [SerializeField] TrainHull hull;
        [SerializeField, Min(0f)] float damageStep = 10f;

        void Update()
        {
            var keyboard = Keyboard.current;
            if (hull == null || keyboard == null || !keyboard.jKey.wasPressedThisFrame || Time.timeScale <= 0f || CabScreenMenu.IsOpen)
                return;
            var info = new DamageInfo(damageStep, DamageType.Debug, gameObject);
            if (keyboard.shiftKey.isPressed)
                hull.Health.Kill(info);
            else
                hull.Health.TakeDamage(info);
        }
    }
}
