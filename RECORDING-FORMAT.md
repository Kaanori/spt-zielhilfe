# Zielhilfe – Combat recording format (format 1)

Source: `src/Aufzeichnung.cs` (writing), taps in `src/Zielhilfe.cs`, impact of each shot in
`src/Einschlag.cs`. The impacts are evaluated with an external evaluation script (not part of this repository).

Field names inside the recordings are German for historical reasons; this document explains each one.

## Files

```
BepInEx/Zielhilfe-Aufzeichnung/<yyyyMMdd-HHmmss>-<Karte>/gefecht-<NNN>-<HHmmss>.jsonl.gz
```

(`Aufzeichnung` = recording, `Karte` = map, `gefecht` = fight.)

- One folder per raid; older folders are deleted at raid start, so that at most
  "Recording: keep only the last x raids" (default 20) remain.
- One file per fight, gzip, containing **JSON Lines** (one JSON line per frame, UTF-8, `\n`).
- At most "Recording limit per raid (MB)" (default 200, compressed) per raid. After that
  nothing more is written.
- If the game is closed in the middle of a fight, the gzip trailer may be missing
  (the file is readable up to the last block, e.g. `zcat` with an error message at the end).

## Fight

- **Starts** as soon as one of these applies:
  - a target of the assist is in the catch area,
  - an own shot,
  - a hit on me,
  - an enemy has me as target (`GoalEnemy`) and sees me, up to
    "Fight starts when an enemy sees you, up to x meters" (default 150).
- **Ends**: 4 s after the last such activity.
- **Lead-in**: the frames of the last 1 s before the start follow directly after the header line
  (ring buffer of 512 frames; correspondingly shorter above 512 FPS).

## Units and coordinates

- **World**: Unity, left-handed, **y up**. Meters, m/s, seconds.
- **Angles**: degrees.
- **`Player.Rotation` = `[x, y]`**:
  - `x` = yaw = `atan2(dir.x, dir.z)` in degrees, grows to the right (clockwise seen from
    above, from +z towards +x).
  - `y` = pitch = `-asin(dir.y)` in degrees, **positive = down**.
- **Mouse → rotation**: in `MoveInputTranslator.TranslateAxes` the game computes
  `delta = (inv.x * axes[2], inv.y * axes[3])` and in `MovementState.ClampRotation`
  `Rotation += delta * k` (limited to `RotationSpeedClamp`, usually 99).
  `k = GetRotationMultiplier() * StateSensitivity` (mouse sensitivity, when aiming down sights
  the ADS sensitivity).
- **Correction shares** (`maus.anz/reib/mag/schub/mit/rcs`) are already in **degrees in the rotation
  space of `Player.Rotation`** (x = yaw, y = pitch), for this frame.

## Numbers

Fixed-point with a decimal point; trailing zeros are omitted (`1.5`, `-0.03`, `0`).
Booleans as `0`/`1`. Missing values: the field is absent.

## Header line (first line)

```json
{"kopf":{"format":1,"plugin":"1.0.0","karte":"bigmap","datum":"2026-11-02T14:10:00",
 "zeit":1234.5678,"gefecht":3,"ich":"<ProfileId>",
 "einstellungen":{"<Sektion>/<Schlüssel>":"<Wert wie in der cfg>", ...},
 "ausruestung":[{"slot":"FirstPrimaryWeapon","tpl":"<TemplateId>","name":"<_name>"}, ...]}}
```

`kopf` = header, `datum` = date, `zeit` = time, `ich` = me, `ausruestung` = equipment.
`einstellungen` (settings; `<section>/<key>`: `<value as in the cfg>`) contains ALL entries of the
Zielhilfe cfg (including class values and legacy modes).

## Frame line

```json
{"t":1234.5678,"dt":0.00694,"f":56789,
 "ich":{...},"maus":{...},"hilfe":{...},"geg":[...],"ev":[...]}
```

| Field | Meaning |
|---|---|
| `t` | `Time.time` (s), timestamp of the frame |
| `dt` | `Time.deltaTime` (s) |
| `f` | `Time.frameCount` |

### `ich` (me)

