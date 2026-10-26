namespace LastTrain.Motion
{
    /// <summary>
    /// Мехатронная платформа (GDD, раздел 16): FutuRift V2 или MockMotionPlatform.
    /// Углы в градусах: pitch &gt; 0 — наклон вперёд, roll &gt; 0 — крен вправо.
    /// Ограничения и сглаживание делает MotionPlatformAdapter, платформа только исполняет команды.
    /// </summary>
    public interface IMotionPlatform
    {
        string DisplayName { get; }
        bool IsConnected { get; }
        void SendAngles(float pitch, float roll);

        /// <summary>Немедленная команда «в нейтраль» при выходе или отключении адаптера. Плавный возврат делает адаптер.</summary>
        void Neutral();
    }

    /// <summary>Движение, которое отражает платформа. Адаптер не знает про TrainController.</summary>
    public interface IMotionSource
    {
        /// <summary>Продольное ускорение, м/с²: &gt; 0 разгон, &lt; 0 торможение.</summary>
        float LongitudinalAcceleration { get; }

        /// <summary>Боковое ускорение, которое ощущает машинист, м/с²: &gt; 0 — тянет вправо.</summary>
        float LateralAcceleration { get; }
    }
}
