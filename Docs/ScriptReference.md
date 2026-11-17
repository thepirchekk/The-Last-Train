# Справочник по скриптам The Last Train

Этот каталог сверён с файлами проекта. Путь внутри каждой секции отсчитывается от указанной папки. Привязка указывает место хранения компонента. Если объект наследуется из префаба, запись может быть только в префабе, даже когда экземпляр есть в Metro. Повторяющиеся объекты и ассеты сгруппированы.

## Runtime — код игры (108 файлов)

Корень: `Assets/_Project/Scripts/Runtime`. «Отдельной привязки нет» означает, что в проверенных YAML-файлах проекта нет прямой ссылки на файл как на Unity-компонент или конфиг. Интерфейсы, перечисления и классы данных вызываются из кода.

### Cockpit

| Файл | Что делает | Где подключён |
|---|---|---|
| `BarGauge.cs` | Лампы и шкалы пульта. | `Prefabs/Train Cab (graybox).prefab` → `Air Gauge`, `Hull Gauge` |
| `CabAlarms.cs` | Сирена, аварийный свет, тиканье. | `Prefabs/Train Cab (graybox).prefab` → `Train Cab (graybox)` |
| `CabMessageDisplay.cs` | Принимает короткое сообщение и скрывает его по таймеру. | `Scenes/Metro.unity` → `Cab Message Display` |
| `CabMessages.cs` | Шина коротких сообщений, на которую подписывается CabMessageDisplay. | Код вызывается другими скриптами. Отдельной привязки в сцене, префабе или ассете проекта нет. |
| `CabScreenMenu.cs` | Управляет центральным экраном в главном меню, паузой, настройками, результатом и радио. Читает стик и кнопки через Input System. | `Prefabs/Train Cab (graybox).prefab` → `Train Cab (graybox)`<br>`Scenes/MainMenu.unity` → `Menu Cab` |
| `CabStatusScreen.cs` | Заряды, воздух, двери, крыша (правый экран). | `Prefabs/Train Cab (graybox).prefab` → `Status Screen` |
| `CockpitButton.cs` | Физическая кнопка под палец: нажатие, удержание, звук, вибрация. | `Prefabs/Train Cab (graybox).prefab` → `Button_door_open_left`, `Button_door_open_right`, `Button_horn`, `Button_door_close_left`, `Button_main_power` и ещё 5<br>`Scenes/MainMenu.unity` → `Button_door_open_right`, `Button_brake_release_ready`, `Button_horn`, `Button_door_open_left`, `Button_door_close_right` и ещё 5<br>`Scenes/Tests/Phase2_CockpitTest.unity` → `Button_main_power`, `Button_horn`, `Button_ready`, `Button_control`, `Button_shock` |
| `DoorIndicator.cs` | Лампы и шкалы пульта. | `Prefabs/Train Cab (graybox).prefab` → `Lamp_DoorsRight`, `Lamp_DoorsLeft` |
| `DriverInstruments.cs` | Скорость, ступень, прочность (левый экран). | `Prefabs/Train Cab (graybox).prefab` → `Main Instruments` |
| `IndicatorLamp.cs` | Лампы и шкалы пульта. | `Prefabs/Train Cab (graybox).prefab` → `Lamp_DoorsRight`, `Lamp_Deadman`, `Lamp_Charge2`, `Lamp_ShockReady`, `Lamp_Informant` и ещё 13<br>`Scenes/MainMenu.unity` → `Lamp_BrakeHint`, `Lamp_RoofCAB`, `Lamp_BrakeRelease`, `Lamp_Track Threat`, `Lamp_RoofMID` и ещё 13 |
| `InformantSystem.cs` | Объявления информатора. | `Prefabs/Train Cab (graybox).prefab` → `Train Cab (graybox)` |
| `InterlockLamp.cs` | Лампы и шкалы пульта. | `Prefabs/Train Cab (graybox).prefab` → `Throttle Pedestal` |
| `PassengerCounterDisplay.cs` | Пассажиры на борту и посадка. | `Prefabs/Train Cab (graybox).prefab` → `Passenger Display` |
| `RoofThreatLamps.cs` | Лампы «КРЫША»: где Ползун. | `Prefabs/Train Cab (graybox).prefab` → `Roof Threat Panel` |
| `StartupSequenceController.cs` | Процедура запуска в депо. | `Prefabs/Train Cab (graybox).prefab` → `Train Cab (graybox)` |
| `StationApproachDisplay.cs` | Следующая станция, расстояние, подсказка (центральный экран). | `Prefabs/Train Cab (graybox).prefab` → `Station Display` |
| `ThrottleLeverController.cs` | Рукоятка контроллера: ступени, экстренное, бдительность. | `Prefabs/Train Cab (graybox).prefab` → `Throttle Pedestal`<br>`Scenes/Metro.unity` |
| `TrackThreatDisplay.cs` | Лампа «ПУТИ»: Громила впереди. | `Prefabs/Train Cab (graybox).prefab` → `Main Instruments` |

### Combat

| Файл | Что делает | Где подключён |
|---|---|---|
| `DamageInfo.cs` | Здоровье и описание урона. | Код вызывается другими скриптами. Отдельной привязки в сцене, префабе или ассете проекта нет. |
| `HealthComponent.cs` | Здоровье и описание урона. | `Prefabs/Brute (graybox).prefab` → `Brute (graybox)`<br>`Prefabs/Crawler (graybox).prefab` → `Crawler (graybox)`<br>`Prefabs/Train Cab (graybox).prefab` → `Train Cab (graybox)`<br>`Scenes/Metro.unity` → `Test Roof Target` |

### Config

