# Sky / Air Force faction (Jackson Drape)

The air faction runs on its own in **`Assets/Scenes/AirForce.unity`**. That scene is a copy of `Main.unity` that keeps the shared Battlefield (terrain, headquarters, XR Origin rig, EventSystem) and switches off the Navy game loop objects. Only the scene copy is changed. `Main.unity`, the Battlefield prefab, `NavyRoot`, `ArmyRoot` and every Navy/Army script are untouched.

## Setup (one time)

1. Copy the `Assets/Scripts/AirForce` folder into the project and wait for Unity to compile.
2. Menu: **Tower Defence > Air Force > Build Everything (assets + scene)**.
   This step generates:
   - `Assets/Prefabs/AirForce/Towers`: 16 tower prefabs (4 types x 4 levels)
   - `Assets/Prefabs/AirForce/Enemies`: 5 enemy aircraft prefabs
   - `Assets/Prefabs/AirForce/{Projectiles, Effects, Materials}`
   - `Assets/Shared/Data/Towers/Sky`: 16 `TowerStatsData` assets
   - `Assets/Shared/Data/Enemies/Sky`: 5 `EnemyStatsData` assets
   - `Assets/Shared/Data/AirForce`: `AirFactionConfig` and 4 `AirTowerType` assets
   - `Assets/Scenes/AirForce.unity`, which is also added to Build Settings
3. Open `AirForce.unity` and press Play, in the headset or on desktop.

You can run the builder again at any time. Assets keep their GUIDs, and any flight routes you edited in the scene are kept.

## Controls

| Action | VR (XR Origin) | Desktop fallback |
|---|---|---|
| Build at aimed sky cell / select structure | Right trigger | Left click |
| Cancel placement / clear selection | Right **B** | Esc |
| Open / close Air Command (left-hand menu) | Left **X** | Tab |
| Launch next wave | Left **Y** (or menu button) | N |
| Move / turn | Thumbsticks (existing rig) | WASD + right-mouse look |

## Design summary

- **Sky layer:** all Sky towers and all enemy aircraft share one height (`AirFactionConfig.SkyHeight`, default 11 m). Towers snap to a 4 m grid that covers the whole battlefield.
  - Enemy flight lanes must stay clear.
  - The airspace directly above the headquarters is restricted.
- **Enemies:** 5 aircraft types fly 5 editable curved routes (`AirForceGame/AirFlightRoutes`) toward the central headquarters, then dive into it.
  - Waves 1–2 use 1 route, waves 3–5 use 3, and later waves use all 5.
  - A Sky Fortress boss arrives every 10 waves.
  - The campaign is 20 waves, followed by optional Endless mode.
- **Economy:** kills and cleared waves pay money and EXP.
  - Money buys structures, upgrades and repairs.
  - EXP is never spent. It permanently unlocks structure types and upgrade levels.
  - Selling is only allowed between waves. The refund is 60% of the money invested, reduced when the structure is damaged.
- **Shared contracts:** every tower uses the shared `TowerRuntime`, `CombatHealth` and `TowerStatsData`. Every enemy uses `EnemyRuntime`, `StatusEffects` and `EnemyStatsData`. Radar buffs go through the shared `TowerBuff` / `ITowerBuffReceiver` path. The headquarters is the shared `CenterBase`.

| Structure | Category | Role | L1 cost | Unlock EXP (L1/L2/L3/L4) |
|---|---|---|---|---|
| Gunship | Attack | Rapid single-target fire. Pierce at L3+ | $100 | 0 / 40 / 160 / 400 |
| Bomber | Attack | Homing cluster missiles with area damage. Burn DoT at L3+ | $160 | 30 / 90 / 220 / 480 |
| Aegis Platform | Defense | Shields neighbours, draws fire, intercepts missiles | $180 | 80 / 140 / 280 / 520 |
| AWACS Radar | Support | Damage, range and fire-rate aura. EMP slow pulse | $150 | 150 / 220 / 360 / 600 |

| Enemy | HP | Speed | Weapon | HQ damage |
|---|---|---|---|---|
| Scout Drone | 45 | 8 | none | 40 |
| Strike Fighter | 110 | 6.5 | guns | 70 |
| Attack Helicopter | 190 | 4.5 | homing missiles | 90 |
| Heavy Bomber | 450 (armor 30) | 3.2 | none (big HQ hit) | 250 |
| Sky Fortress (boss) | 3200 (armor 40) | 2.2 | guns + missiles | 800 |

## Rubric mapping (Technical Design Doc, Sky faction)

The tower count was changed from 13 to 16 by agreement (4 types x 4 levels), with 5 air enemies.

