# NPC AI First Vertical Slice Implementation Plan

> **For agentic workers:** implement tasks sequentially in the current session. Automated and Play Mode verification is intentionally deferred by the user; do not claim runtime success.

**Goal:** Реализовать первую версию расписаний небоевых NPC с игровым временем, NavMesh-перемещением, ранним выходом, ходьбой/бегом, точками, резервируемыми стульями и общим Animator Controller.

**Architecture:** `GameTimeService` публикует игровое время, `NPCScheduleSO` хранит неизменяемое суточное расписание, а `NPCBrain` выбирает текущую и следующую запись и координирует `NavMeshAgent`, registry мест и `NPCAnimatorDriver`. Scene-точки и стулья адресуются стабильными ID; runtime-состояние не записывается в ScriptableObject.

**Tech Stack:** Unity 6000.2.6f2, C#, ScriptableObject, AI Navigation 2.0.9, `NavMeshAgent`, Mecanim Humanoid Animator.

**Spec:** `Assets/NPC_AI/AI_DOCUMENTATION.md`

## Global Constraints

- Весь новый код и assets подсистемы размещаются только внутри `Assets/NPC_AI/`.
- Namespace runtime-кода: `Game.RPG.NPC`.
- Не изменять существующие файлы в `Assets/Scripts/RPG/`.
- Не добавлять сохранение, диалоги, дни недели, зоны активности, случайные события и Root Motion.
- Не запускать сборку, automated tests и Play Mode по текущему указанию пользователя.
- Не перезаписывать пользовательский untracked `Paladin J Nordstrom@Lying Down.fbx` и его `.meta` иначе чем требуемым изменением настроек импорта.
- Новые Unity assets должны иметь соответствующие `.meta`.

## Review Focus

- Интервал расписания через полночь должен корректно определять текущее действие.
- Пересекающиеся интервалы и дублирующиеся scene-ID должны диагностироваться локально.
- `Auto` должен использовать длину полного `NavMeshPath`, а не прямое расстояние.
- Стул должен освобождаться при отключении NPC, смене действия и ошибке пути.
- Trigger Animator не должен оставаться установленным после отменённого перехода.

---

### Task 1: Базовые типы и игровое время

**Files:**
- Create: `Assets/NPC_AI/Scripts/NPCActionType.cs`
- Create: `Assets/NPC_AI/Scripts/NPCMovementPace.cs`
- Create: `Assets/NPC_AI/Scripts/GameTimeService.cs`

**Interfaces:**
- Produces: `NPCActionType`, `NPCMovementPace`, `GameTimeService.CurrentDay`, `Hour`, `Minute`, `MinuteOfDay`, `OnMinuteChanged`, `OnHourChanged`, `OnDayChanged`, `SetTime(int day, int hour, int minute)`, `SetPaused(bool paused)`.

- [ ] Создать enum `NPCActionType` со значениями `Idle`, `Work`, `Eat`, `Sit`, `Sleep`, `Talk`.
- [ ] Создать enum `NPCMovementPace` со значениями `Walk`, `Run`, `Auto`.
- [ ] Реализовать `GameTimeService : MonoBehaviour` с одним scene-instance, сериализуемым начальным временем и `realSecondsPerGameMinute`.
- [ ] Накапливать дробные игровые минуты через `Time.deltaTime`, корректно переходить через час и полночь и публиковать события только при фактической смене значения.
- [ ] Добавить `OnValidate` для диапазонов дня, часов, минут и положительной скорости времени.
- [ ] Не запускать проверки; выполнить только статический просмотр созданных файлов.

### Task 2: Данные расписания и выбор записей

**Files:**
- Create: `Assets/NPC_AI/Scripts/NPCScheduleEntry.cs`
- Create: `Assets/NPC_AI/Scripts/NPCScheduleSO.cs`

**Interfaces:**
- Consumes: `NPCActionType`, `NPCMovementPace`.
- Produces: `NPCScheduleEntry.ContainsMinute(int minuteOfDay)`, `NPCScheduleSO.GetCurrentEntry(int minuteOfDay)`, `GetNextEntry(int minuteOfDay)`, `GetMinutesUntilStart(NPCScheduleEntry entry, int minuteOfDay)`, `DefaultEntry`.

