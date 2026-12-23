// ---------------------------------------------------------------
//  "7 AFK Guard" (since 1.4.0) - the emergency pause ("quick bathroom break").
//
//  One key (default Pause/Break) switches the guard on and off again.
//  While it is running, the player stays where they are (the guard
//  does not move them) and defends themselves:
//
//    a) whoever HITS me (BodyPartCollider.ApplyHit, TrefferAbgriff) or
//       shoots CLOSELY PAST me (bullet spawn InitiateShot, KugelAbgriff:
//       trajectory passes within 1.2 m of the chest) counts as an
//       attacker for a while - no matter whether classed as hostile or
//       excluded in "3 Exclusions"; after all, they did shoot,
//    b) every hostile, living bot within range (25 m) with a
//       clear line of fire - hostile by the same game logic as the
//       aim assist (Spielzugriff.IstFeind) and with the exclusions from "3".
//
//  Priority: attackers before all others, within a group the closest one.
//  The target is STICKY (since 1.4.1, AfkVorrang): it stays as long as it lives and
//  (is an attacker or is in range); an attacker is never swapped for a
//  non-attacker. It only counts as lost once the line of fire has been
//  blocked for longer than "Keep target while hidden". It only switches when
//  a NEW attacker shows up (while the target is not one) or another
//  one in the same group is much closer (less than half the distance).
//
//  Aiming: the same point as with the aim assist (MainPlugin.PunktWaehlen:
//  zone by armor or a clear head box, then Zielpunkt.MitVorhalt with
//  lead and bullet drop for the LINE OF FIRE). Turning is done via
//  Player.Rotation as in the old hold mode, but capped (deg/s).
//  Measurement uses the real line of fire (Rueckstoss.Schusslinie, after
//  AdjustShotVectors) - the difference between weapon and view (hip, zeroing,
//  recoil) is smoothed and compensated out.
//
//  Firing: Player.FirearmController.SetTriggerPressed - the same call
//  that your own mouse button triggers (FirearmHandsInputTranslator,
//  ECommand.ToggleShooting/EndShooting). Full auto in bursts,
//  otherwise single shots (Feuerstoss). Only when the line of fire is close
//  enough to the point. Empty magazine: reload via exactly the path of the
//  R key (FirearmHandsInputTranslator.Reload), otherwise a notice.
//
//  The trigger is released on switching off, without a target, on death,
//  raid end, pause (time stands still) and as soon as a menu/inventory is open.
//  Death and raid end switch the guard off completely.
//
//  Clear line of fire (since 1.4.3, raid 08.11.: 86 of 121 shots hit
//  an obstacle first, only 5 of those then hit the target):
//    - the TRAJECTORY is checked, not the straight ray to the point: up to the
//      lead point (point + lead) and with the arc the bullet flies above
//      the straight line (drop compensation, AfkBahn). Previously the lead
//      (up to 1.5 m at 230 m) was outside the check - the bullet flew into the
//      tram that the test ray passed by 0.7-1.4 m;
//    - only see-through things count as clear (Durchschuss.Durchlaessig with
//      nurDurchsichtig): cars, trash cans, wooden walls no longer do;
//    - since 1.4.7 additionally: the target must be visible to the EYE
//      (Zielpunkt.Sichtlinie in the normal call, Durchschuss.NurOptisch) - "The
//      aim assist should not shoot through covering obstacles". So tarp,
//      cloth, cardboard also block, even if the bullet would get through;
//    - the fire release really is "Aim tolerance (cm)" at the target - the old
//      lower limit of 0.05 degrees turned that into 21 cm at 240 m.
//
//  The pure logic (priority, burst, trajectory) does not depend on Unity - the
//  offline test (Zielhilfe-QuickSetupTest/) calls it via reflection.
// ---------------------------------------------------------------
using System;
using System.Collections.Generic;
using BepInEx.Configuration;
using EFT;
using EFT.Communications;
using EFT.InventoryLogic;
using EFT.UI.Screens;
using UnityEngine;

namespace Zielhilfe
{
	internal static class AfkEinstellungen
	{
		public const string Sektion = "7 AFK Guard";

		public static ConfigEntry<KeyCode> Taste;

		public static ConfigEntry<float> Reichweite;

		public static ConfigEntry<float> Merken;

		public static ConfigEntry<float> Haltezeit;

		public static ConfigEntry<float> Drehrate;

		public static ConfigEntry<float> Toleranz;

		public static ConfigEntry<float> Stoss;

		public static ConfigEntry<float> Pause;

		public static ConfigEntry<bool> Anvisieren;

		public static ConfigEntry<bool> Nachladen;

		public static ConfigEntry<bool> Hinweise;

		private static ConfigDescription D(string text, int platz, AcceptableValueBase werte = null)
		{
			return new ConfigDescription(text, werte, new ConfigurationManagerAttributes { Order = platz });
		}

