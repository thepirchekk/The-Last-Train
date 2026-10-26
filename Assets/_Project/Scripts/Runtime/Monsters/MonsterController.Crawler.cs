using LastTrain.Combat;
using LastTrain.Train;
using LastTrain.XR;
using UnityEngine;

namespace LastTrain.Monsters
{
    /// <summary>
    /// Ползун (GDD, разделы 11–12): Spawn → Stalk (бег вдоль вагона с шорохом) → Leap → RoofCrawl → Breach,
    /// разряд по крыше → Shocked → Destroyed. Всегда предупреждает шорохом перед прыжком.
    /// </summary>
    public sealed partial class MonsterController
    {
        const float EmergeDuration = 0.8f;
        const float FallDuration = 0.8f;
        const float StalkGapForLeap = 4f;

        Vector3 _leapStartLocal;
        Vector3 _roofLocal;
        float _roofTime;
        float _roofDamageTimer;
        float _side;
        float _fallSide;
        bool _breachShown;

        /// <summary>Где на крыше Ползун: 0 — хвост вагона, 1 — над кабиной.</summary>
        public float RoofProgress { get; private set; }

        public bool OnRoof => State is MonsterState.RoofCrawl or MonsterState.Breach;
        public bool IsBreaching => State == MonsterState.Breach;

        void BeginCrawler()
        {
            _side = Mathf.Sign(Lateral == 0f ? 1f : Lateral);
            _roofTime = 0f;
            _roofDamageTimer = 0f;
            _breachShown = false;
            RoofProgress = 0f;
            SetState(MonsterState.Spawn);
            // Сигнал: шорох у стены ещё до того, как Ползуна видно.
            PlayLoop(rustleLoop);
        }

        void UpdateCrawler(float deltaTime, bool think)
        {
            var train = _context.Train;
            switch (State)
            {
                case MonsterState.Spawn:
                {
                    // Выбирается из бокового хода или шахты.
                    var t = Mathf.Clamp01(StateTime / EmergeDuration);
                    PlaceOnTrack(Quaternion.Euler(0f, _side > 0f ? -90f : 90f, 0f));
                    body.localPosition = new Vector3(0f, 0f, -0.5f * (1f - t));
                    if (!think || StateTime < EmergeDuration)
                        break;
                    var ahead = TrackDistance - train.Distance;
                    // На стоянке Ползун сам подбирается к вагону (GDD 9.1: может запрыгнуть, пока поезд стоит).
                    var trainWaiting = train.IsStopped && StateTime > EmergeDuration + 2f && Mathf.Abs(ahead) < 150f;
                    if (ahead < _config.stalkTriggerDistance + train.Speed && ahead > -25f || trainWaiting)
                        SetState(MonsterState.Stalk);
                    else if (-ahead > _config.despawnBehindDistance)
                        Despawn(false);
                    break;
                }

                case MonsterState.Stalk:
                {
                    // Бежит вдоль вагона к его середине, громко шурша, и только потом прыгает.
                    var target = train.Distance - 10f;
                    var gap = target - TrackDistance;
                    var speed = train.Speed + Mathf.Clamp(gap * 1.5f, -_config.moveSpeed * _aggression, _config.moveSpeed * _aggression);
                    TrackDistance += speed * deltaTime;
                    PlaceOnTrack(Quaternion.identity);
                    body.localPosition = new Vector3(0f, Mathf.Abs(Mathf.Sin(StateTime * 14f)) * 0.08f, 0f);
                    if (!think)
                        break;
                    var warned = StateTime >= _config.warningLeadTime / _aggression;
                    if (warned && Mathf.Abs(gap) < StalkGapForLeap || StateTime > _config.warningLeadTime * 4f && Mathf.Abs(gap) < 12f)
                        BeginLeap();
                    else if (train.Distance - TrackDistance > _config.despawnBehindDistance)
                        Despawn(false);
                    break;
                }

                case MonsterState.Leap:
                {
                    var t = Mathf.Clamp01(StateTime / _config.leapDuration);
                    var arc = 4f * t * (1f - t) * 1.4f;
                    transform.localPosition = Vector3.Lerp(_leapStartLocal, _roofLocal, t) + Vector3.up * arc;
                    transform.localRotation = Quaternion.Slerp(transform.localRotation, Quaternion.identity, t);
                    if (t >= 1f)
                        Land();
                    break;
                }

                case MonsterState.RoofCrawl:
                {
                    _roofLocal.z = Mathf.MoveTowards(_roofLocal.z, _context.RoofCabZ, _config.roofCrawlSpeed * _aggression * deltaTime);
                    RoofProgress = Mathf.InverseLerp(_context.RoofTailZ, _context.RoofCabZ, _roofLocal.z);
                    transform.localPosition = _roofLocal + new Vector3(0f, Mathf.Abs(Mathf.Sin(StateTime * 9f)) * 0.03f, 0f);
                    transform.localRotation = Quaternion.identity;
                    _roofTime += deltaTime;
                    DamageFromRoof(deltaTime, 1f);
                    if (_roofTime >= _config.breachDelay)
                        BeginBreach();
                    break;
                }

                case MonsterState.Breach:
                    // Сидит в пробоине над кабиной и грызёт, пока его не ударят током.
                    transform.localPosition = new Vector3(0f, _context.RoofHeight - 0.25f, _context.RoofCabZ) + Random.insideUnitSphere * 0.02f;
                    DamageFromRoof(deltaTime, _config.breachedDamageMultiplier);
                    break;

                case MonsterState.Shocked:
                {
                    // Бьётся током и падает с поезда вбок.
                    var t = Mathf.Clamp01(StateTime / FallDuration);
                    transform.localPosition = _roofLocal + new Vector3(_fallSide * 1.8f * t, -2.6f * t * t, 0f);
                    body.localRotation = Quaternion.Euler(0f, 0f, -_fallSide * 90f * t);
                    body.localPosition = Random.insideUnitSphere * (0.05f * (1f - t));
                    if (t < 1f)
                        break;
                    if (_health.IsDestroyed)
                        Despawn(true);
                    else
                        RecoverFromFall();
                    break;
                }
            }
        }