| Файл | Что делает | Где подключён |
|---|---|---|
| `ConfigValidation.cs` | Вспомогательные проверки значений конфигураций. | Код вызывается другими скриптами. Отдельной привязки в сцене, префабе или ассете проекта нет. |
| `MonsterConfig.cs` | Параметры монстра (GDD, разделы 11–12). Ползун и Громила — разные ассеты одного типа. | `Configs/Monsters/Monster_Brute.asset` → `Monster_Brute`<br>`Configs/Monsters/Monster_Crawler.asset` → `Monster_Crawler` |
| `MotionConfig.cs` | Пределы и сглаживание для FutuRift. | `Configs/MotionConfig.asset` → `MotionConfig` |
| `RouteConfig.cs` | Маршрут Сокольнической линии (GDD, раздел 9): перегон N ведёт к станции N. Для ранней проверки можно собрать укороченный маршрут из трёх станций. | `Configs/Routes/Route_Sokolnicheskaya.asset` → `Route_Sokolnicheskaya`<br>`Configs/Routes/Route_Test3Stations.asset` → `Route_Test3Stations` |
| `SegmentConfig.cs` | Перегон — аналог волны (GDD, раздел 13). Перегон N заканчивается станцией N. | `Configs/Segments/Segment_01.asset` → `Segment_01`<br>`Configs/Segments/Segment_02.asset` → `Segment_02`<br>`Configs/Segments/Segment_03.asset` → `Segment_03`<br>Ещё 10 ассетов того же типа. |
| `StationConfig.cs` | Станция маршрута (GDD, раздел 9). Станции собираются из трёх модулей отделки. | `Configs/Stations/Station_01_BulvarRokossovskogo.asset` → `Station_01_BulvarRokossovskogo`<br>`Configs/Stations/Station_02_Cherkizovskaya.asset` → `Station_02_Cherkizovskaya`<br>`Configs/Stations/Station_03_PreobrazhenskayaPloshchad.asset` → `Station_03_PreobrazhenskayaPloshchad`<br>Ещё 10 ассетов того же типа. |
| `ToolsConfig.cs` | Заряды разряда, воздух гудка, дальность и время оглушения. | `Configs/ToolsConfig.asset` → `ToolsConfig` |
| `TrainConfig.cs` | Скорости, ускорения, торможение, рывок, бдительность, прочность, ремонт на станции. | `Configs/TrainConfig.asset` → `TrainConfig` |

### Core

| Файл | Что делает | Где подключён |
|---|---|---|
| `AppBootstrap.cs` | Точка входа сцены Bootstrap: переход в главное меню. | `Scenes/Bootstrap.unity` → `'[AppBootstrap]'` |
| `AudioVolumeApplier.cs` | Громкости из настроек → MainMixer. | `Scenes/MainMenu.unity` → `Audio Settings`<br>`Scenes/Metro.unity` → `Audio Settings` |
| `GameManager.cs` | Глобальное состояние, загрузка сцен, сохранение, создание платформы; живёт всё время. | Создаётся перед загрузкой первой сцены как [GameManager], сохраняется между сценами. |
| `GameState.cs` | Список состояний приложения. | Код вызывается другими скриптами. Отдельной привязки в сцене, префабе или ассете проекта нет. |
| `GameStateMachine.cs` | Автомат состояний с таблицей разрешённых переходов. | Код вызывается другими скриптами. Отдельной привязки в сцене, префабе или ассете проекта нет. |
| `SceneNames.cs` | Имена сцен. | Код вызывается другими скриптами. Отдельной привязки в сцене, префабе или ассете проекта нет. |
| `ScreenFader.cs` | Плавное затемнение при смене сцен: чёрная плоскость сразу за ближней плоскостью отсечения камеры, поверх всего и в обоих глазах VR. Живёт вместе с GameManager и сама переходит к камере новой сцены. Материал — Resources/M_ScreenFade (шейдер LastTrain/ScreenFade). | GameManager добавляет компонент при старте. Плоскость затемнения следует за текущей камерой. |

### DebugTools