| Field | Meaning |
|---|---|
| `p` | position (m) |
| `v` | `Player.Velocity` (m/s) |
| `r` | `Player.Rotation` `[yaw, pitch]` (°), state **before** the mouse rotation of this frame |
| `fp` | fire point after `AdjustShotVectors` (start point of the bullet) |
| `sd` | shot direction after `AdjustShotVectors` (unit vector, without spread) |
| `kam`, `kamVor` | camera location, camera forward direction |
| `fov` | camera field of view (°, vertical; smaller when zoomed) |
| `ads` | aiming down sights |
| `pose` | `MovementContext.PoseLevel` (0 = deep crouch … 1 = standing) |
| `liegt`, `sprint` | prone, sprinting |
| `lehnen` | `MovementContext.Tilt` (leaning, ± ≈ 5) |
| `k` | sensitivity factor (see above) |
| `w.kl` | weapon class: `Allgemein` (general), `Pistole` (pistol), `MP` (SMG), `Sturmgewehr` (assault rifle), `Praezision` (DMR/sniper), `Schrot` (shotgun), `MG` (machine gun), `Werfer` (launcher) |
| `w.eigen` | the class uses its own values |
| `w.bereit` / `w.grund` | firearm ready to fire / otherwise the reason (e.g. operation name while reloading) |
| `w.tpl` | template ID of the weapon |
| `w.pen`, `w.v0`, `w.patrone` | penetration, muzzle velocity (m/s, InitialSpeed × SpeedFactor) and template ID of the cartridge the plugin calculates with: as long as weapon and magazine stay the same, the one ACTUALLY fired last, otherwise `CurrentAmmoTemplate` |
| `w.visier`, `w.zoom`, `w.nullung` | active sight (template ID of `CurrentAimingMod`), current magnification, set zeroing distance (m). Irrelevant for the drop compensation (the line of fire has its own zeroing); relevant for the feel: corrections in degrees appear in the scope × `zoom` |

The weapon spread is given as an angle in `hilfe.streuung` and in the `schuss` event (`streuung`).

### `maus` (mouse)

| Field | Meaning |
|---|---|
| `eingabe` | 1 = in this frame the game passed mouse axes to the character. 0 = it did not (inventory/menu/map open: `UIScreen.TranslateAxes` sets `axes = null`, the chain ends before) – then `roh`, `inv` and `fertig` are absent, the character does not rotate by mouse in that frame |
| `roh` | `[axes[2], axes[3]]` from the player, BEFORE the assist. **Input units (axis values), not degrees**: degrees = value × `inv` × `k` (e.g. 0.37 × 0.038 ≈ 0.014°) |
| `inv` | `[_xDirection, _yDirection]` (±1, mouse inversion) |
| `fertig` | `[axes[2], axes[3]]` AFTER the assist (what went to the game), also input units; includes the player's own mouse movement, large values come from that (`roh`), not from the assist |
| `teile` | 1 = the correction shares below come from this frame |
| `anz` | bending/attraction (°) |
| `reib` | friction (°) |
| `mag` | magnet with the normal cap (°) |
| `schub` | extra of the capture boost beyond the normal magnet (°) |
| `mit` | target tracking (°) |
| `rcs` | recoil compensation (°) |
| `weg`, `gel` | release-after-travel sum, released. Since build "eigenzielen" in **screen measure** (degrees × `w.zoom`), threshold 2, or return below 1 |
| `schubAktiv`, `schubRest` | capture boost active, remaining time (s) |

Rotation of the frame ≈ `inv * fertig * k`. The sum of the shares equals `inv*(fertig-roh)*k`
except for the conversion "horizontal times cos(pitch)", which is computed internally in the image plane.

### `hilfe` (assist; only when the assist has a target)

