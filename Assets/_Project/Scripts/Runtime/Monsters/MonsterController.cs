using System;
using System.Collections.Generic;
using LastTrain.Combat;
using LastTrain.Config;
using LastTrain.Pooling;
using LastTrain.Tools;
using LastTrain.Train;
using LastTrain.XR;
using LastTrain.World;
using Random = UnityEngine.Random;
using UnityEngine;

namespace LastTrain.Monsters
{
    /// <summary>
    /// Общий ИИ монстров (GDD, разделы 12 и 20.2): конечный автомат без NavMesh, движение относительно поезда.
    /// Ползун и Громила используют разные MonsterConfig и отдельные методы обновления.
    /// Решения принимаются с частотой thinkRate, движение обновляется каждый кадр.
    /// </summary>
    [RequireComponent(typeof(HealthComponent))]
    public sealed class MonsterController : MonoBehaviour, IShockable, IHornTarget
    {
        static readonly List<MonsterController> ActiveMonsters = new List<MonsterController>();

        /// <summary>Активные монстры сцены — для индикаторов угроз и менеджера перегонов.</summary>
        public static IReadOnlyList<MonsterController> Active => ActiveMonsters;

        [SerializeField] Transform body;
        [Tooltip("Разовые звуки: удар о крышу, визг, падение")]
        [SerializeField] AudioSource voice;
        [Tooltip("Циклические звуки: шорох при беге, шаги по крыше")]
        [SerializeField] AudioSource loop;
        [SerializeField] AudioClip rustleLoop;
        [SerializeField] AudioClip stepsLoop;
        [SerializeField] AudioClip landClip;
        [SerializeField] AudioClip shriekClip;
        [SerializeField] bool calibratedWallSole;
        [SerializeField] float wallSoleHeight;

        MonsterConfig _config;
        MonsterContext _context;
        HealthComponent _health;
        PooledObject _pooled;
        float _thinkTimer;
        float _aggression = 1f;

        public MonsterConfig Config => _config;
        public MonsterKind Kind => _config != null ? _config.kind : MonsterKind.Crawler;
        public MonsterState State { get; private set; } = MonsterState.Inactive;
        public float StateTime { get; private set; }
        public HealthComponent Health => _health;
        /// <summary>Положение вдоль пути, пока монстр не на поезде.</summary>
        public float TrackDistance { get; private set; }
        public float Lateral { get; private set; }
        public float Height { get; private set; }

        /// <summary>Монстр исчез: погиб (true) или отстал от поезда (false).</summary>
        public event Action<MonsterController, bool> Despawned;

        /// <summary>Громила оглушён гудком — для ScoreManager («побеждено Громил оглушением»).</summary>
        public static event Action<MonsterController> AnyStunned;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            ActiveMonsters.Clear();
            AnyStunned = null;
        }

        void Awake()
        {
            _health = GetComponent<HealthComponent>();
            _pooled = GetComponent<PooledObject>();
            if (body == null)
                body = transform;
        }

        void OnDisable()
        {
            UnregisterMonster();
        }

        // Очистка нужна и при возврате в пул, и при внешнем отключении объекта.
        void UnregisterMonster()
        {
            ActiveMonsters.Remove(this);
            if (_context != null && _context.Shock != null)
                _context.Shock.UnregisterRoofOccupant(this);
            if (_context != null && _context.Horn != null)
                _context.Horn.UnregisterTarget(this);
        }

        /// <summary>Выпустить монстра (из пула) в точке пути: lateral — от оси пути вбок, height — от уровня пола кабины.</summary>
        public void Activate(MonsterConfig config, MonsterContext context, float trackDistance, float lateral, float height, float aggression = 1f)
        {
            _config = config;
            _context = context;
            _aggression = Mathf.Max(0.1f, aggression);
            _thinkTimer = 0f;
            transform.SetParent(null, true);
            TrackDistance = trackDistance;
            Lateral = lateral;
            Height = height;
            // Здоровье растёт ступенями, а не дробно: иначе 1.15 HP уже требовали второго разряда с 5-го перегона.
            // Ползуну с 1 HP второй разряд нужен только при агрессии от ~1.6 (финальный перегон).
            float scaledHealth = Mathf.Floor(config.maxHealth * _aggression + 0.4f);
            float health = Mathf.Max(config.maxHealth, scaledHealth);
            _health.Configure(HealthKind.Monster, health);
            body.localPosition = Vector3.zero;
            body.localRotation = Quaternion.identity;
            if (!ActiveMonsters.Contains(this))
                ActiveMonsters.Add(this);

            if (config.kind == MonsterKind.Crawler)
            {
                BeginCrawler();
                PlaceCrawlerOnWall();
            }
            else
            {
                BeginBrute();
                PlaceOnTrack(FacingTrain);
            }
        }

