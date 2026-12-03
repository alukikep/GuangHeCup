# Ashfall Demo 系统拆分与接口契约

> 版本：v1.0（基于当前 `Assets/Scripts` + `Assets/Editor` 的可运行 Demo）  
> 目标：把当前单人原型拆成可并行开发的系统，明确每个系统“负责什么、对外给什么、绝不暴露什么”。  
> 原则：**先冻结契约，再并行开发；不做大爆炸重构。**

---

## 0. 结论先行

当前 Demo 建议拆成 **7 个运行系统 + 1 个编辑器/构建管线**，对应 **5 条程序工作流**：

| 工作流 | 负责系统 | 主要文件 | 对外核心接口 |
| --- | --- | --- | --- |
| A. 玩家与武器 | 移动、输入、攻击、盾牌、4 种武器行为 | `PlayerController.cs`、未来的 `Weapons/` | `IPlayerCombatContext`、`IInputSource`、`IWeaponBehavior` |
| B. 敌人 AI | Warden 状态机、索敌、近战/突进、巡逻 | `EnemyWarden.cs` | `IEnemyCombatInfo`、`IEnemyRegistry` |
| C. 战斗规则 | 攻防姿态、4 秒计时、怒气、完美格挡、转场 | `CombatStanceManager.cs` | `IStanceService`、`StanceSnapshot` |
| D. UI / VFX | HUD、U 形条、转场帧、像素文字、命中特效 | `HUDController.cs`、`PixelText.cs`、`KatanaSlashFx.cs`、`SpriteFade.cs` | `IHudModel`、`ICombatFeedback` |
| E. 关卡 / 工具 / 构建 | 关卡、相机、Prefab、美术生成、Windows 包 | `AshfallLevel.cs`、`AshfallFactory.cs`、`AshfallBuilder.cs`、`AshfallArt.cs`、`CameraFollow.cs` | `ILevelConfig`、`IEnemySpawnService`、构建脚本 |
| F. 集成 / 技术负责人 | 启动装配、全局流程、接口治理、QA | `GameManager.cs`、未来的 `Bootstrap` | `IGameFlow`、契约评审 |

当前 Demo 最大的分工障碍不是功能多少，而是**系统之间直接互相引用**：

- `PlayerController` 直接调用 `CombatStanceManager.Instance`、`GameManager.I`、`EnemyWarden`；
- `EnemyWarden` 直接调用 `PlayerController`、`GameManager.I`、`CombatStanceManager` 静态倍率；
- `CombatStanceManager` 直接 `FindObjectsOfType<EnemyWarden>()`；
- `HUDController` 直接读 `PlayerController`、`CombatStanceManager`、`EnemyWarden`，并自己 `FindObjectOfType`；
- `GameManager` 同时管复活、重开、顿帧、震屏、场景；
- 所有系统共享全局 `Time.timeScale`。

所以建议 **P0 先只做“契约层 + 适配器”**，不重写玩法：

1. 定义接口；
2. 让现有类实现接口；
3. 把“直接引用”改成“接口/事件”；
4. 之后再并行拆新功能。

---

## 1. 系统地图

### 1.1 运行系统

```
Input
  │
  ▼
[Player Combat] ──────────────┐
  │  NotifyPlayerAttack       │
  ▼                           │
[Stance Rules] ◄──────────────┘
  │  StanceChanged / RageChanged
  ├──────────────► [HUD / VFX]（只读模型 + 事件订阅）
  │
  ├──────────────► [Enemy Registry] ◄──── [Enemy AI]
  │                                         │
  │                                         ├─ NotifyEnemyAttack
  │                                         └─ MeleeTimeToHit
  │
  ▼
[Game Flow] ── PlayerDied / Respawn / Restart
  │
  ▼
[Level / Spawn / Camera]
```

### 1.2 依赖方向（目标）

- **Gameplay 层**：Player、Enemy、Stance、GameFlow。
- **Presentation 层**：HUD、VFX、动画、相机表现。
- **Content 层**：Level、Spawn、Prefab、Art、Build。