| Файл | Что делает | Где подключён |
|---|---|---|
| `BalanceBot.cs` | Бот-машинист для подбора баланса (RoadMap, Фаза 17): сам проходит запуск, ведёт поезд, встаёт в зону остановки, ждёт посадку, бьёт разрядом Ползунов на крыше и гудит Громилам. Реакция задаётся задержкой, точность — шансом промаха. Добавляется на время прогона из редактора; рекорд не записывает. По каждому перегону собирает урон и монстров. | Временно добавляется для отладочного прогона. |
| `CockpitTestReport.cs` | Табло тестовой сцены Фазы 2: число нажатий каждой кнопки, удержание и состояние захвата рукоятки. По нему проверяется критерий «событие ровно один раз за нажатие». | `Scenes/Tests/Phase2_CockpitTest.unity` → `'[Cockpit Test Report]'` |
| `DebugControlsHelp.cs` | Подсказка по управлению без гарнитуры в углу Game view. F1 — скрыть/показать. | `Scenes/Metro.unity` → `'[Dev] Desktop Controls'`<br>`Scenes/Tests/Phase2_CockpitTest.unity` → `'[Dev] Desktop Controls'` |
| `DebugDamageKeyboard.cs` | Отладка прочности: J — 10 урона поезду, Shift+J — уничтожить поезд. | `Prefabs/Train Cab (graybox).prefab` → `Train Cab (graybox)` |
| `DebugMouseLook.cs` | Отладка без гарнитуры: зажатая правая кнопка мыши поворачивает голову игрока (камеру рига). С активной гарнитурой ничего не делает — камерой управляет трекинг. | `Scenes/Metro.unity` → `'[Dev] Desktop Controls'`<br>`Scenes/Tests/Phase2_CockpitTest.unity` → `'[Dev] Desktop Controls'` |
| `DebugMousePoker.cs` | Отладка без гарнитуры: удержание левой кнопки мыши над кнопкой пульта эмулирует нажатие пальцем. Отключается, когда активно XR-устройство. Кнопке нужен коллайдер. | `Scenes/Metro.unity` → `'[Dev] Desktop Controls'`<br>`Scenes/Tests/Phase2_CockpitTest.unity` → `'[Debug Mouse Poker]'` |
| `DebugSceneNavigator.cs` | Временная навигация Фазы 1 до появления настоящего меню (Фаза 13): A / Space — следующая сцена, B / Esc — назад в меню (или выход из меню). Выводит состояние GameManager и тестовое значение сохранения в мировой текст. | `Scenes/MainMenu.unity` → `'[Debug Navigator]'` |
| `DebugThrottleKeyboard.cs` | Отладка без гарнитуры: W/S — ступень вперёд/назад, X — экстренное, Q — отпустить рукоятку (проверка бдительности). Отключается, когда активно XR-устройство. | `Prefabs/Train Cab (graybox).prefab` → `Train Cab (graybox)` |
| `DebugToolsKeyboard.cs` | Отладка без гарнитуры: F — разряд, удержание H — гудок. Отключается при активной гарнитуре. | `Prefabs/Train Cab (graybox).prefab` → `Train Cab (graybox)` |
| `DebugTrainReadout.cs` | Отладочное табло скорости, положения рукоятки, дистанции, ускорения и бдительности. | `Prefabs/Train Cab (graybox).prefab` → `Debug Readout` |
| `DevelopmentOnly.cs` | Отладочный объект: в релизной сборке выключается (RoadMap, Фаза 20). | `Scenes/Metro.unity` → `Test Roof Target`, `'[Dev] Desktop Controls'`, `'[Dev] Phase 7 Test Targets'`<br>`Scenes/Tests/Phase2_CockpitTest.unity` → `'[Dev] Desktop Controls'` |
| `TestRoofTarget.cs` | Тестовая цель Фаз 7–8 на крыше вагона: разряд наносит урон через HealthComponent, при гибели цель падает с поезда с эффектом гибели из пула и через несколько секунд возвращается с полным здоровьем. | `Scenes/Metro.unity` → `Test Roof Target` |
| `TestTrackTarget.cs` | Тестовая цель Фазы 7 на путях: от гудка оглушается, отходит в нишу тоннеля и через время оглушения возвращается. | `Scenes/Metro.unity` → `Test Track Target` |

### Menu

| Файл | Что делает | Где подключён |
|---|---|---|
| `MainMenuController.cs` | Старая реализация экранов меню. В текущем MainMenu навигацией управляет CabScreenMenu. | В текущих сценах и префабах не привязан. |
| `MenuButton.cs` | Кнопка старого меню, реагирует на указатель и подтверждение. | `Scenes/Metro.unity` → `Button Menu` |
| `MenuPointer.cs` | Луч контроллера для старых панелей меню. | `Scenes/MainMenu.unity` → `объект #777696941`, `объект #777696943`, `объект #777696944`<br>`Scenes/Metro.unity` → `объект #777696943`, `объект #777696945`, `объект #777696946` |
| `VolumeRow.cs` | Строка громкости старого меню. | В текущих сценах и префабах не привязан. |

### Monsters

| Файл | Что делает | Где подключён |
|---|---|---|
| `CrawlerSpawner.cs` | Выпуск Ползунов и точки спавна у стен и в вентшахтах. | `Scenes/Metro.unity` → `Crawler Spawner` |
| `HorrorDirector.cs` | Пугающие звуки и мигание света между атаками. | `Scenes/Metro.unity` → `Horror Director` |
| `MonsterAnimator.cs` | Анимации модели по состоянию ИИ. | `Prefabs/Brute (graybox).prefab` → `Brute (graybox)`<br>`Prefabs/Crawler (graybox).prefab` → `Crawler (graybox)` |
| `MonsterContext.cs` | Состояния ИИ и ссылки на поезд для монстров. | Код вызывается другими скриптами. Отдельной привязки в сцене, префабе или ассете проекта нет. |
| `MonsterController.Brute.cs` | Громила (GDD, разделы 11–12): Spawn (выходит на пути) → Idle (стоит в свете фар) → Charge (шагает навстречу), гудок → Stunned → Retreat (уходит в нишу); не оглушён — Ram: большой урон и резкая потеря скорости. Запасной вариант — экстренное торможение: перед стоящим поездом Громила теряет интерес и уходит. | Часть того же компонента MonsterController в префабе Громилы. |
| `MonsterController.Crawler.cs` | Ползун (GDD, разделы 11–12): Spawn → Stalk (бег вдоль вагона с шорохом) → Leap → RoofCrawl → Breach, разряд по крыше → Shocked → Destroyed. Всегда предупреждает шорохом перед прыжком. | Часть того же компонента MonsterController в префабе Ползуна. |
| `MonsterController.cs` | ИИ монстров: состояния, движение относительно поезда. | `Prefabs/Brute (graybox).prefab` → `Brute (graybox)`<br>`Prefabs/Crawler (graybox).prefab` → `Crawler (graybox)` |
| `MonsterSpawnPoints.cs` | Выпуск Ползунов и точки спавна у стен и в вентшахтах. | `Scenes/Metro.unity` → `Monster Spawn Points` |
| `MonsterState.cs` | Состояния ИИ и ссылки на поезд для монстров. | Код вызывается другими скриптами. Отдельной привязки в сцене, префабе или ассете проекта нет. |
| `RoofThreatMonitor.cs` | Ползун на крыше мешает посадке. | `Scenes/Metro.unity` → `Roof Threat Monitor` |
| `SegmentManager.cs` | Перегоны как волны: выпуск монстров по плану, ограничения Громил. | `Scenes/Metro.unity` → `Segment Manager` |
| `SegmentPlan.cs` | Раскладка монстров по дистанции перегона. | Код вызывается другими скриптами. Отдельной привязки в сцене, префабе или ассете проекта нет. |