| Field | Meaning |
|---|---|
| `ziel` | ProfileId of the target |
| `zone` | leading zone (`Head`/`Chest`/`Pelvis`/`Legs`) |
| `rand` | angular distance line of fire → edge of the hit colliders of the zone (°), 0 = on it |
| `win` | angle to the aim point (°) |
| `radius` | catch radius (°) |
| `imRadius` | inside the catch area |
| `zielRate` | turn rate of the line fire point → aim point `[yaw, pitch]` (°/s, smoothed 0.08 s) |
| `wahl` | zone choice including reasoning (text: expectation per zone raw and smoothed, possibly `switch to X in t s`, P per zone, penetration, spread, unrest). Stability: expected values are smoothed (0.3 s); a switch only happens once another zone is ≥ 20 % better (smoothed) and this lasts 0.5 s (immediately if the current zone becomes covered); a new target resets. The head box is kept as long as it is clear and not > 20 % more heavily armored than the best one |
| `sicht` | sight to the desired zone: `clear`, `through <Material …>` or `covered by …` |
| `sichtZonen` | sight per zone `[head, torso, pelvis, legs]` in this frame: `1` clear, `2` clear through penetrable material (own cartridge), `0` covered, `-1` zone not present, not penetrable by the cartridge or locked in "Allowed zone" (pelvis/legs locked by default, except as fallback when head and torso are not possible; then `wahl` contains `FALLBACK`). Only zones with 1/2 pull (attraction, friction, magnet, target tracking, boost). Checked from the fire point; the desired zone at its aim point, other zones at the center of their hull |
| `fallCm`, `entf` | **Applied** drop compensation in cm and the distance in m for which it was calculated. The desired aim point (head box point or zone point) is raised by `fallCm/100` m in world y, BEFORE the lead (`Zielpunkt.MitVorhalt`: `basis.y += Fallausgleich`). In soft aim mode this is the full bullet drop `Fall(entf)` below the launch line (the zeroing is already contained in the line of fire). `entf` = distance from the OWN position (feet) to the aim point without lead. The drop comes from the same step calculation as the game (`TrajectoryCalculator.NextForPlayer`, 0.01 s, G1) |
| `streuung` | spread radius of the own weapon (°): atan(CoI·AmmoFactor·BarrelDeviation·WeaponSpread/100), deviation uniformly distributed in the sphere (projected). CoI = `Weapon.GetTotalCenterOfImpact(false)` = CoI of the barrel × (1 − ΣAccuracy/100), AmmoFactor = (100+\|ammoAccr\|)/100 for ammoAccr ≤ 0, BarrelDeviation = `Weapon.GetBarrelDeviation()` (durability, already contains WeaponSpread once; `Shot()` multiplies it in a second time). **Up to build "einschlag" of 3 November always 0 when "Choose zone by armor" was off** (the value was only set in the zone choice) – likewise `p` (still stays 0 with zone choice switched off) |
| `unruhe` | measured target unrest per axis (°, 1 σ): deviation of the line of fire around its moving average (0.5 s), measured against a FIXED body point (center of the torso hull without lead) – independent of the zone choice. Up to build 154 112 bytes: residual error to the aim point of the leading zone (jumped along with every zone switch) |
| `p` | hit share per zone for a shot at the chosen point: head, torso, pelvis, legs, arms |

### `geg` – opponents

Hostile opponents (`BotsGroup` logic) within range who are the target, lie in the camera's
field of view or have me as target.

- At most 8, the target first, then the nearest ones.
- The target is in every frame; other opponents at most every 0.1 s.
- An opponent missing from a frame has not been measured anew there; they have not disappeared.
- No line-of-sight ray check, to save performance.

| Field | Meaning |
|---|---|
| `id`, `n`, `rolle` | ProfileId, name, `WildSpawnType` |
| `ziel` | is the target of the assist |
| `p`, `v` | position (m), velocity (m/s) |
| `r` | `Player.Rotation` of the opponent (body rotation, °) |
| `blick` | `LookDirection` (unit vector) |
| `pose`, `liegt`, `sprint` | as for `ich` |
| `zonen.Kopf/Rumpf/Becken/Beine/Arme` (head/torso/pelvis/legs/arms) | `[cx,cy,cz, hx,hy,hz]`: center and half extents of the axis-aligned hull of all colliders of the zone (m) |
| `kopfboxen.<Typ>` (head boxes) | `[cx,cy,cz, a1x,a1y,a1z, a2x,a2y,a2z, a3x,a3y,a3z]`: center and the three semi-axis vectors of the inscribed ellipsoid of the collider (box: half extents, capsule: radius/half height) in world coordinates. Types: HeadCommon, Eyes, Jaw, ParietalHead, BackHead, Ears, NeckFront, NeckBack |
| `durch` | 13 values (0..1): penetration chance of the own cartridge for the 8 head boxes (order as above), torso front, back, side, pelvis front, back; −1 = not readable. Recalculated at most 1× per s |
| `ki.schicht` | `BotOwner.Brain.ActiveLayerName()` (AI layer; with SAIN its layers, e.g. "SAIN : Combat Solo") |
| `ki.knoten` | `Brain.GetLastNode()` (active logic) |
| `ki.entscheidung` | `Brain.LastDecision` |
| `ki.endziel` | `BotOwner.Mover.TargetPoint` (final destination of the navigation, m) |
| `ki.ecke`, `ki.rest` | `Mover.CurrentCornerPoint` (next waypoint), `Mover.DistDestination` (remaining distance, m) – only with a path |
| `ki.bewegt` | `Mover.IsMoving` |
| `ki.hatZiel`, `ki.zielIchBin`, `ki.siehtZiel`, `ki.kannSchiessen` | `Memory.GoalEnemy`: exists, is me, `IsVisible`, `CanShoot` |
| `ki.inDeckung`, `ki.deckung` | `Memory.IsInCover`, location of the cover point (`CurCustomCoverPoint.BasePosition`) |
| `ki.sain.aktiv` | SAIN layers active (`SAINLayersActive`) |
| `ki.sain.kampf/trupp/selbst` | `Decision.CurrentCombatDecision / CurrentSquadDecision / CurrentSelfDecision` |
| `ki.sain.feind`, `sieht`, `sichtlinie` | `EnemyController.GoalEnemy`: `EnemyProfileId`, `IsVisible`, `InLineOfSight` |

