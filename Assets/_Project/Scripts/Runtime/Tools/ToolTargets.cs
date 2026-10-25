using UnityEngine;

namespace LastTrain.Tools
{
    /// <summary>Цель на крыше поезда, которую поражает электроразряд (Ползун, GDD, раздел 10).</summary>
    public interface IShockable
    {
        void OnShocked();
    }

    /// <summary>Цель на путях впереди, которую оглушает гудок (Громила, GDD, раздел 10).</summary>
    public interface IHornTarget
    {
        Vector3 Position { get; }
        bool CanBeStunned { get; }
        void Stun(float duration);
    }
}
