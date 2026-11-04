using LastTrain.Combat;
using LastTrain.Config;
using LastTrain.Tools;
using LastTrain.Train;
using LastTrain.XR;
using UnityEngine;

namespace LastTrain.Monsters
{
    /// <summary>
    /// Громила (GDD, разделы 11–12): Spawn (выходит на пути) → Idle (стоит в свете фар) → Charge (шагает навстречу),
    /// гудок → Stunned → Retreat (уходит в нишу); не оглушён — Ram: большой урон и резкая потеря скорости.
    /// Запасной вариант — экстренное торможение: перед стоящим поездом Громила теряет интерес и уходит.
    /// </summary>
    public sealed partial class MonsterController : IHornTarget
    {
        const float StunSwayDuration = 1f;
        /// <summary>Шаг Громилы при выходе на пути и уходе в нишу, м/с: под анимацию ходьбы.</summary>
        const float BruteWalkSpeed = 1.3f;
        /// <summary>Скорость разворота корпуса, градусов в секунду: поворачивается плавно, а не рывком.</summary>
        const float BruteTurnSpeed = 150f;
        /// <summary>Пока корпус не довернулся до направления на столько градусов, Громила не шагает.</summary>
        const float BruteWalkAngle = 35f;
        const float RamDuration = 0.9f;
        const float NicheOffset = 2.0f;
        /// <summary>Нос поезда впереди точки TrainController.Distance (пол под сиденьем).</summary>
        const float TrainNoseOffset = 1.1f;
        /// <summary>Ниже этой скорости поезд упирается в Громилу без тарана.</summary>
        const float RamMinSpeed = 2f;

        [SerializeField] AudioClip roarClip;
        [SerializeField] AudioClip stunnedClip;
        [SerializeField] AudioClip impactClip;

        float _bruteSide;
        float _stunnedUntil;
        float _waitingTime;
        /// <summary>Вернуться на пути после оглушения, если поезд так и не проехал. Ушедший сам — не возвращается.</summary>
        bool _returnAfterStun;

        Quaternion _facing;

        static Quaternion FacingTrain => Quaternion.Euler(0f, 180f, 0f);

        /// <summary>Лицом к нише: туда уходит; от ниши к путям — оттуда выходит.</summary>
        Quaternion FacingNiche => Quaternion.Euler(0f, _bruteSide > 0f ? 90f : -90f, 0f);
        Quaternion FacingTrack => Quaternion.Euler(0f, _bruteSide > 0f ? -90f : 90f, 0f);

        /// <summary>Доворачивает корпус к цели с ограниченной скоростью и ставит Громилу на путь. Вернёт true, когда смотрит почти туда.</summary>
        bool TurnTowards(Quaternion target, float deltaTime)
        {
            _facing = Quaternion.RotateTowards(_facing, target, BruteTurnSpeed * deltaTime);
            PlaceOnTrack(_facing);
            return Quaternion.Angle(_facing, target) < BruteWalkAngle;
        }

        public Vector3 Position => transform.position + Vector3.up * 1.5f;
        public bool CanBeStunned => Kind == MonsterKind.Brute && State is MonsterState.Spawn or MonsterState.Idle or MonsterState.Charge;
        public bool IsBlockingTrack => Kind == MonsterKind.Brute && State is MonsterState.Idle or MonsterState.Charge;

        /// <summary>Дошёл до ниши и стоит, хотя ещё в Retreat: анимация покоя вместо шага.</summary>
        public bool IsStandingStill => Kind == MonsterKind.Brute && State == MonsterState.Retreat && Mathf.Abs(Lateral - _bruteSide * NicheOffset) < 0.01f;

        /// <summary>Сколько метров от носа поезда до Громилы.</summary>
        public float GapToTrainNose => _context != null ? TrackDistance - (_context.Train.Distance + TrainNoseOffset) : float.PositiveInfinity;

        void BeginBrute()
        {
            _bruteSide = Lateral >= 0f ? 1f : -1f;
            _waitingTime = 0f;
            _stunnedUntil = 0f;
            _returnAfterStun = false;
            _facing = FacingTrack;
            SetState(MonsterState.Spawn);
            PlayOneShot(roarClip);
            if (_context.Horn != null)
                _context.Horn.RegisterTarget(this);
        }