### Motion

| Файл | Что делает | Где подключён |
|---|---|---|
| `FutuRiftPlatform.cs` | Платформа через официальный SDK. | GameManager добавляет на дочерний Motion Platform (FutuRift), если включён FutuRiftSettings. |
| `FutuRiftSettings.cs` | Платформа через официальный SDK. | `Resources/FutuRiftSettings.asset` → `FutuRiftSettings` |
| `IMotionPlatform.cs` | Заглушка, интерфейс, текущая платформа. | Код вызывается другими скриптами. Отдельной привязки в сцене, префабе или ассете проекта нет. |
| `MockMotionPlatform.cs` | Заглушка, интерфейс, текущая платформа. | GameManager создаёт как альтернативу FutuRift, если отправка отключена. |
| `MotionFilter.cs` | Математика сглаживания и ограничений (тестируется). | Код вызывается другими скриптами. Отдельной привязки в сцене, префабе или ассете проекта нет. |
| `MotionPlatformAdapter.cs` | Ускорения и толчки → сглаживание → платформа. | `Scenes/Metro.unity` → `Train` |
| `MotionPlatforms.cs` | Заглушка, интерфейс, текущая платформа. | Код вызывается другими скриптами. Отдельной привязки в сцене, префабе или ассете проекта нет. |
| `TrainMotionSource.cs` | Продольное и боковое ускорение поезда. | `Scenes/Metro.unity` → `Train` |

### Passengers

| Файл | Что делает | Где подключён |
|---|---|---|
| `Passenger.cs` | Один пассажир: движение по точкам, облик. | `Prefabs/Passenger (graybox).prefab` → `Passenger (graybox)` |
| `PassengerSystem.cs` | Ожидание на платформе, посадка, гости-пасхалки, потери. | `Scenes/Metro.unity` → `Passenger System` |

### Pooling

| Файл | Что делает | Где подключён |
|---|---|---|
| `EffectLibrary.cs` | Пулы монстров, пассажиров и эффектов. | `Scenes/Metro.unity` → `Effects` |
| `GameObjectPool.cs` | Пулы монстров, пассажиров и эффектов. | `Scenes/Metro.unity` → `Pool monster_death`, `Pool crawler`, `Pool brute` |
| `PooledObject.cs` | Пулы монстров, пассажиров и эффектов. | `Prefabs/Brute (graybox).prefab` → `Brute (graybox)`<br>`Prefabs/Crawler (graybox).prefab` → `Crawler (graybox)`<br>`Prefabs/FX Monster Death.prefab` → `FX Monster Death` |

### Save

| Файл | Что делает | Где подключён |
|---|---|---|
| `SaveData.cs` | JSON-сохранение настроек и рекорда. | Код вызывается другими скриптами. Отдельной привязки в сцене, префабе или ассете проекта нет. |
| `SaveService.cs` | JSON-сохранение настроек и рекорда. | Код вызывается другими скриптами. Отдельной привязки в сцене, префабе или ассете проекта нет. |

### Score

| Файл | Что делает | Где подключён |
|---|---|---|
| `ResultsScreen.cs` | Показывает итог (через `CabScreenMenu`). | `Scenes/Metro.unity` → `Results Screen` |
| `RunStats.cs` | Статистика поездки, победа и поражение, рекорд. | Код вызывается другими скриптами. Отдельной привязки в сцене, префабе или ассете проекта нет. |
| `ScoreManager.cs` | Статистика поездки, победа и поражение, рекорд. | `Scenes/Metro.unity` → `Score` |

### Tools

| Файл | Что делает | Где подключён |
|---|---|---|
| `HornSystem.cs` | Гудок, оглушение Громилы. | `Prefabs/Train Cab (graybox).prefab` → `Train Cab (graybox)` |
| `ShockSystem.cs` | Электроразряд по крыше. | `Prefabs/Train Cab (graybox).prefab` → `Train Cab (graybox)` |
| `ToolTargets.cs` | Интерфейсы целей разряда и гудка. | Код вызывается другими скриптами. Отдельной привязки в сцене, префабе или ассете проекта нет. |

### Train

| Файл | Что делает | Где подключён |
|---|---|---|
| `CabBreachVisual.cs` | Пробоина в крыше кабины. | `Prefabs/Train Cab (graybox).prefab` → `Train Cab (graybox)` |
| `CabShaker.cs` | Дрожание предметов кабины при толчках. | `Prefabs/Train Cab (graybox).prefab` → `Train Cab (graybox)` |
| `IThrottleInput.cs` | Положения рукоятки и интерфейс источника команд. | Код вызывается другими скриптами. Отдельной привязки в сцене, префабе или ассете проекта нет. |
| `SplineTrack.cs` | Путь поверх сплайна с таблицей «длина дуги → параметр», равномерное движение. | `Scenes/Metro.unity` → `Route Spline` |
| `ThrottleNotch.cs` | Положения рукоятки и интерфейс источника команд. | Код вызывается другими скриптами. Отдельной привязки в сцене, префабе или ассете проекта нет. |
| `TractionInterlock.cs` | Общая блокировка тяги от нескольких систем. | `Prefabs/Train Cab (graybox).prefab` → `Train Cab (graybox)`<br>`Scenes/Metro.unity` |
| `TrainController.cs` | Поезд на сплайне: читает рукоятку, считает скорость, ставит вагон на путь, защитное торможение у станции. | `Scenes/Metro.unity` → `Train` |
| `TrainDoors.cs` | Двери по сторонам, разрешение открытия, блокировка тяги. | `Prefabs/Train Cab (graybox).prefab` → `Train Cab (graybox)`<br>`Scenes/Metro.unity` |
| `TrainDynamics.cs` | Скорость и ускорение с ограничением рывка (без MonoBehaviour, тестируется). | Код вызывается другими скриптами. Отдельной привязки в сцене, префабе или ассете проекта нет. |
| `TrainHull.cs` | Прочность, разрушение, ремонт на станциях. | `Prefabs/Train Cab (graybox).prefab` → `Train Cab (graybox)`<br>`Scenes/Metro.unity` |
| `TrainImpulses.cs` | Толчки вагона для платформы, дрожания и вибрации. | Код вызывается другими скриптами. Отдельной привязки в сцене, префабе или ассете проекта нет. |
| `TrainSounds.cs` | По движению и тормозным командам запускает запись разгона, колесный цикл и двухфазный звук торможения. | `Scenes/Metro.unity` → `Train Sounds` |