SAIN is read via reflection (`SAIN.Components.BotComponent` on the BotOwner object). Without SAIN
`ki.sain` is absent.

### `ev` – events of this frame (only if any)

| `typ` | Fields |
|---|---|
| `schuss` (shot) | `nr` (shot number in the raid, same number as `ergebnis` and the `IMPACT` log line), `ziel`, `zielQuelle` (`hilfe` (assist) = target of the assist, `strahl` (ray) = nearest player ≤ 2.5 m beside the line of fire), `streuung` (°, see `hilfe`), `vorhalt` (lead; only if the assist calculated for this target in this/the last frame): `cm` (applied lead vector in world space, cm, including frame delay, without drop), `bild` [horizontal, vertical] cm in the image plane, `tempoGl` (smoothed speed used for the calculation, m/s world), `tempoRoh` (`Player.Velocity` in the same frame), `tempoGlBild`/`tempoRohBild` [horizontal, vertical] m/s in the image plane, `flugzeit` (flight time, s, for the lead), `fallCm` (applied drop compensation); also `fp`, `sd` (line of fire at the shot: fire point and `WeaponDirection` after `AdjustShotVectors`, WITHOUT spread; the zeroing of iron sights is contained in it, that of a telescopic sight is not – that one only rotates the scope), `zone`, `rand`, `win`, `imRadius`, `gefeuert` (fired) / `benutzt` (used) / `vorhergesagt` (predicted) (each `{tpl, pen, v0}`: the cartridge actually fired from `Shot()`, the cartridge the plugin calculated with up to this shot, and `Weapon.CurrentAmmoTemplate`), `fallCm`, `entf` (applied drop compensation for this shot) |
| `kugel` (bullet) | real start values of the bullet from `InitiateShot`: `p` (start), `dir` (direction WITH spread), `tpl` (cartridge). Follows directly after `schuss` |
| `treffer` (hit) | own bullet hits: `kol` (collider type), `platte` (if an armor plate), `opfer` (victim, ProfileId), `kill` (victim dead afterwards) |
| `getroffen` (got hit) | I am hit: `kol`, `von` (ProfileId of the shooter) |
| `zielwechsel` (target switch) | `neu` (ProfileId or empty) |
| `einschlag` (impact) | first impact of an OWN bullet in the environment (not a body): `kol` (collider name), `mat` (material), `durch` (penetrated), `abpr` (ricocheted), `p` (location), `entf` (m from me), `vorZiel` (m from the chest of the assist target, −1 = no target). Evidence `Shot.HandleCollision` → `CreateFragments` (`BulletState` StopHit / RicochetHit / otherwise penetrated) |

A `treffer` belongs to the last `schuss` before it (flight time < 1 s).

### `ergebnis` (result) – impact of each shot (from build "einschlag" of 3 November)

One entry per own shot, written when the bullet including fragments is finished
(`Shot.ReturnShotToPool`), usually 1–2 frames after the last impact; at the latest 8 s after the
shot (`grund` `no release within 8 s`). So NOT in the frame of the impact (its time is in
`einschlaege[].t`).

