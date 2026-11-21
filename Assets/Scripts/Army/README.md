# Army enemies

## Preview

Open `Assets/Scenes/Army/ArmyEnemyPreview.unity` and enter Play Mode.
The buttons spawn Infantry, Runner, or Armored Vehicle batches on the existing
left ground lane. Damage, slow, and poison buttons exercise the shared combat
components. Enemies reaching the base deal damage once and disappear without
granting rewards. Kills grant money and EXP to the preview's local resource pool.

The models are simple editable placeholders. Health bars show damage, and the
three stat assets give the variants different health, armor, speed, and rewards.
There are no player-controlled units or navigation-mesh dependencies.

## Assets

- Runtime scripts: `Assets/Scripts/Army/Combat`, `Spawning`, and `UI`.
- Enemy prefabs: `Assets/Prefabs/Army/Enemies`.
- Lane prefab: `Assets/Prefabs/Army/ArmyGroundLane.prefab`.
- Enemy stat assets: `Assets/Shared/Data/Army/Enemies`.
- Preview-only controls: `Assets/Scripts/Army/Preview`.
- Asset creation utility: `Assets/Scripts/Army/Editor`.
- Focused tests: `Assets/Scripts/Army/Tests`.

## Integrating with the wave director

1. Place the lane prefab and assign its `Objective` to the existing shared base.
   Its saved waypoints copy the battlefield's left route. If the battlefield
   changes, assign current route transforms through `Waypoints` before starting.
2. Call `BindRewards(session.Resources)` to use the existing resource pool. Do
   not also award the same kill rewards in the director.
3. Call `BeginWave(enemyIndex, count)`; it returns false for invalid configuration
   or an unfinished batch. Prefab indexes are Infantry 0, Runner 1, Vehicle 2.
4. Subscribe to `WaveCompleted` to observe when all scheduled enemies have been
   removed. The director still owns wave numbers, progression, and unlocks.
5. Call `StopAndClear()` on restart, cancellation, or game over. It removes
   enemies without awarding rewards or reporting a completed wave.

`GroundEnemy` uses `EnemyRuntime`, `CombatHealth`, and `StatusEffects`. Existing
weapons can detect it through `IEnemyTarget` when their target domain includes
Ground. No parallel health or damage system is introduced.

Main scene, build scenes, Navy logic, and faction selection are not modified.
The Army faction is not yet playable: towers and production wave integration
remain separate tasks. Money is awarded directly; physical loot drops are not
implemented in this pass.

The optional **Tower Defence > Army > Rebuild Enemy Assets and Preview** menu
recreates generated assets with the initial defaults. It overwrites edits to
those generated Army assets, so use it only when rebuilding is intended.