        void UpdateBrute(float deltaTime, bool think)
        {
            var train = _context.Train;
            switch (State)
            {
                case MonsterState.Spawn:
                {
                    // Выходит из ниши на пути лицом по ходу шага, на путях разворачивается к поезду.
                    if (Mathf.Abs(Lateral) > 0.01f)
                    {
                        if (TurnTowards(FacingTrack, deltaTime))
                            Lateral = Mathf.MoveTowards(Lateral, 0f, BruteWalkSpeed * deltaTime);
                    }
                    else if (TurnTowards(FacingTrain, deltaTime) && Quaternion.Angle(_facing, FacingTrain) < 2f)
                    {
                        _facing = FacingTrain;
                        SetState(MonsterState.Idle);
                    }
                    break;
                }

                case MonsterState.Idle:
                case MonsterState.Charge:
                {
                    Lateral = 0f;
                    var gap = GapToTrainNose;
                    if (gap <= 0.3f)
                    {
                        Contact();
                        break;
                    }

                    if (State == MonsterState.Charge && train.Speed > 1f)
                        TrackDistance -= _config.moveSpeed * _aggression * deltaTime;
                    _facing = FacingTrain;
                    PlaceOnTrack(_facing);
                    body.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(StateTime * (State == MonsterState.Charge ? 6f : 1.5f)) * 3f);

                    // Поезд остановился перед Громилой (экстренное торможение) — постоит и уйдёт с путей.
                    _waitingTime = train.IsStopped && gap < 40f ? _waitingTime + deltaTime : 0f;
                    if (_waitingTime > _config.reactionTime * 2f)
                    {
                        _returnAfterStun = false;
                        BeginRetreat(0f);
                        break;
                    }

                    if (think && State == MonsterState.Idle && gap < _config.chargeDistance && train.Speed > 1f)
                    {
                        // Делает шаг навстречу поезду, когда тот близко.
                        SetState(MonsterState.Charge);
                        PlayOneShot(roarClip);
                    }
                    break;
                }

                case MonsterState.Stunned:
                    // Закрывает уши и шатается.
                    _facing = FacingTrain;
                    PlaceOnTrack(_facing);
                    body.localRotation = Quaternion.Euler(Mathf.Sin(StateTime * 4f) * 6f, 0f, Mathf.Sin(StateTime * 7f) * 14f);
                    if (StateTime >= StunSwayDuration)
                        BeginRetreat(_stunnedUntil - Time.time);
                    break;

                case MonsterState.Retreat:
                {
                    // Сначала разворачивается к нише, потом уходит шагом.
                    body.localRotation = Quaternion.identity;
                    var niche = _bruteSide * NicheOffset;
                    if (TurnTowards(FacingNiche, deltaTime))
                        Lateral = Mathf.MoveTowards(Lateral, niche, BruteWalkSpeed * deltaTime);
                    if (!think || Mathf.Abs(Lateral - niche) > 0.01f)
                        break;

                    if (train.Distance - TrackDistance > _config.despawnBehindDistance)
                    {
                        Despawn(false);
                    }
                    else if (_returnAfterStun && Time.time >= _stunnedUntil && GapToTrainNose > 25f && !train.IsStopped)
                    {
                        // Поезд так и не проехал — оглушение прошло, Громила снова выходит на пути.
                        SetState(MonsterState.Spawn);
                        PlayOneShot(roarClip);
                    }
                    break;
                }

                case MonsterState.Ram:
                {
                    // Отбрасывает в сторону.
                    var t = Mathf.Clamp01(StateTime / RamDuration);
                    Lateral = Mathf.Lerp(0f, _bruteSide * 3f, t);
                    TrackDistance = Mathf.Max(TrackDistance, train.Distance + TrainNoseOffset);
                    PlaceOnTrack(FacingTrain);
                    body.localRotation = Quaternion.Euler(-70f * t, 0f, _bruteSide * 40f * t);
                    if (t >= 1f)
                        Despawn(false);
                    break;
                }
            }
        }

        void Contact()
        {
            var train = _context.Train;
            if (train.Speed < RamMinSpeed)
            {
                // Медленно упёрлись: стоит вплотную, урона нет.
                TrackDistance = train.Distance + TrainNoseOffset + 0.35f;
                PlaceOnTrack(FacingTrain);
                return;
            }

            SetState(MonsterState.Ram);
            PlayOneShot(impactClip);
            if (_context.Hull != null && _context.Hull.Health != null)
                _context.Hull.Health.TakeDamage(new DamageInfo(_config.ramDamage * _aggression, DamageType.BruteRam, gameObject, transform.position));
            train.ApplyImpact(_config.ramSpeedLoss);
            TrainImpulses.Emit(ImpulseKind.BruteImpact, 1f);
            Haptics.Pulse(HandSide.Left, 1f, 0.5f);
            Haptics.Pulse(HandSide.Right, 1f, 0.5f);
            if (_context.Horn != null)
                _context.Horn.UnregisterTarget(this);
        }

        void BeginRetreat(float remainingStun)
        {
            _stunnedUntil = Time.time + Mathf.Max(0f, remainingStun);
            SetState(MonsterState.Retreat);
        }

        public void Stun(float duration)
        {
            if (!CanBeStunned)
                return;
            _stunnedUntil = Time.time + duration;
            _returnAfterStun = true;
            SetState(MonsterState.Stunned);
            PlayOneShot(stunnedClip);
            AnyStunned?.Invoke(this);
        }
    }
}