约束：

1. Presentation 只能依赖 **只读模型/事件**，不能反向调用 Gameplay 修改状态；
2. Enemy 不直接调用 Player 的具体类，只通过 `IPlayerCombatContext` / `IBlockable` / `IDamageable`；
3. Player 不直接操作 Enemy 的具体状态，只通过 `IDamageable` / `IEnemyCombatInfo`；
4. Stance 不直接 `FindObjectsOfType`，通过 `IEnemyRegistry`；
5. 除 Stance/TimeScale 服务外，任何系统不得直接写 `Time.timeScale`。

---

## 2. 当前系统清单（按文件）

| 系统 | 文件 | 当前职责 | 当前对外接口 | 主要问题 |
| --- | --- | --- | --- | --- |
| 玩家控制/战斗 | `PlayerController.cs` | 移动、跳跃、攻击、盾牌、武器切换、受击、D 突进、装备外观 | `CurrentWeapon`、`Health`、`TryBlock`、`TakeDamage`、`Respawn`、`ExecuteDirectionalSkill` | 文件过大；武器行为内联；直接依赖 Manager/Enemy/GameManager |
| 敌人 AI | `EnemyWarden.cs` | 巡逻、Alert、Chase、Charge、Search、Return、近战、血量、血条、死亡 | `StateChanged`、`State`、`MeleeTimeToHit`、`TakeDamage`、`ApplyBlockRecoil`、`ResetEncounter` | 直接引用 `PlayerController`；表现与 AI 同文件 |
| 战斗规则 | `CombatStanceManager.cs` | 先手判定、Attack 4s、Defense、Rage、完美窗口、Transition 四方向、全局慢放 | `StanceChanged`、`Stance`、`Rage`、`NotifyPlayerAttack`、`NotifyEnemyAttack`、`OnBlockSuccess` | 单例；`FindObjectsOfType`；直接改 `Time.timeScale` |
| 全局流程 | `GameManager.cs` | 复活、重开、顿帧、震屏、相机/玩家/敌人引用 | `PlayerDied`、`HitStop`、`Shake`、`IsRespawning` | 单例；职责混杂；直接持有 HUD/Enemy |
| HUD | `HUDController.cs` + `PixelText.cs` | 血条、U 形攻防条、转场帧、完美环、方向提示、死亡界面 | public 字段 + `Update` 轮询 | 直接读所有 gameplay 对象；`FindObjectOfType`；无只读模型 |
| 表现/FX | `SpriteAnimator.cs`、`SpriteFade.cs`、`KatanaSlashFx.cs`、`Projectile.cs`、`ActorShadow.cs` | 动画、渐隐、刀光、投射物（当前未使用）、影子 | `Play`、`Spawn` | 与战斗逻辑有直接调用；`Projectile` 是遗留代码 |
| 关卡/工具 | `AshfallLevel.cs`、`AshfallFactory.cs`、`AshfallBuilder.cs`、`AshfallArt.cs` | 关卡拼装、Prefab、美术生成、构建、Windows 导出 | Editor 静态方法 | 运行时/编辑器未分层；生成逻辑与场景强绑定 |
| 相机/环境 | `CameraFollow.cs`、`ParallaxLayer.cs`、`AmbientDust.cs`、`TorchFlicker.cs` | 跟随、震屏、视差、尘埃、火把 | `Shake`、`SnapToTarget` | 震屏被 GameManager/Player 直接调用 |

---

## 3. 目标接口层（Contracts）

建议新增 `Assets/Scripts/Contracts/`，**不依赖具体 MonoBehaviour**，只依赖 Unity 基础类型（`Transform`、`Vector2`、`Color`）。

### 3.1 战斗基础契约