		public static void Anlegen(ConfigFile c)
		{
			string s = Sektion;
			Taste = Eintrag.B(c, s, "Toggle hotkey", KeyCode.Pause, D(
				"Emergency break (\"AFK guard\"): press once in a raid to switch it ON, press again to switch it OFF. "
				+ "This key is the only off switch (it also turns off when you die or the raid ends).\n"
				+ "While ON you stay where you are and the mod defends you on its own: it shoots back at "
				+ "anyone who hit you or shot close past you, and at every hostile bot that comes within "
				+ "\"Range\" with a clear line of fire. Attackers first, then the nearest.\n"
				+ "Default Pause (Pause/Break key) - not used by the game or by the other installed mods. "
				+ "None = disabled. Single player against bots only.", 100));
			Reichweite = Eintrag.B(c, s, "Range (m)", 25f, D(
				"Hostile bots closer than this are engaged even if they have not attacked you yet. "
				+ "Attackers (they hit you or shot close past you) are engaged at any distance up to "
				+ "\"2 Target / Range in meters\". Exclusions from \"3 Exclusions\" apply here, not to attackers.",
				90, new AcceptableValueRange<float>(5f, 150f)));
			Merken = Eintrag.B(c, s, "Remember attacker (s)", 30f, D(
				"How long someone who hit you or shot close past you stays an attacker. "
				+ "Hits are remembered even while the guard is off, so switching it on right after "
				+ "being shot still knows the shooter.",
				80, new AcceptableValueRange<float>(0f, 300f)));
			Haltezeit = Eintrag.B(c, s, "Keep target while hidden (s)", 0.75f, D(
				"The current target is kept as long as it lives and is an attacker or within range - even if "
				+ "it ducks behind cover for a moment. Only after the line of fire has been blocked this long "
				+ "the guard looks for another target. An attacker is never swapped for a non-attacker while "
				+ "it is still shootable.",
				75, new AcceptableValueRange<float>(0f, 3f)));
			Drehrate = Eintrag.B(c, s, "Max turn rate (deg/s)", 360f, D(
				"How fast the view may turn towards a target. Lower = smoother, but slower on the first shot.",
				70, new AcceptableValueRange<float>(30f, 1080f)));
			Toleranz = Eintrag.B(c, s, "Aim tolerance (cm)", 10f, D(
				"Fires only while the real bullet line (including lead and bullet drop) is closer than this "
				+ "to the chosen point on the target, measured at the target's distance. "
				+ "A head is about 20 cm wide. A full-auto burst is cut short when the line drifts off "
				+ "more than three times this (at least 1.5 degrees).",
				60, new AcceptableValueRange<float>(2f, 50f)));
			Stoss = Eintrag.B(c, s, "Burst length (s)", 0.3f, D(
				"Full-auto weapons: how long the trigger is held per burst. Semi-auto/single-shot weapons fire "
				+ "single shots instead.",
				50, new AcceptableValueRange<float>(0.05f, 2f)));
			Pause = Eintrag.B(c, s, "Burst pause (s)", 0.25f, D(
				"Pause after a burst (full-auto) or between two single shots (semi-auto), so the weapon "
				+ "settles again.",
				40, new AcceptableValueRange<float>(0.05f, 2f)));
			Anvisieren = Eintrag.B(c, s, "Aim down sights", true, D(
				"On = aims down sights while engaging (more accurate) and lowers the weapon again "
				+ "3 seconds after the last target. Off = shoots from the hip.", 30));
			Nachladen = Eintrag.B(c, s, "Auto reload", true, D(
				"On = reloads by itself when the weapon is empty, exactly like pressing the reload key "
				+ "(takes a magazine from your rig/pockets). If nothing can be loaded it stops shooting "
				+ "and shows \"out of ammo\". Off = only shows the notice.", 20));
			Hinweise = Eintrag.B(c, s, "Show notice", true, D(
				"On = game notification when the guard switches on/off or needs you (out of ammo, "
				+ "malfunction, no firearm), plus a small status line at the top of the screen while it is on. "
				+ "The BepInEx log gets a line either way.", 10));
		}
	}

	/// <summary>
	/// Target selection of the AFK guard, without Unity (offline test): only clear candidates
	/// qualify as a NEW target, attackers before all others, within the
	/// group the closest one. The previous target is sticky:
	///   - it stays as long as it is clear OR (aktuellGehalten) has not yet been
	///     covered for long enough;
	///   - a non-attacker gives way to a NEW attacker; an attacker never
	///     gives way to a non-attacker;
	///   - within the same group it only switches if the best
	///     candidate is closer than wechselAnteil x distance of the previous one.
	/// </summary>
	internal static class AfkVorrang
	{
		/// <param name="aktuell">Index of the previous target or -1 (frei[aktuell] == false is allowed).</param>
		/// <param name="wechselAnteil">e.g. 0.5: only swapped below half the distance.</param>
		/// <param name="aktuellGehalten">The previous target is not clear, but still within the hold time.</param>
		/// <returns>Index of the target or -1.</returns>
		internal static int Waehle(bool[] angreifer, float[] abstand, bool[] frei, int anzahl, int aktuell, float wechselAnteil, bool aktuellGehalten)
		{
			int best = -1;
			for (int i = 0; i < anzahl; i++)
			{
				if (!frei[i])
				{
					continue;
				}
				if (best < 0
					|| (angreifer[i] && !angreifer[best])
					|| (angreifer[i] == angreifer[best] && abstand[i] < abstand[best]))
				{
					best = i;
				}
			}
			bool hat = aktuell >= 0 && aktuell < anzahl;
			if (hat && (frei[aktuell] || aktuellGehalten))
			{
				if (best < 0 || best == aktuell)
				{
					return aktuell;
				}
				if (!angreifer[aktuell] && angreifer[best])
				{
					// New attacker: takes precedence.
					return best;
				}
				if (angreifer[aktuell] == angreifer[best] && abstand[best] < wechselAnteil * abstand[aktuell])
				{
					// Same group, but the other one is much closer.
					return best;
				}
				return aktuell;
			}
			return best;
		}
	}

