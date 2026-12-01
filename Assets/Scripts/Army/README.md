# Army faction

## Play Army defense

Choose **Army — Play** from Main, or open `Assets/Scenes/Army/ArmyDefense.unity`.
Click a corner-marked site in the command-board map (or use the pad arrows), then press a
tower's build card. Position the preview, rotate if needed, and confirm; cancel spends nothing. Complete the guided first-use tutorial, then start a wave when ready. Click a tower to inspect its range,
upgrade it, repair it, or request a confirmed sale. Click an enemy to inspect its health, speed,
status durations, travel, and attack timer. The four roles are:

- Artillery: slower armor-piercing splash attacks; L2 adds damage over time.
- Bunker: durable rapid fire with a short slowing effect.
- Field Station: spends regenerating medical supplies to repair nearby structures.
- Supply Depot: generates money and spends supply stock to reduce nearby weapon cooldowns.

Every structure has two prefab/stat levels. Upgrade an individual tower, or spend
two Upgrade Points on its L2 blueprint to improve future builds of that role.
Ground enemies return fire while
moving down the lane. Automatic repairs and production operate during active combat;
the shared construction menu still permits paid repairs between waves.

Campaign uses both ground roads, splitting each wave's total count between them.
Cover both approaches. At wave 10 choose Navy's Ocean or Sky's Right Land;
at wave 20 the remaining faction's regions open. Like Navy, these are region-only
unlocks; other-faction combat stays separate. Army waves continue and scale after
these milestones. **World** shows the wider battlefield; **Focus** inspects a site.

Choose **Campaign** or **Forward** before the first wave. JSON charts configure
enemy type/count, timing, route start, and difficulty. Forward remains a short
finite encounter; Standard is retained as a five-wave test/practice chart.
Base destruction ends the match. Defeated enemies drop visible salvage that automatically collects after
a short delay. Restart in Settings reloads the scene and resets the encounter.
Quit requires a second press within five seconds.

Army follows Navy's controls, menu terminology, preview/confirm construction,
Build/Upgrades tabs, five-rank EXP thresholds, and wave-10/20 region progression.
Each promotion grants one Upgrade Point; L2 requires rank 2. The five-step guided
tutorial requires weapons covering both roads before the first wave. Help replays
it without resetting the match; hiding instructions does not skip required steps.

Desktop: WASD move, right mouse look, Space jump, Tab/Y menu, X commander map,
click select/confirm, Esc cancel, R rotate. VR: left stick move, right stick turn,
right trigger select/confirm, right grip cancel, X menu, A commander map,
Y compact HUD, B jump/double jump. Movement remains available with menus open.
The physical board sits 2.6 metres ahead and can be recentered in Settings.
Settings provide seated height, high contrast, two fonts, text size, and independent
Combat and Alerts volumes. Background music is removed.
Hardware poke/reach/readability testing remains outstanding; automated
world-space, height, and rig-wiring checks do not replace it.
The Army catalogs/prefabs use shared construction, health, resources,
and targeting contracts, ready for that integration. No shared combat implementation
or Navy behavior was replaced. The new scene is appended to build settings so
restart also works in a player build; Main remains first.

## Preview

Open `Assets/Scenes/Army/ArmyEnemyPreview.unity` and enter Play Mode.
The buttons spawn Infantry, Runner, or Armored Vehicle batches on the existing
left ground lane. Damage, slow, and poison buttons exercise the shared combat
components. Enemies reaching the base deal damage once and disappear without
granting rewards. Kills grant money and EXP to the preview's local resource pool.
The camera follows the leading enemy; the camera button returns to the overview.
Spawn controls are disabled during a batch. **Reset preview** clears enemies,
restores the practice base, resets local rewards, and returns the camera to the overview.

The models are simple editable placeholders. Health bars show damage, and the
three stat assets give the variants different health, armor, speed, and rewards.
There are no player-controlled units or navigation-mesh dependencies.

## Assets