```csharp
namespace Ashfall.Contracts
{
    public enum CombatFaction { Player, Enemy, Neutral }
    public enum DamageType { Melee, Projectile, Dash, Environment }

    public readonly struct DamageInfo
    {
        public readonly int Amount;
        public readonly Vector2 SourcePosition;
        public readonly Vector2 HitPoint;
        public readonly bool Heavy;
        public readonly DamageType Type;
        public readonly CombatFaction SourceFaction;
        public readonly object Source; // 可选：攻击者上下文，不强制是 MonoBehaviour

        public DamageInfo(int amount, Vector2 sourcePosition, Vector2 hitPoint,
                          bool heavy, DamageType type, CombatFaction sourceFaction, object source = null)
        {
            Amount = amount;
            SourcePosition = sourcePosition;
            HitPoint = hitPoint;
            Heavy = heavy;
            Type = type;
            SourceFaction = sourceFaction;
            Source = source;
        }
    }

    public interface IHealth
    {
        int Current { get; }
        int Max { get; }
        bool IsAlive { get; }
        event System.Action<int, int> Changed; // current, max
        event System.Action Died;
        void Heal(int amount);
    }

    public interface IDamageable
    {
        CombatFaction Faction { get; }
        Transform Transform { get; }
        IHealth Health { get; }
        void TakeDamage(in DamageInfo info);
    }

    public readonly struct BlockContext
    {
        public readonly Vector2 SourcePosition;
        public readonly bool Ranged;
        public readonly IDamageable Attacker;

        public BlockContext(Vector2 sourcePosition, bool ranged, IDamageable attacker)
        {
            SourcePosition = sourcePosition;
            Ranged = ranged;
            Attacker = attacker;
        }
    }

    public interface IBlockable
    {
        bool TryBlock(in BlockContext context);
    }
}
```

**用途**：玩家和敌人都实现 `IDamageable`；玩家额外实现 `IBlockable`；所有伤害/格挡只走这两个入口。

### 3.2 玩家契约

```csharp
namespace Ashfall.Contracts
{
    public interface IPlayerCombatContext
    {
        Transform Transform { get; }
        IHealth Health { get; }
        bool IsDead { get; }
        bool IsGuarding { get; }
        bool IsAttacking { get; }
        WeaponType CurrentWeapon { get; }

        bool TryBlock(in BlockContext context);
        void ExecuteDirectionalSkill(int direction); // 0=W 1=A 2=S 3=D
    }
}
```

**谁依赖它**：

- `EnemyWarden` 攻击玩家、判断格挡；
- `CombatStanceManager` 触发四方向技能；
- HUD 只读玩家状态时，优先通过 `IHudModel`，不直接依赖此接口。

### 3.3 武器契约

当前 4 种武器（Katana / Chain / Hammer / Bow）的伤害、范围、冷却、外观都写在 `PerformAttackHit` 里。建议拆成策略：

```csharp
public readonly struct WeaponStats
{
    public readonly int Damage;
    public readonly float Range;
    public readonly float Cooldown;
    public readonly float HitBoxWidth;
    public readonly float HitBoxHeight;

    public WeaponStats(int damage, float range, float cooldown, float hitBoxWidth, float hitBoxHeight)
    {
        Damage = damage;
        Range = range;
        Cooldown = cooldown;
        HitBoxWidth = hitBoxWidth;
        HitBoxHeight = hitBoxHeight;
    }
}

public interface IWeaponBehavior
{
    WeaponType Type { get; }
    WeaponStats Stats { get; }
    void OnEquipped(IPlayerCombatContext owner);
    void OnUnequipped(IPlayerCombatContext owner);
    bool TryAttack(IPlayerCombatContext owner);
    void Tick(IPlayerCombatContext owner, float deltaTime);
}
```

**边界**：

- `PlayerController` 只负责“当前武器是谁、攻击键何时按下、动画/装备显示”；
- 具体武器命中盒、伤害、箭矢/链子/锤地效果由 `IWeaponBehavior` 实现；
- D 突进是特殊技能，不算普通武器行为，放在玩家技能系统。