	/// <summary>
	/// Timed trigger, without Unity (offline test). One step per frame; returns
	/// whether the trigger should be pressed now.
	///   Full auto: press when ready and the pause is over; hold until
	///             the burst length is reached or it is aborted.
	///   Otherwise: press briefly (EinzelDruck), then release for at least the
	///             pause - every new actuation is one shot.
	/// </summary>
	internal sealed class Feuerstoss
	{
		internal const float EinzelDruck = 0.05f;

		internal bool Gedrueckt;

		internal float Zeit = 999f;

		internal int Stoesse;

		internal void Zuruecksetzen()
		{
			Gedrueckt = false;
			Zeit = 999f;
		}

		/// <summary>Released from outside (target gone, menu ...): the pause counts from now.</summary>
		internal void Losgelassen()
		{
			if (Gedrueckt)
			{
				Gedrueckt = false;
				Zeit = 0f;
			}
		}

		/// <param name="bereit">Line of fire within tolerance, weapon ready, ammo available.</param>
		/// <param name="abbrechen">Target gone, weapon not ready or line of fire far off.</param>
		internal bool Schritt(float dt, bool bereit, bool abbrechen, bool vollauto, float stoss, float pause)
		{
			Zeit += Math.Max(0f, dt);
			if (Gedrueckt)
			{
				float halten = vollauto ? stoss : EinzelDruck;
				if (abbrechen || Zeit >= halten)
				{
					Gedrueckt = false;
					Zeit = 0f;
				}
			}
			else if (bereit && !abbrechen && Zeit >= pause)
			{
				Gedrueckt = true;
				Zeit = 0f;
				Stoesse++;
			}
			return Gedrueckt;
		}
	}

	/// <summary>
	/// Bullet trajectory for the clearance check, without physics (offline test).
	/// The weapon points at soll = ende + fall upwards (Zielpunkt.MitVorhalt in the
	/// Soft Aim sense: the line of fire carries the whole drop). The bullet falls
	/// roughly quadratically below this line and arrives at ende; compared to the
	/// straight line start -> ende it is higher by fall * (s - s^2) at fraction s
	/// (fall/4 in the middle). So a straight ray to ende misses the arc,
	/// a ray to soll misses the descent at the end - a polyline is checked.
	/// </summary>
	internal static class AfkBahn
	{
		internal const int Stuetzen = 5;

		/// <summary>Fills punkte[0..Stuetzen-1]: start, arc at 1/4, 1/2, 3/4, end.</summary>
		internal static void Punkte(Vector3 start, Vector3 ende, float fall, Vector3[] punkte)
		{
			Vector3 weg = ende - start;
			for (int i = 0; i < Stuetzen; i++)
			{
				float s = i / (float)(Stuetzen - 1);
				Vector3 p = start + weg * s;
				p.y += Mathf.Max(0f, fall) * (s - s * s);
				punkte[i] = p;
			}
			punkte[0] = start;
			punkte[Stuetzen - 1] = ende;
		}

		/// <summary>
		/// Fire release in degrees: tolCm at the target, without the old lower limit of
		/// 0.05 degrees (which allowed more than the configured 10 cm from 115 m on).
		/// </summary>
		internal static float ToleranzGrad(float tolCm, float entfernung)
		{
			return Mathf.Max(0.005f, Mathf.Atan(tolCm * 0.01f / Mathf.Max(0.5f, entfernung)) * 57.29578f);
		}
	}

	internal sealed class AfkWache : MonoBehaviour
	{
		public AfkWache(IntPtr pointer) : base(pointer) { }

		/// <summary>Is the guard running? The normal aim assist then rests (MainPlugin.Update, MausEingabe).</summary>
		public static bool Aktiv;

		// Attacker -> time of the last hit/near miss (Time.time).
		private static readonly Dictionary<Player, float> _angreifer = new Dictionary<Player, float>();

		// For the log: who has already been reported (not on every bullet).
		private static readonly HashSet<Player> _gemeldet = new HashSet<Player>();

		private const float Beinahe = 1.2f;

		// Swap within a group (both attackers / both not) only when the
		// other one is below this distance relative to the current target.
		private const float WechselAnteil = 0.5f;

		private readonly Feuerstoss _stoss = new Feuerstoss();

		private readonly List<Player> _kandidaten = new List<Player>();

		private bool[] _kAngreifer = new bool[32];