- [ ] Реализовать serializable `NPCScheduleEntry` с временем начала/окончания, action, `PointId`, `SeatGroupId`, `PreferredSeatId` и movement pace.
- [ ] Реализовать интервалы внутри суток и через полночь; одинаковое начало и окончание считать ошибочной записью, а не полными сутками.
- [ ] Реализовать `NPCScheduleSO : ScriptableObject` с `[CreateAssetMenu]`, списком записей и обязательной default entry.
- [ ] Возвращать текущую запись без изменения asset и следующую запись по циклическому суточному порядку.
- [ ] Добавить `OnValidate`, диагностирующий некорректное время, пересечения и отсутствующие target ID.
- [ ] Не запускать проверки; выполнить только статический просмотр созданных файлов.

### Task 3: Scene-точки, стулья и registry

**Files:**
- Create: `Assets/NPC_AI/Scripts/NPCSchedulePoint.cs`
- Create: `Assets/NPC_AI/Scripts/NPCSeat.cs`
- Create: `Assets/NPC_AI/Scripts/NPCPointRegistry.cs`

**Interfaces:**
- Produces: `NPCSchedulePoint.PointId`, `ArrivalRadius`, `AlignRotationOnArrival`; `NPCSeat.TryReserve(NPCBrain owner)`, `Release(NPCBrain owner)`, `IsAvailable`; `NPCPointRegistry.TryGetPoint(string id, out NPCSchedulePoint point)`, `TryReserveSeat(string groupId, string preferredSeatId, NPCBrain owner, out NPCSeat seat)`.

- [ ] Реализовать `NPCSchedulePoint` с ID, радиусом прибытия и настройкой финального поворота.
- [ ] Реализовать `NPCSeat` с `SeatId`, `SeatGroupId`, `ApproachPoint`, `SitPose` и владельцем резерва только в runtime-поле.
- [ ] Освобождать резерв при отключении стула и только если освобождающий `NPCBrain` является владельцем.
- [ ] Реализовать один `NPCPointRegistry`, регистрирующий активные точки и стулья и отклоняющий пустые/дублирующиеся ID с диагностикой.
- [ ] При выборе стула сначала проверять preferred ID, затем первый свободный стул нужной группы.
- [ ] Не добавлять `NPCActivityZone`.
- [ ] Не запускать проверки; выполнить только статический просмотр созданных файлов.

### Task 4: Animator driver и общий контракт параметров

**Files:**
- Create: `Assets/NPC_AI/Scripts/NPCAnimatorDriver.cs`

**Interfaces:**
- Produces: `SetMovementSpeed(float currentSpeed, float runSpeed)`, `SetActivity(NPCActionType action)`, `BeginSit()`, `SetSitting(bool value)`, `BeginStand()`, `SetSleeping(bool value)`, `BeginTalk()`, `ResetTransientTriggers()`.

- [ ] Реализовать `[RequireComponent(typeof(Animator))] NPCAnimatorDriver` с закэшированными hash параметров `Speed`, `Sit`, `Stand`, `Talk`, `Sleep`, `IsSitting`, `Activity`.
- [ ] Нормализовать locomotion speed относительно `runSpeed`, ограничивая значение диапазоном `0..1`.
- [ ] Перед установкой взаимоисключающих trigger сбрасывать устаревшие trigger.
- [ ] Не хранить ссылки на AnimationClip и не выбирать state по строковому имени.
- [ ] Не запускать проверки; выполнить только статический просмотр файла.

### Task 5: `NPCBrain` и NavMesh-выполнение расписания

**Files:**
- Create: `Assets/NPC_AI/Scripts/NPCBrain.cs`

**Interfaces:**
- Consumes: все interfaces Tasks 1–4, `NavMeshAgent`.
- Produces: runtime state и Inspector-диагностику одного NPC.