### 3.4 敌人契约

```csharp
public enum EnemyState { Patrol, Alert, Chase, Charge, Search, Return, Dead }

public interface IEnemyCombatInfo
{
    Transform Transform { get; }
    bool IsDead { get; }
    IHealth Health { get; }
    EnemyState State { get; }
    float DistanceToPlayer { get; }
    float MeleeTimeToHit { get; }   // 近战命中前剩余时间，-1 表示没有
    bool IsCharging { get; }
    void ApplyBlockRecoil(float direction);
}

public interface IEnemyRegistry
{
    IReadOnlyList<IEnemyCombatInfo> All { get; }
    IEnemyCombatInfo NearestTo(Vector2 point, float maxDistance);
    float NearestMeleeTimeToHit();
    bool AnyLiving { get; }
    event System.Action<IEnemyCombatInfo> Registered;
    event System.Action<IEnemyCombatInfo> Died;
    void Refresh();
}
```

**谁依赖它**：

- `CombatStanceManager`：判断是否存在可交战敌人、最近近战时间、是否所有敌人死亡；
- HUD：完美格挡环只读 `NearestMeleeTimeToHit()`；
- 不再允许 `FindObjectsOfType<EnemyWarden>()`。

### 3.5 战斗规则契约

```csharp
public enum CombatStance { Neutral, Attack, Defense, Transition }

public readonly struct StanceSnapshot
{
    public readonly CombatStance Stance;
    public readonly float AttackTimeRemaining;
    public readonly float AttackDuration;
    public readonly float TransitionTimeRemaining;
    public readonly int Rage;
    public readonly int MaxRage;
    public readonly float PerfectWindow;

    public StanceSnapshot(CombatStance stance, float attackTimeRemaining, float attackDuration,
                          float transitionTimeRemaining, int rage, int maxRage, float perfectWindow)
    {
        Stance = stance;
        AttackTimeRemaining = attackTimeRemaining;
        AttackDuration = attackDuration;
        TransitionTimeRemaining = transitionTimeRemaining;
        Rage = rage;
        MaxRage = maxRage;
        PerfectWindow = perfectWindow;
    }
}

public interface IStanceService
{
    StanceSnapshot Snapshot { get; }
    CombatStance Stance { get; }
    bool IsTransitioning { get; }

    event System.Action<CombatStance> StanceChanged;
    event System.Action<int, int> RageChanged; // current, max

    void NotifyPlayerAttack(IPlayerCombatContext player);
    void NotifyEnemyAttack(IEnemyCombatInfo enemy);
    void OnBlockSuccess(bool perfect, bool ranged);
    bool IsPerfectWindowOpen();
    float NearestMeleeTimeToHit();
}
```

**边界**：

- U 形条、倒计时、RAGE 数字、转场动画全部由 HUD 订阅 `StanceChanged` / `RageChanged` / `Snapshot` 播放；
- Stance 服务不引用任何 UI；
- 4 秒、完美窗口、怒气阈值只在这一层。

### 3.6 全局流程契约

```csharp
public interface IGameFlow
{
    IPlayerCombatContext Player { get; }
    bool IsRespawning { get; }

    event System.Action PlayerDied;
    event System.Action PlayerRespawned;

    void RequestRespawn();
    void RestartScene();
}

public interface ICombatFeedback
{
    void HitStop(float duration);
    void Shake(float amplitude, float duration);
    void SpawnHitSpark(Vector3 position, Color color, float scale);
    void SpawnFloatingText(Vector3 position, string text, Color color);
}
```

**边界**：

- `GameManager` 只做流程与全局服务；
- 顿帧/震屏通过 `ICombatFeedback`，不要在每个系统里直接 `GameManager.I`；
- 复活逻辑：玩家死亡 → 仍存活敌人重置；已死亡敌人保持死亡（当前需求）。

### 3.7 HUD 只读模型

HUD 不应该知道敌人/玩家具体类。建议：