        /// <summary>Пережил разряд: слезает с вагона на пути позади кабины и снова начинает погоню.</summary>
        void RecoverFromFall()
        {
            transform.SetParent(null, true);
            TrackDistance = _context.Train.Distance - 25f;
            body.localRotation = Quaternion.identity;
            body.localPosition = Vector3.zero;
            PlayLoop(rustleLoop);
            SetState(MonsterState.Stalk);
        }

        void BeginLeap()
        {
            transform.SetParent(_context.CarBody, true);
            _leapStartLocal = transform.localPosition;
            var landZ = Mathf.Clamp(_leapStartLocal.z, _context.RoofTailZ + 2f, _context.RoofCabZ - 6f);
            _roofLocal = new Vector3(0f, _context.RoofHeight, landZ);
            body.localPosition = Vector3.zero;
            PlayLoop(null);
            SetState(MonsterState.Leap);
        }

        void Land()
        {
            transform.localPosition = _roofLocal;
            SetState(MonsterState.RoofCrawl);
            _roofTime = 0f;
            _roofDamageTimer = 0f;
            RoofProgress = Mathf.InverseLerp(_context.RoofTailZ, _context.RoofCabZ, _roofLocal.z);
            if (_context.Shock != null)
                _context.Shock.RegisterRoofOccupant(this);

            // Громкий удар и толчок вагона: платформа, вибрация, дрожание кабины. Камеру не трясём.
            PlayOneShot(landClip);
            PlayLoop(stepsLoop);
            TrainImpulses.Emit(ImpulseKind.CrawlerLanding, 0.7f);
            Haptics.Pulse(HandSide.Left, 0.8f, 0.25f);
            Haptics.Pulse(HandSide.Right, 0.8f, 0.25f);
            Hit(_config.landingDamage, DamageType.CrawlerLanding);
        }

        void BeginBreach()
        {
            SetState(MonsterState.Breach);
            RoofProgress = 1f;
            _roofLocal = new Vector3(0f, _context.RoofHeight, _context.RoofCabZ);
            if (_context.Breach != null && !_breachShown)
            {
                _context.Breach.Show();
                _breachShown = true;
            }
            PlayOneShot(shriekClip);
            TrainImpulses.Emit(ImpulseKind.CrawlerBreach, 0.85f);
            Haptics.Pulse(HandSide.Left, 1f, 0.35f);
            Haptics.Pulse(HandSide.Right, 1f, 0.35f);
            Hit(_config.breachDamage * _aggression, DamageType.CrawlerBreach);
        }

        void DamageFromRoof(float deltaTime, float multiplier)
        {
            _roofDamageTimer += deltaTime;
            while (_roofDamageTimer >= 1f)
            {
                _roofDamageTimer -= 1f;
                Hit(_config.roofDamagePerSecond * _aggression * multiplier, DamageType.CrawlerRoof);
                TrainImpulses.Emit(ImpulseKind.RoofTremor, 0.12f);
            }
        }

        void Hit(float amount, DamageType type)
        {
            if (_context.Hull != null && _context.Hull.Health != null)
                _context.Hull.Health.TakeDamage(new DamageInfo(amount, type, gameObject, transform.position));
        }

        void OnCrawlerShocked()
        {
            if (!OnRoof)
                return;
            // Разряд всегда сбрасывает Ползуна с крыши (GDD, таблица инструментов). Здоровье выше 1 на поздних перегонах значит,
            // что он переживёт падение и снова догонит поезд, а не останется грызть крышу.
            _health.TakeDamage(new DamageInfo(1f, DamageType.Shock, _context.Shock != null ? _context.Shock.gameObject : null, transform.position));

            if (_context.Shock != null)
                _context.Shock.UnregisterRoofOccupant(this);
            if (_breachShown && _context.Breach != null)
            {
                _context.Breach.Hide();
                _breachShown = false;
            }
            _roofLocal = transform.localPosition;
            _fallSide = Random.value < 0.5f ? -1f : 1f;
            PlayLoop(null);
            PlayOneShot(shriekClip);
            SetState(MonsterState.Shocked);
        }
    }
}