		private float[] _kAbstand = new float[32];

		private bool[] _kFrei = new bool[32];

		private Player _ziel;

		private float _naechsteAuswahl;

		private readonly VerlustZaehler _verlust = new VerlustZaehler();

		private Player.FirearmController _abzugAn;

		private bool _adsGesetzt;

		private float _naechsterAds;

		private float _letztesZiel;

		private Vector2 _versatz;

		private bool _versatzHat;

		private float _letzteRate;

		private float _naechstesNachladen;

		private int _nachladeVersuche;

		private string _zustand = "";

		private string _zeile = "";

		private GUIStyle _stil;

		private readonly Vector3[] _bahn = new Vector3[AfkBahn.Stuetzen];

		private bool _warFrei = true;

		private float _naechsteSperrMeldung;

		// ---- Inputs from the Harmony taps ---------------------------

		/// <summary>TrefferAbgriff: I was hit. Also applies while the guard is switched off.</summary>
		public static void Getroffen(Player schuetze)
		{
			Merke(schuetze, "hit you");
		}

		/// <summary>KugelAbgriff: a foreign bullet spawns - does it pass close by me?</summary>
		public static void FremdeKugel(Player.FirearmController fc, Vector3 start, Vector3 richtung)
		{
			Player ich = Spielzugriff.Ich;
			Player schuetze = fc?._player;
			if (ich == null || schuetze == null || Spiel.Gleich(schuetze, ich) || richtung.sqrMagnitude < 0.0001f)
			{
				return;
			}
			Vector3 r = richtung.normalized;
			Vector3 v = Zielpunkt.Koerper(ich) - start;
			float t = Vector3.Dot(v, r);
			if (t <= 0f || t > 1500f)
			{
				return;
			}
			if ((v - r * t).sqrMagnitude <= Beinahe * Beinahe)
			{
				Merke(schuetze, "shot close past you");
			}
		}

		private static void Merke(Player schuetze, string was)
		{
			Player ich = Spielzugriff.Ich;
			if (schuetze == null || ich == null || Spiel.Gleich(schuetze, ich))
			{
				return;
			}
			_angreifer[schuetze] = Time.time;
			if (Aktiv && _gemeldet.Add(schuetze))
			{
				SoftAim.Protokoll?.LogInfo("[Zielhilfe] AFK guard: " + Name(schuetze) + " " + was
					+ $" ({Vector3.Distance(ich.Position, schuetze.Position):0} m) - marked as attacker");
			}
		}

		private static bool IstAngreifer(Player p)
		{
			return _angreifer.TryGetValue(p, out float t) && Time.time - t <= AfkEinstellungen.Merken.Value;
		}

		// ---- Flow ---------------------------------------------------------

		private void Update()
		{
			if (AfkEinstellungen.Taste == null)
			{
				return;
			}
			bool imRaid = Spielzugriff.ImRaid;
			if (!imRaid && _angreifer.Count > 0)
			{
				_angreifer.Clear();
				_gemeldet.Clear();
			}
			KeyCode taste = AfkEinstellungen.Taste.Value;
			if (taste != KeyCode.None && Input.GetKeyDown(taste) && imRaid)
			{
				if (Aktiv)
				{
					Aus("switched off", true);
				}
				else if (!Einstellungen.An.Value)
				{
					Hinweis("AFK guard: Zielhilfe is disabled (\"Enabled\" in 0 Quick Setup).", true);
				}
				else
				{
					Ein();
				}
			}
			if (!Aktiv)
			{
				return;
			}
			try
			{
				if (!Einstellungen.An.Value)
				{
					Aus("Zielhilfe was disabled", true);
					return;
				}
				if (!imRaid)
				{
					Aus("raid ended", false);
					return;
				}
				Player ich = Spielzugriff.Ich;
				if (ich == null || ich.HealthController == null || !ich.HealthController.IsAlive)
				{
					Aus("you died", false);
					return;
				}
				if (Time.deltaTime <= 0f || !KampfBildschirm())
				{
					// Game paused or inventory/menu open: do nothing, but stay on.
					Loslassen();
					Status("paused (menu open)");
					return;
				}
				Schritt(ich, Time.deltaTime);
			}
			catch (Exception ex)
			{
				Loslassen();
				SoftAim.FehlerMelden(ex);
			}
		}

		private void Ein()
		{
			Aktiv = true;
			_ziel = null;
			_naechsteAuswahl = 0f;
			_verlust.Zuruecksetzen();
			_versatzHat = false;
			_letzteRate = 0f;
			_nachladeVersuche = 0;
			_naechstesNachladen = 0f;
			_letztesZiel = Time.time;
			_stoss.Zuruecksetzen();
			_gemeldet.Clear();
			_zustand = "";
			_warFrei = true;
			_naechsteSperrMeldung = 0f;
			Status("watching");
			string taste = AfkEinstellungen.Taste.Value.ToString();
			Hinweis($"AFK guard ON - shoots back at attackers and at enemies within {AfkEinstellungen.Reichweite.Value:0} m. Press {taste} to stop.", false);
			SoftAim.Protokoll?.LogInfo($"[Zielhilfe] AFK guard ON (range {AfkEinstellungen.Reichweite.Value:0} m, "
				+ $"remember attackers {AfkEinstellungen.Merken.Value:0} s, hotkey {taste})");
		}