```csharp
public struct HudModel
{
    public int Health;
    public int MaxHealth;
    public WeaponType Weapon;
    public CombatStance Stance;
    public float AttackRatio;   // 0..1
    public float RageRatio;     // 0..1
    public float TransitionTimeRemaining;
    public float PerfectRingTimeToHit; // -1 = 隐藏
    public bool IsDead;
    public bool IsPerfectWindow;
}

public interface IHudModelSource
{
    HudModel Current { get; }
    event System.Action<HudModel> Changed; // 或细分事件
}
```

**实现方式**：

- `HudModelSource` 订阅 Player、Stance、Registry 事件，组装快照；
- `HUDController` 只读 `IHudModelSource`；
- HUD 不 `FindObjectOfType`，不直接调用 gameplay 方法；
- 转场动画由 `StanceChanged` 驱动，帧资源由 UI/VFX 工作流维护。

### 3.8 关卡 / 生成契约

```csharp
public readonly struct EnemySpawnPoint
{
    public readonly Vector2 Position;
    public readonly float PatrolLeft;
    public readonly float PatrolRight;

    public EnemySpawnPoint(Vector2 position, float patrolLeft, float patrolRight)
    {
        Position = position;
        PatrolLeft = patrolLeft;
        PatrolRight = patrolRight;
    }
}

public interface ILevelConfig
{
    Vector2 PlayerSpawn { get; }
    IReadOnlyList<EnemySpawnPoint> EnemySpawns { get; }
    Vector2 CameraMin { get; }
    Vector2 CameraMax { get; }
}

public interface IEnemySpawnService
{
    IReadOnlyList<IEnemyCombatInfo> SpawnAll(ILevelConfig config);
    void ResetLivingEnemies();
}
```

**边界**：

- 运行时只消费 `ILevelConfig`；
- `AshfallBuilder` / `AshfallFactory` 是编辑器/内容管线，不进入玩家 Runtime；
- 关卡策划改坐标/巡逻区间时，不改相机/敌人 AI 代码。

---

## 4. 各系统对外接口一览

### A. 玩家与武器

**对外只给**：

- `IPlayerCombatContext`：位置、血量、是否格挡、当前武器、`TryBlock`、`ExecuteDirectionalSkill`；
- `IInputSource`：移动轴、跳跃/攻击/格挡/方向选择；
- `IWeaponBehavior`：每种武器自己的攻击；
- `PlayerEvents`：`HealthChanged`、`Died`、`WeaponChanged`、`GuardBroken`。

**绝不暴露**：

- 私有攻击计时器、命中盒实现、动画帧索引、装备 SpriteRenderer；
- 具体武器数值（走 `WeaponStats` 配置）。

**依赖**：

- Stance：通知攻击/被攻击；
- Feedback：命中火花/顿帧/震屏；
- EnemyRegistry：只读目标信息（D 突进找最近敌人）。

### B. 敌人 AI

**对外只给**：

- `IEnemyCombatInfo`：只读状态、血量、距离、近战前摇剩余时间、是否突进；
- `IDamageable`：受伤；
- `IBlockable` 的对侧 `ApplyBlockRecoil`；
- `EnemyStateChanged` 事件。

**绝不暴露**：

- 内部 `ChargePhase`、计时器、巡逻随机、血条/图标引用；
- 不要暴露 `PlayerController` 具体成员。

**依赖**：

- `IPlayerCombatContext`（目标）；
- `IStanceService`（NotifyEnemyAttack）；
- `ICombatFeedback`（受击、死亡、震屏）；
- `IEnemySpawnPoint`（巡逻边界）。

### C. 战斗规则

**对外只给**：

- `IStanceService` + `StanceSnapshot` + 两个事件；
- 只读的 `PerfectWindow`；
- 对方向技能的调用入口（当前是 `player.ExecuteDirectionalSkill`，通过 `IPlayerCombatContext`）。

**绝不暴露**：

