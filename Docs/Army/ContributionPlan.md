# Billy Lu — Army contribution plan: 55 points

This is a rubric mapping, not a claim that points have already been awarded.
Required: **37 points**. Alpha: **18 points**. Headset interaction, reach, height,
and readability still require a hardware demonstration. The desktop play tests
do not establish that a physical poke works on a headset.

Army implements ground tower defense using the existing shared health,
construction, resource, and targeting contracts. Similar to Bhavpreet's Navy
affordances, Army provides its own content and integration; this does not claim
authorship of his shared systems. Army's local encounter controller is for the
standalone Army scene, not a replacement for Jackson's shared wave director.

## Required mechanics — 37 points

| Rubric story | Points | Army implementation and demonstration |
| --- | ---: | --- |
| Prefab Content: 8 | 3 | Artillery_L1/L2, Bunker_L1/L2, FieldStation_L1/L2, SupplyDepot_L1/L2. Each supports build, paid repair, and sell. L2 blueprints allow direct L2 construction. |
| Stat Content: 13 names | 4 | CurrentHealth, FireCooldown, MovementSpeed, SlowRemaining, PoisonRemaining, DistanceTravelled, RemainingDistance, MedicalSupplies, HealingRemaining, SupplyAmount, ProductionRemaining, TransferRemaining, AttackRemaining. Inspect towers/enemies during combat to see changes. Names are counted once. |
| Passive Dynamics: 8 | 3 | Route travel; weapon cooldown; slow expiry; damage-over-time duration/ticks; medical stock recovery; healing pulse timer; depot production timer; supply transfer timer. |
| Collision Dynamic Content: 3 | 1 | ArmyRound damages/slows, ArmyShell applies splash damage, GroundEnemyRound damages a tower. Each spends/destroys the shot and changes a target stat. Shared trigger dispatch has three distinct payload scripts. |
| Spawning Dynamic Content: 3 | 1 | Artillery shell firing, bunker round firing, and the ground lane's timed enemy spawning. Three enemy variants on the same lane are NOT counted as three spawners. |
| Building Content: 8 | 3 | Build each of the eight named tower prefabs on a selected land pad. Similar to Bhavpreet's placement affordance; uses shared placement validation and transactions. |
| Harvesting Content: 8 | 3 | Sell each named tower prefab; it disappears, the pad clears, and money increases by the displayed refund. Similar to Bhavpreet's selling affordance. |
| Caretaking Content: 8 | 3 | Damage and repair each named tower prefab; money decreases and current health is restored. Similar to Bhavpreet's repair affordance. |
| Poke Verb Content: 8 | 3 | Four direct-build buttons plus upgrade, repair, sell, and start wave. Real Unity UI with tracked-device raycasting and the existing rig's two poke interactors. Hardware demonstration pending. |
| Confirmation Content: 7 | 3 | Army feedback confirms four structure builds, upgrade, repair, and sell with spatial sound, particles, and rising text. The Army feedback implementation owns these effects. |
| Multimodal Feedback: 3 | 2 | Spatial sound, particle bursts, and easing motion of floating feedback. Uses the rubric's motion-ease modality; color alone is not counted as another modality. |
| Path Following | 2 | All ground enemy variants use both curved Army roads, respecting road height and body footprint. A wave completes only after both roads finish. |
| Loot Drop | 2 | A killed enemy creates visible spinning salvage at its death location. After a short delay it collects once for money/EXP. Breaches and wave cancellation do not create loot. |
| Neighbor Dynamic Content: 5 pairs | 2 | Field Station spends medical stock to repair Artillery, Bunker, and Supply Depot. Supply Depot spends stock to reduce Artillery and Bunker cooldowns. Both participants change stats. These are separate from projectile collisions. |
| Chart Import | 2 | Standard.json and Fast.json change enemy type/count, timing, starting route location, and runtime health/speed multipliers in the same Army scene. |
| **Required total** | **37** | |

## Alpha mechanics — 18 points