		private void Aus(string grund, bool melden)
		{
			Loslassen();
			AdsAus();
			Aktiv = false;
			ZonenRuhe.Instanz.Vergessen();
			_ziel = null;
			_zeile = "";
			if (melden || grund == "you died")
			{
				Hinweis("AFK guard OFF (" + grund + ")", false);
			}
			SoftAim.Protokoll?.LogInfo($"[Zielhilfe] AFK guard OFF ({grund}), {_stoss.Stoesse} trigger pulls");
			_stoss.Stoesse = 0;
		}

		private void Schritt(Player ich, float dt)
		{
			Camera kamera = Spielzugriff.Kamera;
			if (kamera == null)
			{
				Loslassen();
				return;
			}
			Zielpunkt.EigeneMerken(ich);
			if (!(ich.HandsController is Player.FirearmController fc) || !(fc.Item is Weapon w))
			{
				Loslassen();
				_ziel = null;
				Zustand("no firearm in hands");
				return;
			}
			if (_abzugAn != null && !Spiel.Gleich(_abzugAn, fc))
			{
				// Weapon switched: safely release the old trigger.
				Loslassen();
			}
			bool bereit = SoftAim.WaffeBereit(ich, out string grund);
			bool leer = Leer(w, fc);
			if (leer)
			{
				Loslassen();
				Nachladen(ich, fc);
			}
			else
			{
				_nachladeVersuche = 0;
				if (!bereit && grund.StartsWith("malfunction"))
				{
					Zustand("weapon malfunction - fix it yourself");
				}
				else if (bereit)
				{
					Zustand("");
				}
			}

			if (_ziel != null && (_ziel.HealthController == null || !_ziel.HealthController.IsAlive))
			{
				_ziel = null;
			}
			if (_ziel == null || Time.time >= _naechsteAuswahl)
			{
				_naechsteAuswahl = Time.time + 0.2f;
				Player neu = Auswaehlen(ich, kamera);
				if (!Spiel.Gleich(neu, _ziel))
				{
					_versatzHat = _versatzHat && neu != null;
					_verlust.Zuruecksetzen();
					if (neu != null)
					{
						SoftAim.Protokoll?.LogInfo($"[Zielhilfe] AFK guard target: {Name(neu)}"
							+ $" at {Vector3.Distance(ich.Position, neu.Position):0} m"
							+ (IstAngreifer(neu) ? " (attacker)" : " (in range)"));
					}
				}
				_ziel = neu;
			}
			if (_ziel == null)
			{
				Loslassen();
				if (Time.time - _letztesZiel > 3f)
				{
					AdsAus();
				}
				Status(leer ? "watching - EMPTY" : "watching");
				return;
			}

			// Point on the target: the same choice as the aim assist. During a
			// burst the zone choice (head/chest) stays fixed - the burst goes
			// to the same point.
			ZonenRuhe.Instanz.Gesperrt = _stoss.Gedrueckt;
			Vector3 punkt = Zielpunkt.Fuer(_ziel);
			MainPlugin.PunktWaehlen(ich, _ziel, kamera, Einstellungen.ZoneNachPanzerung.Value, ref punkt, out _);
			Vector3 start = Zielpunkt.SichtStart(ich, kamera);
			// Soft Aim meaning: the LINE OF FIRE is on the point, so
			// the point carries the whole bullet drop (see MainPlugin.Update).
			// Lead and drop BEFORE the clearance check - what is checked is where the bullet
			// really flies (AfkBahn), not the ray to the point without lead.
			Rueckstoss.AktiverAnteil = 1f;
			Vector3 soll = Zielpunkt.MitVorhalt(ich, _ziel, punkt);
			float fall = Mathf.Max(0f, Zielpunkt.VorhaltFall);
			Vector3 vorhalt = soll - punkt - Vector3.up * fall;
			bool frei = SichtbarUndBahnFrei(start, punkt, vorhalt, fall, _ziel, out string sperre);
			if (!frei)
			{
				Vector3 rumpf = Zielpunkt.Koerper(_ziel);
				if (SichtbarUndBahnFrei(start, rumpf, vorhalt, fall, _ziel, out _))
				{
					punkt = rumpf;
					soll = rumpf + vorhalt + Vector3.up * fall;
					frei = true;
					// Head is blocked: from now on hold the chest until the head has been
					// clear again for a while - do not jump between the two frame by frame.
					ZonenRuhe.Instanz.Erzwinge(_ziel, Time.time);
				}
			}
			// Briefly covered (bot goes behind an edge): the target is kept for up to
			// "Keep target while hidden", the trigger is released meanwhile.
			bool gehalten = _verlust.Schritt(dt, frei, AfkEinstellungen.Haltezeit.Value);
			if (!frei)
			{
				Loslassen();
				if (_warFrei && Time.time >= _naechsteSperrMeldung)
				{
					_naechsteSperrMeldung = Time.time + 2f;
					SoftAim.Protokoll?.LogInfo($"[Zielhilfe] AFK guard: holding fire at {Name(_ziel)}"
						+ $" ({Vector3.Distance(ich.Position, _ziel.Position):0} m) - {sperre}");
				}
				_warFrei = false;
				Status($"{(IstAngreifer(_ziel) ? "attacker" : "enemy")} {Name(_ziel)} - holding fire, "
					+ (sperre.StartsWith("not visible") ? "target not visible" : "flight path blocked"));
				if (!gehalten)
				{
					_ziel = null;
					_naechsteAuswahl = 0f;
				}
				return;
			}
			_warFrei = true;
			_letztesZiel = Time.time;
			float fehler = Zielen(ich, kamera, soll, dt);

			if (AfkEinstellungen.Anvisieren.Value && bereit && !fc.IsAiming && Time.time >= _naechsterAds)
			{
				_naechsterAds = Time.time + 0.5f;
				fc.SetAim(true);
				_adsGesetzt = true;
			}

			float entfernung = Mathf.Max(0.5f, Vector3.Distance(start, soll));
			float tolGrad = AfkBahn.ToleranzGrad(AfkEinstellungen.Toleranz.Value, entfernung);
			float abbruchGrad = Mathf.Max(3f * tolGrad, 1.5f);
			// Hold burst fire mode (burst/doublet) like full auto - the game ends the burst itself.
			Weapon.EFireMode modus = w.SelectedFireMode;
			bool vollauto = modus == Weapon.EFireMode.fullauto || modus == Weapon.EFireMode.burst || modus == Weapon.EFireMode.doublet;
			bool druecken = _stoss.Schritt(dt, bereit && !leer && fehler <= tolGrad, !bereit || leer || fehler > abbruchGrad,
				vollauto, AfkEinstellungen.Stoss.Value, AfkEinstellungen.Pause.Value);
			Abzug(fc, druecken);
			Status($"{(IstAngreifer(_ziel) ? "attacker" : "enemy")} {Name(_ziel)} {Vector3.Distance(ich.Position, _ziel.Position):0} m, off by {fehler:0.0}°"
				+ (druecken ? " - FIRING" : "") + (leer ? " - EMPTY" : ""));
		}