- 内部 `rageDrainCarry`、先手帧号、`Time.timeScale` 的直接控制；
- 具体敌人/玩家实现。

**依赖**：

- `IEnemyRegistry`；
- `IPlayerCombatContext`；
- `ITimeScaleService`（建议新增，见风险）。

### D. UI / VFX

**对外只给**：

- `IHudModelSource` 给 UI 自己；
- `ICombatFeedback` 的实现（命中特效、顿帧、震屏）；
- 转场帧播放器（供 Stance 事件调用，或由 HUD 自己订阅）。

**绝不暴露**：

- HUD 的 public 字段（应改为 `[SerializeField] private`）；
- 不向 gameplay 提供“修改血量/怒气/敌人”的方法。

**依赖**：

- 只读模型/事件；
- 不直接引用 `EnemyWarden`、`PlayerController` 的具体成员。

### E. 关卡 / 工具 / 构建

**对外只给**：

- `ILevelConfig`、`IEnemySpawnService`；
- 编辑器构建菜单/CI 脚本；
- Prefab/场景装配结果。

**绝不暴露**：

- 运行时不应依赖 `AshfallBuilder` / `AshfallArt`（仅 Editor）；
- 关卡坐标不要散落在相机/敌人代码。

### F. 集成 / 全局

**对外只给**：

- `IGameFlow`、`ICombatFeedback`；
- Bootstrap：初始化顺序、注入依赖、场景启动；
- 契约版本与评审。

**绝不暴露**：

- 不提供“万能 GameManager”给所有系统调用；
- 不允许业务系统直接 `SceneManager.LoadScene`。

---

## 5. 关键流程的接口时序

### 5.1 玩家普通攻击

```
IInputSource.AttackPressed
  → PlayerCombat.StartAttack()
  → IStanceService.NotifyPlayerAttack(player)
  → IWeaponBehavior.TryAttack(player)
  → Hitbox 命中 IDamageable
  → DamageInfo → IDamageable.TakeDamage
  → IHealth.Changed / Died
  → ICombatFeedback.SpawnHitSpark / HitStop / Shake
```

### 5.2 敌人攻击 / 格挡 / 完美格挡

```
EnemyAI 进入攻击前摇
  → IStanceService.NotifyEnemyAttack(enemy)
  → Stance = Defense（脱战时）
  → 敌人命中帧
  → IBlockable.TryBlock(BlockContext)
      → 成功：IStanceService.OnBlockSuccess(perfect, ranged)
      → RageChanged
      → 完美：enemy.ApplyBlockRecoil()
      → Feedback
      → 失败：IDamageable.TakeDamage
```

### 5.3 击杀敌人

```
IDamageable.TakeDamage
  → IHealth.Died
  → EnemyAI Dead
  → IEnemyRegistry.Died
  → Stance 检查 AnyLiving
  → 全部死亡 → Neutral
  → HUD 收到 Died/StanceChanged
```

注意当前需求：**死亡敌人不复活；玩家死亡重置时只重置仍存活的敌人**。

### 5.4 攻防转场

```
IStanceService.StanceChanged
  → HUD:
      Attack → Defense：播放 atk_def 12 帧
      Transition → Attack：播放 def_atk 12 帧
  → 转场期间 HUD 隐藏静态 U 形条
  → 结束后显示目标形态
```

### 5.5 玩家死亡 / 复活

```
IHealth.Died
  → IGameFlow.PlayerDied
  → 1.65s 后:
      reset 仍存活敌人
      Player.Respawn
      Camera.Snap
  → PlayerRespawned
```

---

## 6. 程序分工建议（5 人）