- [ ] Реализовать `[RequireComponent(typeof(NavMeshAgent))] NPCBrain` с `NpcId`, schedule, service/registry references, animator driver, walk/run speeds и retry interval.
- [ ] Подписываться на смену игровой минуты и отписываться при disable; при старте немедленно вычислять актуальную запись.
- [ ] Вычислять длину `NavMeshPath` суммой расстояний между corners и принимать только `PathComplete`.
- [ ] Для следующей записи вычислять момент раннего выхода: Walk использует walk speed, Run — run speed, Auto предпочитает walk и переключается на run при нехватке времени.
- [ ] При смене цели вызывать `SetDestination` один раз; отслеживать `pathPending` и `remainingDistance` для прибытия.
- [ ] Для обычной точки после прибытия при необходимости плавно довернуть NPC к forward точки.
- [ ] Для `Sit` зарезервировать стул до пути, дойти до `ApproachPoint`, остановить agent, выровнять Transform по `SitPose`, запустить посадку и состояние sitting.
- [ ] Перед уходом со стула запустить вставание, затем вернуть agent и освободить резерв; без Animation Event использовать сериализуемую длительность перехода как ограничение первой версии.
- [ ] Для `Sleep` включать sleep bool, для `Talk` trigger, для `Work`/`Eat` передавать Activity при сохранении Idle locomotion.
- [ ] При недоступной цели локально перейти в Blocked/Idle, освободить стул и повторить попытку не чаще retry interval.
- [ ] В `OnDisable` остановить coroutine/переходы, отписаться от времени, сбросить trigger и освободить стул.
- [ ] Не запускать проверки; выполнить только статический просмотр файла и caller search внутри `Assets/NPC_AI/`.

### Task 6: Humanoid import и Animator Controller

**Files:**
- Modify: `Assets/NPC_AI/NPC_Models/Animations/*.fbx.meta`
- Create: `Assets/NPC_AI/NPC_Models/Animations/NPCAnimator.controller`
- Create/modify: соответствующие `.meta`

**Interfaces:**
- Consumes: параметры Animator из Task 4.
- Produces: общий Humanoid Animator Controller.

- [ ] Через Unity Editor/MCP перевести animation FBX из Generic в Humanoid и назначить Avatar `character (1)`, не меняя сами FBX.
- [ ] Включить loop только для циклических walking/running/sitting-idle клипов; переходные sit/stand/lying clips оставить нециклическими.
- [ ] Создать controller с параметрами `Speed`, `Sit`, `Stand`, `Talk`, `Sleep`, `IsSitting`, `Activity`.
- [ ] Создать locomotion blend tree Idle/Walk/Run; если отдельного standing Idle clip нет, использовать нейтральный доступный клип или пустой state без добавления внешних assets.
- [ ] Создать переходы StandToSit → SittingIdle → SitToStand, Talking/SittingTalking и Lying/Sleeping.
- [ ] Выключить Apply Root Motion на настраиваемом NPC/prefab, если такой объект создаётся в рамках редакторской настройки.
- [ ] Не выполнять визуальную проверку Avatar, ног, таза, переходов и Root Transform.

### Task 7: Документация фактической реализации и проектный контекст

**Files:**
- Modify: `Assets/NPC_AI/AI_DOCUMENTATION.md`
- Modify: `PROJECT_CONTEXT.md`
- Modify: `docs/ARCHITECTURE.md`

**Interfaces:**
- Consumes: фактические имена файлов, параметры и ограничения Tasks 1–6.

- [ ] Изменить статус AI-документа с дизайна на реализованную первую версию и исправить любые расхождения с кодом.
- [ ] Добавить краткую пошаговую настройку GameObject времени, registry, точек, стульев и NPC.
- [ ] Зафиксировать в `PROJECT_CONTEXT.md` принятые решения, созданные файлы, отложенные проверки и известные ограничения.
- [ ] Обновить раздел NPC AI в `docs/ARCHITECTURE.md`, включая фактический путь `Assets/NPC_AI/AI_DOCUMENTATION.md`.
- [ ] Не запускать сборку, Unity Play Mode и Graphify по прямому указанию пользователя; явно записать это как непроверенное состояние.

## Deferred Verification

Пользователь самостоятельно проверяет анимации. После снятия ограничения рекомендуется выполнить:

```text
dotnet build Assembly-CSharp.csproj --no-restore
Unity Console compile/import errors
Play Mode: Walk, Run, Auto, Sit, Stand, Talk, Sleep
NavMesh unreachable point and occupied seat
Humanoid Avatar/retargeting
```

После изменения кода также потребуется `graphify update .`, но в рамках текущего запроса запуск проверки отложен.