		/// <summary>Rate all candidates and choose by AfkVorrang.</summary>
		private Player Auswaehlen(Player ich, Camera kamera)
		{
			Il2CppSystem.Collections.Generic.List<Player> alle = Spielzugriff.Welt?.AllAlivePlayersList;
			_kandidaten.Clear();
			if (alle == null)
			{
				return null;
			}
			Vector3 start = Zielpunkt.SichtStart(ich, kamera);
			float nah = AfkEinstellungen.Reichweite.Value;
			float fern = Einstellungen.Reichweite.Value;
			bool gehalten = _ziel != null && _verlust.Verloren <= AfkEinstellungen.Haltezeit.Value;
			int aktuell = -1;
			foreach (Player p in alle)
			{
				if (p == null || Spiel.Gleich(p, ich) || p.HealthController == null || !p.HealthController.IsAlive)
				{
					continue;
				}
				bool angreifer = IstAngreifer(p);
				bool istZiel = Spiel.Gleich(p, _ziel);
				float d = Vector3.Distance(ich.Position, p.Position);
				if (angreifer)
				{
					if (d > fern)
					{
						continue;
					}
				}
				else
				{
					// The previous target may move somewhat beyond the range,
					// otherwise it drops out and back in frame by frame at the limit.
					if (d > (istZiel ? nah * 1.1f : nah) || !Spielzugriff.IstFeind(p, ich))
					{
						continue;
					}
					if ((Einstellungen.ScavsAuslassen.Value && Spielzugriff.IstScav(p))
						|| (Einstellungen.PmcsAuslassen.Value && Spielzugriff.IstPmc(p))
						|| (Einstellungen.BosseAuslassen.Value && Spielzugriff.IstBoss(p)))
					{
						continue;
					}
				}
				// Only see-through things count as clear (as in Schritt) - a bot behind
				// a car is not a candidate. Lead/arc are only checked by Schritt.
				// Since 1.4.7 also: visible to the eye (Sichtbar).
				Vector3 fuer = Zielpunkt.Fuer(p), koerper = Zielpunkt.Koerper(p);
				bool frei = (Zielpunkt.Sichtlinie(start, fuer, p, out _, out _, out _, true) && Sichtbar(start, fuer, p, out _))
					|| (Zielpunkt.Sichtlinie(start, koerper, p, out _, out _, out _, true) && Sichtbar(start, koerper, p, out _));
				if (!frei && istZiel && _verlust.Verloren <= 0f)
				{
					// The line of fire to the target was clear in the last frame (Schritt checks
					// the real aim point) - a single miss does not count.
					frei = true;
				}
				if (!frei && !(istZiel && gehalten))
				{
					continue;
				}
				int i = _kandidaten.Count;
				if (i >= _kAbstand.Length)
				{
					Array.Resize(ref _kAngreifer, i * 2);
					Array.Resize(ref _kAbstand, i * 2);
					Array.Resize(ref _kFrei, i * 2);
				}
				_kandidaten.Add(p);
				_kAngreifer[i] = angreifer;
				_kAbstand[i] = d;
				_kFrei[i] = frei;
				if (istZiel)
				{
					aktuell = i;
				}
			}
			int wahl = AfkVorrang.Waehle(_kAngreifer, _kAbstand, _kFrei, _kandidaten.Count, aktuell, WechselAnteil, gehalten);
			return wahl < 0 ? null : _kandidaten[wahl];
		}