### World

| Файл | Что делает | Где подключён |
|---|---|---|
| `DepotGate.cs` | Ворота депо. | `Scenes/Metro.unity` → `Depot Gate` |
| `RouteManager.cs` | Фазы поездки по маршруту, двери, отправление. | `Scenes/Metro.unity` → `Route Manager` |
| `StationController.cs` | Станция: точка остановки, допуск, вывески. | `Scenes/Metro.unity` → `"Station 09 \u041B\u0443\u0431\u044F\u043D\u043A\u0430"`, `"Station 06 \u041A\u043E\u043C\u0441\u043E\u043C\u043E\u043B\u044C\u0441\u043A\u0430\u044F"`, `"Station 07 \u041A\u0440\u0430\u0441\u043D\u044B\u0435 \u0432\u043E\u0440\u043E\u0442\u0430"`, `"Station 12 \u041A\u0440\u043E\u043F\u043E\u0442\u043A\u0438\u043D\u0441\u043A\u0430\u044F"`, `"Station 04 \u0421\u043E\u043A\u043E\u043B\u044C\u043D\u0438\u043A\u0438"` и ещё 8 |
| `TunnelStreamer.cs` | Подгрузка сегментов тоннеля, детали, туман. | `Scenes/Metro.unity` → `Tunnel Streamer` |

### XR

| Файл | Что делает | Где подключён |
|---|---|---|
| `GrabHandle.cs` | Зона захвата рукоятки. | `Prefabs/Train Cab (graybox).prefab` → `Throttle Lever`<br>`Scenes/Tests/Phase2_CockpitTest.unity` → `Throttle Lever (stub)` |
| `HandController.cs` | Захват рукоятки, притягивание кисти. | `Prefabs/XR Rig (Seated).prefab` → `Left Controller`, `Right Controller` |
| `HandPose.cs` | Поза руки: палец или кулак. | `Prefabs/XR Rig (Seated).prefab` → `Hand Visual` |
| `HandSide.cs` | Перечисление левой и правой руки для XR-ввода и вибрации. | Код вызывается другими скриптами. Отдельной привязки в сцене, префабе или ассете проекта нет. |
| `Haptics.cs` | Вибрация. | Код вызывается другими скриптами. Отдельной привязки в сцене, префабе или ассете проекта нет. |
| `PokeTip.cs` | Кончик пальца для кнопок. | `Prefabs/XR Rig (Seated).prefab` → `Poke Tip` |
| `XRInputService.cs` | Grip, Trigger, трекинг контроллеров. | `Prefabs/XR Rig (Seated).prefab` → `XR Rig (Seated)` |

## Editor — инструменты сборки контента (50 файлов)

Корень: `Assets/_Project/Scripts/Editor`. Эти скрипты выполняются в редакторе. Сборщики создают и сохраняют сцены, префабы, настройки и ассеты. В готовой игре работает результат их работы и Runtime-компоненты.

