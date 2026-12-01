# Army verification — December 1, 2026

- Latest full project Play Mode suite: **71 passed, 0 failed** (`models-final-tests.xml`).
- Additional final layout/gallery check: **1 passed, 0 failed** (`campaign-visuals.xml`).
- Both authored Army encounters were won using actual builds, repairs, upgrades,
  and projectile combat. An undefended Standard encounter loses naturally.
- A paid defense on both roads survived twenty real combat waves and reached
  both campaign unlocks. Separate tests verify Navy-first and Sky-first choices,
  actual locked-overlay visibility, and no advance/spending during unlock prompts.
- Campaign restart clears both roads, structures, resources, base damage, and
  faction-region progress. Waves continue after the wave-20 confirmation.
- Solid blue site plates are replaced by thin neutral corners. Markers disappear
  under occupied towers and return after selling. Army music playback, its slider,
  and the unused music mixer group are removed; Combat and Alerts remain.
- Tests cover all eight tower prefabs' build/repair/sell transactions, chart
  validation, enemy path/footprint behavior, slow entrance spacing, damage and
  splash, support stock exchanges, delayed salvage payout, and game-over cleanup.
- Main's Army button opens a buildable Army scene. Navy start and existing
  Navy/shared tests pass.
- The Windows player build succeeded and reached Main's faction-selection state
  in a bounded headless startup check without script exceptions. The test closed
  that player after 15 seconds (`army-ux-player-smoke.log`); this was not a
  headset/rendered-player playtest.
- Visually inspected command-board and settings captures at maximum text size
  with both fonts, including a 1024×768 capture. Controls fit the window.
- Tracked UI raycasting, both rig poke interactors, world-space board creation,
  and height/recenter behavior were checked without physical headset input.
  A further regression check passed for tower/enemy health bars facing the
  tactical-map camera while an XR camera is present (`vr-health-bars.xml`).
  **Actual headset pokes, reach, audio comfort, and readability remain unverified.**

Reports and screenshots: `E:/CS417/verification/Army`.

- `models-final-tests.xml`: latest complete project results.
- `army-ux-full.xml`: earlier workflow regression results.
- `workflow-tests.xml`: six focused Army workflow checks.
- `campaign-balance.xml`: twenty-wave combat survival check.
- `campaign-visuals.xml`: final presentation/gallery check.
- `army-command-board.png`, `army-compact.png`, `army-default-font.png`:
  construction layouts.
- `army-settings.png`, `army-settings-default-font.png`: settings layouts.
- `army-natural-sites.png`: normal-contrast site appearance on both roads.
- `army-wave10-unlock.png`, `army-wave20-unlock.png`: faction-region prompts.
- `army-world-unlocked.png`: wider battlefield after both region milestones.
- `army-ux-build.log`: updated Windows review build output.

Play from Main → **Army — Play**, or open
`Assets/Scenes/Army/ArmyDefense.unity` in Unity 6000.5.6f1.
The review executable is `E:/CS417/Builds/ArmyReview/TowerDefense.exe`.
Keep its adjacent data, DLL, and runtime folders with the executable.

The point plan is **37 Required + 18 Alpha = 55**, subject to the mentor's
grading and required demonstration. No collaboration-history points are claimed.
Simple Army models and synthesized audio are placeholders suitable for replacing
later. Army remains a separate scene launched from Main; this does not claim a
finished combined Navy/Army/Sky campaign.

## Army workflow alignment

Army-only changes align documented controls, menu vocabulary and palette,
preview/rotate/confirm/cancel building, Build/Upgrades tabs, sale confirmation,
rank thresholds and promotion rewards with the Navy reference. Navy gameplay,
UI and input code were left unchanged in this pass. Movement providers stay
active in physical and commander views. Guided onboarding requires weapons on
both roads; Help replays it, and hiding it cannot bypass the first-wave gate.

All six new workflow tests pass within the 67-test full suite. The command-board
and settings gallery was regenerated and inspected. Physical headset input still
requires a hardware pass; automated wiring checks do not establish comfort.

## Low-poly turret prefabs

Four Army weapon prefabs now use custom flat-shaded geometry: single/twin-barrel
Bunker and L1/L2 Artillery. Models keep existing stats, projectile references,
upgrade links, root selection colliders, health bars, yaw pivots and muzzle bindings.
New tests check these bindings, independent head rotation, material/mesh validity
and bounded geometry. All 71 tests pass, including the existing twenty-wave
campaign test. Visuals were inspected in individual model renders and the
regenerated gameplay gallery. The updated player build log is `models-build.log`.

Model geometry uses 2,496–3,200 triangles and 10–11 material batches per turret,
plus the existing health bar. No textures, added model colliders, external packages,
or Navy asset edits. Geometric source and regeneration instructions are in the
Army README. Previews: `E:/CS417/verification/Army/Models`.

## Desktop pointer fix

Army's canvas now includes both a standard GraphicRaycaster for mouse input and
the existing tracked-device raycaster for XR. The tracked raycaster alone ignored
ordinary pointer events. Nine focused workflow tests pass (`desktop-input-tests.xml`),
including an actual mouse press/release advancing onboarding through the EventSystem,
keyboard X/Tab/R/Esc handling, and WASD moving the rendered desktop camera.
The headless input tests explicitly route synthetic devices to the Game view and
restore those test-only settings afterward; project input settings are unchanged.
Updated review build: `desktop-input-build.log`. Navy remains unchanged.