		/// <summary>
		/// Since 1.4.7: is the point visible to the eye? Normal call of Sichtlinie =
		/// the same optical rule as aiming/zone choice (foliage, frosted glass, tarp
		/// block). With "Only visible targets" off always true (old behavior).
		/// </summary>
		private static bool Sichtbar(Vector3 start, Vector3 punkt, Player ziel, out string grund)
		{
			grund = "";
			if (!Durchschuss.NurOptisch)
			{
				return true;
			}
			if (Zielpunkt.Sichtlinie(start, punkt, ziel, out grund, out _, out _))
			{
				return true;
			}
			grund = "not visible: " + grund;
			return false;
		}

		/// <summary>First visible (eye), then clear trajectory (bullet) up to point + lead.</summary>
		private bool SichtbarUndBahnFrei(Vector3 start, Vector3 punkt, Vector3 vorhalt, float fall, Player ziel, out string grund)
		{
			if (!Sichtbar(start, punkt, ziel, out grund))
			{
				return false;
			}
			if (BahnFrei(start, punkt + vorhalt, fall, ziel, out grund))
			{
				return true;
			}
			grund = "flight path " + grund;
			return false;
		}

		/// <summary>
		/// Clear trajectory from start to ende (point + lead) with the arc above
		/// the straight line (AfkBahn); only see-through things count as clear.
		/// </summary>
		private bool BahnFrei(Vector3 start, Vector3 ende, float fall, Player ziel, out string grund)
		{
			AfkBahn.Punkte(start, ende, fall, _bahn);
			for (int i = 0; i + 1 < _bahn.Length; i++)
			{
				if (!Zielpunkt.Sichtlinie(_bahn[i], _bahn[i + 1], ziel, out grund, out _, out float abstand, true))
				{
					float vorher = Vector3.Distance(start, _bahn[i]) + abstand;
					grund = $"{grund} ({vorher:0} m out)";
					return false;
				}
			}
			grund = "clear";
			return true;
		}

		/// <summary>
		/// Turns the view direction so that the LINE OF FIRE points at soll.
		/// The offset of weapon versus view (hip, zeroing, recoil) is
		/// subtracted smoothed - the view is turned, not the weapon; this way
		/// the control loop does not oscillate with the weapon lagging behind. Returns
		/// the error of the line of fire BEFORE this turn in degrees.
		/// </summary>
		private float Zielen(Player ich, Camera kamera, Vector3 soll, float dt)
		{
			if (!Rueckstoss.Schusslinie(ich, out Vector3 start, out Vector3 richtung))
			{
				if (kamera == null)
				{
					return 180f;
				}
				start = kamera.transform.position;
				richtung = kamera.transform.forward;
			}
			Vector3 weg = soll - start;
			if (weg.sqrMagnitude < 0.0001f)
			{
				return 0f;
			}
			Vector3 wunsch = weg.normalized;
			float fehler = Vector3.Angle(richtung, wunsch);
			Vector2 rot = ich.Rotation;
			Vector2 ist = new Vector2(Mathf.DeltaAngle(rot.x, Rueckstoss.Gieren(richtung)),
									  Mathf.DeltaAngle(rot.y, Rueckstoss.Nicken(richtung)));
			if (!_versatzHat)
			{
				_versatz = ist;
				_versatzHat = true;
			}
			else if (_letzteRate < 90f)
			{
				// Only correct while the view is calm: during a fast swing the
				// weapon lags behind, that is not a lasting offset.
				_versatz = Vector2.Lerp(_versatz, ist, 1f - Mathf.Exp(-dt / 0.15f));
			}
			_versatz.x = Mathf.Clamp(_versatz.x, -15f, 15f);
			_versatz.y = Mathf.Clamp(_versatz.y, -15f, 15f);
			float zielG = Rueckstoss.Gieren(wunsch) - _versatz.x;
			float zielN = Rueckstoss.Nicken(wunsch) - _versatz.y;
			Vector2 d = new Vector2(Mathf.DeltaAngle(rot.x, zielG), Mathf.DeltaAngle(rot.y, zielN));
			Vector2 schritt = d * (1f - Mathf.Exp(-dt * 20f));
			float max = AfkEinstellungen.Drehrate.Value * dt;
			if (schritt.magnitude > max)
			{
				schritt = schritt.normalized * max;
			}
			_letzteRate = (dt > 0.0001f) ? schritt.magnitude / dt : 0f;
			ich.Rotation = rot + schritt;
			return fehler;
		}

		private void Abzug(Player.FirearmController fc, bool an)
		{
			if (!an)
			{
				Loslassen();
				return;
			}
			if (Spiel.Gleich(_abzugAn, fc))
			{
				return;
			}
			fc.SetTriggerPressed(true);
			_abzugAn = fc;
		}