- Runtime scripts: `Assets/Scripts/Army/Combat`, `Spawning`, and `UI`.
- Enemy prefabs: `Assets/Prefabs/Army/Enemies`.
- Lane prefab: `Assets/Prefabs/Army/ArmyGroundLane.prefab`.
- Enemy stat assets: `Assets/Shared/Data/Army/Enemies`.
- Tower/projectile prefabs: `Assets/Prefabs/Army/Towers` and `Projectiles`.
- Tower stats/upgrades/catalogs: `Assets/Shared/Data/Army/Towers` and `Construction`.
- Encounter charts: `Assets/Shared/Data/Army/Encounters`.
- Playable-scene glue and controls: `Assets/Scripts/Army/Integration`.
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
   removed while the base survives. Base destruction cancels the batch instead.
   The director still owns wave numbers, progression, and unlocks.
5. Call `StopAndClear()` on restart, cancellation, or game over. It removes
   enemies without awarding rewards or reporting a completed wave.

The spawner waits if a slowed enemy still occupies the entrance. Its interval,
objective, and route are captured when a batch starts, so Inspector changes apply
to the next batch. A disabled spawner, invalid interval, or zero-length lane
cannot start a batch.

The Army lane follows the road's rising approach to the base. Enemies breach
when their footprint reaches the entrance, using the enemy component's
`Base Contact Margin`, rather than driving their centers into the platform.
All three footprints and complete slowed batches are covered by Play Mode tests.

`GroundEnemy` uses `EnemyRuntime`, `CombatHealth`, and `StatusEffects`. Existing
weapons can detect it through `IEnemyTarget` when their target domain includes
Ground. No parallel health or damage system is introduced.

Main's Army start button launches the Army scene; Navy keeps its existing flow.
The enemy-only preview remains separate from the Army defense scene. Money is
awarded directly in the enemy-only preview. The defense scene uses an Army
salvage prefab and delays each kill payout until automatic collection.

The optional **Tower Defence > Army > Rebuild Enemy Assets and Preview** menu
recreates generated assets with the initial defaults. It overwrites edits to
those generated Army assets, so use it only when rebuilding is intended.
**Build Defense Assets** creates the tower/projectile assets and defense scene;
run it after rebuilding enemy assets so return-fire bindings are restored. Both
utilities restore generated defaults, so preserve custom tuning before rebuilding.
**Build Defense Assets** also installs the command board, two-road campaign, and Army workflow.
**Align Army Workflow with Navy** updates only Army scene bindings and rank/catalog assets.
For an existing scene, **Install Command Board and Feedback** updates feedback
bindings, and **Update Campaign and Both Roads** refreshes both roads, subtle
site markers, and the wave-10/20 region flow without recreating tower assets.

The rubric map and short demo checklist are in `Docs/Army/ContributionPlan.md`:
37 Required + 18 Alpha = 55 planned points. This excludes unperformed code reviews,
rescoping-history claims, and extra personal points for unchanged shared systems.
Local test reports and rendered layout checks are in `E:/CS417/verification/Army`.

## Low-poly turret models

Bunker L1 uses a single machine gun; L2 has twin barrels and extra cheek armor.
Artillery uses a faceted cannon, muzzle brake, recoil cylinders and rear shell rack.
Both roles share olive/sand armor, a neutral concrete plinth, dark metal, brass
ammunition and small blue optics to fit the existing low-poly battlefield.
Models are baked into separate base/head meshes per material to limit draw calls;
the yaw pivot and muzzle remain editable prefab transforms. Visual details add no
colliders, textures, packages, or gameplay stat changes. L2 upgrades keep the same
asset paths and references.

`ArmyTurretModels.cs` contains the editable geometric source. **Tower Defence >
Army > Install Low Poly Turret Models** regenerates only these four tower visuals
and their muzzle bindings, preserving gameplay data. It overwrites custom edits
to those visual children. The full Defense Assets generator also invokes it.
Meshes: `Assets/Prefabs/Army/Models/Turrets`; previews:
`E:/CS417/verification/Army/Models`.
