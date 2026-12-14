# 《共鸣之境》领域术语表（GLOSSARY）

本术语表用于统一毕业论文正文、图表与 `Project/Assets/Code/` 源码之间的概念命名与边界。

| 中文规范术语 | 英文/代码对应概念 | 准确定义与边界说明 | 禁用旧称/混淆词 |
| :--- | :--- | :--- | :--- |
| **分层领域架构** | `Resonance.Domain` / `Foundation` / `Runtime` / `Bootstrap` / `Editor` / `Tests` | 按依赖倒置划分的 20 个 `.asmdef` 程序集体系，其中 `Domain` 为零引擎依赖的纯 C# 规则层 | 重构前架构、Legacy 脚本 |
| **全局共鸣值** | `ResonanceValue`（由 `ResonanceRuleEngine` 结算） | 衡量战局激化程度的全局有符号标量，由击杀、占点、道具拾取等事件驱动增减，影响环境联动触发 | — |
| **共鸣贡献路由器** | `ResonanceContributionRouter` | 纯 C# 规则路由器，将不同战斗与目标事件映射为对应的共鸣值增量 | `ResonanceManager` |
| **阈值区间追踪器** | `ThresholdIntervalTracker` | 按正负共鸣阈值区间追踪状态跃迁与周期触发窗口的纯领域组件 | `EnvironmentEffectManager` |
| **状态权威端** | `StateAuthority`（Photon Fusion `NetworkRunner` Host/Server） | 在联机对局中持有 `[Networked]` 状态写权限、负责共鸣结算与判定仲裁的权威节点 | `MasterClient`、PUN 房主 |
| **Tick 同步与状态属性** | `[Networked]` / `TickTimer` / `NetworkRunner` | 基于 Photon Fusion 固定仿真步长（Tick）的状态快照同步与计时机制 | `IPunObservable`、`PunRPC`、`RaiseEvent`、四通道同步 |
| **延迟补偿命中检测** | `LagCompensatedHit` / `FusionWeaponBallistics` | 基于历史 Hitbox 快照回溯的客户端射击服务端权威命中校验机制 | `ShotController` |
| **主机迁移令牌** | `HostMigrationToken` / `FusionNetworkSession` | 支持在主机掉线时由其余客户端接管对局状态权威的迁移机制 | `OnMasterClientSwitched` |
| **依存注入容器** | `VContainer`（`ApplicationScope` / `LifetimeScope`） | 管理跨场景服务生命周期与接口绑定的轻量级依赖注入框架 | `UpdateManager`、全局单例 |
| **沙盒竞技场与实体** | `FusionSandboxArena` / `FusionSandboxActor` | 运行期承载对局规则、环境事件（火海、重力、陨石、空投、机器人）与角色/AI 状态的联机控制器 | `AIBotAgent`、`GravityManager` |
| **AI 状态机状态** | `AIBrainState` | 描述机器人行为决策阶段（巡逻、追击、掩体、交火等）的领域枚举 | — |
| **配置中心与架构审计** | `ConfigCenterWindow` / `ArchitectureAuditTools` | 面向策划与开发的编辑器配置工作台及静态完整性检查工具 | — |
