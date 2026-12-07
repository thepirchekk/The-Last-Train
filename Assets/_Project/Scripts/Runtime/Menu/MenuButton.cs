using System;
using UnityEngine;

namespace LastTrain.Menu
{
    /// <summary>
    /// Кнопка меню в мире: на неё наводится луч MenuPointer, нажатие — курок контроллера или ЛКМ.
    /// Нужен коллайдер на этом объекте или дочернем.
    /// </summary>
    public sealed class MenuButton : MonoBehaviour
    {
        [SerializeField] Renderer background;
        [SerializeField] TextMesh label;
        [SerializeField] Color normalColor = new Color(0.12f, 0.13f, 0.15f);
        [SerializeField] Color hoverColor = new Color(0.55f, 0.18f, 0.12f);
        [SerializeField] Color disabledColor = new Color(0.06f, 0.06f, 0.07f);
        [SerializeField] AudioSource clickSound;

        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        MaterialPropertyBlock _block;
        int _hoverCount;
        bool _interactable = true;

        public event Action Clicked;

        /// <summary>Сколько кнопок меню сейчас включено: без них указатель не рисует луч (например, в кабине во время поездки).</summary>
        public static int EnabledCount { get; private set; }

        public bool IsHovered => _hoverCount > 0;

        public bool Interactable
        {
            get => _interactable;
            set
            {
                _interactable = value;
                Refresh();
            }
        }

        public string Text
        {
            get => label != null ? label.text : null;
            set
            {
                if (label != null)
                    label.text = value;
            }
        }

        void OnEnable()
        {
            EnabledCount++;
            _hoverCount = 0;
            Refresh();
        }

        void OnDisable()
        {
            EnabledCount = Mathf.Max(0, EnabledCount - 1);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            EnabledCount = 0;
        }

        /// <summary>Несколько указателей (две руки и мышь) могут навестись одновременно.</summary>
        public void SetHovered(bool hovered)
        {
            if (hovered)
                _hoverCount++;
            else
                _hoverCount--;
            _hoverCount = Mathf.Max(0, _hoverCount);
            Refresh();
        }

        public void Click()
        {
            if (!_interactable || !isActiveAndEnabled)
                return;
            if (clickSound != null)
                clickSound.Play();
            Clicked?.Invoke();
        }

        void Refresh()
        {
            if (background == null)
                return;
            if (_block == null)
                _block = new MaterialPropertyBlock();
            background.GetPropertyBlock(_block);
            var color = normalColor;
            if (!_interactable)
                color = disabledColor;
            else if (IsHovered)
                color = hoverColor;
            _block.SetColor(BaseColorId, color);
            background.SetPropertyBlock(_block);
        }
    }
}