| 角色 | 负责系统 | 文件/目录 | 必须交付的接口 | 可并行内容 |
| --- | --- | --- | --- | --- |
| A. 玩家/武器 | 移动、输入、攻击、盾、4 武器、D 技能 | `PlayerController.cs`、`Scripts/Weapons/`、`Scripts/Input/` | `IPlayerCombatContext`、`IWeaponBehavior`、`IInputSource` | 新武器、攻击手感、装备显示 |
| B. 敌人 AI | 巡逻/索敌/近战/突进/搜索、多敌人 | `EnemyWarden.cs`、`Scripts/Enemies/` | `IEnemyCombatInfo`、敌人状态事件 | 新敌人类型、AI 参数、巡逻配置 |
| C. 战斗规则 | Attack/Defense/Transition、Rage、完美窗口、时间缩放 | `CombatStanceManager.cs`、`Contracts/Stance` | `IStanceService`、`StanceSnapshot` | 数值、转场规则、时间服务 |
| D. UI/VFX | HUD、U 形条、转场帧、像素字、命中特效 | `HUDController.cs`、`PixelText.cs`、`KatanaSlashFx.cs`、`SpriteFade.cs`、`Art/UI` | `IHudModelSource`、`ICombatFeedback` | 新 HUD、转场、VFX、动效 |
| E. 关卡/工具/构建 | 关卡、相机、Prefab、美术生成、Windows/CI | `AshfallLevel.cs`、`AshfallFactory.cs`、`AshfallBuilder.cs`、`AshfallArt.cs`、`CameraFollow.cs` | `ILevelConfig`、`IEnemySpawnService`、构建脚本 | 新区域、敌人布置、打包 |

集成/技术负责人（可由 C 或 E 兼任）：

- 维护 `Contracts/`；
- 维护 Bootstrap/依赖注入；
- 每周一次接口评审；
- 管场景装配与最终验收；
- 不允许工作流直接改别人的契约。

### 6.1 如果只有 3–4 人

- **4 人**：A 玩家/武器；B 敌人 AI；C 规则 + 全局流程；D UI/VFX + 关卡/构建（或 E 独立）。
- **3 人**：A 玩家 + 武器 + 规则；B 敌人 AI + 关卡；C UI/VFX + 工具/构建；契约由 A 主导、全员评审。
- 无论几人，`Contracts/` 必须单独 ownership，不能“谁顺手谁改”。

### 6.2 协作规则

1. 一个文件一个 owner；跨文件改动先提接口变更；
2. 接口变更必须同时更新调用方和测试；
3. 禁止在业务代码里新增 `FindObjectOfType` / `FindObjectsOfType`（Bootstrap 除外）；
4. 禁止 UI 直接调用 gameplay 修改状态；
5. 禁止在 A/B/D 里直接写 `Time.timeScale`；
6. 禁止用 `GameObject.SendMessage` / 字符串事件；
7. 所有伤害必须走 `IDamageable`，所有格挡走 `IBlockable`；
8. 所有敌人查询走 `IEnemyRegistry`，所有姿态查询走 `IStanceService`。

---

## 7. 最小落地顺序（不建议大爆炸重构）

### P0：契约与适配（2–3 天）

1. 新建 `Contracts/`：`DamageInfo`、`IDamageable`、`IBlockable`、`IHealth`、`ICombatFeedback`；
2. `PlayerController` / `EnemyWarden` 实现 `IDamageable` / `IHealth`；
3. `CombatStanceManager` 实现 `IStanceService`，保留现有 public 方法作为适配；
4. 新建 `EnemyRegistry`，替换 `FindObjectsOfType`；
5. HUD 改为订阅 `StanceChanged` / `RageChanged` / 敌人死亡，不再轮询具体对象；
6. `GameManager` 实现 `IGameFlow` / `ICombatFeedback` 适配。

### P1：并行功能

- A：武器策略化，新增武器只加 `IWeaponBehavior`；
- B：敌人 AI 拆 Brain/View，新增敌人；
- C：时间服务、姿态数值、转场规则；
- D：HUD 只读模型、转场/VFX；
- E：关卡配置、敌人布置、构建。

### P2：集成与验收

- 场景 Bootstrap 注入；
- 多敌人、死亡永久、转场、Windows 包回归；
- 性能/内存/输入/分辨率检查。