| Rubric story | Points | Army implementation and demonstration |
| --- | ---: | --- |
| Highlight Content: 7 | 3 | Enemy approaches the base; base becomes critical; tower destroyed; tower becomes critical; automatic treatment occurs; supply income pays out; slowed enemy recovers speed. Triggered by simulation. Navy's wave-clear/faction-unlock effects are excluded. |
| Audio Slider Content: 2 | 2 | Combat and Alerts control two separately exposed AudioMixer group volumes. No background music or music control. |
| Restart Option | 1 | Reload Army to reset both roads, structures, resources, wave progress, and faction-region unlocks. Similar to Bhavpreet's restart affordance, integrated with Army's campaign state. |
| Height Adjustment | 2 | Seated-height slider moves the local XR origin; board recenter remains available. Hardware reach check pending. |
| High Contrast Mode | 2 | Darker menu panels, bright text, contrasting selected/free/occupied pads, and range indicators. Health values are also available as text. |
| Simplified Text Mode | 2 | Switch the command board from Source Code Pro to Liberation Sans. |
| Legible Text | 1 | Change board text from 18 to 22; inspect both the construction and settings screens for clipping at the maximum size. Requires Simplified Text Mode. |
| Mastery Threshold Content: 2 | 2 | Similar to Navy: wave 10 permits choosing Navy's Ocean or Sky's Right Land; wave 20 opens the remaining faction's regions. These are region-only unlocks; Army combat continues. No additional points for duplicating Navy's pattern. |
| Progress Scoreboard | 1 | Shows Army wave progress, faction-region progress, kills, breaches, and structures built. Requires Mastery Thresholding. |
| Pop-up Content: 5 | 2 | First-use spatial hints for initial lane preparation and the four tower roles. Management help is extra, not needed for this count. |
| **Alpha total** | **18** | |

## Implementation effort and ownership

The core combat and tower roles are medium effort. UI/accessibility, feedback,
and first-use hints are low to medium effort because they reuse the same board
and event hooks. VR hardware verification remains a medium-risk integration
step; it must happen before submitting those interaction/accessibility claims.

Quit confirmation is an implemented extra with **zero additional points claimed
here**. Shared death/resource machinery
is reused, with no additional personal claim for writing it. No points are
claimed for PR reviews, teammate revisions, design-history comments, teleport,
armor debuffs, unit control, or features that have not been implemented.

## Short demonstration route

1. Start Main and choose Army. Complete the guided tutorial, covering both roads.
   Select a build card, position/rotate the preview, confirm or cancel, and build each role.
   Inspect a weapon and its range, and a support tower's stock/timers.
2. Start Standard. Inspect enemies, slow recovery, splash damage, healing,
   supply transfers, income, base danger alerts, and salvage collection.
3. Damage a structure, pay to repair it, upgrade one surviving L1 structure,
   earn rank 2, unlock each L2 blueprint, and build/repair/sell each L2 prefab.
   Show sale confirmation and one Upgrade Point awarded per promotion.
4. Cover both roads in Campaign. At wave 10 choose Navy or Sky regions; at wave
   20 confirm the remaining faction's regions. Show progress and the opened
   areas with World view. The campaign continues after wave 20.
5. Before the first wave of a restarted encounter, choose Forward assault to
   show different chart contents and route start. Show natural defeat/restart.
6. On a headset, physically poke all eight controls. Adjust height, recenter,
   switch font/contrast/text size, and independently adjust Combat and Alerts.
   Record this hardware pass before claiming those points as verified.

## Evidence

Runtime: `Assets/Scripts/Army/Combat`, `Spawning`, `Integration`, and `UI`.
Content: `Assets/Prefabs/Army` and `Assets/Shared/Data/Army`.
Playable scene: `Assets/Scenes/Army/ArmyDefense.unity`.
Tests: `Assets/Scripts/Army/Tests`.
Local verification outputs: `E:/CS417/verification/Army`.