        /// <summary>Убрать монстра без гибели (конец перегона, новая поездка).</summary>
        public void Retire()
        {
            if (State != MonsterState.Inactive && State != MonsterState.Destroyed)
                Despawn(false);
        }

        void Update()
        {
            if (State == MonsterState.Inactive || State == MonsterState.Destroyed || _config == null)
                return;

            if (Kind == MonsterKind.Crawler && !CrawlerHasTunnel())
            {
                Retire();
                return;
            }

            StateTime += Time.deltaTime;
            _thinkTimer -= Time.deltaTime;
            var think = _thinkTimer <= 0f;
            if (think)
                _thinkTimer = 1f / (_config.thinkRate * Mathf.Sqrt(_aggression));

            if (_config.kind == MonsterKind.Crawler)
                UpdateCrawler(Time.deltaTime, think);
            else
                UpdateBrute(Time.deltaTime, think);
        }

        public void OnShocked()
        {
            if (Kind == MonsterKind.Crawler)
                OnCrawlerShocked();
        }

        void SetState(MonsterState state)
        {
            State = state;
            StateTime = 0f;
        }

        void PlaceOnTrack(Quaternion localFacing)
        {
            var pose = _context.Track.EvaluatePose(TrackDistance);
            transform.SetPositionAndRotation(pose.position + pose.rotation * new Vector3(Lateral, Height, 0f), pose.rotation * localFacing);
        }

        void PlayLoop(AudioClip clip)
        {
            if (loop == null)
                return;
            if (clip == null)
            {
                loop.Stop();
                return;
            }
            if (loop.clip == clip && loop.isPlaying)
                return;
            loop.clip = clip;
            loop.loop = true;
            loop.Play();
        }

        void PlayOneShot(AudioClip clip)
        {
            if (voice != null && clip != null)
                voice.PlayOneShot(clip);
        }

        void Despawn(bool died)
        {
            if (Kind == MonsterKind.Crawler && _breachShown && _context.Breach != null)
            {
                _context.Breach.Hide();
                _breachShown = false;
            }
            if (died)
                EffectLibrary.Spawn(EffectLibrary.MonsterDeath, body.position, Quaternion.identity);
            PlayLoop(null);
            UnregisterMonster();
            SetState(MonsterState.Destroyed);
            Despawned?.Invoke(this, died);
            Despawned = null;
            State = MonsterState.Inactive;
            if (_pooled != null)
                _pooled.Release();
            else
                gameObject.SetActive(false);
        }

        // Ползун

        const float EmergeDuration = 0.8f;
        const float FallDuration = 0.8f;
        const float StalkGapForLeap = 4f;

        Vector3 _leapStartLocal;
        Vector3 _roofLocal;
        float _roofTime;
        Quaternion _leapStartRotation;
        float _wallSoleHeight;
        float _roofDamageTimer;
        float _side;
        float _fallSide;
        bool _breachShown;

        /// <summary>Где на крыше Ползун: 0 — хвост вагона, 1 — над кабиной.</summary>
        public float RoofProgress { get; private set; }

        public bool OnRoof => (State == MonsterState.RoofCrawl || State == MonsterState.Breach);
        public bool IsBreaching => State == MonsterState.Breach;

        void BeginCrawler()
        {
            _side = Mathf.Sign(Lateral == 0f ? 1f : Lateral);
            _roofTime = 0f;
            _roofDamageTimer = 0f;
            _breachShown = false;
            RoofProgress = 0f;
            _wallSoleHeight = 0f;
            bool foundSole = false;
            foreach (var renderer in body.GetComponentsInChildren<Renderer>())
            {
                var bounds = renderer.localBounds;
                for (int corner = 0; corner < 8; corner++)
                {
                    var point = bounds.center + Vector3.Scale(bounds.extents,
                        new Vector3((corner & 1) == 0 ? -1 : 1, (corner & 2) == 0 ? -1 : 1, (corner & 4) == 0 ? -1 : 1));
                    float y = body.InverseTransformPoint(renderer.transform.TransformPoint(point)).y;
                    if (!foundSole || y < _wallSoleHeight)
                        _wallSoleHeight = y;
                    foundSole = true;
                }
            }
            if (calibratedWallSole)
                _wallSoleHeight = wallSoleHeight;
            SetState(MonsterState.Spawn);
            // Сигнал: шорох у стены ещё до того, как Ползуна видно.
            PlayLoop(rustleLoop);
        }