| Requirement | Count delivered | Where |
|---|---|---|
| Prefab Content (21) | **21** prefabs: 16 towers + 5 enemies | `Prefabs/AirForce/Towers`, `Prefabs/AirForce/Enemies` |
| Stat Content (21) | **30+** distinct stat names (list below) | `TowerStatsData` / `EnemyStatsData` assets and the air components. Shown live in the **Selected** tab |
| Building Content | **16** buildable structures | `AirBuildController.TryBuild` (new) and `TryUpgrade` (levels 2–4) |
| Harvesting Content | **16** sellable, between waves only | `AirBuildController.TrySell` |
| Caretaking Content | **16** repairable | `AirBuildController.TryRepair` |
| Passive Dynamics (13) | **14** time-based dynamics (list below) | `Towers/*`, `Enemies/*`, shared `TowerRuntime` / `StatusEffects` |
| Neighbor Dynamics (5 pairs) | **6** pairs (list below) | `AirRadar.RefreshBuffs`, `AirAegis` shield pulse |
| Pop-up Tutorials (17) | **20** threshold popups, plus game-over and victory dialogs | `AirTutorials.Tips` |
| Path Following | 5 curved Catmull-Rom flight routes | `AirFlightRoute`, `AirEnemy` |
| Error Tolerant Lessons (13) | **20** distinct caught errors (list below) | `AirBuildController`, `AirPlacementPreview`, `AirGame`, `AirInput` |
| Death | Towers and enemies at 0 HP explode and are removed. A destroyed tower frees its cell | `AirTower.OnDied`, `AirEnemy.OnDied`, shared `CombatHealth` |
| Collisions (3 scripts) | **5** collision scripts | `PiercingRound` (pierce), `ClusterMissile` (AoE + burn), `EnemyRound`, `EnemyMissile`, `InterceptorRound` |
| Shared: wave progression | Wave roster, spawn timer, difficulty scaling, boss waves, endless mode | `AirWaveDirector`, `AirGame` |
| Shared: tutorial interfaces | Queued one-at-a-time popup system that follows the player's view | `AirTutorials` |
| *Faction unlocking* | Not built, by agreement (air gameplay only for now) | n/a |
| **Alpha:** Direct Feedback (11) | **16** confirmations (list below) | `AirFeedback` |
| **Alpha:** Multimodal Feedback (5) | **5** modalities: particles, spatial audio, eased floating text, controller haptics, colour-coded grid / ghost / range rings | `AirFeedback`, `AirHaptics`, `AirSynth`, `AirSkyGrid` |

**Stats (distinct names):**
- Towers:
  - Combat: MaxHealth, CurrentHealth, Armor, Damage, AttackRange, AttackInterval, FireCooldown, ProjectileSpeed, ArmorPenetration, PierceCount, MissilesPerVolley, SplashRadius
  - Burn: PoisonDamage, PoisonDuration, PoisonTickInterval
  - Shields: Shield, MaxShield (ShieldCapacity), ShieldRegen
  - Support: SupportRange, BuffStrength, RangeBuff, FireRateBuff, SlowStrength, SlowDuration, AbilityCooldown
  - Economy: PurchaseCost, UpgradeCost, SellValue, RepairCost, RequiredExp
- Enemies: MovementSpeed, AttackDamage, ShotSpeed, MoneyReward, ExpReward, BaseDamage, SlowResistance, StatusEffectResistance

**Passive dynamics:**
1. Gunship yaws to track its target.
2. Gunship fire cooldown.
3. Bomber volley cooldown and in-volley launch timer.
4. Bomber yaw tracking.
5. Shield regeneration on shielded towers.
6. Shield decay after the Aegis lease expires.
7. Aegis interceptor cooldown.
8. Aegis ring spin and dome pulse.
9. Radar aura refresh pulse.
10. Radar EMP ability cooldown.
11. Radar dish rotation.
12. Rotor spin and hover bob on every tower.
13. Homing steering of missiles and interceptors.
14. Enemy flight, banking and weapon cooldowns, plus burn ticks and slow expiry through the shared `StatusEffects`.

**Neighbor pairs:**
- Radar → Gunship (damage, range, fire rate)
- Radar → Bomber (damage, range, fire rate)
- Radar → Aegis (interceptor range and rate)
- Aegis → Gunship (shield)
- Aegis → Bomber (shield)
- Aegis → Radar (shield)

Pulsing link lines show each active pair.

**Error catches:**
- Building and placement:
  - Structure locked (EXP)
  - Not enough money to buy
  - Outside airspace
  - Cell occupied
  - Cell is on a flight lane
  - Restricted airspace above the HQ
  - Not aiming at the sky layer
  - No sky cell aimed at
- Upgrading and repairing:
  - Upgrade locked (EXP)
  - Not enough money to upgrade
  - Already at max level
  - Already at full health
  - Not enough money to repair
- Managing structures:
  - Selling during a wave
  - No structure selected
  - No weapon to retarget
- Waves and game state:
  - Wave already in progress
  - Launching a wave with no structures
  - Building after game over
  - Launching a wave after game over

**Direct feedback (confirmations):**
- Building: build, upgrade, repair, sell, money spent (−$), structure unlocked
- Combat: hit spark, kill explosion with "+$ +EXP" text, muzzle flash and shot sound, shield hit, missile intercepted, EMP pulse, HQ hit, tower destroyed
- Waves: wave started, wave cleared with bonus

All sound effects are generated in code (`AirSynth`), so the faction needs no imported audio files.

## Tuning

Grid, sky height, lanes, economy and wave pacing are set in `Assets/Shared/Data/AirForce/AirFactionConfig.asset`. Per-level combat numbers are set in the `Sky_*` `TowerStatsData` assets. If you edit those assets by hand, re-running the builder rewrites them from the tables in `Editor/AirForceBuilder.cs`. Edit the tables there to make the changes permanent.

## Later integration with Main

When the team's faction selection is ready to hand control to Sky, drop the `AirForceGame` object (and its `AirFlightRoutes`) into Main and start it when Sky is chosen. It only depends on `TowerDefence.Shared` and the Unity XR packages.
