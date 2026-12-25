# Zielhilfe: all settings

Everything in the F12 menu besides **0 Quick Setup**, which is explained in the [README](../README.md). Tick "Show all settings" there to see these sections.

Values were taken from the source. Entry names are shown exactly as in the F12 menu.

## 1 General

The master switch "Enabled" now lives in "0 Quick Setup".

| Entry | Meaning | Default | Range |
|---|---|---|---|
| Hotkey | Key or mouse button for hold/toggle activation. | LeftAlt | any KeyCode |

## 1b Soft Aim (mouse) (main section)

| Entry | Meaning | Default | Range |
|---|---|---|---|
| Assist type | Mode: SoftAimMouse, LegacySoftAim, LegacyLockOn. | SoftAimMouse | enum |
| When active | When active: Always (always), HoldKey (hold key), ToggleKey (toggle). Always is harmless since nothing happens without mouse movement. | Always | enum |
| Only when aiming down sights (ADS) | Only when aiming down sights. Off = also from the hip (calculated with the weapon's bullet direction, not the camera). | off | on/off |
| Choose zone by armor | Choose the hit zone by armor and enemy facing (see the README). Off = fixed body part from "9 Legacy Modes - Target". | on | on/off |
| Allowed zone: Head | Allow pulling onto the head. | on | on/off |
| Allowed zone: Torso | Allow pulling onto the torso. | on | on/off |
| Allowed zone: Pelvis | Allow pelvis. Off = pelvis only as fallback. | off | on/off |
| Allowed zone: Legs | Allow legs. Off = legs only as last fallback. | off | on/off |
| Enemies only | Only enemies according to the game's own hostility logic. "3 Exclusions" applies additionally. | on | on/off |
| Recoil compensation horizontal (%) | Subtracts newly added sideways weapon recoil from your mouse movement while firing, independent of any target. 0 = off (you probably already pull against recoil; both together would over-correct). | 0 | 0-100 |
| Recoil compensation vertical (%) | Same for the vertical component. | 0 | 0-100 |
| Radius type | How the capture radius is specified: Meters (distance at the enemy, converted by distance) or Degrees (fixed angle). | Meters | enum |
| Radius in meters from zone edge | Capture radius in metres beyond the zone edge (Meters mode). | 0.75 | 0.05-5 |
| Maximum radius (degrees) | Upper angle limit for close range (Meters mode). | 12 | 1-30 |
| Minimum radius (degrees) | Lower angle limit for long range (Meters mode). | 1 | 0.05-5 |
| Radius in degrees | Fixed radius angle (Degrees mode), measured from the zone edge. | 3 | 0.2-15 |
| Pull strength (weight) | Weight w of the pull toward the target inside the radius. 0 = off, 1 = movement points fully at the target. | 0.5 | 0-1 |
| Friction | Friction on movement across/away from the target inside the radius. 0 = off. | 0.3 | 0-1 |
| Maximum correction (degrees per second) | Cap for attraction plus friction, in degrees per second. | 120 | 1-600 |
| Hold without mouse (magnet), maximum degrees per second | Magnet strength: pulls the bullet line back to the aim point even when the mouse is still. 0 = off. | 10 | 0-60 |
| Magnet pull time in seconds | How fast the magnet removes a remainder (about two thirds gone after this time). Smaller = firmer. | 0.05 | 0.02-1 |
| Magnet yields to own mouse above x degrees per second (screen) | Above this own on-screen turn rate the magnet no longer holds against your movement. 0 = off. | 10 | 0-100 |
| Free movement inside hit zone | While the predicted impact is inside the desired zone (minus the margin), pull, friction and magnet do not act against your own movement; the magnet holds your own chosen point against recoil and sway. Fades back in towards the edge. | on | on/off |
| Free zone inner margin (%) | Safety margin of the free zone, in percent of the zone width (at least 2 cm). Larger = smaller free core, more centring of tremor. | 15 | 0-45 |
| Target tracking share | Share of the follow-through (target line turn rate minus your own turn rate). 0 = off. | 0.7 | 0-1 |
| Target tracking maximum degrees per second | Cap for the follow-through. | 60 | 0-200 |
| Tracking: do not count assist rotation as own | Do not count the rotation made by the assist itself as your own when comparing turn rates (so it can follow walking enemies at full speed). | on | on/off |
| Capture boost duration (s) | Duration of the capture boost after the bullet line enters the capture area. | 0.3 | 0-1 |
| Capture boost maximum degrees per second | Magnet cap during the boost. 0 = off. | 40 | 0-150 |
| Divide caps by zoom | Divide boost, follow-through and attraction caps by the scope magnification. The magnet itself is not divided. | on | on/off |
| Release after travel (degrees) | If you move the mouse this far (summed) away from the wanted zone, magnet, follow-through and boost switch off until the sum halves. 0 = off. | 2 | 0-10 |
| Re-engage after release (s) | After a release by your own movement, re-engage once the mouse has been calm for this long. 0 = off. | 0.06 | 0-0.5 |

## 1c to 1h Class ... (per weapon class)

Sections: "1c Class Pistol", "1d Class SMG", "1e Class Assault Rifle and Carbine", "1f Class DMR and Sniper", "1g Class Shotgun", "1h Class Machine Gun". Each has the same entries; the class values replace the general values from "1b" only when "Use own values instead of general" is on.

| Entry | Meaning | Default (all classes unless noted) | Range |
|---|---|---|---|
| Use own values instead of general | Use this class's own values instead of "1b". | off; **on** for DMR/sniper and shotgun | on/off |
| Radius in meters from zone edge | As in 1b. | 0.75 (DMR/sniper 0.5, shotgun 1.0) | 0.05-5 |
| Pull strength (weight) | As in 1b. | 0.5 | 0-1 |
| Friction | As in 1b. | 0.3 (DMR/sniper 0.4) | 0-1 |
| Hold without mouse (magnet), maximum degrees per second | As in 1b. | 10 | 0-60 |
| Magnet pull time in seconds | As in 1b. | 0.05 | 0.02-1 |
| Target tracking share | As in 1b. | 0.7 | 0-1 |
| Target tracking maximum degrees per second | As in 1b. | 60 | 0-200 |
| Capture boost duration (s) | As in 1b. | 0.3 | 0-1 |
| Capture boost maximum degrees per second | As in 1b. | 40 | 0-150 |

## 2 Target (targeting)

| Entry | Meaning | Default | Range |
|---|---|---|---|
| Range in meters | Enemies farther away are ignored. | 930 | 10-1500 |
| Body part | Preferred body part: Head, Chest, Pelvis, Legs. With armor-based zone choice it only determines the point where visibility is checked. | Head | enum |
| Head hitbox | Which head box to aim at: Visible (first free box), HeadCenter, Face, Jaw, Skull. | Visible | enum |
| Height within head box | Aim height inside the box (0 bottom, 0.5 middle, 1 top), scaled to the box's real height. | 0.72 | 0-1 |
| Fall back to chest when head is covered | Aim at the chest when no head box is free (only without armor-based zone choice). | on | on/off |
| Clear line of sight only | Skip enemies behind walls. | on | on/off |
| Only visible targets (cover blocks even if penetrable) | Visibility is optical: any opaque obstacle hides an enemy even if your round would penetrate it. See-through: clear glass (not frosted), broken glass, chain-link fence, grates, open windows, low grass; foliage by depth. At least one of head, chest or pelvis must be visible. Also used by the AFK guard (fires only at visible enemies) and the ESP. Off = penetrable cover counts as clear. | on | on/off |
| Ignore shoot-through obstacles | Glass, mesh, grates etc. do not count as obstacles (game's material/penetration data). Tall grass only when "Bushes and foliage block aim assist" is off. | on | on/off |
| Shoot-through from probability | Only when "Only visible targets" is off. Probability above which other materials count as passable for your loaded cartridge. | 0.5 | 0-1 |
| Check only layers bullets travel on | Check only physics layers bullets use for the line of sight. | on | on/off |
| Bushes and foliage block aim assist | An enemy hidden behind or inside a bush, tree crown or tall grass counts as covered, although a bullet would pass. Uses the game's own foliage layer (the one bots use for their vision). Low grass never blocks. At least one of head, chest or pelvis must be clearly visible. | on | on/off |
| Foliage depth that hides (m) | How much foliage the line to a body point may cross before it counts as covered. Bots stop seeing through foliage at 0.4-0.8 m. | 0.3 | 0-2 |
| Target switch margin (pixels) | A different enemy must be better by this many pixels before the target switches. 0 = always the nearest. | 40 | 0-300 |

## 3 Exclusions (who to skip)

| Entry | Meaning | Default |
|---|---|---|
| Scavs | Ignore scavs. | off |
| PMCs | Ignore PMCs. | off |
| Bosses and guards | Ignore bosses and guards. | off |

## 5 Lead (lead and bullet drop)

| Entry | Meaning | Default | Range |
|---|---|---|---|
| Compensate bullet drop | Compensate bullet drop against the sight's zero distance. | on | on/off |
| Enabled | Lead on/off. Off = always aim directly at the target. | on | on/off |
| Factor | Multiplier on the computed flight time (1 = unchanged). Raise it if you shoot behind. | 1 | 0-3 |
| Maximum (meters) | Cap on the lead distance. | 4 | 0.5-20 |
| Only above (m/s) | Minimum enemy speed for lead. | 1.2 | 0-5 |
| Smoothing (seconds) | Averaging time for the enemy's measured velocity. | 0.15 | 0.02-1 |
| Minimum smoothing (seconds) | Lower bound for the smoothing, independent of flight time. | 0.06 | 0-0.5 |
| Compensate frame delay (frames) | Compensate your own frame delay by leading this many frames. 0 = off. | 1 | 0-3 |
| Horizontal movement only | Ignore vertical motion (walking bob). | on | on/off |
| Reduce on direction change | Reduce the lead when the enemy turns sharply. 0 = off, 1 = lead vanishes on a hard turn. | 0.7 | 0-1 |

## 6 ESP (enemy overlay, off by default)

The on/off switch "Enemy ESP" now lives in "0 Quick Setup".

| Entry | Meaning | Default | Range |
|---|---|---|---|
| Toggle hotkey | Toggles "Enemy ESP" (in "0 Quick Setup") during the raid. None = no hotkey. | Insert | any KeyCode |
| Maximum distance (m) | Enemies farther away are not drawn. | 300 | 10-1500 |
| Hostile enemies only | Only bots hostile to you (same logic as the aim assist). Off = every living bot. | on | on/off |
| Only while the aim assist is active | Draw only while the aim assist is active (e.g. hotkey held with HoldKey). | off | on/off |
| Draw while aiming through a scope | Draw even through magnifying scopes (positions will not match the lens image). | off | on/off |
| Visibility checks per second | Line-of-sight re-check rate per enemy. 0 = never check (all count as visible). | 8 | 0-30 |
| Show: PMC USEC / PMC BEAR / Scav / Boss / Guard / Follower / Raider / Rogue / Cultist / Other | One switch per enemy type. | all on | on/off |

## 6b ESP Appearance

| Entry | Meaning | Default | Range |
|---|---|---|---|
| Draw style | Box, CornerBox or Marker. | CornerBox | enum |
| Show type label | Type text above the box. | on | on/off |
| Show boss names | Bosses show their name instead of the type. | on | on/off |
| Show distance | Distance in meters below the box. | on | on/off |
| Show health bar | Vertical health bar left of the box. | on | on/off |
| Show head dot | Small dot on the head. | off | on/off |
| Draw occluded enemies | Off = only enemies in line of sight are drawn. | on | on/off |
| Opacity when visible | Opacity for enemies in line of sight. | 1 | 0.05-1 |
| Opacity when occluded | Opacity for enemies behind cover. | 0.45 | 0.05-1 |
| Simplify beyond (m) | Farther enemies get only a marker and the distance. 0 = never. | 150 | 0-1500 |
| Label size (% of screen height) | Font size relative to the screen height. | 1.5 | 0.8-4 |
| Line thickness (pixels at 1080p) | Scaled with the screen height. | 1.5 | 1-6 |
| Marker size (% of screen height) | Size of the small marker / head dot. | 0.9 | 0.3-3 |
| Color: PMC USEC / PMC BEAR / Scav / Boss / Guard / Follower / Raider / Rogue / Cultist / Other | One colour per enemy type. | blue / red / yellow / magenta / orange / cyan / violet / lime / grey | colour |

## 7 AFK Guard (automatic defense, only after pressing its key)

Only "Toggle hotkey" is shown while "Show all settings" is off.

| Entry | Meaning | Default | Range |
|---|---|---|---|
| Toggle hotkey | Press once in a raid to switch the guard on, again to switch it off (the only off switch besides death/raid end). None = disabled. | Pause | any KeyCode |
| Range (m) | Hostile bots closer than this are engaged even if they have not attacked you. | 25 | 5-150 |
| Remember attacker (s) | How long someone who hit you or shot close past you stays an attacker. | 30 | 0-300 |
| Keep target while hidden (s) | The current target is kept this long after the line of fire is blocked; only then another target is chosen. | 0.75 | 0-3 |
| Max turn rate (deg/s) | How fast the view may turn towards a target. | 360 | 30-1080 |
| Aim tolerance (cm) | Fires only while the bullet line is this close to the aim point (at the target's distance). A full-auto burst stops when it drifts off more than 3x this (at least 1.5 degrees). | 10 | 2-50 |
| Burst length (s) | Full-auto/burst weapons: trigger time per burst. | 0.3 | 0.05-2 |
| Burst pause (s) | Pause after a burst, or between two single shots. | 0.25 | 0.05-2 |
| Aim down sights | Aim down sights while engaging. | on | on/off |
| Auto reload | Reload by itself when empty (like the reload key). Off = only a notice. | on | on/off |
| Show notice | Game notifications and the status line at the top of the screen. | on | on/off |

## 8 Diagnostics (diagnostics, off by default)

| Entry | Meaning | Default | Range |
|---|---|---|---|
| Diagnostics to log | Writes diagnostic lines to the BepInEx log (plus a shot line and hit line per own shot and impact analysis lines in Soft Aim). For troubleshooting only. | off | on/off |
| Diagnostics interval in seconds | Interval of the diagnostic line; 0 = every frame (the log grows fast). | 1 | 0-5 |
| Combat recording | Records every engagement frame by frame to disk (see below). | off | on/off |
| Recording limit per raid (MB) | Size cap per raid. | 200 | 10-5000 |
| Recording: keep only the last x raids | Older raid folders are deleted when a new raid starts. | 20 | 1-500 |
| Fight starts when an enemy sees you, up to x meters | Distance up to which an enemy that has you as a target and sees you starts an engagement. | 150 | 10-1000 |

## 9 Legacy Modes (legacy modes, only visible with "Advanced settings")

Used only when "Assist type" is LegacySoftAim or LegacyLockOn (except where noted).

| Section | Entry | Meaning | Default | Range |
|---|---|---|---|---|
| 9 Legacy Modes - General | When it pulls | HoldKey / ToggleKey / Always. | HoldKey | enum |
| 9 Legacy Modes - Target | Field of view (pixels) | Max. distance of an enemy from screen centre in pixels. | 61 | 10-600 |
| 9 Legacy Modes - Target | Field of view (degrees) | Same as an angle (zoom independent, preferred). 0 = use pixels. | 3 | 0-30 |
| 9 Legacy Modes - Target | Aim angle from fire point instead of camera | Compute the aim angle from the fire point instead of the camera. | on | on/off |
| 9 Legacy Modes - Movement | Pull speed | Pull speed toward the target (1/s, frame-rate independent). | 60 | 2-200 |
| 9 Legacy Modes - Movement | Soft aim maximum degrees per second | Cap in LegacySoftAim. | 80 | 10-600 |
| 9 Legacy Modes - Movement | Dead zone (degrees) | No further correction below this deviation. | 0.05 | 0-1 |
| 9 Legacy Modes - Movement | Own mouse has priority | Assist lets go when you turn fast. | on | on/off |
| 9 Legacy Modes - Movement | Priority above x degrees per second | Own turn rate that triggers the release. | 50 | 5-400 |
| 9 Legacy Modes - Movement | Then do not pull for x seconds | Time the assist stays off after your last turn. | 0.25 | 0-2 |
| 9 Legacy Modes - Movement | Track moving targets | Follow-through strength (1 = lag fully removed). | 1 | 0-1.5 |
| 9 Legacy Modes - Movement | Tracking smoothing (seconds) | Averaging time of the measured turn rate. | 0.08 | 0.02-0.5 |
| 9 Legacy Modes - Movement | Target tracking maximum degrees per second | Safety cap for the follow-through. | 150 | 10-400 |
| 9 Legacy Modes - Recoil | Compensate recoil | Shift the view so the muzzle (not the camera) points at the target; ADS only. 1 = full. | 0.8 | 0-1 |
| 9 Legacy Modes - Recoil | Smoothing (seconds) | Smoothing of weapon animation jitter. | 0.04 | 0.005-0.3 |
| 9 Legacy Modes - Recoil | Correct muzzle | Measure where the muzzle really points and regulate the remainder away (closed loop). | on | on/off |
| 9 Legacy Modes - Recoil | Correction speed | Speed of that regulation (1/s). | 6 | 0-30 |
| 9 Legacy Modes - Recoil | Correction maximum (degrees) | Cap of the accumulated correction. | 2 | 0.1-8 |
| 9 Legacy Modes - Recoil | Maximum (degrees) | Safety cap of the recoil compensation. | 3 | 0.5-10 |
| 9 Legacy Modes - Recoil | Compensate from hip | Hip-fire offset compensation (0 = none, 1 = full). | 1 | 0-1 |
| 9 Legacy Modes - Recoil | Hip maximum (degrees) | Cap for hip compensation; if the offset exceeds twice this, nothing is compensated. | 8 | 0-20 |