        bool CrawlerHasTunnel()
        {
            var tunnel = _context.Tunnel;
            if (tunnel == null)
                return true;
            float head = _context.Train.Distance;
            if (!tunnel.IsTunnel(head, 3f) || !tunnel.IsTunnel(head - 20f, 3f))
                return false;
            return (State != MonsterState.Spawn && State != MonsterState.Stalk) || tunnel.IsTunnel(TrackDistance, 3f);
        }

        void PlaceCrawlerOnWall(float forward = 1f)
        {
            if (_context.Tunnel == null)
            {
                PlaceOnTrack(Quaternion.Euler(0f, forward < 0f ? 180f : 0f, _side * 90f));
                return;
            }
            var wall = _context.Tunnel.WallPose(TrackDistance, _side, Height, forward);
            transform.SetPositionAndRotation(wall.position - wall.up * _wallSoleHeight, wall.rotation);
            if (body != transform)
            {
                body.localPosition = Vector3.zero;
                body.localRotation = Quaternion.identity;
            }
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
                    PlaceCrawlerOnWall(TrackDistance > train.Distance ? -1f : 1f);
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
                    float catchUpSpeed = Mathf.Clamp(gap * 1.5f, -_config.moveSpeed * _aggression, _config.moveSpeed * _aggression);
                    float speed = train.Speed + catchUpSpeed;
                    TrackDistance += speed * deltaTime;
                    PlaceCrawlerOnWall(speed < 0f ? -1f : 1f);
                    if (!think)
                        break;
                    var warned = StateTime >= _config.warningLeadTime / _aggression;
                    // После долгой погони разрешён прыжок с большего расстояния.
                    bool readyToLeap = warned && Mathf.Abs(gap) < StalkGapForLeap;
                    if (!readyToLeap)
                        readyToLeap = StateTime > _config.warningLeadTime * 4f && Mathf.Abs(gap) < 12f;
                    if (readyToLeap)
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
                    transform.localRotation = Quaternion.Slerp(_leapStartRotation, Quaternion.identity, t);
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
            _leapStartRotation = transform.localRotation;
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
            // После долгого кадра учитываем каждую полную секунду урона.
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

        // Громила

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
        public bool CanBeStunned => Kind == MonsterKind.Brute && (State == MonsterState.Spawn || State == MonsterState.Idle || State == MonsterState.Charge);
        public bool IsBlockingTrack => Kind == MonsterKind.Brute && (State == MonsterState.Idle || State == MonsterState.Charge);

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
                    if (train.IsStopped && gap < 40f)
                        _waitingTime += deltaTime;
                    else
                        _waitingTime = 0f;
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
            Hit(_config.ramDamage * _aggression, DamageType.BruteRam);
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

namespace LastTrain.Monsters
{
    /// <summary>Состояния ИИ монстров (GDD, раздел 12.1).</summary>
    public enum MonsterState
    {
        Inactive,
        // Ползун
        Spawn,
        Stalk,
        Leap,
        RoofCrawl,
        Breach,
        Shocked,
        // Громила (Фаза 10)
        Idle,
        Charge,
        Stunned,
        Retreat,
        Ram,
        Destroyed
    }
}

namespace LastTrain.Monsters
{
    /// <summary>Ссылки на поезд и кабину, которые нужны монстрам. Собирается спавнером один раз.</summary>
    public sealed class MonsterContext
    {
        public TrainController Train;
        public SplineTrack Track;
        /// <summary>Кузов вагона: монстр на крыше становится его дочерним объектом и едет вместе с поездом.</summary>
        public Transform CarBody;
        public ShockSystem Shock;
        public HornSystem Horn;
        public TrainHull Hull;
        public CabBreachVisual Breach;
        public TunnelStreamer Tunnel;
        /// <summary>Крыша в локальных координатах кузова: высота, хвост и точка над кабиной.</summary>
        public float RoofHeight = 2.4f;
        public float RoofTailZ = -17f;
        public float RoofCabZ = 1.2f;

        public static MonsterContext FromTrain(TrainController train)
        {
            var doors = train.GetComponentInChildren<TrainDoors>(true);
            return new MonsterContext
            {
                Train = train,
                Tunnel = UnityEngine.Object.FindAnyObjectByType<TunnelStreamer>(),
                Track = train.Track,
                CarBody = doors != null ? doors.transform.Find("Car Body") : train.transform,
                Shock = train.GetComponentInChildren<ShockSystem>(true),
                Horn = train.GetComponentInChildren<HornSystem>(true),
                Hull = train.GetComponentInChildren<TrainHull>(true),
                Breach = train.GetComponentInChildren<CabBreachVisual>(true)
            };
        }
    }
}
