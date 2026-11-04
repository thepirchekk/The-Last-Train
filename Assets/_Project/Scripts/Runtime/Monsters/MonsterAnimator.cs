using System;
using UnityEngine;

namespace LastTrain.Monsters
{
    /// <summary>
    /// Анимации модели монстра по состоянию ИИ: при смене состояния плавно переходит в нужный клип Animator.
    /// Движение по пути задаёт MonsterController, клипы играются на месте (корневое движение выключено).
    /// </summary>
    public sealed class MonsterAnimator : MonoBehaviour
    {
        [Serializable]
        public struct Entry
        {
            public MonsterState state;
            [Tooltip("Имя состояния в Animator Controller")]
            public string animation;
            [Min(0f)] public float speed;
        }

        [SerializeField] MonsterController monster;
        [SerializeField] Animator animator;
        [SerializeField] Entry[] map = Array.Empty<Entry>();
        [Tooltip("Состояние Animator для состояний ИИ без своей записи")]
        [SerializeField] string fallback = "Idle";
        [SerializeField, Min(0f)] float crossFade = 0.25f;

        MonsterState _shown = (MonsterState)(-1);
        bool _shownStill;

        public string Playing { get; private set; }

        void Awake()
        {
            if (monster == null)
                monster = GetComponentInParent<MonsterController>();
            if (animator == null)
                animator = GetComponentInChildren<Animator>();
        }

        void OnEnable()
        {
            _shown = (MonsterState)(-1);
        }

        void LateUpdate()
        {
            if (monster == null || animator == null)
                return;
            var still = monster.IsStandingStill;
            if (monster.State == _shown && still == _shownStill)
                return;
            _shown = monster.State;
            _shownStill = still;
            var name = fallback;
            var speed = 1f;
            foreach (var entry in map)
            {
                if (still || entry.state != _shown)
                    continue;
                name = entry.animation;
                speed = entry.speed > 0f ? entry.speed : 1f;
                break;
            }
            if (string.IsNullOrEmpty(name) || name == Playing && Mathf.Approximately(animator.speed, speed))
                return;
            animator.speed = speed;
            animator.CrossFadeInFixedTime(name, crossFade);
            Playing = name;
        }
    }
}