| Field | Meaning |
|---|---|
| `nr`, `tSchuss` | shot number, `Time.time` at the shot |
| `grund` | reason: `einschlag` (impact), `verfallen` (expired: TimeSinceShot > AmmoLifeTime, nothing hit), `released without impact` (raid end), `no release within 8 s`, `verdraengt` (displaced: more than 16 bullets in flight at once) |
| `fp`, `sd`, `kdir` | line of fire (without spread) and real start direction WITH spread |
| `einschlaege[]` | up to 4 impacts of the chain (main bullet, then fragments after penetration/ricochet; from 1.4.4 the FIRST body hit takes the 4th slot if it only came after the 4th impact): `p`, `kol` (collider name), `mat` (MaterialType), `zust` (BulletState afterwards: StopHit, RicochetHit, DeviationHit = penetrated and possibly deflected, FragmentationHit, Flying), `ebene` (Unity layer of the collider), `abl`/`ablChance` (TrajectoryDeviation and -Chance of the material, only if > 0), `splitter` (1 = fragment, not main bullet), `flug` (flight time up to here, s, summed over the chain, exactly up to the hit point), `t`, for bodies `koerper` (collider type[/plate]) and `opfer` |
| `anzahl` | number of all impacts (including more than 4) |
| `letzterOrt` | location of the bullet at release if nothing was hit |
| `durchgang` | point at which bullet/fragment flew through the target depth (from `PositionHistory`, linear between two flight steps) |
| `ziel`, `zielN`, `zielQuelle` | as for `schuss` |
| `entf`, `flugzeitZiel` | fire point → head center at the shot (m), estimated flight time to there |
| `beimSchuss` / `beimEinschlag` | target at the moment of the shot / of the FIRST impact: `kopf` (center of the HeadCommon box from its transform), at impact additionally `kopfPhys` (the same from `Collider.bounds`, physics state), `rumpf` (center of the hull of the 8 torso colliders), `p`, `v`, `pose`, `liegt` |
| `beimDurchgang` | `kopf`, `rumpf`, `t` from the frame that was closest to `tSchuss + flugzeitZiel` |
| `vorhalt` | as in the `schuss` event, `bild` here around the line to the reference head |
| `bezug` | reference: what `a`/`b`/`c` are measured against: `koerper` / `koerper-nach-hindernis` (body hit / body hit after an obstacle; head at the first impact), `durchgang` / `durchgang-nach-hindernis` (flew past / after an obstacle; head at the pass time), `einschlag` (impact before or up to 1.5 m behind the target, head at impact), `einschlag-hinten` (impact behind) / `letzter-ort` (last location) (no pass-through found, uncertain) |
| `pz` | the point chosen this way |
| `a`, `b`, `c` | deviation from `pz` in cm [horizontal + = right, vertical + = up] in the image plane of the shooter, converted to target depth (angle × distance): `a` against the head at the reference time, `b` against the head at the shot, `c` = `a` minus applied lead (= where the bullet would have landed without lead) |
| `linie` | where the line of fire WITHOUT spread passes the head at the shot at target depth (cm); contains drop compensation and lead |
| `streu` | share of the weapon spread (`kdir` against `sd`) at target depth (cm) |
| `kopfWeg` | head movement shot → reference time (cm, world) |
| `vorZiel`, `abstandZiel`, `durchlaessig` | only with an impact: first impact this many m before the target depth (along the line, + = before), distance to the nearer of head/torso center (m), 1 = soft/penetrable material (grass, WoodThin, Chainfence, fabric, cardboard, glass, grating) |
| `treffer`, `zone`, `zielGetroffen` | body hit in the chain, zone (`Kopf` (head)/`Rumpf` (torso)/`Becken` (pelvis)/`Beine` (legs)/`Arme` (arms)), victim = target |

### Log line `IMPACT` (with "Diagnostics to log")

```
[Zielhilfe] IMPACT t=<Time.time> shot=<nr> | point x,y,z | <collider> [<Material>, <BulletState>, layer <Layer>(, deflection d with chance p)] (body <type> on target|on other) | flight time s
  | target <name> (<source>) <m> m, hit <zone> [(other)]|miss | target point x,y,z | reference <bezug>
  | (a) head now horizontal ± vertical ± cm | (b) head at shot … | (c) without lead … | line …, spread …
  | head moved cm (vertical ±), stance S->E, speed m/s | lead horizontal ± vertical ± cm, drop cm | x m before the target, y m from the target (PERMEABLE: …) | follow-up n: …
```

Without an impact: `no impact (<grund>)`, "point" is then the pass-through point or the last location.
Since the same build the `SHOT` line ends with `| shot=<nr> | lead horizontal/vertical cm, flight time | speed
smoothed horizontal … m/s (magnitude), instantaneous horizontal … | drop compensation cm`. The old line
`EINSCHLAG t=… bild=…` (environment only) is gone; the `einschlag` event of the recording remains.

## Performance

The diagnostics line ("Diagnostics to log") shows `recording … ms/frame` (moving average),
compressed and raw MB as well as lost blocks (queue full).
Rough size: about 25 MB raw and 4 MB compressed per minute of fighting at 144 FPS, with a target in every frame
and 7 further opponents.