		/// <summary>Release the trigger if the guard has pressed it. Always safe to call.</summary>
		private void Loslassen()
		{
			_stoss.Losgelassen();
			if (_abzugAn == null)
			{
				return;
			}
			try
			{
				_abzugAn.SetTriggerPressed(false);
			}
			catch
			{
				// Controller already destroyed (weapon switch, death) - then there is nothing left to press.
			}
			_abzugAn = null;
		}

		private void AdsAus()
		{
			if (!_adsGesetzt)
			{
				return;
			}
			_adsGesetzt = false;
			try
			{
				if (Spielzugriff.Ich?.HandsController is Player.FirearmController fc && fc.IsAiming)
				{
					fc.SetAim(false);
				}
			}
			catch
			{
			}
		}

		/// <summary>
		/// No shot left in the weapon? With a chamber: the chamber is empty and the
		/// weapon is at rest (Idling). In the middle of firing/cycling the chamber is briefly empty
		/// (casing out, next round coming) - then only the magazine counts.
		/// Without a chamber (cylinder): the magazine.
		/// </summary>
		private static bool Leer(Weapon w, Player.FirearmController fc)
		{
			int magazin = w.GetCurrentMagazineCount();
			if (!w.HasChambers)
			{
				return magazin == 0;
			}
			if (w.ChamberAmmoCount > 0)
			{
				return false;
			}
			return (fc.CurrentOperation is Player.FirearmController.Idling) || magazin == 0;
		}

		/// <summary>
		/// Reload via the same path as the R key. If an operation is already
		/// running (e.g. the reload itself), it waits. If the weapon stays
		/// empty after two attempts, there is nothing left to load.
		/// </summary>
		private void Nachladen(Player ich, Player.FirearmController fc)
		{
			if (!(fc.CurrentOperation is Player.FirearmController.Idling))
			{
				// Something is already running (usually the reload itself) - wait.
				return;
			}
			if (!AfkEinstellungen.Nachladen.Value)
			{
				Zustand("out of ammo");
				return;
			}
			if (Time.time < _naechstesNachladen)
			{
				return;
			}
			_nachladeVersuche++;
			if (_nachladeVersuche > 2)
			{
				Zustand("out of ammo");
				// Keep trying now and then - maybe the player adds something.
				_naechstesNachladen = Time.time + 15f;
				return;
			}
			_naechstesNachladen = Time.time + 4f;
			AdsAus();
			SoftAim.Protokoll?.LogInfo("[Zielhilfe] AFK guard: weapon empty, reloading");
			new FirearmHandsInputTranslator(ich, fc).Reload();
		}

		private static bool KampfBildschirm()
		{
			try
			{
				return EftScreenManager.Instance.CheckCurrentScreen(EEftScreenType.BattleUI);
			}
			catch
			{
				return true;
			}
		}

		private static string Name(Player p)
		{
			try
			{
				string n = p?.Profile?.Nickname;
				return string.IsNullOrEmpty(n) ? "?" : n;
			}
			catch
			{
				return "?";
			}
		}

		// ---- Display --------------------------------------------------------

		/// <summary>Message that needs the player - only once per change.</summary>
		private void Zustand(string z)
		{
			if (z == _zustand)
			{
				return;
			}
			_zustand = z;
			if (z.Length == 0)
			{
				return;
			}
			SoftAim.Protokoll?.LogInfo("[Zielhilfe] AFK guard: " + z);
			Hinweis("AFK guard: " + z, true);
		}

		private void Status(string s)
		{
			string z = "AFK GUARD ON - " + AfkEinstellungen.Taste.Value + " to stop | " + s
				+ (_zustand.Length > 0 ? " | " + _zustand.ToUpperInvariant() : "");
			if (z != _zeile)
			{
				_zeile = z;
			}
		}

		private static void Hinweis(string text, bool warnung)
		{
			if (!AfkEinstellungen.Hinweise.Value)
			{
				return;
			}
			try
			{
				NotificationManager.DisplayMessageNotification(text, ENotificationDurationType.Default,
					warnung ? ENotificationIconType.Alert : ENotificationIconType.Default);
			}
			catch
			{
				// It works without a notification too - the line above and the log remain.
			}
		}

		private void OnGUI()
		{
			if (!Aktiv || !AfkEinstellungen.Hinweise.Value || _zeile.Length == 0)
			{
				return;
			}
			if (_stil == null)
			{
				_stil = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.UpperCenter, fontStyle = FontStyle.Bold };
			}
			_stil.fontSize = Mathf.Max(12, Screen.height / 60);
			Rect r = new Rect(0f, Screen.height * 0.04f, Screen.width, _stil.fontSize * 2f);
			Rect s = r;
			s.x += 1f;
			s.y += 1f;
			_stil.normal.textColor = Color.black;
			GUI.Label(s, _zeile, _stil);
			_stil.normal.textColor = new Color(1f, 0.55f, 0.1f);
			GUI.Label(r, _zeile, _stil);
		}
	}
}