| Файл | Назначение |
|---|---|
| `AnimatedMonstersArt.cs` | Анимированные модели монстров: Громила — Warrok (Mixamo) с Injured Idle и Walking, Ползун — ассет Nightmare Beetle со всеми его клипами. Старые модели из Blender в префабах выключаются. Размеры подгоняются под старые модели, чтобы монстры стояли там же, где и раньше. Повторный запуск безопасен. Пункты меню: `Last Train/Art/Apply Animated Monsters`. |
| `AudioMixerFactory.cs` | Создаёт MainMixer: Master → SFX, Music и выводит их громкость наружу (MasterVolume, SFXVolume, MusicVolume). У Unity нет публичного API для этого, поэтому используется внутренний AudioMixerController через рефлексию. |
| `CockpitButtonFactory.cs` | Создаёт графбокс-кнопку пульта. Используется тестовой панелью Фазы 2 и кабиной следующих фаз. |
| `DefaultConfigFactory.cs` | Создаёт конфиги со стартовыми значениями из GDD. Существующие ассеты не перезаписываются, чтобы не затирать ручную балансировку. |
| `DesktopDebugSetup.cs` | Отладочное управление без гарнитуры для Metro и тестовой сцены кабины: обзор мышью, нажатие кнопок пульта мышью и подсказка по клавишам. В релизной сборке отключается. Пункты меню: `Last Train/Setup/Desktop Debug Controls`. |
| `EditModeTestReport.cs` | Запуск EditMode-тестов с отчётом в Library/EditModeTestReport.txt: CLI Unity видит только PlayMode-тесты. Пункты меню: `Last Train/Debug/Run EditMode Tests`. |
| `GrayboxKit.cs` | Графбокс-примитивы и общие материалы URP Lit для временной геометрии. |
| `IndicatorLampFactory.cs` | Графбокс-лампа пульта: колпачок на корпусе. Локальная +Y родителя — наружу от панели. |
| `InformantSetup.cs` | Информатор: записи из Audio/Informant привязываются к станциям по номеру файла («N. Станция» — прибытие, «N. Станция отпр» — отправление), в кабине появляется кнопка INFORM. Нумерация: отправление со станции k — файл 2k−1, прибытие на станцию k — файл 2k−2. Пункты меню: `Last Train/Setup/Informant`. |
| `MainMenuCabSetup.cs` | Главное меню в кабине поезда: та же кабина, что в поездке, стоит в тёмном тоннеле. Центральный экран — пункты меню и песочные часы загрузки, левый — название игры, правый — рекорд. Повторный запуск пересобирает кабину меню заново. Пункты меню: `Last Train/Setup/Main Menu Cab`. |
| `Phase10SegmentBuilder.cs` | Фаза 10: префаб Громилы и его пул, SegmentManager и директор ужаса в Metro. Выпуском Ползунов теперь управляет SegmentManager, тестовая цель Фазы 7 на путях отключается. |
| `Phase10Setup.cs` | Фаза 10 RoadMap: Громила, перегоны и директор ужаса. Повторный запуск безопасен. Пункты меню: `Last Train/Setup/Phase 10 — Brute & Segments`. |
| `Phase11Setup.cs` | Фаза 11 RoadMap: адаптер FutuRift V2. Mock-платформу создаёт GameManager при запуске, источник движения и адаптер — на поезде в Metro. Повторный запуск безопасен. Пункты меню: `Last Train/Setup/Phase 11 — Motion Platform`. |
| `Phase12Setup.cs` | Фаза 12 RoadMap: главный прибор (скорость, ступень, прочность, лампа «ПУТИ») в кабине и экран коротких сообщений у камеры. Повторный запуск безопасен. Пункты меню: `Last Train/Setup/Phase 12 — Cab Instruments`. |
| `Phase13Setup.cs` | Фаза 13 RoadMap: главное меню Play / Settings / Quit с лучом контроллера, MainMixer (Master, SFX, Music) и маршрутизация всех источников звука в группы. Повторный запуск безопасен. Пункты меню: `Last Train/Setup/Phase 13 — Main Menu & Settings`. |
| `Phase14Setup.cs` | Фаза 14 RoadMap: ScoreManager, экран результатов с кнопкой «В МЕНЮ» и лучи меню на контроллерах в Metro. Повторный запуск пересобирает экран. Пункты меню: `Last Train/Setup/Phase 14 — Results & Record`. |
| `Phase15Setup.cs` | Фаза 15 RoadMap: обстановка депо, детали тоннеля (боковые проходы, вентшахты, следы лаборатории) и отделка станций по трём модулям. Надстройка над готовым маршрутом: станции, монстры и пассажиры не пересобираются. Повторный запуск пересобирает только декор. Пункты меню: `Last Train/Setup/Phase 15 — Depot, Tunnels & Stations`. |
| `Phase16Setup.cs` | Фаза 16 RoadMap: звук хода (колёса, стыки, тормоза), предупреждения кабины (сирена, тикание Громилы, аварийный свет) и лимит одновременно активных эффектов. Повторный запуск безопасен. Пункты меню: `Last Train/Setup/Phase 16 — Lighting, SFX & Haptics`. |
| `Phase1PlatformSetup.cs` | XR и Player Settings под Meta Quest 3 (OpenXR) плюс Standalone OpenXR для отладки через Quest Link. |
| `Phase1SceneBuilder.cs` | Собирает пустые сцены Фазы 1: Bootstrap, MainMenu, Metro и сидячий XR-риг. Существующие сцены не пересобираются. |
| `Phase1Setup.cs` | Одна кнопка для Фазы 1 RoadMap: папки, конфиги, теги и слои, сцены, Build Settings, XR под Quest 3. Повторный запуск безопасен: существующие ассеты и сцены не перезаписываются. Пункты меню: `Last Train/Setup/Phase 1 — Project Setup`. |
| `Phase2RigBuilder.cs` | Добавляет в сидячий XR-риг контроллеры с руками машиниста, кончиками пальцев и XRInputService. Сцены используют префаб, поэтому руки появляются во всех сценах сразу. |
| `Phase2Setup.cs` | Фаза 2 RoadMap: руки и контроллеры в риге, физические кнопки, заготовка рукоятки, тестовая сцена. Повторный запуск безопасен. Пункты меню: `Last Train/Setup/Phase 2 — XR Hands & Cockpit Buttons`. |
| `Phase2TestSceneBuilder.cs` | Тестовая сцена Фазы 2: сиденье, панель кнопок справа, заготовка рукоятки слева и табло со счётчиками. |
| `Phase3CabBuilder.cs` | Графбокс-кабина машиниста: корпус, пульт запуска с лампами, рукоятка слева, блокировка тяги и StartupSequenceController. Начало координат — пол кабины под сиденьем, игрок смотрит в +Z. |
| `Phase3MetroBuilder.cs` | Сцена Metro для Фазы 3: поезд (кабина + XR-риг) стоит в графбокс-депо перед закрытыми воротами. Готовность к отправлению открывает ворота. |
| `Phase3Setup.cs` | Фаза 3 RoadMap: кабина с пультом запуска, блокировка тяги, депо с воротами в сцене Metro. Повторный запуск безопасен. Пункты меню: `Last Train/Setup/Phase 3 — Depot Startup`. |
| `Phase4CabUpgrade.cs` | Дорабатывает префаб кабины для Фазы 4: поворотная часть рукоятки, шкала ступеней, лампа бдительности, ThrottleLeverController, фара и отладочное табло. Повторный запуск ничего не дублирует. |
| `Phase4Setup.cs` | Фаза 4 RoadMap: рукоятка машиниста со ступенями и бдительностью, движение поезда по сплайну, пробная трасса. Повторный запуск безопасен. Пункты меню: `Last Train/Setup/Phase 4 — Throttle & Spline Driving`. |
| `Phase4TrackBuilder.cs` | Сцена Metro для Фазы 4: сплайн пробной трассы (депо → тоннель с плавными поворотами), графбокс-тоннель с рельсами вдоль сплайна и TrainController на объекте Train. Маршрут со станциями — Фаза 5. |
| `Phase5CabUpgrade.cs` | Фаза 5 в префабе кабины: вагон за кабиной с дверями по обе стороны, TrainDoors, правый пульт дверей с лампами и табло подъезда к станции. Повторный запуск ничего не дублирует. |
| `Phase5RouteBuilder.cs` | Маршрут Фазы 5 по RouteConfig: сплайн всей линии (депо → 13 станций) с прямыми под платформами, графбокс-станции из трёх модулей, пул сегментов тоннеля и RouteManager. |
| `Phase5Setup.cs` | Фаза 5 RoadMap: маршрут из 13 станций, двери вагона, пульт дверей, табло подъезда, пул тоннеля. Повторный запуск безопасен. Пункты меню: `Last Train/Setup/Phase 5 — Route & Stations`. |
| `Phase6PassengerBuilder.cs` | Фаза 6: графбокс-пассажир (капсула и голова, 4 цвета одежды), счётчик в кабине и PassengerSystem в Metro. |
| `Phase6Setup.cs` | Фаза 6 RoadMap: пассажиры на платформах, посадка, счётчик в кабине. Повторный запуск безопасен. Пункты меню: `Last Train/Setup/Phase 6 — Passengers`. |
| `Phase7Setup.cs` | Фаза 7 RoadMap: электроразряд и гудок, индикаторы батареи и воздуха, тестовые цели. Повторный запуск безопасен. Пункты меню: `Last Train/Setup/Phase 7 — Shock & Horn`. |
| `Phase7ToolsBuilder.cs` | Фаза 7: пульт инструментов (разряд, гудок, батарея, воздух), ShockSystem и HornSystem в кабине, искры и вспышка на крыше вагона, тестовые цели в Metro. |
| `Phase8HealthBuilder.cs` | Фаза 8: прочность поезда и реакция на разрушение в кабине, пул эффектов с эффектом гибели монстра, здоровье тестовой цели на крыше. |
| `Phase8Setup.cs` | Фаза 8 RoadMap: здоровье и разрушение, пул эффектов. Повторный запуск безопасен. Пункты меню: `Last Train/Setup/Phase 8 — Health & Destruction`. |
| `Phase9CrawlerBuilder.cs` | Фаза 9: префаб Ползуна, пул, точки спавна вдоль линии, спавнер и монитор крыши в Metro; в кабине — дрожание пультов, пробоина крыши и лампы «КРЫША». |
| `Phase9Setup.cs` | Фаза 9 RoadMap: монстр «Ползун» и базовый ИИ. Повторный запуск безопасен. Пункты меню: `Last Train/Setup/Phase 9 — Crawler`. |
| `PlaceholderAudio.cs` | Синтезирует временные WAV-звуки механики кабины до финального саунд-дизайна (Фаза 16). |
| `PolySubwayArt.cs` | Круглый тоннель из ArtSource/Blender/metro_tube.py, торцы станций и шрифты кабины. Повторный запуск безопасен. Пункты меню: `Last Train/Art/Apply Metro Tube`, `Last Train/Art/Apply Station Portals`, `Last Train/Art/Apply Screen Font`. |
| `ProjectPaths.cs` | Общие пути к сценам, префабам, звукам и конфигам для редакторских сборщиков. |
| `QuestBuild.cs` | Сборка APK для Meta Quest 3. Development-сборка оставляет отладочные объекты (RoadMap, Фаза 20). Пункты меню: `Last Train/Build/Quest 3 — Development APK`, `Last Train/Build/Quest 3 — Development APK, Build And Run`, `Last Train/Build/Quest 3 — Release APK`, `Last Train/Build/Quest 3 — Cockpit Test APK (Phase 2 scene)`. |
| `RouteRebuild.cs` | Пересборка маршрута после правки конфигов станций: станции, тоннельный стример, RouteManager и тупик строятся заново (сплайн детерминирован), ссылка PassengerSystem на маршрут переподключается. Пункты меню: `Last Train/Setup/Rebuild Route & Stations`. |
| `StationArtApply.cs` | Заменяет черновую геометрию станции моделью из Blender (ArtSource/Blender/station_*.py → FBX). Секции по 6 м раскладываются по длине зала, торцы закрываются стенами с порталом тоннеля. Логика станции (StationController, знак «СТОП», свет, таблички) не трогается. Повторный запуск безопасен. Пункты меню: `Last Train/Art/Apply Bulvar Rokossovskogo Model`. |
| `StationArtLibrary.cs` | Ставит на станции модели из ArtSource/Blender/metro_stations.py. Для каждой папки Art/Stations/*/station.json: URP-материалы с текстурами, секции по длине зала, торцы с порталом тоннеля, вывески по образцу станции. Черновая геометрия прячется, логика станции не трогается. Повторный запуск безопасен. Пункты меню: `Last Train/Art/Apply All Station Models`, `Last Train/Art/Apply Guest Passengers`, `Last Train/Art/Apply Cab Console`, `Last Train/Art/Apply Crowd Passengers`, `Last Train/Art/Apply Driver Hands`, `Last Train/Art/Apply Monster Models`, `Last Train/Art/Apply Tunnel Model`. |
| `StripDebugInRelease.cs` | RoadMap, Фаза 20: в релизной (не Development) сборке из сцен вырезаются отладочные инструменты — компоненты LastTrain.DebugTools, а объекты «Debug …» и «[Dev] …» удаляются целиком (табло, тестовые цели). В редакторе и Development Build всё остаётся. |
| `WindowsBuild.cs` | Сборка для Windows: VR через Quest Link / Air Link (OpenXR, рантайм Meta на ПК). Development-сборка оставляет управление мышью и клавиатурой, если шлем не подключён. После сборки активной остаётся платформа Windows; для APK переключите обратно на Android. Пункты меню: `Last Train/Build/Windows — VR (Quest Link), Development`, `Last Train/Build/Windows — VR (Quest Link), Release`. |

## SDK FutuRift (10 файлов)

Корень: `Assets/Plugins/Futurift`. Рабочая точка входа со стороны игры — Runtime-компонент FutuRiftPlatform.

| Файл | Назначение |
|---|---|
| `Data/Flag.cs` | Флаги протокола FutuRift. |
| `Data/MSG.cs` | Структура сообщения протокола FutuRift. |
| `DataSenders/IDataSender.cs` | Контракт отправителя пакетов SDK. |
| `DataSenders/UdpPortSender.cs` | Отправляет данные контроллера по UDP. |
| `Extensions/IComparableExtensions.cs` | Вспомогательные операции сравнения для SDK. |
| `FutuRiftController.cs` | Формирует и передаёт команды платформе через настроенный отправитель SDK. |
| `Options/ComPortOptions.cs` | Модель параметров последовательного порта SDK. |
| `Options/FutuRiftOptions.cs` | Общие настройки контроллера SDK. |
| `Options/UdpOptions.cs` | Адрес и порт отправки UDP. |
| `SimpleController.cs` | Демонстрационный Unity-компонент SDK для ручного управления платформой. |

## Тестовые скрипты (27 файлов)

Корень: `Assets/_Project/Tests`. EditMode проверяет преимущественно логику, PlayMode создаёт объекты или загружает сцены. Список отражает покрытие в исходниках, запуск тестов для подготовки документации не выполнялся.

| Файл | Что проверяет |
|---|---|
| `PlayMode/BruteTests.cs` | Таран, оглушение гудком, уход при экстренной остановке. |
| `PlayMode/CabMessageTests.cs` | Появление и скрытие сообщений кабины. |
| `PlayMode/CockpitButtonTests.cs` | Порог нажатия, удержание и отпускание кнопок. |
| `PlayMode/CrawlerTests.cs` | Предупреждение, прыжок, урон крыше, сброс разрядом. |
| `PlayMode/FutuRiftPlatformTests.cs` | UDP-пакеты углов, знак крена, завершение в нейтрали. |
| `PlayMode/GrabHandleTests.cs` | Захват рукоятки по Grip, дистанция и потеря захвата. |
| `PlayMode/HealthAndPoolTests.cs` | Урон, однократное разрушение, лечение и пулы. |
| `PlayMode/InformantTests.cs` | Выбор объявления по фазе поездки. |
| `PlayMode/MotionPlatformTests.cs` | Наклон, толчок и переход в нейтраль через программную платформу. |
| `PlayMode/PassengerTests.cs` | Появление, посадка, потери и счётчик пассажиров. |
| `PlayMode/RouteTests.cs` | Сортировка станций, остановка, разрешение дверей. |
| `PlayMode/RunLifecycleTests.cs` | Чистый старт новой поездки, поражение, результаты и возврат в меню. |
| `PlayMode/StartupSequenceTests.cs` | Порядок запуска, лампы и снятие блокировки тяги. |
| `PlayMode/ThrottleLeverTests.cs` | Ступени, экстренное торможение и гистерезис. |
| `PlayMode/ToolsTests.cs` | Расход, перезарядка, блокировки и воздействие инструментов на цели. |
| `PlayMode/TrainHullTests.cs` | Максимальная прочность, разрушение, отключение кабины и ремонт. |
| `PlayMode/TrainOnSplineTests.cs` | Длина сплайна, равномерная выборка и движение по кривой. |
| `EditMode/CabTextTests.cs` | Текстовые обозначения всех положений рукоятки. |
| `EditMode/GameStateMachineTests.cs` | Разрешённые переходы, отклонение ошибочных, отсутствие респавна. |
| `EditMode/MenuTests.cs` | Перевод громкости в децибелы и текст рекорда. |
| `EditMode/MotionFilterTests.cs` | Пределы углов, скорость изменения, тормозной наклон и нейтраль. |
| `EditMode/RunStatsTests.cs` | Данные рекорда и формат старого текстового представления результата. |
| `EditMode/SaveServiceTests.cs` | Сохранение, резервная копия и порядок сравнения результатов. |
| `EditMode/SegmentTests.cs` | Состав и сложность перегонов, распределение монстров. |
| `EditMode/TrainDynamicsTests.cs` | Целевые скорости, ускорение и движение на нейтрали. |
| `EditMode/TunnelDetailTests.cs` | Детерминированность выбора деталей тоннеля. |
| `PlayMode/TestUtil.cs` | Общие вспомогательные операции PlayMode-тестов. |

## Скрипты Blender (9 файлов)

Корень: `ArtSource/Blender`. Запускаются в Blender для создания моделей. Unity использует экспортированные ассеты.

| Файл | Назначение |
|---|---|
| `cab_console.py` | Пульт и поверхности экранов. |
| `driver_hands.py` | Кисти в перчатках и варианты поз. |
| `guests.py` | Модели гостей и варианты толпы. |
| `metro_kit.py` | Общие функции геометрии, материалов и экспорта станций. |
| `metro_stations.py` | Геометрия станций после Бульвара Рокоссовского. |
| `metro_tube.py` | Подготовка импортированной трубы и вариантов LOD. |
| `monsters.py` | Прежние процедурные модели монстров. |
| `station_bulvar_rokossovskogo.py` | Модель Бульвара Рокоссовского. |
| `tunnel_segment.py` | Прежний процедурный сегмент тоннеля. |
