# ADR 0001: 纯 C# 领域层与 Photon Fusion 运行时解耦

- **状态**：已采纳
- **日期**：2026-12-14

## 上下文

《共鸣之境》包含复杂的联机对局规则（共鸣值结算、阈值区间触发、弹道散布与后坐力、武器弹药、伤害判定、占旗与回合状态机）。若将这些规则直接耦合在 Photon Fusion 的 `NetworkBehaviour` 或 Unity `MonoBehaviour` 中，会导致：
1. 规则无法脱离 Unity 引擎与网络会话独立测试，联机回归成本极高；
2. 表现层与核心玩法规则互相渗透，难以在不影响网络状态同步的前提下调整数值或扩展环境事件。

## 决策

采用“**纯 C# 领域层（`Resonance.Domain`，`noEngineReferences: true`）+ 基础设施层（`Resonance.Foundation`）+ 运行时适配层（`Resonance.Runtime.*`）**”的分层设计，并通过 **VContainer** 进行接口注入（如 `INetworkSession`、`INetworkRoomDirectory`、`IResonanceStateSync`）。

## 权衡与后果

- **收益**：
  - 核心规则可在脱离 Unity 引擎与网络环境的 EditMode 下毫秒级完成全量单元测试（107 项用例约 3.5 秒完成）。
  - 网络同步（`[Networked]` 属性、`TickTimer`、`LagCompensatedHit`）与规则计算职责清晰，降低状态不一致风险。
- **代价**：
  - 需维护 20 个 `.asmdef` 程序集边界与领域接口适配代码，初期工程结构复杂度高于单程序集脚本组织。