### P3：清理

- 移除 `Projectile` 等未使用遗留；
- 移除 `GameManager` 对 HUD 的直接引用；
- 补 EditMode/PlayMode 测试；
- 补 Assembly Definition。

---

## 8. 接口验收清单

每个接口合入前检查：

- [ ] 不依赖具体 MonoBehaviour（Contracts 层）；
- [ ] 不引用 UI / HUD；
- [ ] 事件参数不可变、语义明确；
- [ ] 调用方不再直接 `FindObjectOfType`；
- [ ] 有至少一个调用方和一个测试/验证场景；
- [ ] 旧 public 方法保留适配，不一次性删；
- [ ] 文档更新（本文件 + README）。

关键回归用例：

1. 玩家先手攻击 → Attack 4 秒；
2. 敌人先手 → Defense；
3. 完美格挡 → 70 怒气 + 敌人后撤；
4. 普通格挡 → 20 怒气 + 玩家后撤；
5. 满怒 → Transition → 选择方向 → Attack；
6. 5 个敌人全部击杀 → Neutral，且不复活；
7. 玩家死亡 → 仍存活敌人重置，已死亡敌人保持死亡；
8. 攻防转场帧播放 0.5 秒，期间不锁操作；
9. Windows 包可启动、键位正确。

---

## 9. 风险与暂不做

| 风险 | 说明 | 建议 |
| --- | --- | --- |
| 单例初始化顺序 | `GameManager.I` / `CombatStanceManager.Instance` 在 Awake/Start 中竞争 | P0 改 Bootstrap 显式注入 |
| 全局 `Time.timeScale` | 顿帧、Transition、Attack 慢放互相覆盖 | 新增 `ITimeScaleService`，统一优先级/栈 |
| `FindObjectsOfType` | 新增敌人/场景切换后列表过期 | `IEnemyRegistry` 注册/注销 |
| HUD public 字段 | 场景/预制体引用易断 | 改 `[SerializeField] private` + 注入 |
| `PlayerController` 过大 | 移动/战斗/装备/动画混在一起 | P1 拆 `PlayerMotor` / `PlayerCombat` / `PlayerEquipmentView` |
| 敌人 AI 与表现耦合 | 血条/图标/动画在 AI 内 | P1 拆 `WardenBrain` / `WardenView` |
| `Projectile` 遗留 | 当前敌人远程已移除，类还在 | P3 删除或明确未来用途 |
| Editor 代码混入 Runtime | `AshfallBuilder` 等 | 用 asmdef 隔离 Editor |

**暂不做**：

- 通用 EventBus（当前显式接口 + C# event 足够）；
- ECS/DOTS；
- 联网/存档/多语言；
- 音频系统（后续单独工作流）。

---

## 10. 附：当前可直接使用的现有 API（过渡期）

在接口层完成前，团队可以先按现有 public API 协作：

- `CombatStanceManager`：`Stance`、`StanceChanged`、`Rage`、`NotifyPlayerAttack`、`NotifyEnemyAttack`、`OnBlockSuccess`、`IsPerfectWindowOpen`、`NearestMeleeTimeToHit`。
- `PlayerController`：`CurrentWeapon`、`Health`、`TryBlock`、`TakeDamage`、`Respawn`、`ExecuteDirectionalSkill`、`BreakGuard`。
- `EnemyWarden`：`State`、`StateChanged`、`MeleeTimeToHit`、`IsCharging`、`TakeDamage`、`ApplyBlockRecoil`、`ResetEncounter`。
- `GameManager`：`PlayerDied`、`HitStop`、`Shake`、`IsRespawning`。
- `CameraFollow`：`Shake`、`SnapToTarget`。
- `SpriteAnimator`：`Play`、`PlayOnce`、`SetFrame`、`HasClip`。

**过渡期规则**：新增代码优先依赖上面的 public API，不再新增对私有字段/私有方法的反射调用；等 P0 契约就位后统一替换。
