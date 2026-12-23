// ---------------------------------------------------------------
//  Zielhilfe - own aim assist, independent of the cheat menu.
//
//  ORIGIN OF THIS FILE (12.09.2026):
//  The original source was in the old home directory and was lost in the
//  switch to CachyOS. It was restored by
//  DECOMPILING the running Zielhilfe.dll (as of 05.09.2026).
//  So it is guaranteed to be what actually ran - the
//  original comments, however, were lost in the process.
//  The explanatory texts for all controls are still in there:
//  they are part of the ConfigDescription and survive
//  decompilation.
// ---------------------------------------------------------------
using BepInEx.Unity.IL2CPP;
using SPTushonka.Reflection.Patching;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.Versioning;
using BepInEx;
using BepInEx.Configuration;
using Comfort.Common;
using EFT;
using EFT.Ballistics;
using EFT.InventoryLogic;
using HarmonyLib;
using Il2CppInterop.Runtime.Injection;
using Il2CppInterop.Runtime.InteropTypes;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using UnityEngine;
namespace Zielhilfe
{
	internal enum Ausloeser
	{
		HoldKey,
		ToggleKey,
		Always
	}
	/// <summary>
	/// Which kind of assist is running.
	///
	/// SoftaimMaus = true Soft Aim: the assist NEVER turns on its own. It only bends
	/// your own mouse movement a bit towards the target, as long as the
	/// weapon's point of impact is close enough to the hit zone. Without
	/// mouse movement nothing happens.
	/// AltesSoftaim = the previous mode "soft aim instead of hold": every frame
	/// a capped turn towards the target, independent of the mouse.
	/// AltesFesthalten = the view direction is set onto the target every frame.
	/// </summary>
	/// <summary>
	/// Weapon class from Weapon.WeapClass (WeaponTemplate.weapClass). Values in the
	/// SPT database (items.json): pistol, smg, assaultRifle, assaultCarbine,
	/// marksmanRifle, sniperRifle, shotgun, machinegun, grenadeLauncher,
	/// specialWeapon.
	/// </summary>
	internal enum Waffenklasse
	{
		Allgemein,
		Pistole,
		MP,
		Sturmgewehr,
		Praezision,
		Schrot,
		MG,
		Werfer
	}
	/// <summary>How the catch radius of Soft Aim by mouse is specified.</summary>
	internal enum Radiusart
	{
		Meters,
		Degrees
	}
	internal enum Zielmodus
	{
		SoftAimMouse,
		LegacySoftAim,
		LegacyLockOn
	}
	/// <summary>
	/// Read by the ConfigurationManager (F12) via reflection over class and
	/// field names - no reference to its DLL needed.
	/// </summary>
	internal sealed class ConfigurationManagerAttributes
	{
		public bool? IsAdvanced;

		public int? Order;

		// false = the ConfigurationManager hides the entry (read when
		// F12 is opened). Controls "Show all settings" (QuickSetup.cs).
		public bool? Browsable;
	}
	internal static class Einstellungen
	{
		public static ConfigEntry<bool> An;

		public static ConfigEntry<Zielmodus> Art;

		public static ConfigEntry<Ausloeser> SoftWann;

		public static ConfigEntry<float> SoftRadius;

		public static ConfigEntry<Radiusart> SoftRadiusArt;

		public static ConfigEntry<float> SoftRadiusMeter;

		public static ConfigEntry<float> SoftRadiusMinGrad;

		public static ConfigEntry<float> SoftRadiusMaxGrad;

		public static ConfigEntry<bool> ZoneNachPanzerung;

		public static ConfigEntry<bool> NurFeinde;

		public static ConfigEntry<bool> ZoneKopf, ZoneRumpf, ZoneBecken, ZoneBeine;

		/// <summary>May this body part be pulled towards?</summary>
		public static bool Erlaubt(Knochen k)
		{
			switch (k)
			{
			case Knochen.Head:
				return ZoneKopf.Value;
			case Knochen.Chest:
				return ZoneRumpf.Value;
			case Knochen.Pelvis:
				return ZoneBecken.Value;
			default:
				return ZoneBeine.Value;
			}
		}

		public static ConfigEntry<float> RcsQuer;

		public static ConfigEntry<float> RcsHoch;

		// Per weapon class (index = weapon class, 1..6 used).
		public static readonly ConfigEntry<bool>[] KlasseEigen = new ConfigEntry<bool>[8];

		public static readonly ConfigEntry<float>[] KlasseMeter = new ConfigEntry<float>[8];

		public static readonly ConfigEntry<float>[] KlasseStaerke = new ConfigEntry<float>[8];

		public static readonly ConfigEntry<float>[] KlasseReibung = new ConfigEntry<float>[8];

		public static readonly ConfigEntry<float>[] KlasseMagnet = new ConfigEntry<float>[8];

		public static readonly ConfigEntry<float>[] KlasseMagnetZeit = new ConfigEntry<float>[8];

		public static readonly ConfigEntry<float>[] KlasseMitAnteil = new ConfigEntry<float>[8];

		public static readonly ConfigEntry<float>[] KlasseMitDeckel = new ConfigEntry<float>[8];

		public static ConfigEntry<float> SoftMitAnteil;

		public static ConfigEntry<float> SoftSchubDauer;

		public static ConfigEntry<float> SoftSchubMax;

		public static ConfigEntry<float> SoftLoesenWeg;

		public static ConfigEntry<float> SoftWiedergreifen;

		public static ConfigEntry<bool> MitOhneHilfe;

		public static ConfigEntry<bool> DeckelDurchZoom;

		public static ConfigEntry<float> MagnetWeicht;

		public static ConfigEntry<bool> SoftFreizone;

		public static ConfigEntry<float> SoftFreizoneRand;

		public static ConfigEntry<bool> KampfAufzeichnung;

		public static ConfigEntry<int> AufzMaxMB;

		public static ConfigEntry<int> AufzMaxRaids;

		public static ConfigEntry<float> AufzSichtMeter;

		/// <summary>Our own ConfigFile (for the header line of the recording).</summary>
		public static ConfigFile Datei;

		public static readonly ConfigEntry<float>[] KlasseSchubDauer = new ConfigEntry<float>[8];

		public static readonly ConfigEntry<float>[] KlasseSchubMax = new ConfigEntry<float>[8];

		public static ConfigEntry<float> SoftMitDeckel;

		/// <summary>The values that apply to the weapon in hand.</summary>
		internal struct Werte
		{
			public Waffenklasse Klasse;

			public bool Eigen;

			public float Meter;

			public float Staerke;

			public float Reibung;

			public float Magnet;

			public float MagnetZeit;

			public float MitAnteil;

			public float MitDeckel;

			public float SchubDauer;

			public float SchubMax;
		}

		private static Werte _aktiv;

		private static int _aktivBild = -1;

		internal static Waffenklasse Klasse(Weapon w)
		{
			string k = w?.WeapClass ?? "";
			switch (k)
			{
			case "pistol":
				return Waffenklasse.Pistole;
			case "smg":
				return Waffenklasse.MP;
			case "assaultRifle":
			case "assaultCarbine":
				return Waffenklasse.Sturmgewehr;
			case "marksmanRifle":
			case "sniperRifle":
				return Waffenklasse.Praezision;
			case "shotgun":
				return Waffenklasse.Schrot;
			case "machinegun":
				return Waffenklasse.MG;
			case "grenadeLauncher":
				return Waffenklasse.Werfer;
			default:
				return Waffenklasse.Allgemein;
			}
		}

		/// <summary>
		/// Values for the weapon the own player is currently holding - determined once
		/// per frame. Classes without "Own values" take the general ones
		/// from "1b".
		/// </summary>
		internal static Werte Aktiv()
		{
			if (_aktivBild == Time.frameCount)
			{
				return _aktiv;
			}
			_aktivBild = Time.frameCount;
			Weapon w = null;
			try
			{
				w = Spielzugriff.Ich?.HandsController?.Item as Weapon;
			}
			catch
			{
			}
			Waffenklasse kl = Klasse(w);
			int i = (int)kl;
			Werte r = default(Werte);
			r.Klasse = kl;
			if (i >= 1 && i <= 6 && KlasseEigen[i] != null && KlasseEigen[i].Value)
			{
				r.Eigen = true;
				r.Meter = KlasseMeter[i].Value;
				r.Staerke = KlasseStaerke[i].Value;
				r.Reibung = KlasseReibung[i].Value;
				r.Magnet = KlasseMagnet[i].Value;
				r.MagnetZeit = KlasseMagnetZeit[i].Value;
				r.MitAnteil = KlasseMitAnteil[i].Value;
				r.MitDeckel = KlasseMitDeckel[i].Value;
				r.SchubDauer = KlasseSchubDauer[i].Value;
				r.SchubMax = KlasseSchubMax[i].Value;
			}
			else
			{
				r.Meter = SoftRadiusMeter.Value;
				r.Staerke = SoftStaerke.Value;
				r.Reibung = SoftReibung.Value;
				r.Magnet = SoftMagnet.Value;
				r.MagnetZeit = SoftMagnetZeit.Value;
				r.MitAnteil = SoftMitAnteil.Value;
				r.MitDeckel = SoftMitDeckel.Value;
				r.SchubDauer = SoftSchubDauer.Value;
				r.SchubMax = SoftSchubMax.Value;
			}
			_aktiv = r;
			return r;
		}

		/// <summary>
		/// THE catch radius in degrees for a zone at this distance (meters,
		/// from the fire point). Single calculation path - target search, attraction, friction
		/// and magnet all ask here.
		///   Kind meters: atan(meters / distance), clamped to [lower limit, upper limit]
		///   Kind degrees: the fixed value "Radius in degrees"
		/// </summary>
		public static float RadiusGrad(float entfernung)
		{
			if (SoftRadiusArt.Value == Radiusart.Degrees)
			{
				return Mathf.Max(0.01f, SoftRadius.Value);
			}
			float roh = Mathf.Atan(Mathf.Max(0.01f, Aktiv().Meter) / Mathf.Max(0.05f, entfernung)) * 57.29578f;
			float unten = Mathf.Min(SoftRadiusMinGrad.Value, SoftRadiusMaxGrad.Value);
			float oben = Mathf.Max(SoftRadiusMinGrad.Value, SoftRadiusMaxGrad.Value);
			return Mathf.Max(0.01f, Mathf.Clamp(roh, unten, oben));
		}

		public static ConfigEntry<float> SoftStaerke;

		public static ConfigEntry<float> SoftReibung;

		public static ConfigEntry<float> SoftDeckel;

		public static ConfigEntry<bool> SoftNurAnschlag;

		public static ConfigEntry<float> SoftMagnet;

		public static ConfigEntry<float> SoftMagnetZeit;

		public static ConfigEntry<Ausloeser> Modus;

		public static ConfigEntry<KeyCode> Taste;

		public static ConfigEntry<bool> Diagnose;

		public static ConfigEntry<float> DiagnoseTakt;

		public static ConfigEntry<float> Blickfeld;

		public static ConfigEntry<float> BlickfeldGrad;

		public static ConfigEntry<float> Reichweite;

		public static ConfigEntry<Knochen> Ziel;

		public static ConfigEntry<Kopfbox> Kopfziel;

		public static ConfigEntry<float> BoxHoehe;

		public static ConfigEntry<bool> NurSichtbare;

		// Since 1.4.7: sight purely optical (Durchschuss.NurOptisch).
		public static ConfigEntry<bool> NurOptisch;


		public static ConfigEntry<bool> DurchschussIgnorieren;

		public static ConfigEntry<float> DurchschussSchwelle;

		public static ConfigEntry<bool> NurKugelEbenen;

		// Since 1.4.6: bushes/foliage block (Laub, below).
		public static ConfigEntry<bool> LaubVerdeckt;

		public static ConfigEntry<float> LaubTiefe;

		public static ConfigEntry<float> Wechselvorsprung;

		public static ConfigEntry<bool> ScavsAuslassen;

		public static ConfigEntry<bool> PmcsAuslassen;

		public static ConfigEntry<bool> BosseAuslassen;

		public static ConfigEntry<float> Nachziehen;

		public static ConfigEntry<float> SoftaimHoechstens;

		public static ConfigEntry<bool> MuendungNachregeln;

		public static ConfigEntry<float> MuendungVerstaerkung;

		public static ConfigEntry<float> MuendungHoechstens;

		public static ConfigEntry<bool> BrustAusweichen;

		public static ConfigEntry<bool> VomFeuerpunkt;

		public static ConfigEntry<bool> MausVorrang;

		public static ConfigEntry<float> MausSchwelle;

		public static ConfigEntry<float> MausNachlauf;

		public static ConfigEntry<float> Totzone;

		public static ConfigEntry<float> NachfuehrungStaerke;

		public static ConfigEntry<float> NachfuehrungRuhe;

		public static ConfigEntry<float> NachfuehrungHoechstens;

		public static ConfigEntry<bool> VorhaltAn;

		public static ConfigEntry<bool> FallAusgleich;

		public static ConfigEntry<float> VorhaltFaktor;

		public static ConfigEntry<float> VorhaltHoechstens;

		public static ConfigEntry<float> VorhaltAbTempo;

		public static ConfigEntry<float> VorhaltRuhe;

		public static ConfigEntry<float> VorhaltRuheMin;

		public static ConfigEntry<float> Bildvorhalt;

		public static ConfigEntry<bool> NurWaagerecht;

		public static ConfigEntry<float> RueckstossAusgleich;

		public static ConfigEntry<float> RueckstossRuhe;

		public static ConfigEntry<float> RueckstossHoechstens;

		public static ConfigEntry<float> HuefteAusgleich;

		public static ConfigEntry<float> HuefteHoechstens;

		public static ConfigEntry<float> VorhaltDaempfung;

		// --- Menu tools -----------------------------------------------

		/// <summary>Entry only for the old kinds: note in front, only visible under "Advanced settings".</summary>
		private static ConfigDescription Alt(string text)
		{
			return new ConfigDescription("[legacy modes only] " + text, null,
				new ConfigurationManagerAttributes { IsAdvanced = true });
		}

		private static ConfigDescription Alt(ConfigDescription d)
		{
			return new ConfigDescription("[legacy modes only] " + d.Description, d.AcceptableValues,
				new ConfigurationManagerAttributes { IsAdvanced = true });
		}

		/// <summary>Position in the section: higher = further up (ConfigurationManager sorts descending).</summary>
		private static ConfigDescription Reihe(string text, int platz)
		{
			return new ConfigDescription(text, null, new ConfigurationManagerAttributes { Order = platz });
		}

		private static ConfigDescription Reihe(ConfigDescription d, int platz)
		{
			return new ConfigDescription(d.Description, d.AcceptableValues,
				new ConfigurationManagerAttributes { Order = platz });
		}

		/// <summary>
		/// The entries that BepInEx found in the cfg but did not assign to
		/// any bind. BepInEx 5 keeps them in the private property
		/// ConfigFile.OrphanedEntries and writes them back on every
		/// save - which is why old entries stayed in the file forever.
		/// </summary>
		private static Dictionary<ConfigDefinition, string> Waisen(ConfigFile c)
		{
			PropertyInfo pi = typeof(ConfigFile).GetProperty("OrphanedEntries", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
			return pi?.GetValue(c, null) as Dictionary<ConfigDefinition, string>;
		}

		/// <summary>
		/// After all binds: whatever is still orphaned now no longer belongs to any
		/// setting (old versions, moved and already taken over
		/// entries). Delete and rewrite the cfg. Returns the names.
		/// </summary>
		public static string WaisenEntfernen(ConfigFile c)
		{
			Dictionary<ConfigDefinition, string> w = Waisen(c);
			if (w == null || w.Count == 0)
			{
				return "";
			}
			List<string> namen = new List<string>();
			foreach (ConfigDefinition d in w.Keys)
			{
				namen.Add("[" + d.Section + "] " + d.Key);
			}
			w.Clear();
			c.Save();
			return string.Join(", ", namen.ToArray());
		}

		private static void KlasseAnlegen(ConfigFile c, Waffenklasse k, string sektion, bool eigen,
			float meter, float staerke, float reibung, float magnet, float zeit, string warum)
		{
			int i = (int)k;
			KlasseEigen[i] = Eintrag.B(c, sektion, "Use own values instead of general", eigen, Reihe(warum, 100));
			KlasseMeter[i] = Eintrag.B(c, sektion, "Radius in meters from zone edge", meter,
				new ConfigDescription("As in \"1b\", but for this class only (radius type Meters).", new AcceptableValueRange<float>(0.05f, 5f)));
			KlasseStaerke[i] = Eintrag.B(c, sektion, "Pull strength (weight)", staerke,
				new ConfigDescription("As in \"1b\", but for this class only.", new AcceptableValueRange<float>(0f, 1f)));
			KlasseReibung[i] = Eintrag.B(c, sektion, "Friction", reibung,
				new ConfigDescription("As in \"1b\", but for this class only.", new AcceptableValueRange<float>(0f, 1f)));
			KlasseMagnet[i] = Eintrag.B(c, sektion, "Hold without mouse (magnet), maximum degrees per second", magnet,
				new ConfigDescription("As in \"1b\", but for this class only.", new AcceptableValueRange<float>(0f, 60f)));
			KlasseMagnetZeit[i] = Eintrag.B(c, sektion, "Magnet pull time in seconds", zeit,
				new ConfigDescription("As in \"1b\", but for this class only.", new AcceptableValueRange<float>(0.02f, 1f)));
			KlasseMitAnteil[i] = Eintrag.B(c, sektion, "Target tracking share", 0.7f,
				new ConfigDescription("As in \"1b\", but for this class only.", new AcceptableValueRange<float>(0f, 1f)));
			KlasseMitDeckel[i] = Eintrag.B(c, sektion, "Target tracking maximum degrees per second", 60f,
				new ConfigDescription("As in \"1b\", but for this class only.", new AcceptableValueRange<float>(0f, 200f)));
			KlasseSchubDauer[i] = Eintrag.B(c, sektion, "Capture boost duration (s)", 0.3f,
				new ConfigDescription("As in \"1b\", but for this class only.", new AcceptableValueRange<float>(0f, 1f)));
			KlasseSchubMax[i] = Eintrag.B(c, sektion, "Capture boost maximum degrees per second", 40f,
				new ConfigDescription("As in \"1b\", but for this class only.", new AcceptableValueRange<float>(0f, 150f)));
		}

		public static void Anlegen(ConfigFile c)
		{
			Datei = c;
			// Before all binds, remember which entries the cfg already has under the
			// new (English) names - those are never overwritten.
			HashSet<ConfigDefinition> vorher = Einstellungsumzug.Vorhandene(c);
			KampfAufzeichnung = Eintrag.B(c, "8 Diagnostics", "Combat recording", defaultValue: false, Reihe(
				"Records every fight frame by frame (own player, mouse including all correction "
				+ "shares, enemies with hit zones, armor and AI intent, shots, hits) to "
				+ "BepInEx/Zielhilfe-Recordings/<date>-<map>/, one gzip file (JSON Lines) per fight. "
				+ "Format: see RECORDING-FORMAT.md next to the source code (field names are German). "
				+ "Written in a background thread.", 50));
			AufzMaxMB = Eintrag.B(c, "8 Diagnostics", "Recording limit per raid (MB)", 200, Reihe(new ConfigDescription(
				"After this, nothing more is recorded in this raid.",
				new AcceptableValueRange<int>(10, 5000)), 49));
			AufzMaxRaids = Eintrag.B(c, "8 Diagnostics", "Recording: keep only the last x raids", 20, Reihe(new ConfigDescription(
				"Older raid folders are deleted when a new raid starts.",
				new AcceptableValueRange<int>(1, 500)), 48));
			AufzSichtMeter = Eintrag.B(c, "8 Diagnostics", "Fight starts when an enemy sees you, up to x meters", 150f, Reihe(new ConfigDescription(
				"A fight starts with: target inside the capture area, own shot, a hit on you, "
				+ "or an enemy that has you as its target and sees you (up to this distance). "
				+ "It ends 4 s after the last such activity; 1 s before the start is recorded as well.",
				new AcceptableValueRange<float>(10f, 1000f)), 47));
			An = Eintrag.B(c, QuickSetup.Sektion, "Enabled", defaultValue: true, Reihe("Master switch. Off = the mod does nothing (aim assist and Enemy ESP).", 100));
			Modus = Eintrag.B(c, "9 Legacy Modes - General", "When it pulls", Ausloeser.HoldKey, Alt("HoldKey = only while the key is held (recommended). ToggleKey = key switches on and off. Always = permanently."));
			Taste = Eintrag.B(c, "1 General", "Hotkey", KeyCode.LeftAlt, Reihe("Used for \"When active\" = HoldKey or ToggleKey (and for the legacy modes).", 90));
			Diagnose = Eintrag.B(c, "8 Diagnostics", "Diagnostics to log", defaultValue: false, "On = writes a line to the BepInEx log at the diagnostics interval; with Soft Aim (mouse) also a SHOT line for each own shot and a HIT line for each hit: whether a raid is running, whether the key works, how many enemies were candidates and why they were dropped. Only switch on for troubleshooting.");

			DiagnoseTakt = Eintrag.B(c, "8 Diagnostics", "Diagnostics interval in seconds", 1f, new ConfigDescription(
					"How often a diagnostics line is written. 1 second is enough to "
					+ "see whether something is fundamentally stuck. To examine single "
					+ "shots set it MUCH smaller - 0 = every frame. Then you can see whether "
					+ "the aim point really jumps or whether the sampling was just too coarse. "
					+ "Careful: at 0 the log grows quickly.",
					new AcceptableValueRange<float>(0f, 5f)));

			// --- Soft Aim by mouse input ------------------------------------
			Art = Eintrag.B(c, "1b Soft Aim (mouse)", "Assist type", Zielmodus.SoftAimMouse, Reihe(new ConfigDescription(
					"SoftAimMouse = real soft aim (recommended). The assist never turns on its "
					+ "own. It intercepts your mouse movement and bends it a bit towards the "
					+ "target as long as the weapon's point of impact is inside the radius around "
					+ "the hit zone. Mouse still = no correction.\n"
					+ "LegacySoftAim = the former mode \"soft aim instead of lock-on\": "
					+ "a capped rotation towards the target every frame, even without mouse input.\n"
					+ "LegacyLockOn = the view direction is set onto the target every frame.\n"
					+ "Their settings are in the \"9 Legacy Modes\" sections (only visible with "
					+ "\"Advanced settings\"); SoftAimMouse uses this section (plus target selection, "
					+ "line-of-sight check and exclusions from \"2 Target\"/\"3\" and the "
					+ "lead from \"5\")."), 100));
			SoftWann = Eintrag.B(c, "1b Soft Aim (mouse)", "When active", Ausloeser.Always, Reihe(new ConfigDescription(
					"Always = permanently ready. Harmless, because nothing happens without your own "
					+ "mouse movement. HoldKey / ToggleKey = as before, with the "
					+ "hotkey from \"1 General\"."), 95));
			SoftNurAnschlag = Eintrag.B(c, "1b Soft Aim (mouse)", "Only when aiming down sights (ADS)", defaultValue: false, Reihe("On = only while aiming down sights. Off = also from the hip. In both cases the calculation uses the weapon's "
				+ "pointing direction, not the camera - "
				+ "from the hip the muzzle points a few degrees off screen center, "
				+ "and the assist aims where the bullet will actually go.", 90));
			ZoneNachPanzerung = Eintrag.B(c, "1b Soft Aim (mouse)", "Choose zone by armor", defaultValue: true, Reihe("On = instead of the fixed body part, the zone with the best expected "
				+ "hit: for each enemy the worn armor is queried (same calculation as the game: "
				+ "ShotMatches + penetration chance from armor class, durability and penetration "
				+ "of the loaded round), plus the enemy's facing direction (chest/back plate, sides). "
				+ "Weights: head 1.0, torso 0.6, pelvis 0.25 (head and thorax are lethal, the belly is not). "
				+ "On the head, the least armored FREE head box is chosen (e.g. face "
				+ "without visor). Off = body part from \"2 Target\" as before.", 85));
			ZoneKopf = Eintrag.B(c, "1b Soft Aim (mouse)", "Allowed zone: Head", defaultValue: true, Reihe(
				"May the assist pull onto the head (zone selection, fallback zones).", 84));
			ZoneRumpf = Eintrag.B(c, "1b Soft Aim (mouse)", "Allowed zone: Torso", defaultValue: true, Reihe(
				"May the assist pull onto the thorax.", 83));
			ZoneBecken = Eintrag.B(c, "1b Soft Aim (mouse)", "Allowed zone: Pelvis", defaultValue: false, Reihe(
				"Off = pelvis only as a fallback, when head AND torso are covered or cannot be "
				+ "penetrated by the round (then pelvis first, then legs).", 82));
			ZoneBeine = Eintrag.B(c, "1b Soft Aim (mouse)", "Allowed zone: Legs", defaultValue: false, Reihe(
				"Off = legs only as a last resort (head and torso not possible, pelvis neither). "
				+ "A leg hit does not kill; with weight 0.1 (about 10 hits to kill) "
				+ "they would otherwise only win if the head is almost never hit.", 81));
			NurFeinde = Eintrag.B(c, "1b Soft Aim (mouse)", "Enemies only", defaultValue: true, Reihe("On = only bots whose group is hostile to you - the game's own logic "
				+ "(BotsGroup: listed as ally = never, already registered as enemy = yes, otherwise IsPlayerEnemy: side, karma, boss loyalty, "
				+ "friend/warn/enemy types from the bot settings). As a Scav, "
				+ "peaceful Scavs stay out until they turn hostile. Applies to all "
				+ "modes. \"3 Exclusions\" applies in addition.", 80));
			RcsQuer = Eintrag.B(c, "1b Soft Aim (mouse)", "Recoil compensation horizontal (%)", 0f, Reihe(new ConfigDescription(
					"Only while shooting, subtracts the NEWLY added weapon recoil, "
					+ "independent of a target, via the mouse movement (does not set the camera). "
					+ "It measures how far the shot line has moved relative to the "
					+ "body rotation since the last frame while the weapon's recoil "
					+ "(HandRotationRecoil + WeaponRecoil) is acting. 0 = off "
					+ "(default, because you pull the recoil down yourself - both together "
					+ "would overcorrect). Try 50.",
					new AcceptableValueRange<float>(0f, 100f)), 20));
			RcsHoch = Eintrag.B(c, "1b Soft Aim (mouse)", "Recoil compensation vertical (%)", 0f, Reihe(new ConfigDescription(
					"Like horizontal, for the vertical part (the larger one in EFT). 0 = off. "
					+ "Try 50.",
					new AcceptableValueRange<float>(0f, 100f)), 25));
			KlasseAnlegen(c, Waffenklasse.Pistole, "1c Class Pistol", false, 0.75f, 0.5f, 0.3f, 10f, 0.05f,
				"Off = general values from \"1b\". Pistols: short range, the maximum in "
				+ "degrees applies anyway - no reason to deviate.");
			KlasseAnlegen(c, Waffenklasse.MP, "1d Class SMG", false, 0.75f, 0.5f, 0.3f, 10f, 0.05f,
				"Off = general values from \"1b\".");
			KlasseAnlegen(c, Waffenklasse.Sturmgewehr, "1e Class Assault Rifle and Carbine", false, 0.75f, 0.5f, 0.3f, 10f, 0.05f,
				"Off = general values from \"1b\" - they are tuned for this case (10-80 m, "
				+ "automatic and single fire).");
			KlasseAnlegen(c, Waffenklasse.Praezision, "1f Class DMR and Sniper", true, 0.5f, 0.5f, 0.4f, 10f, 0.05f,
				"On by default: single shots at long range. Pull time as in general, "
				+ "0.05 s (simulation holding still: 30 m 96 %, 80 m 38 % head hits). Radius 0.5 m, because at "
				+ "range the minimum in degrees applies anyway and close neighbors should not "
				+ "be caught as well; friction 0.4 for fine settling in the scope.");
			KlasseAnlegen(c, Waffenklasse.Schrot, "1g Class Shotgun", true, 1f, 0.5f, 0.3f, 10f, 0.05f,
				"On by default: buckshot spreads (buckshotDispersion), a narrow miss "
				+ "often still hits with some of the pellets - the capture area may be wider "
				+ "(1 m instead of 0.75 m). May be switched off for slugs.");
			KlasseAnlegen(c, Waffenklasse.MG, "1h Class Machine Gun", false, 0.75f, 0.5f, 0.3f, 10f, 0.05f,
				"Off = general values from \"1b\".");
			SoftRadiusArt = Eintrag.B(c, "1b Soft Aim (mouse)", "Radius type", Radiusart.Meters, Reihe(new ConfigDescription(
					"Meters = the capture area is a DISTANCE at the enemy (\"Radius in meters "
					+ "from zone edge\"), converted with each enemy's distance: "
					+ "radius in degrees = atan(meters / distance). A fixed angle is too narrow up close "
					+ "and too wide far away: 3 degrees are only 16 cm at 3 m, but 4.2 m at 80 m. "
					+ "Degrees = the fixed value \"Radius in degrees\", as before."), 75));
			SoftRadiusMeter = Eintrag.B(c, "1b Soft Aim (mouse)", "Radius in meters from zone edge", 0.75f, Reihe(new ConfigDescription(
					"Only for radius type Meters. How far beside the hit zone the assist still "
					+ "acts, in meters at the enemy. Simulation (sweep across past the head, "
					+ "strength 0.5, friction 0.3): 0.5 m only pulls in lines that are up to about "
					+ "0.1 m off; 0.75 m also pulls lines 0.25 m off onto the head at 10-80 m; "
					+ "1 m pulls 0.5 m off in to 0.2 m.",
					new AcceptableValueRange<float>(0.05f, 5f)), 70));
			SoftRadiusMaxGrad = Eintrag.B(c, "1b Soft Aim (mouse)", "Maximum radius (degrees)", 12f, Reihe(new ConfigDescription(
					"Only for radius type Meters. Upper limit for close combat: at 1-2 m "
					+ "0.75 m would be 20-37 degrees, a large part of the screen. 12 degrees is "
					+ "about a sixth of the screen height on each side and still "
					+ "larger than the head at 1 m (5.7 degrees); the limit is reached from "
					+ "about 3.5 m.",
					new AcceptableValueRange<float>(1f, 30f)), 65));
			SoftRadiusMinGrad = Eintrag.B(c, "1b Soft Aim (mouse)", "Minimum radius (degrees)", 1f, Reihe(new ConfigDescription(
					"Only for radius type Meters. Lower limit for long range: 0.75 m "
					+ "would be only 0.14 degrees at 300 m - less than the weapon sway when "
					+ "aiming down sights. 1 degree (before: 0.3) applies from about 43 m: at range "
					+ "the assist then catches earlier (simulation 80 m: 90 % of the time to head "
					+ "1.5 -> 1.0 s). That the larger area does not stick is handled by \"Release "
					+ "after travel\".",
					new AcceptableValueRange<float>(0.05f, 5f)), 60));
			SoftRadius = Eintrag.B(c, "1b Soft Aim (mouse)", "Radius in degrees", 3f, Reihe(new ConfigDescription(
					"Only for radius type Degrees. "
					+ "How close the weapon's point of impact must be to a hit zone "
					+ "for the assist to act - measured from the EDGE of the zone (head, "
					+ "torso, pelvis), as an angle, so it stays the same when zooming. Anyone aiming "
					+ "at the body in close combat is inside the zone and not 8 degrees "
					+ "beside the head point. Towards the edge of the radius the effect fades to 0. "
					+ "Measured from the fire point along the shot direction, the zones "
					+ "are shifted by lead and bullet drop. The zone of the selected "
					+ "body part has priority; the nearest other one helps while "
					+ "the own one is out of reach. In this mode it replaces the field of view of the "
					+ "legacy modes.",
					new AcceptableValueRange<float>(0.2f, 15f)), 55));
			SoftStaerke = Eintrag.B(c, "1b Soft Aim (mouse)", "Pull strength (weight)", 0.5f, Reihe(new ConfigDescription(
					"How strongly the mouse movement is bent towards the target. Calculated as "
					+ "result = w x target vector + (1 - w) x mouse movement; the target vector "
					+ "points at the target and is as long as your own movement. This "
					+ "setting is w inside the radius. 0 = off, 1 = the movement points "
					+ "fully at the target. The assist never reverses your movement: if you pull "
					+ "away from the target you always get away. It backs off by itself as soon as "
					+ "your own movement already reaches the target point, and inside the zone it fades "
					+ "to 0 towards the center - so nothing snaps or sticks.",
					new AcceptableValueRange<float>(0f, 1f)), 50));
			SoftReibung = Eintrag.B(c, "1b Soft Aim (mouse)", "Friction", 0.3f, Reihe(new ConfigDescription(
					"Slows the part of your movement that goes ACROSS or AWAY from the target "
					+ "while you are inside the radius - full in the middle, fading to 0 "
					+ "towards the edge. Movement towards the target is never slowed. 0 = off, "
					+ "0.3 = default (noticeable, in the simulation never more than 30 % "
					+ "of forward motion lost), 1 = in the middle the sideways movement stands still "
					+ "(feels sticky).",
					new AcceptableValueRange<float>(0f, 1f)), 45));
			SoftDeckel = Eintrag.B(c, "1b Soft Aim (mouse)", "Maximum correction (degrees per second)", 120f, Reihe(new ConfigDescription(
					"Upper limit for what the assist changes in your movement "
					+ "(pull and friction together). Converted per frame with the frame time "
					+ "and therefore independent of the frame rate. On fast "
					+ "sweeps the cap applies, and the assist then hardly shows.",
					new AcceptableValueRange<float>(1f, 600f)), 40));

			SoftMagnet = Eintrag.B(c, "1b Soft Aim (mouse)", "Hold without mouse (magnet), maximum degrees per second", 10f, Reihe(new ConfigDescription(
					"The only part that also acts with a STILL mouse: if the "
					+ "shot line is inside the radius of a hit zone, it is slowly pulled back to the "
					+ "target point - against sway and recoil. The bullet's real flight direction is "
					+ "measured, so the recoil is already included. At most this many degrees per second; "
					+ "it fades towards the edge of the radius and eases off when you pull away. 0 = off (then "
					+ "again: mouse still = no correction). In the simulation: holding still "
					+ "with sustained fire at 30 m, 0 % head hits without, about 80 % with the magnet. "
					+ "Above 10 it gets sticky: already at 20 you can no longer get off the head "
					+ "with a very slow mouse movement (5 degrees/s); from 10 degrees/s you always can.",
					new AcceptableValueRange<float>(0f, 60f)), 35));
			SoftFreizone = Eintrag.B(c, "1b Soft Aim (mouse)", "Free movement inside hit zone", defaultValue: true, Reihe(
				"On = as long as the predicted impact (real shot line incl. lead and bullet drop) lies inside the "
				+ "desired hit zone minus the inner margin, pull, friction and magnet do NOT act against your own "
				+ "mouse movement - you can correct freely on the target. The magnet then holds the line at the "
				+ "point YOU chose (it moves with your mouse) instead of the zone centre, so recoil and sway are "
				+ "still caught. Towards the zone edge (inside the margin) the normal pull/friction/magnet fade "
				+ "back in, outside the zone they act as before. Target tracking stays. Off = old behaviour "
				+ "(magnet always pulls to the zone centre). Simulation 30 m, holding still with sustained fire: "
				+ "head per shot 98 -> 96 %. Trade-off: hand tremor is also your own movement and is no longer "
				+ "pulled back to the centre inside the free zone (bots 30 m, tremor 5 degrees/s: head per shot "
				+ "25 -> 17 %; a larger inner margin brings it back: 30 % -> 18, 45 % -> 21).", 34));
			SoftFreizoneRand = Eintrag.B(c, "1b Soft Aim (mouse)", "Free zone inner margin (%)", 15f, Reihe(new ConfigDescription(
				"Safety margin of the free zone inside the hit zone, in percent of the zone width (at least 2 cm "
				+ "at the target, at most 90 % of the half width). 15 = the outer 15 % of the zone width on each "
				+ "side are not free: there the assist fades back in so the line does not slip off the edge. "
				+ "Larger = smaller free core, safer; 0 = free up to the edge (still at least 2 cm).",
				new AcceptableValueRange<float>(0f, 45f)), 33));
			SoftMitAnteil = Eintrag.B(c, "1b Soft Aim (mouse)", "Target tracking share", 0.7f, Reihe(new ConfigDescription(
					"Turns along with moving targets - but only the DIFFERENCE: share x (turn rate "
					+ "of the line fire point-target point minus your own turn rate), both "
					+ "smoothed (0.08 s). If you already lead yourself, nothing is added. Only inside the "
					+ "capture area (like the magnet); if you pull away from the zone it releases (fully "
					+ "from 10 degrees/s) - you get away as fast as without it. 0 = off. Simulation "
					+ "(head per shot without/with): zigzag 30 m 28 -> 34 %, 80 m 19 -> 24 %; "
					+ "running straight 80 m 31 -> 37 %; turning away unchanged.",
					new AcceptableValueRange<float>(0f, 1f)), 28));
			SoftMitDeckel = Eintrag.B(c, "1b Soft Aim (mouse)", "Target tracking maximum degrees per second", 60f, Reihe(new ConfigDescription(
					"Upper limit of target tracking. A walking enemy at 10 m turns at about "
					+ "25 degrees/s, a sprinting one at 5 m at 70.",
					new AcceptableValueRange<float>(0f, 200f)), 27));
			DeckelDurchZoom = Eintrag.B(c, "1b Soft Aim (mouse)", "Divide caps by zoom", defaultValue: true, Reihe(
				"All corrections are in degrees (correct for the hit), but in a scope they appear "
				+ "larger by the magnification: 40 degrees/s capture boost feels like 240 at 6x. On = "
				+ "capture boost, target tracking and the pull cap are divided by the magnification, "
				+ "at most down to the magnet cap. The magnet itself stays: dividing it costs "
				+ "almost all hits (simulation holding still with sustained fire, 30 m: 95 % at 10 degrees/s, "
				+ "28 % at 10/4, 7 % at 10/6) - it carries the recoil recovery.", 29));
			MagnetWeicht = Eintrag.B(c, "1b Soft Aim (mouse)", "Magnet yields to own mouse above x degrees per second (screen)", 10f, Reihe(new ConfigDescription(
				"If you steer faster than this value - measured on screen (degrees per second x "
				+ "magnification) and relative to the target's movement - the magnet no longer holds AGAINST "
				+ "your movement (it only pulls across it). With a still or trembling mouse it holds fully "
				+ "(recoil recovery). 10 = boundary between trembling/fine correction and steering (75 % of "
				+ "measured mouse movements at 6x were below it). Simulation 80 m, 6x: swallowed "
				+ "own movement when sweeping away 17 -> 2 %, head while tracking 72 -> 59 %. 0 = off "
				+ "(more hits, more resistance), 3 = even freer (head 42 %).",
				new AcceptableValueRange<float>(0f, 100f)), 30));
			SoftSchubDauer = Eintrag.B(c, "1b Soft Aim (mouse)", "Capture boost duration (s)", 0.3f, Reihe(new ConfigDescription(
					"When the shot line enters the capture area of the desired zone (also right "
					+ "after a target change), the magnet may pull harder for this time "
					+ "(\"Capture boost maximum\"). Aborts immediately if you pull away from the zone at least "
					+ "10 degrees/s or \"Release after travel\" applies.",
					new AcceptableValueRange<float>(0f, 1f)), 26));
			SoftSchubMax = Eintrag.B(c, "1b Soft Aim (mouse)", "Capture boost maximum degrees per second", 40f, Reihe(new ConfigDescription(
					"Magnet cap during the capture boost instead of the normal one. 0 = off. "
					+ "Simulation 10 m: 90 % of the time to head after release 0.72 -> about 0.4 s.",
					new AcceptableValueRange<float>(0f, 150f)), 25));
			MitOhneHilfe = Eintrag.B(c, "1b Soft Aim (mouse)", "Tracking: do not count assist rotation as own", true, new ConfigDescription(
					"Target tracking compares the target's turn rate with YOUR rotation. On: the rotation the "
					+ "assist makes itself does not count - so it tracks walking enemies "
					+ "at full speed instead of only ~41 %. Off = old behavior."));
			SoftWiedergreifen = Eintrag.B(c, "1b Soft Aim (mouse)", "Re-engage after release (s)", 0.06f, new ConfigDescription(
					"If the assist was released by your own mouse movement, it engages again as soon as the mouse "
					+ "has been calm for this long - instead of waiting until the travel sum has decayed (up to 0.5 s). "
					+ "Recording Interchange 02.11. (6x, 50 m, enemy walking 2-5 m/s): released four times by "
					+ "small corrections, afterwards 0.3-0.5 s of no following, distance grew to ~1 degree. 0 = off.",
					new AcceptableValueRange<float>(0f, 0.5f)));
			SoftLoesenWeg = Eintrag.B(c, "1b Soft Aim (mouse)", "Release after travel (degrees)", 2f, Reihe(new ConfigDescription(
					"Sums up how far you move the mouse AWAY from the desired zone (towards the zone "
					+ "does not count, decays with 0.5 s). From this value on, magnet, target tracking "
					+ "and capture boost are fully off until the sum has fallen below half. "
					+ "Pull and friction stay. Against sticking when slowly sweeping "
					+ "past (simulation 5 degrees/s, 10-30 m: from almost always stuck to "
					+ "10-22 %). 0 = off.",
					new AcceptableValueRange<float>(0f, 10f)), 24));
			SoftMagnetZeit = Eintrag.B(c, "1b Soft Aim (mouse)", "Magnet pull time in seconds", 0.05f, Reihe(new ConfigDescription(
					"How fast the magnet removes a remainder: after this time about "
					+ "two thirds are gone. Small = holds firmer, large = softer. The "
					+ "hit rate when holding still depends mostly on this value, not on "
					+ "the cap above it. Simulation with measured SMG data (35 m, 800 rounds/min, "
					+ "recoil, sway, spread, one frame of measurement delay): 0.1 s = 49/58 % "
					+ "head hits at 60/144 fps, 0.05 s = 65/77 %, 0.03 s = 70/82 %. Below "
					+ "0.05 s it gets restless at a low frame rate (gain per frame at "
					+ "30 fps 0.67 instead of 0.49).",
					new AcceptableValueRange<float>(0.02f, 1f)), 30));

			Blickfeld = Eintrag.B(c, "9 Legacy Modes - Target", "Field of view (pixels)", 61f, Alt(new ConfigDescription("How far an enemy may be from the screen center to be considered at all. Small = only what you are almost aiming at.", new AcceptableValueRange<float>(10f, 600f))));
			BlickfeldGrad = Eintrag.B(c, "9 Legacy Modes - Target", "Field of view (degrees)", 3f, Alt(new ConfigDescription("Recommended instead of the pixel value: an angle stays the same when zooming. The pixel value does not - with a scope the camera's field of view shrinks, the same enemy is then mathematically many times farther from the center and drops out of the field of view. That is exactly why the aim assist helped at a low zoom level and no longer at a high one. 0 = use the pixel value after all.", new AcceptableValueRange<float>(0f, 30f))));
			Reichweite = Eintrag.B(c, "2 Target", "Range in meters", 930f, new ConfigDescription("Enemies farther away are ignored.", new AcceptableValueRange<float>(10f, 1500f)));
			Ziel = Eintrag.B(c, "2 Target", "Body part", Knochen.Head, "Head, Chest, Pelvis or Legs. With \"Choose zone by armor\" "
				+ "the assist picks the zone itself; then this value only determines the point at which "
				+ "target selection checks the line of sight.");
			Kopfziel = Eintrag.B(c, "2 Target", "Head hitbox", Kopfbox.Visible,
				new ConfigDescription(
					"What is aimed at when the body part is \"Head\". In the game the head "
					+ "is not a single box but eight - all count as a hit on the "
					+ "head, they differ in position and armor.\n"
					+ "Visible = recommended. Checks every box individually and takes the first "
					+ "one that is really FREE from the eye. If the enemy is behind a "
					+ "wall edge, half the head is covered - aiming at the covered half "
					+ "means shooting into the wall. Order of preference: head center, face, jaw, skull top, back of head, "
					+ "ears, front neck, back neck (with \"Choose zone by armor\" the least "
					+ "armored first). If none is free, the "
					+ "preferred one is taken.\n"
					+ "HeadCenter = always the big head box (HeadCommon), without a check.\n"
					+ "Face = the eye area (Eyes). Smaller, but the spot that helmets "
					+ "cover least often.\n"
					+ "Jaw = Jaw, just below.\n"
					+ "Skull = ParietalHead, on top."));

			BoxHoehe = Eintrag.B(c, "2 Target", "Height within head box", 0.72f, new ConfigDescription(
				"WHERE in the hit box to aim. 0 = bottom edge, 0.5 = middle, 1 = top edge. "
				+ "The middle of the head box is at chin height, not in the middle of the skull - "
				+ "at 0.5 the assist therefore visibly aimed too low. The value is converted to the "
				+ "actual height of the box, so it adapts by itself "
				+ "when the enemy is crouched or another box is chosen.",
				new AcceptableValueRange<float>(0f, 1f)));
			VomFeuerpunkt = Eintrag.B(c, "9 Legacy Modes - Target", "Aim angle from fire point instead of camera", defaultValue: true, Alt(new ConfigDescription(
					"The angle to the target used to be calculated from the CAMERA. "
					+ "The bullet starts at the muzzle, though, which sits quite a bit "
					+ "lower and further forward. At short range this offset is not a rounding error: "
					+ "10 cm of distance are already 0.57 degrees at 10 m - more than the error the assist "
					+ "is meant to remove in the first place. That is exactly why the measured "
					+ "muzzle error rose in close combat (0.70 degrees under 10 m versus "
					+ "0.30 degrees at 55-80 m), although nothing was aimed any worse there.\n\n"
					+ "When enabled, the aim angle is calculated from the fire point. A side effect that is NOT a bug: "
					+ "the crosshair then visibly sits slightly beside the enemy up close - "
					+ "that is parallax, and it belongs there. The shot "
					+ "lands, not the crosshair.\n\n"
					+ "The turn-rate measurement for target tracking deliberately stays on "
					+ "the camera: the fire point wobbles with the weapon animation, "
					+ "and that wobble has no place in a speed measurement.")));
			BrustAusweichen = Eintrag.B(c, "2 Target", "Fall back to chest when head is covered",
				defaultValue: true,
				new ConfigDescription(
					"Only without \"Choose zone by armor\" (there a covered head zone drops out anyway). "
					+ "If NONE of the eight head boxes is free, the assist used to aim at the "
					+ "head anyway - right into the cover standing in front of it. When enabled it then takes the chest: larger, "
					+ "and above all actually hittable. In the raid of 18.09.2026 "
					+ "this concerned 6 of 1231 frames, so it is not a big lever - "
					+ "but in exactly those frames the shot was certainly wasted."));
			NurSichtbare = Eintrag.B(c, "2 Target", "Clear line of sight only", defaultValue: true, "On = enemies behind walls are skipped.");
			NurOptisch = Eintrag.B(c, "2 Target", "Only visible targets (cover blocks even if penetrable)", defaultValue: true,
				new ConfigDescription(
					"On = visibility means what you can SEE, not where a bullet would get through. Every opaque "
					+ "obstacle hides an enemy - tarps, fabric, cardboard, thin sheet metal, wooden boards, plastic, "
					+ "car bodies - even if your round would penetrate it. Only really see-through things count as "
					+ "clear: clear glass (not frosted/milky), broken glass, chain-link fence and grates (they have "
					+ "gaps), open windows (nothing there), low grass; bushes, tree crowns and tall grass by depth "
					+ "(\"Foliage depth that hides\"). At least one of head, chest or pelvis must be visible for the "
					+ "assist to pull. Applies to aiming, zone choice, the AFK guard (it only fires at a visible "
					+ "enemy) and the ESP visible/covered display. "
					+ "Off = old behavior (penetrable cover counts as clear, \"Shoot-through from probability\")."));

			DurchschussIgnorieren = Eintrag.B(c, "2 Target", "Ignore shoot-through obstacles", defaultValue: true,
				"On = glass, chain-link fence, grates, tall grass and the like do "
				+ "NOT count as a sight obstruction. They stop the line-of-sight ray, but "
				+ "not the bullet - without this exception the assist drops enemies "
				+ "behind a window pane although you can shoot them. "
				+ "The rating comes from the game itself (material type and "
				+ "penetration values of the collider that was hit), not from a "
				+ "guessed list. Bodies never count as permeable.");

			DurchschussSchwelle = Eintrag.B(c, "2 Target", "Shoot-through from probability", 0.5f,
				new ConfigDescription(
					"Only used when \"Only visible targets\" is off. For everything that is not see-through anyway (wood, sheet metal, plastic ...): "
					+ "from which probability it counts as permeable. Calculated as in the "
					+ "game with your OWN loaded round: only if its penetration power "
					+ "is above the material's level, then chance = obstacle chance of the "
					+ "round + chance of the material. 1 = only what surely goes through.",
					new AcceptableValueRange<float>(0f, 1f)));
			NurKugelEbenen = Eintrag.B(c, "2 Target", "Check only layers bullets travel on", defaultValue: true,
				new ConfigDescription(
					"The line-of-sight ray used to run over ALL Unity layers. As a result it was stopped by "
					+ "things no bullet flies through - above all the "
					+ "invisible cubes of the visibility system (\"Cube (4)\" and "
					+ "similar, reported in the log as [no ballistic collider]). "
					+ "In an open field such a cube stood 11 m in front of an enemy at "
					+ "162 m and the aim assist did nothing at all. When enabled, only the layers the game "
					+ "itself uses for projectiles are checked. Switching off restores the old behavior."));
			LaubVerdeckt = Eintrag.B(c, "2 Target", "Bushes and foliage block aim assist", defaultValue: true,
				new ConfigDescription(
					"On = an enemy hidden behind or inside a bush, tree crown or tall grass counts as covered, "
					+ "even though a bullet would pass through. Uses the same foliage layer the game's bots use "
					+ "for their own vision (bush and tree trigger volumes), plus colliders made of the material "
					+ "\"tall grass\". Low grass on the ground never blocks. At least one of head, chest or pelvis "
					+ "must be clearly visible for the assist to act. Off = old behavior (foliage is ignored)."));
			LaubTiefe = Eintrag.B(c, "2 Target", "Foliage depth that hides (m)", 0.3f,
				new ConfigDescription(
					"How much foliage the line to a body point may cross before it counts as covered "
					+ "(length of the line inside bush/tree volumes). The game's bots stop seeing "
					+ "through foliage at 0.4-0.8 m. Smaller = stricter.",
					new AcceptableValueRange<float>(0f, 2f)));
			Wechselvorsprung = Eintrag.B(c, "2 Target", "Target switch margin (pixels)", 40f, new ConfigDescription("The current target is kept as long as no other one is better by at least this many pixels. Prevents jumping between two enemies standing next to each other. 0 = always the nearest.", new AcceptableValueRange<float>(0f, 300f)));
			ScavsAuslassen = Eintrag.B(c, "3 Exclusions", "Scavs", defaultValue: false, "");
			PmcsAuslassen = Eintrag.B(c, "3 Exclusions", "PMCs", defaultValue: false, "");
			BosseAuslassen = Eintrag.B(c, "3 Exclusions", "Bosses and guards", defaultValue: false, "");
			Nachziehen = Eintrag.B(c, "9 Legacy Modes - Movement", "Pull speed", 60f, Alt(new ConfigDescription("How fast the weapon pulls onto the target, in 1/second. High = hard and fast, low = soft. IMPORTANT: this value is independent of the frame rate - unlike a per-frame smoothing factor, which pulls faster by itself at high fps and changes its speed with every stutter.", new AcceptableValueRange<float>(2f, 200f))));
			SoftaimHoechstens = Eintrag.B(c, "9 Legacy Modes - Movement", "Soft aim maximum degrees per second", 80f, Alt(new ConfigDescription(
					"ONLY for \"Assist type\" = LegacySoftAim. "
					+ "How much the assist may contribute per second at most in soft aim mode. "
					+ "THIS is the setting for the feel: "
					+ "small = the assist only nudges gently and you lead, large = it "
					+ "takes the fine work off you. It can never overrule you, "
					+ "because your own rotation is left untouched. 80 is deliberately "
					+ "restrained - if it takes over too little, raise it; "
					+ "if it still feels sticky, go down to 40.",
					new AcceptableValueRange<float>(10f, 600f))));
			Totzone = Eintrag.B(c, "9 Legacy Modes - Movement", "Dead zone (degrees)", 0.05f, Alt(new ConfigDescription("Below this deviation no more correction is made. Prevents a fine constant jitter right on the target.", new AcceptableValueRange<float>(0f, 1f))));

			MausVorrang = Eintrag.B(c, "9 Legacy Modes - Movement", "Own mouse has priority", defaultValue: true, Alt("On = as soon as you turn fast yourself, the assist lets go. Without this "
				+ "it resets your view direction every frame and you cannot get away from "
				+ "a target once it is acquired."));

			MausSchwelle = Eintrag.B(c, "9 Legacy Modes - Movement", "Priority above x degrees per second", 50f, Alt(new ConfigDescription(
					"At which OWN turn speed the assist lets go. What is measured "
					+ "is the difference between what the assist last set "
					+ "and what is actually there in the next frame - that is your mouse. "
					+ "Too small and even recoil makes it let go; too large and you "
					+ "cannot get off the target. 50 is a calm starting value.",
					new AcceptableValueRange<float>(5f, 400f))));

			MausNachlauf = Eintrag.B(c, "9 Legacy Modes - Movement", "Then do not pull for x seconds", 0.25f, Alt(new ConfigDescription(
					"How long the assist stays off after your last turn. Without "
					+ "this delay it snaps back to the old target immediately between two "
					+ "mouse movements.",
					new AcceptableValueRange<float>(0f, 2f))));
			NachfuehrungStaerke = Eintrag.B(c, "9 Legacy Modes - Movement", "Track moving targets", 1f, Alt(new ConfigDescription("The most important setting against \"hits standing targets well, moving ones badly\". Plain pulling ALWAYS stays a bit behind a walking enemy - the lag is turn speed divided by pull speed. Here the turn speed of the aim line is measured and exactly that is turned along. 1.0 = lag removed completely. 0 = off, behaves as before. Above 1.0 it runs ahead of the target.", new AcceptableValueRange<float>(0f, 1.5f))));
			NachfuehrungRuhe = Eintrag.B(c, "9 Legacy Modes - Movement", "Tracking smoothing (seconds)", 0.08f, Alt(new ConfigDescription("Over how much time the measured turn speed is averaged. Small = reacts immediately to direction changes, but picks up every twitch. Large = calmer, lags briefly on sidesteps.", new AcceptableValueRange<float>(0.02f, 0.5f))));
			NachfuehrungHoechstens = Eintrag.B(c, "9 Legacy Modes - Movement", "Tracking maximum degrees per second", 150f, Alt(new ConfigDescription("Safety cap. Prevents an outlier in the measurements from yanking the weapon away.", new AcceptableValueRange<float>(10f, 400f))));
			FallAusgleich = Eintrag.B(c, "5 Lead", "Compensate bullet drop", defaultValue: true, "Raises the aim point by what the bullet drops on the way to the target - calculated against the distance your optic is currently zeroed for. Without it the shot is only right at the zero distance and goes too low beyond it.");
			VorhaltAn = Eintrag.B(c, "5 Lead", "Enabled", defaultValue: true, "Aims at moving enemies where they will be when the bullet arrives. Off = always aim directly at them.");
			VorhaltFaktor = Eintrag.B(c, "5 Lead", "Factor", 1f, new ConfigDescription("1.0 = the calculated flight time unchanged. The ballistics come from the game itself; normally nothing needs doing here. If you shoot behind: increase.", new AcceptableValueRange<float>(0f, 3f)));
			VorhaltHoechstens = Eintrag.B(c, "5 Lead", "Maximum (meters)", 4f, new ConfigDescription("Safety limit against outliers in the movement data.", new AcceptableValueRange<float>(0.5f, 20f)));
			VorhaltAbTempo = Eintrag.B(c, "5 Lead", "Only above (m/s)", 1.2f, new ConfigDescription("Below this the assist aims directly. Anyone who is just raising the weapon or turning gets no lead. Walking is about 2 m/s.", new AcceptableValueRange<float>(0f, 5f)));
			VorhaltRuhe = Eintrag.B(c, "5 Lead", "Smoothing (seconds)", 0.15f, new ConfigDescription("Over how much time the measured speed of the enemy is averaged. Small = follows direction changes immediately, but picks up every twitch. Large = calm, lags on sidesteps. NOTE, meaning changed: the old setting \"Beruhigung\" was a share per FRAME and therefore acted completely differently at 144 fps than at 60. The old entry in the cfg is no longer read.", new AcceptableValueRange<float>(0.02f, 1f)));
			VorhaltRuheMin = Eintrag.B(c, "5 Lead", "Minimum smoothing (seconds)", 0.06f,
				new ConfigDescription(
					"Lower bound for the smoothing of the target speed, "
					+ "independent of the flight time. Up close the flight time is so "
					+ "short that without this bound almost the instantaneous value "
					+ "is used - the lead direction then jitters and the aim point jumps. "
					+ "Chosen too high, the lead reacts sluggishly to direction changes and "
					+ "comes out too small: with 0.12 s the lead probe reported -24 cm, "
					+ "at about 0.05 s it was -4 cm. The probe in the log "
					+ "is the yardstick - it should be as close to 0 as possible.",
					new AcceptableValueRange<float>(0f, 0.5f)));
			Bildvorhalt = Eintrag.B(c, "5 Lead", "Compensate frame delay (frames)", 1f,
				new ConfigDescription(
					"Compensates your OWN delay, not the bullet's flight. The aim point "
					+ "is calculated at the start of a frame; by the time the shot is fired the "
					+ "target has moved on. Measured: at 7 degrees/s target rotation and 43 ms per "
					+ "frame that is 0.30 degrees - exactly the residual error that "
					+ "remained in close combat. 1 = lead by one frame, 0 = off. At a high frame rate "
					+ "it acts weaker by itself, because a frame is then shorter.",
					new AcceptableValueRange<float>(0f, 3f)));
			NurWaagerecht = Eintrag.B(c, "5 Lead", "Horizontal movement only", defaultValue: true, "On = the up and down while walking is ignored.");
			RueckstossAusgleich = Eintrag.B(c, "9 Legacy Modes - Recoil", "Compensate recoil", 0.8f, Alt(new ConfigDescription("The bullet leaves the MUZZLE, not the camera - confirmed in the game code (WeaponDirection). With recoil the muzzle climbs away from the camera: the view direction sits cleanly on the head, the burst still goes over it. With single fire this is barely noticeable, with sustained fire it grows with every shot. Here the view direction is shifted so that the MUZZLE points at the target. 1.0 = compensate fully, 0 = off. Only acts while aiming down sights; when hip-firing the weapon is permanently skewed, that is not recoil but the stance.", new AcceptableValueRange<float>(0f, 1f))));
			RueckstossRuhe = Eintrag.B(c, "9 Legacy Modes - Recoil", "Smoothing (seconds)", 0.04f, Alt(new ConfigDescription("Smooths the jitter of the weapon animation so that it does not carry through one to one into the view direction. Small = follows the recoil immediately, large = calmer, lags on fast bursts.", new AcceptableValueRange<float>(0.005f, 0.3f))));
			MuendungNachregeln = Eintrag.B(c, "9 Legacy Modes - Recoil", "Correct muzzle", defaultValue: true, Alt(new ConfigDescription(
					"THE answer to \"once it has locked on it no longer readjusts\". "
					+ "Previously the offset between camera and muzzle was calculated "
					+ "FORWARD and subtracted - open-loop control. In the log of the raid of 18.09.2026 it removed "
					+ "only about a tenth of the offset: the camera was 0.04 degrees off the head, the muzzle "
					+ "0.34 degrees below, and that did not change no matter how long you held on. "
					+ "When enabled, the place the MUZZLE "
					+ "really points is measured instead, and the remainder is corrected away cumulatively - "
					+ "until it is gone. That is the difference between "
					+ "\"calculated correctly once\" and \"keeps correcting until it sits\".")));
			MuendungVerstaerkung = Eintrag.B(c, "9 Legacy Modes - Recoil", "Correction speed", 6f, Alt(new ConfigDescription(
					"How fast the remainder is corrected away, in 1/second. 6 means "
					+ "roughly: after just under a second the remaining error is gone. "
					+ "Chosen too high the control starts to oscillate (the weapon "
					+ "lags when turning, that is a feedback loop) - then "
					+ "the aim point trembles, and the value should go down.",
					new AcceptableValueRange<float>(0f, 30f))));
			MuendungHoechstens = Eintrag.B(c, "9 Legacy Modes - Recoil", "Correction maximum (degrees)", 2f, Alt(new ConfigDescription(
					"Safety cap for the sum. Prevents the control from "
					+ "winding up further and further on a continuously wrong measurement.",
					new AcceptableValueRange<float>(0.1f, 8f))));
			RueckstossHoechstens = Eintrag.B(c, "9 Legacy Modes - Recoil", "Maximum (degrees)", 3f, Alt(new ConfigDescription("Safety cap. Tarkov's weapon lags behind when turning - if we turn against the offset, it lags further and the offset grows. This feedback is weak enough to stay stable with a strength below 1; the cap secures the rest.", new AcceptableValueRange<float>(0.5f, 10f))));
			HuefteAusgleich = Eintrag.B(c, "9 Legacy Modes - Recoil", "Compensate from hip", 1f, Alt(new ConfigDescription(
					"There used to be no compensation here at all: when hip-firing the weapon stands "
					+ "PERMANENTLY skewed relative to the camera, and a compensation turns the view direction "
					+ "away accordingly. It was measured, though, that the camera sits cleanly "
					+ "on the target while the MUZZLE is on average 2.8 degrees off - at 19 m "
					+ "about 90 cm. The shot surely misses. 0 = as before, "
					+ "1 = compensate fully.",
					new AcceptableValueRange<float>(0f, 1f))));
			HuefteHoechstens = Eintrag.B(c, "9 Legacy Modes - Recoil", "Hip maximum (degrees)", 8f, Alt(new ConfigDescription(
					"Own upper limit for hip compensation. It is larger than the one when "
					+ "aiming down sights, because the stance offset is larger there: measured "
					+ "median 3 degrees, in a tenth of the cases above 14. If the offset exceeds "
					+ "DOUBLE this limit, nothing is compensated at all - "
					+ "then the weapon is lowered or just being raised, and a "
					+ "compensation would only work against the animation.",
					new AcceptableValueRange<float>(0f, 20f))));
			VorhaltDaempfung = Eintrag.B(c, "5 Lead", "Reduce on direction change", 0.7f, new ConfigDescription("The lead assumes the enemy keeps walking straight. If he sidesteps, the assist aims where he WOULD have been - and that can be further off than no lead at all. Here it is measured how strongly he is currently changing direction, and the lead is reduced accordingly. 0 = off (always full lead), 1 = on a hard sidestep the lead drops out completely.", new AcceptableValueRange<float>(0f, 1f)));

			EspEinstellungen.Anlegen(c);

			// "7 AFK Guard" (since 1.4.0): emergency pause with automatic defense (AfkWache.cs).
			AfkEinstellungen.Anlegen(c);

			// "0 Quick Setup" (since 1.3.0): combines the most important settings.
			QuickSetup.Anlegen(c, vorher);

			// One time: take over values from the old German names.
			Migriert = Einstellungsumzug.Uebernehmen(c, vorher);

			// Only AFTER the transfer: now the user's values are in the
			// entries, and only against those can "Strength" be determined.
			QuickSetup.NachUebernahme(c, vorher);
		}

		/// <summary>How many settings were taken over from the German names at startup.</summary>
		public static int Migriert;
	}
	internal sealed class Flugbahn
	{
		private const int MaxMeter = 1000;

		private const float Schritt = 0.001f;

		private const float MaxZeit = 3f;

		private readonly float[] _fallBisMeter = new float[1001];

		private readonly float[] _zeitBisMeter = new float[1001];

		private static readonly Dictionary<string, Flugbahn> _bekannt = new Dictionary<string, Flugbahn>();

		internal static Flugbahn Fuer(AmmoTemplate patrone, float laufzuschlag)
		{
			string key = string.Concat(patrone._id, "|", laufzuschlag.ToString("0.00"));
			if (!_bekannt.TryGetValue(key, out var value))
			{
				value = new Flugbahn(patrone, laufzuschlag);
				_bekannt[key] = value;
			}
			return value;
		}

		/// <summary>
		/// Trajectory as in the game, recomputed step by step.
		///
		/// Previously: Shot.FormTrajectory + PredictedTrajectoryCalculation. Evidence
		/// TrajectoryCalculator.Initialize: only sets the start point - the path
		/// is only created DURING the flight (Next()); "history" comes from a
		/// pool (TrajectoryCalculatorHistory.Withdraw). So the query read
		/// entries of an EARLIER bullet or empty ones - in the raid of 02.11. this put the
		/// drop at 110 m at 72 instead of 60 cm, at 150 m at 108 instead of 117 cm,
		/// and the value stayed stuck per round for the whole session. In addition
		/// the calculator was never returned to the pool.
		///
		/// Now exactly TrajectoryCalculator.NextForPlayer (player bullets with
		/// gravity), step 0.01 s:
		///   k  = Shot.CalculateG1DragCoefficient(|v|) x m x 0.0014223 / (d^2 x BC)
		///   a  = g - 1.2 x (pi d^2 / 4) x k x |v|^2 / (2 m) x v/|v|
		///   x' = x + v x 0,01 + 0,00005 x a,  v' = v + a x 0,01
		/// Muzzle velocity InitialSpeed x Weapon.SpeedFactor as in
		/// BallisticsCalculator.CreateShot. Drop = distance below the launch line.
		/// </summary>
		private Flugbahn(AmmoTemplate patrone, float laufzuschlag)
		{
			float v0 = patrone.InitialSpeed * Mathf.Max(0.1f, laufzuschlag);
			float masse = patrone.BulletMassGram / 1000f;
			float d = patrone.BulletDiameterMilimeters / 1000f;
			float bc = Mathf.Max(0.001f, patrone.BallisticCoeficient);
			float bkoef = masse * 0.0014223f / (d * d * bc);
			float bremse = 1.2f * (d * d * Mathf.PI / 4f);
			float g = Physics.gravity.y;
			float px = 0f, py = 0f, vx = v0, vy = 0f, t = 0f;
			int i = 0;
			_zeitBisMeter[0] = 0f;
			_fallBisMeter[0] = 0f;
			i = 1;
			while (i <= 1000 && t < 3f)
			{
				float sp = Mathf.Sqrt(vx * vx + vy * vy);
				float k = EFT.Ballistics.Shot.CalculateG1DragCoefficient(sp) * bkoef;
				float f = (sp > 1E-04f) ? (bremse * k * sp * sp / (2f * masse) / sp) : 0f;
				float ax = 0f - f * vx;
				float ay = g - f * vy;
				float nx = px + vx * 0.01f + 5E-05f * ax;
				float ny = py + vy * 0.01f + 5E-05f * ay;
				float r0 = Mathf.Sqrt(px * px + py * py);
				float r1 = Mathf.Sqrt(nx * nx + ny * ny);
				while (i <= 1000 && r1 >= i)
				{
					float a = (r1 > r0) ? ((i - r0) / (r1 - r0)) : 1f;
					_zeitBisMeter[i] = t + 0.01f * a;
					_fallBisMeter[i] = 0f - (py + (ny - py) * a);
					i++;
				}
				px = nx;
				py = ny;
				vx += ax * 0.01f;
				vy += ay * 0.01f;
				t += 0.01f;
			}
			for (; i <= 1000; i++)
			{
				_zeitBisMeter[i] = t;
				_fallBisMeter[i] = _fallBisMeter[i - 1];
			}
		}

		internal float Fall(float entfernung)
		{
			if (entfernung <= 0f)
			{
				return 0f;
			}
			int num = Mathf.Clamp((int)entfernung, 0, 999);
			float t = Mathf.Clamp01(entfernung - (float)num);
			return Mathf.Lerp(_fallBisMeter[num], _fallBisMeter[num + 1], t);
		}

		internal float Zeit(float entfernung)
		{
			if (entfernung <= 0f)
			{
				return 0f;
			}
			int num = Mathf.Clamp((int)entfernung, 0, 999);
			float t = Mathf.Clamp01(entfernung - (float)num);
			return Mathf.Lerp(_zeitBisMeter[num], _zeitBisMeter[num + 1], t);
		}
	}
	[BepInPlugin("com.kaan.zielhilfe", "Zielhilfe (Aim Assist)", "2.0.0")]
	public class MainPlugin : BasePlugin
	{
		private readonly Zielsuche _suche = new Zielsuche();

		private readonly Nachfuehrung _nachfuehrung = new Nachfuehrung();

		private Player _letztesZiel;

		private bool _umschaltZustand;

		private bool _tasteWarUnten;

		// What the assist last set itself. If the rotation in the
		// next frame deviates from it, the difference comes from the player's
		// mouse (or from the game's recoil).
		private Vector2 _gesetzteDrehung;

		private bool _hatGesetzt;

		// In WHICH frame it was last set. Without this,
		// _gesetzteDrehung goes stale: the assist only pulls in the frames in which it
		// has a target (4.8 % of all frames in the last raid). In all others
		// _gesetzteDrehung stays put while the player keeps turning.
		// At the next target the rotation of MANY frames is then divided by the
		// duration of ONE frame - up to 7324 deg/s were measured this way,
		// which no mouse can do. That triggered the mouse priority and locked the
		// assist for 0.25 s, precisely in the 2nd and 3rd frame of an encounter:
		// in 64 % of encounters, i.e. while swinging onto the target.
		private int _gesetztImBild = -99;

		private float _mausVorrangBis;

		public static float EigeneDrehrate;

		public static bool MausHatVorrang;

		private float _letzteDiagnose;

		private bool _kamerasGemeldet;

		private float _klemmt;

		private float _letzterFehlerGieren;

		private float _letzterFehlerNicken;

		/// <summary>Is the aim assist active in this frame (key held / Always)? For the ESP setting "only with aim assist".</summary>
		public static bool HilfeAktiv;

		public override void Load()
		{
			Einstellungen.Anlegen(base.Config);
			// 5.0: own MonoBehaviours must be known to IL2CPP. EspZeichner
			// is only attached in EnemyEsp.Awake, so register it beforehand.
			ClassInjector.RegisterTypeInIl2Cpp<EspZeichner>();
			AddComponent<EnemyEsp>();
			AddComponent<AfkWache>();
			ZielhilfeHost.Plugin = this;
			AddComponent<ZielhilfeHost>();
			if (Einstellungen.Migriert > 0)
			{
				Log.LogInfo("[Zielhilfe] Migrated " + Einstellungen.Migriert + " settings from the German names");
			}
			string entfernt = Einstellungen.WaisenEntfernen(base.Config);
			if (entfernt.Length > 0)
			{
				Log.LogInfo("[Zielhilfe] Removed obsolete entries from the cfg: " + entfernt);
			}
			SoftAim.Protokoll = base.Log;
			Aufzeichnung.Protokoll = base.Log;
			// The hooks into the game (intercept mouse movement, shot, hit,
			// impact) - each on its own, so that a missing target does not
			// take the others down with it.
			Haken("Mouse hook", () => new MausEingabe().Enable());
			Haken("Shot hook", () => new SchussAbgriff().Enable());
			Haken("Impact hook", () => new EinschlagAbgriff().Enable());
			Haken("Bullet end hook", () => new KugelEndeAbgriff().Enable());
			Haken("Bullet start hook", () => new KugelAbgriff().Enable());
			// Overridden methods: ArmorPlateCollider does not call the
			// base, therefore a separate hook per class.
			Haken("Hit hook", () => new TrefferAbgriff(TrefferAbgriff.Ziel(typeof(BodyPartCollider))).Enable());
			Haken("Plate hit hook", () => new TrefferAbgriff(TrefferAbgriff.Ziel(typeof(ArmorPlateCollider))).Enable());
			Log.LogInfo("[Zielhilfe] Ready. Hotkey: " + Einstellungen.Taste.Value.ToString() + ", type: " + Einstellungen.Art.Value + ", mode: " + Einstellungen.Modus.Value);
		}

		private void Haken(string name, Action einschalten)
		{
			try
			{
				einschalten();
			}
			catch (Exception ex)
			{
				Log.LogError("[Zielhilfe] " + name + " failed: " + ex);
			}
		}

		internal void Update()
		{
			HilfeAktiv = false;
			QuickSetup.Tick();
			try
			{
				bool flag = Einstellungen.Diagnose.Value && Time.time - _letzteDiagnose > Einstellungen.DiagnoseTakt.Value;
				if (!Einstellungen.An.Value)
				{
					return;
				}
				if (!Spielzugriff.ImRaid)
				{
					if (flag)
					{
						_letzteDiagnose = Time.time;
						Log.LogInfo("[Zielhilfe] no raid active");
					}
					return;
				}
				if (AfkWache.Aktiv)
				{
					// The AFK guard aims and shoots by itself (AfkWache.cs). The
					// normal assist rests completely meanwhile - otherwise two controllers would pull
					// on the same view direction. For the ESP ("only with aim assist")
					// the guard counts as an active assist.
					HilfeAktiv = true;
					SoftAim.Vergessen();
					_suche.Vergessen();
					_nachfuehrung.Vergessen();
					_letztesZiel = null;
					return;
				}
				bool maus = Einstellungen.Art.Value == Zielmodus.SoftAimMouse;
				bool flag2 = Zieht(maus ? Einstellungen.SoftWann.Value : Einstellungen.Modus.Value);
				Player ich = Spielzugriff.Ich;
				Camera kamera = Spielzugriff.Kamera;
				if (maus && flag2 && Einstellungen.SoftNurAnschlag.Value && !SoftAim.ImAnschlag(ich))
				{
					flag2 = false;
				}
				if (maus && flag2 && !SoftAim.WaffeBereit(ich, out _))
				{
					// No firearm ready to shoot (knife, grenade, reload,
					// malfunction ...): no target search, so no zones either.
					flag2 = false;
				}
				HilfeAktiv = flag2;
				Player ziel = null;
				Vector3 zielpunkt = Vector3.zero;
				bool flag3 = false;
				if (ich != null && kamera != null && (flag2 || flag))
				{
					// Once per frame remember what belongs to ME - both
					// sight checks then skip that.
					Zielpunkt.EigeneMerken(ich);
					// Which axis the search cone lies around. The old kinds search
					// as before around the camera view direction. Soft Aim by mouse
					// checks the radius around the LINE OF FIRE (fire point +
					// barrel direction after AdjustShotVectors) - otherwise the search would pick
					// opponents by a different measure than the correction then
					// applies, and from the hip (muzzle a few degrees off the
					// screen center) exactly the opponents the weapon points at would drop out.
					Vector3 achseOrt = kamera.transform.position;
					Vector3 achse = kamera.transform.forward;
					float grenzeGrad = Einstellungen.BlickfeldGrad.Value;
					if (maus)
					{
						// Suchen computes the limit per opponent from their distance
						// (Einstellungen.RadiusGrad); this value is replaced there.
						grenzeGrad = Einstellungen.RadiusGrad(10f);
						if (Rueckstoss.Schusslinie(ich, out var schussOrt, out var schussRichtung))
						{
							achseOrt = schussOrt;
							achse = schussRichtung;
						}
					}
					flag3 = _suche.Suchen(ich, kamera, achseOrt, achse, grenzeGrad, maus, out ziel, out zielpunkt);
				}
				if (flag && !_kamerasGemeldet)
				{
					_kamerasGemeldet = true;
					Log.LogInfo("[Zielhilfe] Cameras in raid: " + Spielzugriff.AlleKameras());
					// Show once which head hitboxes the model has and where their
					// center lies relative to the head bone. The bone sits at the
					// base of the neck - the numbers show how far off it is.
					Log.LogInfo("[Zielhilfe] Head boxes on own player (center "
						+ "relative to head bone, up/distance): " + Zielpunkt.Kopfboxen(ich));
				}
				if (flag)
				{
					_letzteDiagnose = Time.time;
					Log.LogInfo($"[Zielhilfe] key={Einstellungen.Taste.Value} pressed={flag2} " + $"me={ich != null} camera={Spielzugriff.Kameraquelle} " + $"alive={_suche.Gesamt} outFriend={_suche.RausFreund} outFaction={_suche.RausFraktion} " + $"outFar={_suche.RausEntfernung} outBehind={_suche.RausHinterKamera} " + $"outNoBone={_suche.RausKeinKnochen} " + $"outFov={_suche.RausBlickfeld} outSight={_suche.RausSicht} " + $"left={_suche.Uebrig} | nearest enemy {_suche.NaechsterAbstand:0} px " + $"= {_suche.NaechsterWinkel:0.00}° from center | camera field of view " + $"{((kamera != null) ? kamera.fieldOfView : 0f):0.0}° | limit " + ((Einstellungen.BlickfeldGrad.Value > 0f) ? $"{Einstellungen.BlickfeldGrad.Value:0.0}°" : $"{Einstellungen.Blickfeld.Value:0} px") + Zielsuche.GrenzeText(_suche.NaechsterGrenze, _suche.NaechsterGrenzeEntf, _suche.NaechsterWinkel) + ((_suche.LetztesHindernis.Length > 0) ? (" | sight blocked by " + _suche.LetztesHindernis) : "") + " | aim point: " + ((Zielpunkt.LetzteWahl.Length > 0) ? Zielpunkt.LetzteWahl : Zielpunkt.LetzteQuelle) + ((Zielpunkt.LetzterVersatz > 0.001f) ? $" | lead shifts {Zielpunkt.LetzterVersatz * 100f:0} cm = {Zielpunkt.LetzterVersatzGrad:0.000}° [sideways {Zielpunkt.LetzterVersatzSeitlich * 100f:0} cm, up {Zielpunkt.LetzterVersatzHoch * 100f:0} cm]" : "") + ((Zielpunkt.ProbeText.Length > 0) ? (" | lead probe " + Zielpunkt.ProbeText) : "") + ((Zielpunkt.LetzterBildvorhalt > 0.001f) ? $" | frame delay {Zielpunkt.LetzterBildvorhalt * 100f:0} cm" : "") + ((Zielpunkt.LetzteBoxlage.Length > 0) ? (" | head boxes " + Zielpunkt.LetzteBoxlage) : "") + ((Zielpunkt.LetzteBoxhebung != 0f) ? $" | box lift {Zielpunkt.LetzteBoxhebung * 100f:0.0} cm" : "") + ((Zielpunkt.LetzterBoxfehler.Length > 0) ? (" | BOX ERROR " + Zielpunkt.LetzterBoxfehler) : "") + ((Zielpunkt.LetzteEntfernung > 0f) ? $" | {Zielpunkt.LetzteEntfernung:0} m, scope zeroed at {(Zielpunkt.LetzteEinschiessung < 0 ? $"{-Zielpunkt.LetzteEinschiessung} m (default!)" : $"{Zielpunkt.LetzteEinschiessung} m")}" : "") + ((Zielpunkt.LetzterFall != 0f) ? $" | drop compensation {Zielpunkt.LetzterFall * 100f:0} cm [drop {Zielpunkt.FallBeiZiel * 100f:0}/{Zielpunkt.FallBeiEinschuss * 100f:0} cm, zeroing acts {Zielpunkt.NullungWirkt * 100f:0}%, v0 {Zielpunkt.Muendungstempo:0} m/s]" : "") + $" | {1f / Mathf.Max(0.0001f, Time.smoothDeltaTime):0} fps ({Time.smoothDeltaTime * 1000f:0} ms/frame)" + $" | aim line turns {(maus ? SoftAim.ZielRate.x : _nachfuehrung.Gieren):0.0}°/s horizontal, " + $"{(maus ? SoftAim.ZielRate.y : _nachfuehrung.Nicken):0.0}°/s vertical" + (MausHatVorrang ? " | MOUSE HAS PRIORITY" : "") + $" | own rotation {EigeneDrehrate:0}°/s" + " | residual error " + $"{_letzterFehlerGieren:0.000}° / {_letzterFehlerNicken:0.000}°" + ((Rueckstoss.MuendungZumZiel >= 0f) ? $" | MUZZLE to target {Rueckstoss.MuendungZumZiel:0.000}° (horizontal {Rueckstoss.FehlerGieren:0.000}°, vertical {Rueckstoss.FehlerNicken:0.000}°)" : "") + Aufzeichnung.Diagnose() + (maus ? SoftAim.Diagnose() : ((Einstellungen.Art.Value == Zielmodus.LegacySoftAim) ? $" | SOFTAIM, cap {Einstellungen.SoftaimHoechstens.Value:0}°/s" : " | LOCK-ON")) + $" | readjustment {Rueckstoss.NachGieren:0.00}° / {Rueckstoss.NachNicken:0.00}°" + ((Zielpunkt.LetzteParallaxe > 0.001f) ? $" | origin fire point, {Zielpunkt.LetzteParallaxe * 100f:0} cm beside the camera" : " | origin camera") + $" | direction change {Zielpunkt.LetzterWechsel:0.00}" + $" | muzzle vs. camera {Rueckstoss.LetzterGieren:0.00}° / " + $"{Rueckstoss.LetzterNicken:0.00}°" + (Rueckstoss.ImAnschlag ? " (ADS)" : $" | HIP, not compensated: {Rueckstoss.HuefteGieren:0.00}° / {Rueckstoss.HuefteNicken:0.00}°"));
				}
				if (!flag2 || !flag3 || !maus)
				{
					// No fresh target for the mouse correction - then it
					// must not use one from an earlier frame either.
					SoftAim.Vergessen();
				}
				if (!flag2)
				{
					_suche.Vergessen();
					_nachfuehrung.Vergessen();
					Rueckstoss.Vergessen();
					Rueckstoss.Aufgeben();
					_letztesZiel = null;
					ZonenRuhe.Instanz.Vergessen();
					Zielpunkt.LetzteWahl = "";
					Zielpunkt.LetzterVersatz = 0f;
					Zielpunkt.LetzterVersatzGrad = 0f;
				}
				else if (flag3)
				{
					if (!Spiel.Gleich(ziel, _letztesZiel))
					{
						_nachfuehrung.Vergessen();
						// The accumulated remainder belonged to the old opponent.
						Rueckstoss.Aufgeben();
						_letztesZiel = ziel;
					}
					// Only now, for the ONE chosen target, search for the head box
					// that is currently clear. In the search pass that would be eight rays
					// per opponent and frame.
					Knochen stelle = PunktWaehlen(ich, ziel, kamera, maus && Einstellungen.ZoneNachPanzerung.Value, ref zielpunkt, out bool kopfZu);
					Vector3 vorVorhalt = zielpunkt;
					if (maus)
					{
						// Soft Aim by mouse puts the LINE OF FIRE on the aim point,
						// not the scope. This calculates out the elevation from zeroing
						// and the aim point must carry the whole bullet
						// drop (case b in Fallausgleich). Rueckstoss.Versatz and
						// readjustment do not run in this kind - without this line
						// a leftover value from an old kind would sit here.
						Rueckstoss.AktiverAnteil = 1f;
					}
					zielpunkt = Zielpunkt.MitVorhalt(ich, ziel, zielpunkt);
					// How far do lead and drop compensation push the point away from the
					// box? A head is a good 20 cm in size - anything beyond that
					// misses, no matter how cleanly the box was chosen.
					Vector3 versatz = zielpunkt - vorVorhalt;
					Zielpunkt.LetzterVersatz = versatz.magnitude;
					Zielpunkt.LetzterVersatzHoch = versatz.y;
					Zielpunkt.LetzterVersatzSeitlich =
						new Vector3(versatz.x, 0f, versatz.z).magnitude;
					Vector3 augeOrt = (kamera != null)
						? kamera.transform.position
						: (ich.Position + Vector3.up * 1.5f);
					Zielpunkt.LetzterVersatzGrad =
						Vector3.Angle(vorVorhalt - augeOrt, zielpunkt - augeOrt);
					if (maus)
					{
						// Do not turn - only store for the mouse correction.
						ZonenMerken(ziel, zielpunkt, vorVorhalt, versatz, kopfZu, stelle,
							Vector3.Distance(ich.Position, vorVorhalt));
					}
					else
					{
						Hinziehen(ich, kamera, zielpunkt);
					}
				}
			}
			catch (Exception ex)
			{
				Log.LogWarning("[Zielhilfe] " + ex.Message);
			}
		}

		/// <summary>
		/// Chooses the spot and the point (before lead/drop) for the ONE target:
		/// by armor (Panzerung.Waehlen) or the configured body part
		/// including clear head box and chest fallback. zielpunkt comes in with the point
		/// from the target search (Zielpunkt.Fuer) and stays if nothing better
		/// is found. Shared by the aim assist and the AFK guard (since 1.4.0).
		/// </summary>
		internal static Knochen PunktWaehlen(Player ich, Player ziel, Camera kamera, bool nachPanzerung, ref Vector3 zielpunkt, out bool kopfZu)
		{
			kopfZu = false;
			Knochen stelle = Einstellungen.Ziel.Value;
			SoftAim.ZonenGrund = "body part";
			if (nachPanzerung)
			{
				// For this kind replaces the fixed body part including
				// the head box and chest fallback logic: the same sight check
				// per head box, just in the order of the armor, and a
				// covered head zone is dropped.
				stelle = Panzerung.Waehlen(ich, ziel, kamera, out zielpunkt, out kopfZu);
			}
			else if (Einstellungen.Ziel.Value == Knochen.Head
				&& Einstellungen.Kopfziel.Value == Kopfbox.Visible
				&& Zielpunkt.SichtbareBox(ziel, kamera, out var boxmitte, out var boxname))
			{
				// Not a single head box clear? Then there is cover in front.
				// Aiming at the head then means shooting into the
				// cover - the chest is larger and often clear beside it.
				// Do not switch head <-> chest on every flicker of sight
				// (ZonenRuhe, Ruhe.cs): covered only goes to the chest after a short time,
				// back only once the head has been clear for a while in a row.
				bool kopfFrei = !boxname.EndsWith("(covered)");
				bool ausweichen = Einstellungen.BrustAusweichen != null && Einstellungen.BrustAusweichen.Value;
				if (ZonenRuhe.Instanz.Schritt(ziel, Time.time, kopfFrei, ausweichen))
				{
					zielpunkt = Zielpunkt.Koerper(ziel);
					Zielpunkt.LetzteWahl = "Chest(head covered)";
					kopfZu = true;
				}
				else
				{
					zielpunkt = boxmitte;
					Zielpunkt.LetzteWahl = boxname
						+ $"+{zielpunkt.y - ziel.Position.y:0.00}m";
				}
			}
			else
			{
				Zielpunkt.LetzteWahl = "";
			}
			if (!nachPanzerung && kopfZu)
			{
				stelle = Knochen.Chest;
			}
			return stelle;
		}

		private readonly Zone[] _zonen = new Zone[4];

		// Sight per zone debounced (Ruhe.cs): a zone only counts as blocked after ZoneZuSek
		// of uninterrupted cover and only as clear again after ZoneFreiSek of uninterrupted
		// clearance. Without this, Soft Aim pulls back and forth between head and torso
		// frame by frame when sight flickers.
		private readonly Entprellung[] _zonenSicht = { new Entprellung(), new Entprellung(), new Entprellung(), new Entprellung() };

		private const float ZoneZuSek = 0.25f;

		private const float ZoneFreiSek = 0.3f;

		private readonly Collider[][] _kollider = { new Collider[8], new Collider[8], new Collider[8], new Collider[8] };

		/// <summary>
		/// Sets up the hit zones of the chosen opponent for Soft Aim by mouse:
		/// the zone of the configured body part (preferred zone, aim point =
		/// the chosen point including head box choice) and the others of head,
		/// torso, pelvis as fallback (aim point = center of their hull). All
		/// zones are shifted by the same lead/bullet drop. If the head is
		/// covered and it therefore fell back to the chest, the head zone
		/// is dropped - otherwise the fallback would pull into the cover again.
		/// </summary>
		private void ZonenMerken(Player ziel, Vector3 zielpunkt, Vector3 vorVorhalt, Vector3 versatz, bool kopfZu, Knochen stelle, float entfernung)
		{
			int anzahl = 0;
			int wunsch = -1;
			// Sight PER ZONE in every frame, from the fire point: a zone behind
			// cover does not pull - neither attraction nor magnet, turn-along or
			// boost. If the preferred zone is covered, only the clear zone remains.
			Vector3 start = Zielpunkt.SichtStart(Spielzugriff.Ich, Spielzugriff.Kamera);
			SoftAim.SichtGrund = "";
			for (int i = 0; i < 4; i++)
			{
				Knochen art = (Knochen)i;
				SoftAim.SichtZonen[i] = -1;
				// Blocked zones do not pull as fallback either - unless they are
				// the chosen (fallback or configured) zone itself.
				if (art != stelle && !Einstellungen.Erlaubt(art))
				{
					continue;
				}
				if (art == Knochen.Head && kopfZu)
				{
					// No head box clear (SichtbareBox).
					SoftAim.SichtZonen[i] = 0;
					continue;
				}
				EBodyPartColliderType[] typen = Trefferzonen.Typen(art);
				bool nurDurchschlagbar = art == Knochen.Head && Einstellungen.ZoneNachPanzerung.Value;
				if (!Trefferzonen.Bilden(ziel, art.ToString(), typen, versatz, _kollider[i], nurDurchschlagbar, out var z))
				{
					continue;
				}
				Vector3 pruefpunkt = (art == stelle) ? vorVorhalt : (z.Mitte - versatz);
				bool roh = Zielpunkt.Sichtlinie(start, pruefpunkt, ziel, out var grund, out _, out _);
				bool frei = _zonenSicht[i].Schritt(ziel, Time.time, roh, ZoneFreiSek, ZoneZuSek);
				SoftAim.SichtZonen[i] = !frei ? 0 : ((roh && grund.StartsWith("through")) ? 2 : 1);
				if (art == stelle)
				{
					SoftAim.SichtGrund = grund;
				}
				if (!frei)
				{
					continue;
				}
				if (art == stelle)
				{
					z.Ziel = zielpunkt;
					wunsch = anzahl;
				}
				_zonen[anzahl++] = z;
			}
			if (anzahl == 0)
			{
				SoftAim.Vergessen();
				return;
			}
			// Turn-along gets the MOMENTARY speed of the target (since 1.4.4) and the
			// lead of this frame (whose change moves the aim point along).
			// Both come from the MitVorhalt call directly before (Update).
			Vector3 tempoRoh = Zielpunkt.VorhaltTempoRoh;
			tempoRoh.y = 0f;
			SoftAim.Merken(ziel, _zonen, anzahl, wunsch, entfernung, tempoRoh, Zielpunkt.VorhaltVektor);
		}

		internal void LateUpdate()
		{
			try
			{
				if (Spielzugriff.ImRaid)
				{
					Einschlaege.Tick();
				}
				else
				{
					Einschlaege.RaidVorbei();
				}
			}
			catch (Exception ex)
			{
				Aufzeichnung.FehlerMelden(ex);
			}
			try
			{
				if (Einstellungen.KampfAufzeichnung.Value && Spielzugriff.ImRaid)
				{
					Aufzeichnung.Bild(Spielzugriff.Ich, Spielzugriff.Kamera);
				}
				else
				{
					Aufzeichnung.RaidVorbei();
				}
			}
			catch (Exception ex)
			{
				Aufzeichnung.FehlerMelden(ex);
			}
		}

		internal void OnDestroy()
		{
			Aufzeichnung.RaidVorbei();
		}

		private bool Zieht(Ausloeser wann)
		{
			switch (wann)
			{
			case Ausloeser.Always:
				return true;
			case Ausloeser.ToggleKey:
			{
				bool flag = TasteUnten();
				if (flag && !_tasteWarUnten)
				{
					_umschaltZustand = !_umschaltZustand;
				}
				_tasteWarUnten = flag;
				return _umschaltZustand;
			}
			default:
				return TasteUnten();
			}
		}

		private static bool TasteUnten()
		{
			KeyCode value = Einstellungen.Taste.Value;
			return value switch
			{
				KeyCode.Mouse0 => Input.GetMouseButton(0), 
				KeyCode.Mouse1 => Input.GetMouseButton(1), 
				KeyCode.Mouse2 => Input.GetMouseButton(2), 
				KeyCode.Mouse3 => Input.GetMouseButton(3), 
				KeyCode.Mouse4 => Input.GetMouseButton(4), 
				KeyCode.Mouse5 => Input.GetMouseButton(5), 
				KeyCode.Mouse6 => Input.GetMouseButton(6), 
				_ => Input.GetKey(value), 
			};
		}

		private void Hinziehen(Player ich, Camera kamera, Vector3 zielWelt)
		{
			Vector3 vector = ((kamera != null) ? kamera.transform.position : (ich.Position + Vector3.up * 1.5f));
			// Origin for the TARGET ANGLE: the point where the bullet starts.
			// The camera is kept alongside - it is still needed for the
			// turn rate measurement and the diagnostics.
			Vector3 ursprung = vector;
			if (Einstellungen.VomFeuerpunkt != null && Einstellungen.VomFeuerpunkt.Value)
			{
				try
				{
					if (ich.HandsController is Player.FirearmController waffe0)
					{
						Vector3 fp = waffe0.FireportPosition;
						// Guard against the case that the weapon is just being
						// switched and the point is still at the origin.
						if ((fp - vector).sqrMagnitude < 4f)
						{
							ursprung = fp;
						}
					}
				}
				catch
				{
				}
			}
			Zielpunkt.LetzteParallaxe = (ursprung - vector).magnitude;
			Vector3 vector2 = zielWelt - ursprung;
			if (!(vector2.sqrMagnitude < 0.0001f))
			{
				vector2.Normalize();
				float num = Mathf.Atan2(vector2.x, vector2.z) * 57.29578f;
				float num2 = (0f - Mathf.Asin(Mathf.Clamp(vector2.y, -1f, 1f))) * 57.29578f;
				float deltaTime = Time.deltaTime;
				Vector3 relativTempo = Zielpunkt.LetztesTempo - ((ich != null) ? ich.Velocity : Vector3.zero);
				// DELIBERATELY the camera and not the fire point: the fire point
				// swings with the weapon animation, and this swinging would come
				// through as target rotation. The difference in angle is
				// second order here, the noise would be first order.
				_nachfuehrung.Messen(vector, zielWelt, relativTempo, deltaTime);
				_nachfuehrung.Beitrag(deltaTime, out var gieren, out var nicken);
				Rueckstoss.Versatz(ich, kamera, deltaTime, out var gieren2, out var nicken2);
				num += gieren2;
				num2 += nicken2;
				// And on top of that the readjustment from what the muzzle
				// would REALLY have hit in the last frame. Its measure is
				// the camera error of the last frame: as long as that is large,
				// the assist is still swinging in and there is nothing to readjust.
				Rueckstoss.Nachregeln(deltaTime,
					Mathf.Max(Mathf.Abs(_letzterFehlerGieren), Mathf.Abs(_letzterFehlerNicken)),
					out var nachG, out var nachN);
				num += nachG;
				num2 += nachN;
				Vector2 rotation = ich.Rotation;

				// --- Priority for your own mouse ---------------------------
				// The assist SETS the view direction anew every frame. Without this
				// brake you could no longer get away from a target once acquired.
				// The emergency brake only exists because holding kept the pointer
				// captured. In soft aim mode the rotation is never set,
				// only added to - there is nothing to be freed
				// from, and every lock would just be a hole in the assist.
				bool weich = Einstellungen.Art.Value == Zielmodus.LegacySoftAim;
				if (weich)
				{
					MausHatVorrang = false;
					EigeneDrehrate = 0f;
				}
				if (Einstellungen.MausVorrang.Value && !weich)
				{
					// Only compare if the reference point comes from the immediately
					// preceding frame. Otherwise you measure not the mouse
					// but the gap in which the assist did not run at all.
					if (_hatGesetzt && Time.frameCount == _gesetztImBild + 1 && deltaTime > 0.0001f)
					{
						float quer = Mathf.Abs(Mathf.DeltaAngle(_gesetzteDrehung.x, rotation.x));
						float hoch = Mathf.Abs(Mathf.DeltaAngle(_gesetzteDrehung.y, rotation.y));
						EigeneDrehrate = Mathf.Max(quer, hoch) / deltaTime;
						if (EigeneDrehrate > Einstellungen.MausSchwelle.Value)
						{
							_mausVorrangBis = Time.time + Einstellungen.MausNachlauf.Value;
						}
					}
					else
					{
						// No usable reference point: do not judge in this frame.
						// The value is zeroed, so that the log
						// does not keep showing the old one.
						EigeneDrehrate = 0f;
					}
					if (Time.time < _mausVorrangBis)
					{
						// Do not pull. Discard the remembered rotation, otherwise
						// your own movement counts as a deviation again in the next frame
						// and the priority keeps itself alive.
						_hatGesetzt = false;
						_letzterFehlerGieren = 0f;
						_letzterFehlerNicken = 0f;
						MausHatVorrang = true;
						return;
					}
					MausHatVorrang = false;
				}

				float value = Einstellungen.Totzone.Value;
				if (!(Mathf.Abs(gieren) > 0.0005f) && !(Mathf.Abs(nicken) > 0.0005f) && Mathf.Abs(Mathf.DeltaAngle(rotation.x, num)) < value && Mathf.Abs(Mathf.DeltaAngle(rotation.y, num2)) < value)
				{
					// In the dead zone nothing is turned - then the current
					// rotation is the right reference for the next frame. Otherwise
					// calmly staying on the target counts as mouse movement
					// in the next frame.
					_gesetzteDrehung = rotation;
					_hatGesetzt = true;
					_gesetztImBild = Time.frameCount;
					_letzterFehlerGieren = 0f;
					_letzterFehlerNicken = 0f;
					return;
				}
				float value2 = 1f - Mathf.Exp((0f - Einstellungen.Nachziehen.Value) * deltaTime);
				value2 = Mathf.Clamp01(value2);
				bool vollerZug = true;
				if (weich)
				{
					// Soft aim: do NOT set, but push.
					//
					// The difference is the whole point. When setting, it does
					// not matter what the mouse did in the same frame - the
					// value is overwritten, and the pointer sticks. Here
					// everything the mouse did is already in rotation and
					// is preserved; only the correction is added, and it
					// is capped at SoftaimHoechstens degrees per second.
					// So the player always turns at full speed
					// and the assist adds at most its cap on top.
					float fehlerX = Mathf.DeltaAngle(rotation.x, num);
					float fehlerY = Mathf.DeltaAngle(rotation.y, num2);
					float deckel = Einstellungen.SoftaimHoechstens.Value * deltaTime;
					float wunschX = fehlerX * value2;
					float wunschY = fehlerY * value2;
					float zugX = Mathf.Clamp(wunschX, 0f - deckel, deckel);
					float zugY = Mathf.Clamp(wunschY, 0f - deckel, deckel);
					// If it was capped, the assist pulls with full force and
					// still cannot keep up - then a remaining
					// error is normal and no reason for the emergency stop.
					vollerZug = Mathf.Abs(wunschX) <= deckel
								&& Mathf.Abs(wunschY) <= deckel;
					ich.Rotation = new Vector2(rotation.x + zugX + gieren,
											   rotation.y + zugY + nicken);
				}
				else
				{
					ich.Rotation = new Vector2(Mathf.LerpAngle(rotation.x, num, value2) + gieren, Mathf.LerpAngle(rotation.y, num2, value2) + nicken);
				}
				_gesetzteDrehung = ich.Rotation;
				_hatGesetzt = true;
				_gesetztImBild = Time.frameCount;
				_letzterFehlerGieren = Mathf.DeltaAngle(ich.Rotation.x, num);
				_letzterFehlerNicken = Mathf.DeltaAngle(ich.Rotation.y, num2);
				Rueckstoss.FehlerZumZiel(ich, vector, zielWelt);
				Notaus(deltaTime, vollerZug);
			}
		}

		private void Notaus(float dt, bool vollerZug)
		{
			float num = Mathf.Max(Mathf.Abs(_letzterFehlerGieren), Mathf.Abs(_letzterFehlerNicken));
			if (num > 2f && vollerZug)
			{
				_klemmt += dt;
			}
			else
			{
				_klemmt = 0f;
			}
			if (_klemmt > 0.5f)
			{
				_nachfuehrung.Vergessen();
				_klemmt = 0f;
				if (Einstellungen.Diagnose.Value)
				{
					Log.LogWarning($"[Zielhilfe] Emergency stop: was {num:0.0}° off the target, " + "target tracking reset.");
				}
			}
		}
	}
	internal class Nachfuehrung
	{
		private bool _hat;

		public float LetzterBeitragGieren;

		public float LetzterBeitragNicken;

		public float Gieren { get; private set; }

		public float Nicken { get; private set; }

		public void Vergessen()
		{
			_hat = false;
			Gieren = 0f;
			Nicken = 0f;
			LetzterBeitragGieren = 0f;
			LetzterBeitragNicken = 0f;
		}

		public void Messen(Vector3 kamera, Vector3 zielpunkt, Vector3 relativTempo, float dt)
		{
			if (dt <= 0.0001f)
			{
				return;
			}
			Vector3 vector = zielpunkt - kamera;
			if (vector.sqrMagnitude < 0.09f)
			{
				Gieren = 0f;
				Nicken = 0f;
				return;
			}
			Vector3 vector2 = vector + relativTempo * 0.05f;
			if (vector2.sqrMagnitude < 0.09f)
			{
				Gieren = 0f;
				Nicken = 0f;
				return;
			}
			float current = Mathf.Atan2(vector.x, vector.z) * 57.29578f;
			float target = Mathf.Atan2(vector2.x, vector2.z) * 57.29578f;
			float current2 = (0f - Mathf.Asin(Mathf.Clamp(vector.normalized.y, -1f, 1f))) * 57.29578f;
			float target2 = (0f - Mathf.Asin(Mathf.Clamp(vector2.normalized.y, -1f, 1f))) * 57.29578f;
			float num = Mathf.DeltaAngle(current, target) / 0.05f;
			float num2 = Mathf.DeltaAngle(current2, target2) / 0.05f;
			if (!_hat)
			{
				_hat = true;
				Gieren = num;
				Nicken = num2;
			}
			else
			{
				float value = Einstellungen.NachfuehrungRuhe.Value;
				float t = ((value <= 0.001f) ? 1f : (1f - Mathf.Exp((0f - dt) / value)));
				Gieren = Mathf.Lerp(Gieren, num, t);
				Nicken = Mathf.Lerp(Nicken, num2, t);
			}
			float value2 = Einstellungen.NachfuehrungHoechstens.Value;
			Gieren = Mathf.Clamp(Gieren, 0f - value2, value2);
			Nicken = Mathf.Clamp(Nicken, 0f - value2, value2);
		}

		public void Beitrag(float dt, out float gieren, out float nicken)
		{
			float value = Einstellungen.NachfuehrungStaerke.Value;
			gieren = Gieren * dt * value;
			nicken = Nicken * dt * value;
			LetzterBeitragGieren = gieren;
			LetzterBeitragNicken = nicken;
		}
	}
	internal static class Rueckstoss
	{
		public static float LetzterGieren;

		public static float LetzterNicken;

		// For hip fire there is NO compensation (see below), but the offset
		// is measured anyway - otherwise you do not know how big the problem
		// in close combat is at all.
		public static float HuefteGieren;

		public static float HuefteNicken;

		public static bool ImAnschlag;

		// How strongly the muzzle was turned onto the aim point in THIS
		// frame - 0 = not at all, 1 = fully. The drop compensation depends on it:
		// if the muzzle itself points at the target, the elevation from
		// zeroing is calculated out and the aim point must carry the whole drop.
		public static float AktiverAnteil;

		// THE decisive number: angle between the muzzle and the direction
		// to the aim point. The residual error only measures camera against aim point - but the
		// bullet leaves the muzzle. Only this value tells whether the
		// shot hits the head.
		public static float MuendungZumZiel = -1f;

		// The same error, but signed and separated into sideways/up -
		// only this way can it be regulated away instead of just displayed.
		public static float FehlerGieren;

		public static float FehlerNicken;

		private static bool _hatFehler;

		// Accumulated correction. That is the difference from the old
		// feed-forward calculation: what one frame did not manage remains
		// and continues to be reduced in the next.
		private static float _nachGieren;

		private static float _nachNicken;

		public static float NachGieren => _nachGieren;

		public static float NachNicken => _nachNicken;

		private static float _gieren;

		private static float _nicken;

		public static void Vergessen()
		{
			_gieren = 0f;
			_nicken = 0f;
			LetzterGieren = 0f;
			LetzterNicken = 0f;
			AktiverAnteil = 0f;
			// WARNING: the accumulated readjustment is deliberately NOT
			// cleared here. Vergessen() also runs when only the feed-forward compensation
			// is off or the weapon could not be accessed for a moment - otherwise the sum
			// would start at zero again every frame. It is cleared via Aufgeben(),
			// namely on target change and when there is no target.
		}

		/// <summary>
		/// Resets only the accumulated readjustment. Needed on every
		/// target change: the remainder left over with the old opponent has
		/// no business with the new one.
		/// </summary>
		public static void Aufgeben()
		{
			_nachGieren = 0f;
			_nachNicken = 0f;
			_hatFehler = false;
		}

		/// <summary>
		/// The actual control loop on the MUZZLE.
		///
		/// It measures where the muzzle really pointed in the last
		/// frame (FehlerZumZiel). The remainder is accumulated and added
		/// to the target value - until it has disappeared. Unlike the
		/// feed-forward calculation this needs no model of HOW the offset
		/// arises; it is enough to see it.
		///
		/// It only accumulates when the camera is already close to the aim point.
		/// Otherwise the sum would fill up during the swing-in and then yank the
		/// weapon past the target.
		/// </summary>
		public static void Nachregeln(float dt, float kamerafehler,
									  out float gieren, out float nicken)
		{
			gieren = 0f;
			nicken = 0f;
			if (Einstellungen.MuendungNachregeln == null
				|| !Einstellungen.MuendungNachregeln.Value)
			{
				Aufgeben();
				return;
			}
			if (_hatFehler)
			{
				// Tell the drop compensation. It computes differently depending
				// on WHAT ends up pointing at the aim point: if the scope points
				// there, the zeroing already raises the barrel by itself; if the
				// MUZZLE points there, this raise is calculated out and the aim point
				// must carry the whole bullet drop.
				//
				// And that is exactly what this control loop does: it turns the muzzle
				// onto the aim point. Looked up in the game code,
				// WeaponDirection = Fireport.TransformDirection(
				//   ProceduralWeaponAnimation.ShotDirection), and ShotDirection
				// comes from CalculateShotDirectionForIron - so from rear sight,
				// front sight and the zeroing distance of the weapon. The zeroing
				// is therefore already in the barrel direction; whoever turns the
				// muzzle onto the target calculates it out.
				//
				// Without this line the calculation was only right by chance, namely
				// as long as the feed-forward compensation was at 1 anyway.
				AktiverAnteil = 1f;
			}
			if (_hatFehler && kamerafehler < 1f)
			{
				float v = Einstellungen.MuendungVerstaerkung.Value;
				float grenze = Einstellungen.MuendungHoechstens.Value;
				_nachGieren = Mathf.Clamp(_nachGieren + FehlerGieren * v * dt,
										  0f - grenze, grenze);
				_nachNicken = Mathf.Clamp(_nachNicken + FehlerNicken * v * dt,
										  0f - grenze, grenze);
			}
			gieren = _nachGieren;
			nicken = _nachNicken;
		}

		public static void Versatz(Player ich, Camera kamera, float dt, out float gieren, out float nicken)
		{
			gieren = 0f;
			nicken = 0f;
			float value = Einstellungen.RueckstossAusgleich.Value;
			if (value <= 0.001f || ich == null || kamera == null)
			{
				Vergessen();
				return;
			}
			try
			{
				ImAnschlag = ich.ProceduralWeaponAnimation != null
							 && ich.ProceduralWeaponAnimation.IsAiming;
				if (!ImAnschlag)
				{
					// From the hip there used to be NO compensation - the
					// weapon there is permanently tilted relative to the camera, that is
					// posture and not recoil. But the measurement
					// disproved that: the camera sat cleanly on the target, the
					// MUZZLE was 2.8 degrees off on average. So now it is
					// compensated here too, with its own strength and
					// its own upper limit.
					Messen(ich, kamera, out HuefteGieren, out HuefteNicken);
					float huefte = ((Einstellungen.HuefteAusgleich != null)
						? Mathf.Clamp01(Einstellungen.HuefteAusgleich.Value) : 0f);
					if (huefte <= 0.001f)
					{
						Vergessen();
						return;
					}
					float grenze = ((Einstellungen.HuefteHoechstens != null)
						? Einstellungen.HuefteHoechstens.Value : 8f);
					// Weapon lowered or being raised: then do not counteract.
					if (Mathf.Sqrt(HuefteGieren * HuefteGieren + HuefteNicken * HuefteNicken)
						> grenze * 2f)
					{
						Vergessen();
						return;
					}
					float ruhe = Einstellungen.RueckstossRuhe.Value;
					float tH = ((ruhe <= 0.001f) ? 1f
						: (1f - Mathf.Exp((0f - Mathf.Max(0.0001f, dt)) / ruhe)));
					_gieren = Mathf.Clamp(Mathf.Lerp(_gieren, HuefteGieren, tH), 0f - grenze, grenze);
					_nicken = Mathf.Clamp(Mathf.Lerp(_nicken, HuefteNicken, tH), 0f - grenze, grenze);
					LetzterGieren = _gieren;
					LetzterNicken = _nicken;
					AktiverAnteil = huefte;
					gieren = (0f - _gieren) * huefte;
					nicken = (0f - _nicken) * huefte;
					return;
				}
				HuefteGieren = (HuefteNicken = 0f);
				// The direction in which the bullet REALLY flies (after
				// AdjustShotVectors), not the raw WeaponDirection. Previously
				// the raw vector stood here - at field of view 70 the offset was then
				// measured about 1.4 times too small, and the remainder stayed with the
				// readjustment, which only accumulates it slowly.
				if (!Schusslinie(ich, out _, out var weaponDirection))
				{
					Vergessen();
					return;
				}
				Vector3 forward = kamera.transform.forward;
				float b = Mathf.DeltaAngle(Gieren(forward), Gieren(weaponDirection));
				float b2 = Mathf.DeltaAngle(Nicken(forward), Nicken(weaponDirection));
				float value2 = Einstellungen.RueckstossRuhe.Value;
				float t = ((value2 <= 0.001f) ? 1f : (1f - Mathf.Exp((0f - Mathf.Max(0.0001f, dt)) / value2)));
				_gieren = Mathf.Lerp(_gieren, b, t);
				_nicken = Mathf.Lerp(_nicken, b2, t);
				float value3 = Einstellungen.RueckstossHoechstens.Value;
				_gieren = Mathf.Clamp(_gieren, 0f - value3, value3);
				_nicken = Mathf.Clamp(_nicken, 0f - value3, value3);
				LetzterGieren = _gieren;
				LetzterNicken = _nicken;
				AktiverAnteil = value;
				gieren = (0f - _gieren) * value;
				nicken = (0f - _nicken) * value;
			}
			catch
			{
				Vergessen();
			}
		}

		/// <summary>
		/// Measures how far the MUZZLE is off the aim point. That is the
		/// number that decides between hit and miss - independent
		/// of how cleanly the camera sits.
		/// </summary>
		public static void FehlerZumZiel(Player ich, Vector3 kameraOrt, Vector3 zielWelt)
		{
			MuendungZumZiel = -1f;
			try
			{
				if (!Schusslinie(ich, out var start, out var r))
				{
					return;
				}
				Vector3 zumZiel = zielWelt - start;
				if (zumZiel.sqrMagnitude < 0.0001f)
				{
					return;
				}
				Vector3 z = zumZiel.normalized;
				MuendungZumZiel = Vector3.Angle(r, z);
				// Sign: how much the MUZZLE has to turn to end up
				// on the target. Exactly that is added to the target value next.
				FehlerGieren = Mathf.DeltaAngle(Gieren(r), Gieren(z));
				FehlerNicken = Mathf.DeltaAngle(Nicken(r), Nicken(z));
				_hatFehler = true;
			}
			catch
			{
			}
		}

		/// <summary>
		/// The line of fire: start point and flight direction of the bullet, exactly as
		/// Player.FirearmController.Shot() passes them to the projectile
		/// (CurrentFireport.position + WeaponDirection, both through
		/// AdjustShotVectors). Direction normalized. False if no firearm
		/// is in hand.
		/// </summary>
		internal static bool Schusslinie(Player ich, out Vector3 start, out Vector3 richtung)
		{
			start = Vector3.zero;
			richtung = Vector3.zero;
			try
			{
				if (!(ich?.HandsController is Player.FirearmController waffe))
				{
					return false;
				}
				richtung = waffe.WeaponDirection;
				if (richtung.sqrMagnitude < 0.0001f)
				{
					return false;
				}
				// WeaponDirection is NOT the direction in which the bullet
				// flies. The game first pushes both values through
				// AdjustShotVectors - looked up in Player.FirearmController,
				// where Shot() and LauncherShot() do exactly that right before InitiateShot
				// (in 4.0.x the two were still called method_57/method_58).
				// The field of view un-distortion is in there:
				//
				//   CalculateScaleValueByFov: Lerp(1, 0.65, InverseLerp(50, 75, fov))
				//   AdjustShotVectors:        direction.z *= RibcageScaleCurrent
				//
				// At field of view 70 the factor is 0.72 - every angle deviation
				// thereby becomes about 1.4 times larger than WeaponDirection
				// suggests. Whoever regulates against the unadjusted vector
				// regulates onto the wrong point. So here the
				// game's own calculation is called instead of rebuilding it; it
				// also returns the correct start point of the bullet.
				// Measured from the MUZZLE, not from the camera. Previously
				// the camera position stood here - so the distance between
				// camera and muzzle was included in the angle as parallax, and the
				// more so the closer the target is: a 10 cm offset is already
				// 0.57 degrees at 10 m. So the value punished close combat
				// without anything being aimed wrong there. FireportPosition is
				// the point where the game really sends the bullet off.
				start = waffe.FireportPosition;
				try
				{
					waffe.AdjustShotVectors(ref start, ref richtung);
				}
				catch
				{
					// Should the signature ever change, better keep computing with the raw
					// values than not at all.
				}
				if (richtung.sqrMagnitude < 0.0001f)
				{
					return false;
				}
				richtung.Normalize();
				return true;
			}
			catch
			{
				return false;
			}
		}

		/// <summary>
		/// Measures the angle between view direction and muzzle - without
		/// compensating anything. Needed for the hip compensation and the diagnostics.
		/// As in Versatz: the shot direction after AdjustShotVectors, not the
		/// raw WeaponDirection.
		/// </summary>
		private static void Messen(Player ich, Camera kamera, out float gieren, out float nicken)
		{
			gieren = 0f;
			nicken = 0f;
			try
			{
				if (!Schusslinie(ich, out _, out var richtung))
				{
					return;
				}
				Vector3 blick = kamera.transform.forward;
				gieren = Mathf.DeltaAngle(Gieren(blick), Gieren(richtung));
				nicken = Mathf.DeltaAngle(Nicken(blick), Nicken(richtung));
			}
			catch
			{
			}
		}

		internal static float Gieren(Vector3 v)
		{
			return Mathf.Atan2(v.x, v.z) * 57.29578f;
		}

		internal static float Nicken(Vector3 v)
		{
			return (0f - Mathf.Asin(Mathf.Clamp(v.y, -1f, 1f))) * 57.29578f;
		}
	}
	internal static class Spielzugriff
	{
		public static string Kameraquelle = "?";

		public static GameWorld Welt
		{
			get
			{
				if (!Singleton<GameWorld>.Instantiated)
				{
					return null;
				}
				return Singleton<GameWorld>.Instance;
			}
		}

		public static Player Ich => Welt?.MainPlayer;

		public static Camera Kamera
		{
			get
			{
				if (EFT.CameraControl.CameraManager.Exist && EFT.CameraControl.CameraManager.Instance.Camera != null)
				{
					Kameraquelle = "CameraManager:" + EFT.CameraControl.CameraManager.Instance.Camera.name;
					return EFT.CameraControl.CameraManager.Instance.Camera;
				}
				Camera[] allCameras = Camera.allCameras;
				foreach (Camera camera in allCameras)
				{
					if (!(camera == null) && camera.isActiveAndEnabled)
					{
						string text = camera.name ?? "";
						if (text.IndexOf("fps", StringComparison.OrdinalIgnoreCase) >= 0 || text.IndexOf("base", StringComparison.OrdinalIgnoreCase) >= 0)
						{
							Kameraquelle = "searched:" + text;
							return camera;
						}
					}
				}
				Camera main = Camera.main;
				Kameraquelle = ((main != null) ? ("Camera.main:" + main.name) : "none");
				return main;
			}
		}

		public static bool ImRaid
		{
			get
			{
				if (!Singleton<AbstractGame>.Instantiated)
				{
					return false;
				}
				AbstractGame instance = Singleton<AbstractGame>.Instance;
				if (instance == null || instance.Status != GameStatus.Started)
				{
					return false;
				}
				return Welt?.MainPlayer != null;
			}
		}

		public static string AlleKameras()
		{
			List<string> list = new List<string>();
			Camera[] allCameras = Camera.allCameras;
			foreach (Camera camera in allCameras)
			{
				if (camera != null)
				{
					list.Add($"{camera.name}(depth {camera.depth:0})");
				}
			}
			return string.Join(", ", list.ToArray());
		}

		// The round REALLY fired last (from Player.FirearmController.Shot),
		// with the weapon and magazine it came from.
		private static Weapon _gefWaffe;

		private static object _gefMagazin;

		private static AmmoTemplate _gefPatrone;

		/// <summary>From the shot tap: this round has just been fired.</summary>
		public static void Gefeuert(Weapon w, Ammo ammo)
		{
			_gefWaffe = w;
			_gefMagazin = w?.GetCurrentMagazine();
			_gefPatrone = ammo?.Template as AmmoTemplate;
		}

		/// <summary>
		/// The round the next bullet will fly with - basis for drop,
		/// flight time and penetration.
		///
		/// Previously Weapon.CurrentAmmoTemplate (chamber, otherwise Magazin.Cartridges.Last).
		/// In the raid of 02.11. (Lighthouse, MP5) this returned AP 6.3 (v0 337) after the first
		/// shot, but what flew was demonstrably 7N31 (v0 482): flight time
		/// to impact for all 7 shots within one frame of the
		/// 7N31 model, AP 6.3 would be 1-2 frames later; drop below the line of fire
		/// on average +1 cm from the 7N31 model. So the drop compensation raised by
		/// 7 cm too high at 72 m -> shots over the head. The game sources show
		/// no difference (what is fired is SingleShotData.AmmoToFire = chamber,
		/// what is reloaded is Cartridges.Last); the cause of the contradiction is open
		/// and continues to be measured via "vorhergesagt"/"gefeuert" in the shot
		/// event. Until then: as long as weapon and magazine are the same,
		/// the round REALLY fired last counts (measurement instead of
		/// prediction); otherwise CurrentAmmoTemplate.
		/// </summary>
		public static AmmoTemplate Patrone(Player ich, out Weapon w)
		{
			w = ich?.HandsController?.Item as Weapon;
			if (w == null)
			{
				return null;
			}
			try
			{
				if (Spiel.Gleich(w, _gefWaffe) && _gefPatrone != null && Spiel.Gleich(w.GetCurrentMagazine(), _gefMagazin))
				{
					return _gefPatrone;
				}
				return w.CurrentAmmoTemplate;
			}
			catch
			{
				return null;
			}
		}

		/// <summary>Weapon.CurrentAmmoTemplate, only for the diagnostics (the game's prediction).</summary>
		public static AmmoTemplate Vorhersage(Player ich)
		{
			try
			{
				return (ich?.HandsController?.Item as Weapon)?.CurrentAmmoTemplate;
			}
			catch
			{
				return null;
			}
		}

		/// <summary>
		/// Is this bot hostile towards me? The game logic itself
		/// (BotsGroup.cs): listed as ally (IsAlly) = no; already entered as
		/// enemy (IsEnemy, e.g. after being shot at) = yes; otherwise the
		/// basic attitude IsPlayerEnemy (side, karma/HostileScavs, boss loyalty,
		/// friendly/warn/enemy types, Mark of Unknown). Without a bot brain (no
		/// BotOwner/BotsGroup) it counts as hostile - better to help than to
		/// pass over a real opponent.
		/// </summary>
		public static bool IstFeind(Player p, Player ich)
		{
			try
			{
				BotsGroup gruppe = p?.AIData?.BotOwner?.BotsGroup;
				if (gruppe == null || ich == null)
				{
					return true;
				}
				// Cast via object: the direct conversion Player -> IPlayer
				// required the Dissonance assembly at build time (base interface).
				IPlayer selbst = (IPlayer)(object)ich;
				if (gruppe.IsAlly(selbst))
				{
					return false;
				}
				if (gruppe.IsEnemy(selbst))
				{
					return true;
				}
				return Grundhaltung(gruppe, ich);
			}
			catch
			{
				return true;
			}
		}

		// 5.0-CHECK: BotsGroup.IsPlayerEnemy and BotSettings.IsPlayerEnemy no longer
		// exist. Rebuilt from the 4.1 method bodies with the values that
		// 5.0 still has - whether the game today determines the basic attitude the same
		// way can only be checked in a raid. The human is never an
		// AI, so the AI branch is omitted.
		private static bool Grundhaltung(BotsGroup gruppe, Player ich)
		{
			BotSettings einstellungen = gruppe._initialBot.Settings;
			BotGlobalsMindSettings denken = gruppe._initialBotMindSettings;
			bool laut = LautVorgaben(einstellungen, ich.Side);
			bool feind = false;
			switch (ich.Side)
			{
			case EPlayerSide.Usec:
				feind = laut || gruppe.IsPlayerBadUsec(ich);
				break;
			case EPlayerSide.Bear:
				feind = laut;
				break;
			case EPlayerSide.Savage:
				feind = ich.Loyalty.HostileScavs;
				if (laut)
				{
					feind = !gruppe.InitialBotType.IsBoss() || ich.Loyalty == null || feind
						|| !ich.Loyalty.BossNoAttack || denken.BOSS_IGNORE_LOYALTY;
				}
				break;
			}
			if (denken.CHECK_MARK_OF_UNKNOWS && (ich.Side == EPlayerSide.Usec || ich.Side == EPlayerSide.Bear)
				&& gruppe.GroupMarkOfUnknown.HasMarkOfUnknown(ich))
			{
				feind = false;
			}
			return feind;
		}

		/// <summary>What the backend or the bot setting says about the side
		/// (formerly BotSettings.IsPlayerEnemy).</summary>
		private static bool LautVorgaben(BotSettings einstellungen, EPlayerSide seite)
		{
			if (seite != EPlayerSide.Usec && seite != EPlayerSide.Bear && seite != EPlayerSide.Savage)
			{
				return false;
			}
			AdditionalHostilitySettings eigene = null;
			var alle = Singleton<IBotGame>.Instance.BotsController.BotLocationModifier.AdditionalHostilitySettings;
			if (alle != null)
			{
				foreach (AdditionalHostilitySettings a in alle)
				{
					if (a.BotRole == einstellungen._role)
					{
						eigene = a;
						break;
					}
				}
			}
			BotGlobalsMindSettings denken = einstellungen.FileSettings.Mind;
			EWarnBehaviour vorgabe = (seite == EPlayerSide.Usec) ? denken.DEFAULT_USEC_BEHAVIOUR
				: (seite == EPlayerSide.Bear) ? denken.DEFAULT_BEAR_BEHAVIOUR : denken.DEFAULT_SAVAGE_BEHAVIOUR;
			bool zufall = false;
			if (eigene != null)
			{
				EWarnBehaviour verhalten = (seite == EPlayerSide.Usec) ? eigene.UsecPlayerBehaviour
					: (seite == EPlayerSide.Bear) ? eigene.BearPlayerBehaviour : eigene.SavagePlayerBehaviour;
				if (verhalten.HasFlag(EWarnBehaviour.AlwaysFriends) || verhalten.HasFlag(EWarnBehaviour.Neutral)
					|| verhalten.HasFlag(EWarnBehaviour.Warn))
				{
					return false;
				}
				if (verhalten.HasFlag(EWarnBehaviour.AlwaysEnemies))
				{
					return true;
				}
				if (verhalten.HasFlag(EWarnBehaviour.ChancedEnemies))
				{
					int chance = (seite == EPlayerSide.Usec) ? eigene.UsecEnemyChance
						: (seite == EPlayerSide.Bear) ? eigene.BearEnemyChance : eigene.SavageEnemyChance;
					zufall = UnityEngine.Random.Range(0, 100) < chance;
					if (seite == EPlayerSide.Bear)
					{
						return zufall;
					}
				}
			}
			return vorgabe.HasFlag(EWarnBehaviour.AlwaysEnemies) || zufall;
		}

		public static bool IstScav(Player p)
		{
			ProfileInfo infoClass = p?.Profile?.Info;
			if (infoClass == null)
			{
				return false;
			}
			if (infoClass.Side == EPlayerSide.Savage)
			{
				return true;
			}
			string text = Rolle(infoClass);
			if (!text.Contains("assault") && !text.Contains("marksman"))
			{
				return text.Contains("cursed");
			}
			return true;
		}

		public static bool IstPmc(Player p)
		{
			ProfileInfo infoClass = p?.Profile?.Info;
			if (infoClass == null)
			{
				return false;
			}
			int side = (int)infoClass.Side;
			if (side == 1 || side == 2)
			{
				return !IstBoss(p);
			}
			return false;
		}

		public static bool IstBoss(Player p)
		{
			string text = Rolle(p?.Profile?.Info);
			if (!text.Contains("boss") && !text.Contains("follower") && !text.StartsWith("big") && !text.StartsWith("bird") && !text.Contains("knight"))
			{
				return text.Contains("sectant");
			}
			return true;
		}

		internal static string RolleKlein(Player p)
		{
			return Rolle(p?.Profile?.Info);
		}

		private static string Rolle(ProfileInfo info)
		{
			try
			{
				return (info?.Settings != null) ? info.Settings.Role.ToString().ToLowerInvariant() : "";
			}
			catch
			{
				return "";
			}
		}
	}
	internal enum Knochen
	{
		Head,
		Chest,
		Pelvis,
		Legs
	}

	/// <summary>
	/// Which hitbox on the head is aimed at.
	///
	/// In the game the head is not a single box but seven:
	/// HeadCommon, ParietalHead, BackHead, Ears, Eyes, Jaw, NeckFront, NeckBack
	/// (enum EBodyPartColliderType). All count as body part "Head",
	/// but differ in armor and position.
	///
	/// "Bone" is the old way: head bone plus a fixed height offset.
	/// The offset points up in WORLD coordinates and does not rotate with
	/// the head - if the opponent lies down or leans, the aim point slips
	/// off the head. The hitboxes do not have this problem.
	/// </summary>
	internal enum Kopfbox
	{
		Visible,
		HeadCenter,
		Face,
		Jaw,
		Skull
	}
	/// <summary>
	/// Decides whether an obstacle blocks the SHOT - not just the sight.
	///
	/// Glass, chain link fence, grating, tall grass, cardboard: all of this stops the
	/// sight ray, but not the bullet. Without this distinction
	/// the aim assist sorts out opponents behind a window pane,
	/// although you can shoot them without any problem.
	///
	/// The evaluation comes from the game itself: every shootable collider
	/// carries a BallisticCollider with material type and penetration values
	/// (PenetrationChance, PenetrationLevel). So we do not guess, but
	/// read it off.
	/// </summary>
	internal static class Durchschuss
	{
		// Materials you can SEE and SHOOT through. For these the
		// matter is clear regardless of the numbers.
		private static readonly HashSet<MaterialType> Durchsichtig =
			new HashSet<MaterialType>
			{
				MaterialType.Glass, MaterialType.GlassShattered,
				MaterialType.GlassVisor, MaterialType.Chainfence,
				MaterialType.Grate, MaterialType.GrassHigh,
				MaterialType.GrassLow, MaterialType.Cardboard,
				MaterialType.GarbagePaper, MaterialType.Fabric,
				MaterialType.GenericSoft
			};

		// Since 1.4.7 (report 09.11.: "The aim assist should not shoot through
		// covering obstacles"): what the EYE lets through. No longer included:
		// Fabric, Cardboard, GarbagePaper, GenericSoft (tarps, cloth, boxes,
		// trash - opaque, even if the bullet goes through). GlassVisor only sits
		// on helmets, so on a body - which covers anyway.
		// GrassHigh is judged by SichtlinieRechnen by depth (Laub), GrassLow is
		// grass near the ground (never covers, as in the foliage model of 1.4.6).
		// Not in the ray: the layer "TransparentCollider" - the bots see through
		// it (LookSensor mask HighPolyWithTerrainMaskAI = Terrain |
		// HighPolyCollider | Grass | Foliage), so the game itself treats it
		// as see-through.
		private static readonly HashSet<MaterialType> OptischDurchsichtig =
			new HashSet<MaterialType>
			{
				MaterialType.Glass, MaterialType.GlassShattered,
				MaterialType.Chainfence, MaterialType.Grate,
				MaterialType.GrassHigh, MaterialType.GrassLow
			};

		/// <summary>Sight purely optical ("Only visible targets ...")?</summary>
		public static bool NurOptisch => Einstellungen.NurOptisch != null && Einstellungen.NurOptisch.Value;

		// Frosted glass: the same material type Glass, recognizable only by the name of the
		// render material/shader. Determined once per collider ("" = clear).
		private static readonly Dictionary<Collider, string> _milchig = new Dictionary<Collider, string>(256);

		private static readonly string[] MilchWoerter = { "frost", "milk", "matt", "opaque", "frozen", "privacy" };

		private static string Milchig(Collider c, BallisticCollider b)
		{
			if (_milchig.TryGetValue(c, out string treffer))
			{
				return treffer;
			}
			if (_milchig.Count > 4096)
			{
				_milchig.Clear();
			}
			treffer = "";
			try
			{
				// Only renderers on the collider itself or the pane of the window
				// (WindowBreaker.Renderer) - not those of the parent object, that would often
				// be the frame.
				treffer = MilchigIn(c.GetComponent<Renderer>());
				if (treffer.Length == 0 && b != null && b.gameObject != c.gameObject)
				{
					treffer = MilchigIn(b.GetComponent<Renderer>());
				}
				if (treffer.Length == 0)
				{
					EFT.Interactive.WindowBreaker wb = c.GetComponentInParent<EFT.Interactive.WindowBreaker>();
					if (wb != null)
					{
						treffer = MilchigIn(wb.Renderer);
						if (treffer.Length == 0 && wb.Material != null)
						{
							treffer = MilchigName(wb.Material);
						}
					}
				}
			}
			catch
			{
				treffer = "";
			}
			_milchig[c] = treffer;
			return treffer;
		}

		private static string MilchigIn(Renderer r)
		{
			if (r == null)
			{
				return "";
			}
			Material[] mats = r.sharedMaterials;
			for (int i = 0; i < mats.Length; i++)
			{
				string t = MilchigName(mats[i]);
				if (t.Length > 0)
				{
					return t;
				}
			}
			return "";
		}

		private static string MilchigName(Material m)
		{
			if (m == null)
			{
				return "";
			}
			string n = (m.name + " " + ((m.shader != null) ? m.shader.name : "")).ToLowerInvariant();
			for (int i = 0; i < MilchWoerter.Length; i++)
			{
				if (n.Contains(MilchWoerter[i]))
				{
					return m.name;
				}
			}
			return "";
		}

		/// <summary>
		/// True if the bullet goes through this obstacle.
		///
		/// The reason is returned as an out value and NOT via a shared
		/// field: previously it held the text of the last examined collider,
		/// even if the check had exited earlier. The diagnostics thereby paired
		/// names and material wrongly.
		/// </summary>
		// The layers on which the game computes projectiles. Read off
		// LayerMaskClass: HighPolyWithTerrainMask | HitCollider, plus
		// doors, players and corpses. Everything else - visibility cubes,
		// AI barriers, pathfinding helpers - stops no bullet.
		private static int _ebenen = -1;

		private static readonly string[] EbenenNamen =
		{
			"Terrain", "HighPolyCollider", "HitCollider",
			"DoorLowPolyCollider", "Player", "Deadbody", "Interactive"
		};

		public static int Ebenenmaske()
		{
			if (Einstellungen.NurKugelEbenen == null || !Einstellungen.NurKugelEbenen.Value)
			{
				return -1;
			}
			if (_ebenen == -1)
			{
				int m = 0;
				for (int i = 0; i < EbenenNamen.Length; i++)
				{
					int e = LayerMask.NameToLayer(EbenenNamen[i]);
					if (e >= 0)
					{
						m |= 1 << e;
					}
				}
				// If not a single one is found - then rather check everything than
				// aim blindly through walls.
				_ebenen = ((m != 0) ? m : (-1));
			}
			return _ebenen;
		}

		/// <param name="nurDurchsichtig">
		/// AFK watch (since 1.4.3): only see-through things (glass, chain link, grates, grass,
		/// cloth, cardboard ...) count as clear, not "penetrable by game rule".
		/// Measured on the raid of 08.11. (Streets, 5.56 mm Pen 53): the rule called MetalThin
		/// (level 4) and Plastic (level 1) 100 % penetrable, WoodThick (level 25) 95 %;
		/// after that the target was hit across all recordings in only 16 % (MetalThin,
		/// 67 shots), 18 % (WoodThick, 45) and 0 % (Plastic, 32) - the rule does not
		/// compute fragmentation, deflection and multiple wall layers (car, trash can).
		/// Fabric on the other hand 77 % (22). The normal aim assist keeps the game rule.
		/// </param>
		/// <param name="optisch">
		/// Since 1.4.7: sight for the EYE (OptischDurchsichtig, frosted glass covers);
		/// penetration does not count then. Takes precedence over nurDurchsichtig.
		/// </param>
		public static bool Durchlaessig(Collider c, out string grund, bool nurDurchsichtig = false, bool optisch = false)
		{
			grund = "";
			if (c == null)
			{
				return false;
			}
			if (!Einstellungen.DurchschussIgnorieren.Value)
			{
				grund = "shoot-through disabled";
				return false;
			}
			try
			{
				BallisticCollider b = c.GetComponent<BallisticCollider>();
				if (b == null)
				{
					b = c.GetComponentInParent<BallisticCollider>();
				}
				if (b == null)
				{
					// Log the layer: only then can one tell afterwards
					// whether the obstacle was real or just a helper object.
					grund = "no ballistic collider, layer " + LayerMask.LayerToName(c.gameObject.layer);
					return false;
				}
				if (b is BodyPartCollider)
				{
					// A body is never "penetrable" - otherwise the assist aims
					// through the teammate standing in front of the enemy.
					grund = "body";
					return false;
				}
				MaterialType m = b.TypeOfMaterial;
				if (optisch)
				{
					if (!OptischDurchsichtig.Contains(m))
					{
						grund = $"{m} opaque (hides even if penetrable)";
						return false;
					}
					if (m == MaterialType.Glass)
					{
						string milch = Milchig(c, b);
						if (milch.Length > 0)
						{
							grund = $"Glass frosted ({milch})";
							return false;
						}
					}
					grund = $"{m} see-through";
					return true;
				}
				if (Durchsichtig.Contains(m))
				{
					grund = $"{m} see-through";
					return true;
				}
				if (nurDurchsichtig)
				{
					grund = $"{m} blocks (AFK guard: only see-through material counts as clear)";
					return false;
				}
				// Game rule (BallisticCollider.IsPenetrated): penetrate only if
				// PenetrationChance > 0 AND the cartridge's penetration power >
				// PenetrationLevel; then with probability
				// PenetrationChanceObstacle of the cartridge + PenetrationChance.
				// Previously anything with PenetrationChance >= threshold counted as clear -
				// regardless of one's own cartridge (wood/sheet metal wall with 9 mm).
				AmmoTemplate patrone = null;
				try
				{
					patrone = Spielzugriff.Patrone(Spielzugriff.Ich, out _);
				}
				catch
				{
				}
				float pen = (patrone != null) ? patrone.PenetrationPower : 0f;
				float chance = 0f;
				if (b.PenetrationChance >= float.Epsilon && pen > b.PenetrationLevel)
				{
					chance = Mathf.Clamp01(((patrone != null) ? patrone.PenetrationChanceObstacle : 0f) + b.PenetrationChance);
				}
				float schwelle = Einstellungen.DurchschussSchwelle.Value;
				if (chance > 0f && chance >= schwelle)
				{
					grund = $"{m} shoot-through (pen {pen:0} > {b.PenetrationLevel:0}, {chance * 100f:0} %)";
					return true;
				}
				grund = $"{m} blocks (pen {pen:0} / level {b.PenetrationLevel:0}, {chance * 100f:0} %)";
				return false;
			}
			catch (Exception ex)
			{
				grund = ex.GetType().Name;
				return false;
			}
		}

		/// <summary>Material type of the collider (BallisticCollider), if present.</summary>
		public static bool Material(Collider c, out MaterialType m)
		{
			m = default(MaterialType);
			try
			{
				BallisticCollider b = c.GetComponent<BallisticCollider>() ?? c.GetComponentInParent<BallisticCollider>();
				if (b == null || b is BodyPartCollider)
				{
					return false;
				}
				m = b.TypeOfMaterial;
				return true;
			}
			catch
			{
				return false;
			}
		}
	}

	/// <summary>
	/// Bushes and foliage as a sight obstacle (since 1.4.6).
	///
	/// Report of 09.11.: "The aim assist also aims through bushes, where I cannot
	/// see the enemy." The sight ray only ran over the bullet layers
	/// (Durchschuss.Ebenenmaske) and ignored triggers - but bushes are
	/// TreeInteractive objects with TRIGGER colliders on the "Foliage" layer
	/// (TreeInteractive: OnTriggerEnter/Stay -> AIData.StayInTree ->
	/// FoliageIntersectionSystem "triggerCollider"). Doubly invisible.
	///
	/// The bots do it like this (Assembly-CSharp):
	///  - LookSensor.Mask = LayersMaskController.HighPolyWithTerrainMaskAI
	///    = Terrain | HighPolyCollider | Grass | Foliage,
	///  - EnemyPartVision.DoCastAndCacheObstacles: Physics.Linecast with this
	///    mask (triggers count, queriesHitTriggers stays at the Unity default),
	///    a hit on Foliage -> ELookObstacleType.Tree, on Grass -> Grass,
	///  - ProcessVisionObstacles: Tree = length of the path INSIDE the sphere
	///    (SphereIntersectionLength), Grass a flat 0.6 m; method_7 turns this into
	///    sight: (1 - d/MAX_VISION_GRASS_METERS)/(1 + 1.5 d), from
	///    d >= MAX_VISION_GRASS_METERS (0.4-0.8 m in the bot data) the bot sees nothing.
	/// Same here: measure the path in foliage, from "Foliage depth that hides" on
	/// the point counts as covered. The Grass layer (low ground grass) NOT - for the bots
	/// it never covers completely (0.6 m < 0.8 m), and Kaan should not lose
	/// the assist at every tuft of grass. In addition, bullet colliders of material
	/// GrassHigh (penetrable for the bullet, not for the eye).
	/// </summary>
	internal static class Laub
	{
		private static int _maske = -1;

		private static readonly Il2CppStructArray<RaycastHit> _treffer = new Il2CppStructArray<RaycastHit>(32);

		// Segments [from, to] on the ray that lie in foliage.
		private static readonly float[] _von = new float[48];

		private static readonly float[] _bis = new float[48];

		private static int _anzahl;

		public static bool An => Einstellungen.LaubVerdeckt != null && Einstellungen.LaubVerdeckt.Value;

		public static int Maske()
		{
			if (_maske == -1)
			{
				int e = LayerMask.NameToLayer("Foliage");
				_maske = (e >= 0) ? (1 << e) : 0;
			}
			return _maske;
		}

		public static void Beginnen()
		{
			_anzahl = 0;
		}

		/// <summary>
		/// Remember the ray's path INSIDE this collider: entry from the
		/// ray hit, exit via a backward ray from the target point
		/// (if it does not hit, the target point lies inside the collider - the enemy is
		/// in the bush). If the ray starts inside the collider (own bush), Unity
		/// reports no hit: so one's own bush does not cover.
		/// </summary>
		public static void Merken(Collider c, float eintritt, Vector3 punkt, Vector3 richtung, float laenge)
		{
			if (_anzahl >= _von.Length)
			{
				return;
			}
			float austritt = laenge;
			try
			{
				if (c.Raycast(new Ray(punkt, -richtung), out RaycastHit h, laenge))
				{
					austritt = laenge - h.distance;
				}
			}
			catch
			{
			}
			if (austritt <= eintritt)
			{
				return;
			}
			_von[_anzahl] = eintritt;
			_bis[_anzahl] = austritt;
			_anzahl++;
		}

		/// <summary>Add foliage colliders along the path (ONE ray, triggers count).</summary>
		public static void Strahl(Vector3 start, Vector3 richtung, float laenge, Vector3 punkt, Player ziel,
								  Il2CppSystem.Collections.Generic.HashSet<Collider> zielKollider, Transform zielWurzel, ref string name)
		{
			int maske = Maske();
			if (maske == 0)
			{
				return;
			}
			int n = Physics.RaycastNonAlloc(start, richtung, _treffer, laenge, maske, QueryTriggerInteraction.Collide);
			for (int i = 0; i < n; i++)
			{
				Collider c = _treffer[i].collider;
				if (c == null || Zielpunkt.IstEigener(c) || (ziel != null && Zielpunkt.ZumZiel(c, zielKollider, zielWurzel)))
				{
					continue;
				}
				int vorher = _anzahl;
				Merken(c, _treffer[i].distance, punkt, richtung, laenge);
				if (_anzahl > vorher && name.Length == 0)
				{
					name = c.name;
				}
			}
		}

		/// <summary>Total length in foliage (overlapping spheres of one bush only once).</summary>
		public static float Tiefe()
		{
			// Insertion sort by entry - there are only a few.
			for (int i = 1; i < _anzahl; i++)
			{
				float v = _von[i], b = _bis[i];
				int j = i - 1;
				while (j >= 0 && _von[j] > v)
				{
					_von[j + 1] = _von[j];
					_bis[j + 1] = _bis[j];
					j--;
				}
				_von[j + 1] = v;
				_bis[j + 1] = b;
			}
			float summe = 0f;
			float a = 0f, e = -1f;
			for (int i = 0; i < _anzahl; i++)
			{
				if (_von[i] > e)
				{
					if (e > a)
					{
						summe += e - a;
					}
					a = _von[i];
					e = _bis[i];
				}
				else if (_bis[i] > e)
				{
					e = _bis[i];
				}
			}
			if (e > a)
			{
				summe += e - a;
			}
			return summe;
		}
	}

	internal static class Zielpunkt
	{
		private struct Glaettung
		{
			public Vector3 Tempo;

			public float Zeit;

			public float Wechsel;
		}

		public static string LetzteQuelle = "";

		private static readonly Dictionary<int, Glaettung> Verlauf = new Dictionary<int, Glaettung>();

		public static float LetzterFall;

		// Decisive at long range and invisible until now: target distance
		// and the zeroing distance of the optic. If the latter is wrong,
		// the drop compensation is systematically off.
		public static float LetzteEntfernung;

		public static int LetzteEinschiessung;

		// Raw values of the trajectory calculation. They allow checking whether the
		// amount of drop compensation is right - on a fixed-zero optic
		// it cannot be switched off, so it must be correct.
		public static float FallBeiZiel;

		public static float FallBeiEinschuss;

		public static float Muendungstempo;

		// How much the zeroing still contributes: 1 = full (optic leads),
		// 0 = not at all (muzzle is turned onto the target point).
		public static float NullungWirkt = 1f;

		public static Vector3 LetztesTempo;

		public static float LetzterWechsel;

		// Diagnostics only (impact recording): what MitVorhalt actually applied
		// in the last call. Does not affect the calculation.
		public static Player VorhaltZiel;

		public static int VorhaltBild = -99;

		/// <summary>Applied lead (m, world) including frame lag, without drop compensation.</summary>
		public static Vector3 VorhaltVektor;

		/// <summary>Smoothed velocity from which the lead was computed (m/s, world).</summary>
		public static Vector3 VorhaltTempoGl;

		/// <summary>Instantaneous velocity of the target (WirklichesTempo) in the same frame.</summary>
		public static Vector3 VorhaltTempoRoh;

		public static float VorhaltFlugzeit;

		/// <summary>Applied drop compensation (m, world y) in this call.</summary>
		public static float VorhaltFall;

		/// <summary>Point without lead and without drop (box/zone point), for reference.</summary>
		public static Vector3 VorhaltBasis;

		public static Vector3 Koerper(Player p)
		{
			PlayerBones playerBones = p?.PlayerBones;
			if (playerBones?.Ribcage != null)
			{
				return playerBones.Ribcage.position;
			}
			if (!(p != null))
			{
				return Vector3.zero;
			}
			return p.Position;
		}

		public static Vector3 Becken(Player p)
		{
			PlayerBones playerBones = p?.PlayerBones;
			// Like the zone selection (Pelvis.Original) - then the offset matches every frame.
			Transform pb = playerBones?.Pelvis?.Original;
			if (pb != null)
			{
				return pb.position;
			}
			return (p != null) ? p.Position : Vector3.zero;
		}

		// Raise above the head bone for the fallback without a head box (formerly
		// the slider "Kopf-Hoehenkorrektur in Metern", default 0.12 m).
		private const float KopfknochenHebung = 0.12f;

		public static Vector3 Fuer(Player p)
		{
			PlayerBones playerBones = p?.PlayerBones;
			if (playerBones == null)
			{
				LetzteQuelle = "NO BONES";
				if (!(p != null))
				{
					return Vector3.zero;
				}
				return p.Position;
			}
			Vector3 result;
			switch (Einstellungen.Ziel.Value)
			{
			case Knochen.Chest:
				result = ((playerBones.Ribcage != null) ? playerBones.Ribcage.position : p.Position);
				break;
			case Knochen.Pelvis:
				result = ((playerBones.Pelvis != null) ? playerBones.Pelvis.position : p.Position);
				break;
			case Knochen.Legs:
				result = Trefferzonen.Huelle(p, Trefferzonen.Oberschenkel, out var bh) ? bh.center : p.Position;
				break;
			default:
				if (Trefferbox(playerBones, Einstellungen.Kopfziel.Value, out var boxmitte, out var boxname))
				{
					// The center of the real hitbox - that is, exactly the body with which
					// the game resolves the hit. Rotates along with the head.
					result = boxmitte;
					LetzteQuelle = boxname + $"+{result.y - p.Position.y:0.00}m";
				}
				else if (playerBones.Head != null)
				{
					// Fallback only if NO head box was found: head bone
					// (sits at the base of the neck) plus fixed raise.
					result = playerBones.Head.position + Vector3.up * KopfknochenHebung;
					LetzteQuelle = $"Head+{result.y - p.Position.y:0.00}m";
				}
				else
				{
					result = p.Position;
					LetzteQuelle = "NO HEAD BONE";
				}
				break;
			}
			return result;
		}

		// Fallback chains. If the desired box is missing on a model, the next best
		// one in order is taken - rather another head box than
		// back to the bone with its estimated offset.
		private static readonly EBodyPartColliderType[] KetteKopfmitte =
		{
			EBodyPartColliderType.HeadCommon, EBodyPartColliderType.ParietalHead,
			EBodyPartColliderType.Eyes
		};

		private static readonly EBodyPartColliderType[] KetteGesicht =
		{
			EBodyPartColliderType.Eyes, EBodyPartColliderType.Jaw,
			EBodyPartColliderType.HeadCommon
		};

		private static readonly EBodyPartColliderType[] KetteKiefer =
		{
			EBodyPartColliderType.Jaw, EBodyPartColliderType.Eyes,
			EBodyPartColliderType.HeadCommon
		};

		private static readonly EBodyPartColliderType[] KetteSchaedeldecke =
		{
			EBodyPartColliderType.ParietalHead, EBodyPartColliderType.HeadCommon,
			EBodyPartColliderType.Eyes
		};

		// All head boxes, ordered by preference: first the large head box,
		// then the rest. Neck last - it does count as head, but is the
		// narrowest spot.
		//
		// Eyes used to be first, on the grounds "least often covered
		// by the helmet". That was wrong, and doubly so:
		//   - The armor share of damage did NOT drop because of it
		//     (34 % before, 36 % after) - the reasoning does not hold.
		//   - Eyes lies 11 cm IN FRONT of the head bone, that is at the face
		//     surface. HeadCommon is 6 cm away, in the middle of the head.
		//     If the enemy is not facing head-on, Eyes aims at the edge of the
		//     hitbox or past it. Measured on 13.09.2026: 345 of 348
		//     aim points were Eyes, muzzle error 0.507° instead of 0.335°.
		internal static readonly EBodyPartColliderType[] AlleKopfboxen =
		{
			EBodyPartColliderType.HeadCommon, EBodyPartColliderType.Eyes,
			EBodyPartColliderType.Jaw, EBodyPartColliderType.ParietalHead,
			EBodyPartColliderType.BackHead, EBodyPartColliderType.Ears,
			EBodyPartColliderType.NeckFront, EBodyPartColliderType.NeckBack
		};

		private static EBodyPartColliderType[] Kette(Kopfbox wunsch)
		{
			switch (wunsch)
			{
			case Kopfbox.Face:
				return KetteGesicht;
			case Kopfbox.Jaw:
				return KetteKiefer;
			case Kopfbox.Skull:
				return KetteSchaedeldecke;
			default:
				return KetteKopfmitte;
			}
		}

		/// <summary>
		/// Returns the center of the desired head hitbox.
		///
		/// Why this is better than the head bone: the bone sits at the
		/// base of the neck, which is why a height offset used to be needed - and it
		/// pointed upward in WORLD coordinates, so it did not rotate with the
		/// head. For enemies lying, leaning or looking up,
		/// the aim point thereby slid down off the head.
		///
		/// PlayerBones keeps the boxes itself in BodyPartCollidersDictionary,
		// Last applied upward shift, for diagnostics.
		public static float LetzteBoxhebung;

		// Distance between camera and fireport - exactly the amount by which
		// the aim angle used to be off.
		public static float LetzteParallaxe;

		/// <summary>
		/// The aim point INSIDE a hitbox.
		///
		/// Previously box.Center was simply taken, that is the center of the
		/// collider. For the head box, however, that is at chin height - on screen
		/// the crosshair sat visibly at the lower edge of the head. Now
		/// a fraction of the box height is added on top: 0.5 would be the old
		/// center, 1 the top edge.
		/// </summary>
		private static Vector3 BoxPunkt(BodyPartCollider box)
		{
			Vector3 mitte = box.Center;
			try
			{
				float anteil = (Einstellungen.BoxHoehe != null) ? Einstellungen.BoxHoehe.Value : 0.5f;
				Collider c = box.Collider;
				if (c == null || Mathf.Abs(anteil - 0.5f) < 0.001f)
				{
					LetzteBoxhebung = 0f;
					return mitte;
				}
				float hoehe = c.bounds.size.y;
				if (hoehe <= 0.001f || hoehe > 1f)
				{
					// Implausible - then rather shift nothing.
					LetzteBoxhebung = 0f;
					return mitte;
				}
				float hebung = hoehe * (anteil - 0.5f);
				LetzteBoxhebung = hebung;
				mitte.y += hebung;
			}
			catch
			{
				LetzteBoxhebung = 0f;
			}
			return mitte;
		}

		/// and BodyPartCollider.Center returns the center of the collider in
		/// world coordinates - it moves and rotates with the bone.
		///
		/// CAUTION, do not use RealCenter: the property calls a delegate
		/// func_0 that BSG assigns nowhere. Every access throws a
		/// NullReferenceException. Measured in raid on 12.09.2026: table with
		/// 26 entries present, all eight head boxes threw on access.
		/// </summary>
		private static bool Trefferbox(PlayerBones knochen, Kopfbox wunsch,
									   out Vector3 mitte, out string name)
		{
			mitte = Vector3.zero;
			name = "";
			try
			{
				Il2CppSystem.Collections.Generic.Dictionary<EBodyPartColliderType, BodyPartCollider> karte =
					knochen.BodyPartCollidersDictionary;
				if (karte == null)
				{
					return false;
				}
				EBodyPartColliderType[] kette = Kette(wunsch);
				for (int i = 0; i < kette.Length; i++)
				{
					if (!karte.TryGetValue(kette[i], out var box) || box == null)
					{
						continue;
					}
					if (box.Collider == null)
					{
						continue;
					}
					// Deliberately NOT checking collider.enabled: EFT does not necessarily keep
					// the hit bodies active, the pose is still correct.
					mitte = BoxPunkt(box);
					name = kette[i].ToString();
					return true;
				}
			}
			catch (Exception ex)
			{
				// Rather fall back to the bone than lose the frame.
				LetzterBoxfehler = ex.GetType().Name + ": " + ex.Message;
			}
			return false;
		}

		/// <summary>
		/// Does this collider belong to the enemy itself? Then it must not
		/// cover that enemy's own head boxes.
		/// </summary>
		internal static bool ZumZiel(Collider c, Il2CppSystem.Collections.Generic.HashSet<Collider> eigene, Transform wurzel)
		{
			if (eigene != null && eigene.Contains(c))
			{
				return true;
			}
			if (wurzel != null && c.transform != null && c.transform.IsChildOf(wurzel))
			{
				return true;
			}
			return false;
		}

		public static string LetzteBoxlage = "";

		public static string LetzterBoxfehler = "";

		// The box actually chosen and how far the FINAL aim point
		// (after lead and drop compensation) deviates from its center.
		// Separate from LetzteQuelle, because Fuer() overwrites the label in the search pass every
		// frame - diagnostics therefore showed HeadCommon
		// although Eyes was being aimed at.
		public static string LetzteWahl = "";

		public static float LetzterVersatz;

		// Split into SIDEWAYS and UP. So far the log only had the
		// total amount - and at range that is 90 % bullet drop, not
		// lead. To check "the lead is too far ahead" one needs
		// the sideways number alone; the vertical one belongs to drop compensation.
		public static float LetzterVersatzSeitlich;

		public static float LetzterVersatzHoch;

		// What matters is not by how many centimeters the lead shifts the point,
		// but by how many DEGREES - that is, across the line of sight.
		// If it shifts along the line of sight, it does not change the aim angle.
		public static float LetzterVersatzGrad;

		// Fixed buffer for the ray hits of the box check.
		private static readonly RaycastHit[] Strahl = new RaycastHit[24];

		// --- Own colliders ---------------------------------------
		// Measured in the raid of 19.09.2026: of 133 cases in which the
		// sight check rejected an enemy, 123 were one's OWN
		// forearm (Base HumanRForearm1 at 0.4 m, Base HumanLForearm1 at
		// 0.8 m). The assist then did nothing although there was a clear line of fire.
		//
		// The slider "Sichtpruefung startet x Meter vor der Kamera" was the
		// stopgap so far - it pushes the ray start in front of one's own
		// body. That is a patch job: chosen too small, the arm is in the way,
		// too large, one overlooks thin cover close in front, and where the
		// arm currently is changes with every animation.
		//
		// The right way is to name one's own body parts and
		// skip them. That is exactly what happens here.
		public static Il2CppSystem.Collections.Generic.HashSet<Collider> EigeneKollider;

		public static Transform EigeneWurzel;

		/// <summary>
		/// Remembers once per frame which colliders belong to the player
		/// THEMSELVES - body, arms, gear, weapon.
		/// </summary>
		public static void EigeneMerken(Player ich)
		{
			try
			{
				EigeneKollider = ich?.PlayerBones?.BodyPartCollidersHashSet;
				EigeneWurzel = ich?.Transform?.Original;
			}
			catch
			{
				EigeneKollider = null;
				EigeneWurzel = null;
			}
		}

		/// <summary>
		/// Start point of every sight check: the fireport (the bullet starts there,
		/// line of fire after AdjustShotVectors), otherwise the camera.
		/// </summary>
		public static Vector3 SichtStart(Player ich, Camera kamera)
		{
			if (ich != null && Rueckstoss.Schusslinie(ich, out var start, out _))
			{
				return start;
			}
			return (kamera != null) ? kamera.transform.position : ((ich != null) ? (ich.Position + Vector3.up * 1.5f) : Vector3.zero);
		}

		private static readonly Il2CppStructArray<RaycastHit> _sichtStrahl = new Il2CppStructArray<RaycastHit>(32);

		/// <summary>
		/// Clear line of fire from start to EXACTLY the point? Only one's own
		/// colliders and those of the target itself are skipped (body parts, armor plates,
		/// everything under its object - ZumZiel); every other obstacle counts, unless
		/// it is see-through (default since 1.4.7, Durchschuss.NurOptisch) or one's
		/// own cartridge penetrates it by game rule (Durchschuss.Durchlaessig).
		/// No tolerance at the end: the ray length ends at the point.
		/// </summary>
		/// <param name="nurDurchsichtig">See Durchschuss.Durchlaessig (AFK watch).</param>
		// Result cache per frame (since 1.4.6): the same segment is checked several times
		// in the same frame (held head box, then the box loop; target search,
		// then zone selection) - every further query thus costs no more ray.
		private struct SichtErgebnis
		{
			public Vector3 Start, Punkt;
			public int Ziel;
			public bool NurDurchsichtig, Laub, Optisch, Frei;
			public string Grund;
			public Collider Hindernis;
			public float Abstand;
		}

		private static readonly SichtErgebnis[] _sichtAblage = new SichtErgebnis[64];

		private static int _sichtAblageBild = -1;

		private static int _sichtAblageAnzahl;

		public static bool Sichtlinie(Vector3 start, Vector3 punkt, Player ziel, out string grund, out Collider hindernis, out float abstand, bool nurDurchsichtig = false)
		{
			// Foliage only for the aim assist itself. The AFK watch (nurDurchsichtig)
			// checks the bullet's trajectory, and that goes through a bush.
			bool laub = !nurDurchsichtig && Laub.An;
			// Since 1.4.7: sight for the eye - likewise only for the aim assist; the
			// trajectory check of the AFK watch stays with the bullet (it additionally
			// checks sight with this normal call).
			bool optisch = !nurDurchsichtig && Durchschuss.NurOptisch;
			int zielId = (ziel != null) ? ziel.GetInstanceID() : 0;
			if (_sichtAblageBild != Time.frameCount)
			{
				_sichtAblageBild = Time.frameCount;
				_sichtAblageAnzahl = 0;
			}
			for (int k = 0; k < _sichtAblageAnzahl; k++)
			{
				ref SichtErgebnis s = ref _sichtAblage[k];
				if (s.Ziel == zielId && s.NurDurchsichtig == nurDurchsichtig && s.Laub == laub && s.Optisch == optisch && s.Start == start && s.Punkt == punkt)
				{
					grund = s.Grund;
					hindernis = s.Hindernis;
					abstand = s.Abstand;
					return s.Frei;
				}
			}
			bool frei = SichtlinieRechnen(start, punkt, ziel, out grund, out hindernis, out abstand, nurDurchsichtig, laub, optisch);
			if (_sichtAblageAnzahl < _sichtAblage.Length)
			{
				_sichtAblage[_sichtAblageAnzahl++] = new SichtErgebnis
				{
					Start = start, Punkt = punkt, Ziel = zielId, NurDurchsichtig = nurDurchsichtig, Laub = laub, Optisch = optisch,
					Frei = frei, Grund = grund, Hindernis = hindernis, Abstand = abstand
				};
			}
			return frei;
		}

		private static bool SichtlinieRechnen(Vector3 start, Vector3 punkt, Player ziel, out string grund, out Collider hindernis, out float abstand, bool nurDurchsichtig, bool laub, bool optisch)
		{
			grund = "clear";
			hindernis = null;
			abstand = 0f;
			Vector3 weg = punkt - start;
			float laenge = weg.magnitude;
			if (laenge < 0.01f)
			{
				return true;
			}
			Vector3 richtung = weg / laenge;
			int anzahl = Physics.RaycastNonAlloc(start, richtung, _sichtStrahl, laenge,
												 Durchschuss.Ebenenmaske(), QueryTriggerInteraction.Ignore);
			if (laub)
			{
				Laub.Beginnen();
			}
			string laubName = "";
			Il2CppSystem.Collections.Generic.HashSet<Collider> zielKollider = null;
			Transform zielWurzel = null;
			try
			{
				zielKollider = ziel?.PlayerBones?.BodyPartCollidersHashSet;
				zielWurzel = ziel?.Transform?.Original;
			}
			catch
			{
			}
			float naechstes = float.MaxValue;
			string durch = "";
			string blockGrund = "";
			for (int i = 0; i < anzahl; i++)
			{
				Collider c = _sichtStrahl[i].collider;
				if (c == null || IstEigener(c))
				{
					continue;
				}
				if (ziel != null && ZumZiel(c, zielKollider, zielWurzel))
				{
					continue;
				}
				if (Durchschuss.Durchlaessig(c, out var g, nurDurchsichtig, optisch))
				{
					// Tall grass/undergrowth as a bullet collider: the bullet goes through,
					// the eye does not - evaluate by depth like foliage.
					if (laub && Durchschuss.Material(c, out var mat) && mat == MaterialType.GrassHigh)
					{
						int vorher = laubName.Length;
						Laub.Merken(c, _sichtStrahl[i].distance, punkt, richtung, laenge);
						if (vorher == 0)
						{
							laubName = c.name;
						}
						continue;
					}
					if (durch.Length == 0)
					{
						durch = g;
					}
					continue;
				}
				if (_sichtStrahl[i].distance < naechstes)
				{
					naechstes = _sichtStrahl[i].distance;
					hindernis = c;
					blockGrund = g;
				}
			}
			if (hindernis != null)
			{
				abstand = naechstes;
				grund = $"covered by {hindernis.name} [{blockGrund}] at {naechstes:0.0} m";
				return false;
			}
			if (laub)
			{
				// Only now the foliage ray: with solid cover it is unnecessary.
				Laub.Strahl(start, richtung, laenge, punkt, ziel, zielKollider, zielWurzel, ref laubName);
				float tiefe = Laub.Tiefe();
				if (tiefe > 0f && tiefe >= Einstellungen.LaubTiefe.Value)
				{
					abstand = 0f;
					grund = $"covered by {laubName} [foliage {tiefe:0.00} m]";
					return false;
				}
				if (tiefe > 0f && durch.Length == 0)
				{
					durch = $"foliage {tiefe:0.00} m";
				}
			}
			if (durch.Length > 0)
			{
				grund = "through " + durch;
			}
			return true;
		}

		/// <summary>
		/// Does this collider belong to myself? Then it is no obstacle -
		/// the bullet leaves the muzzle in front of my arm, not behind it.
		/// </summary>
		public static bool IstEigener(Collider c)
		{
			return ZumZiel(c, EigeneKollider, EigeneWurzel);
		}

		/// <summary>
		/// Looks for the head hitbox that is currently EXPOSED as seen from the eye.
		///
		/// The head is eight individual boxes. If the enemy is behind a
		/// wall edge, half the head is covered and the other half is not -
		/// aiming at the covered half means shooting into the wall.
		/// So here every box is checked individually and the first exposed one
		/// is taken, in the order of AlleKopfboxen.
		///
		/// The check is deliberately STRICTER than the general sight check
		/// in Zielsuche: that one works with half a meter of tolerance, which is
		/// right for "can the enemy be seen at all", but would be pointless for a head of
		/// a good 20 centimeters. Here a box only counts as
		/// exposed if the ray actually lands on ITS collider.
		///
		/// Runs only for the already selected target, not for every
		/// enemy in the search pass - otherwise it would be eight rays per enemy and frame.
		/// </summary>
		// Last chosen exposed head box (persistence): BoxHalter (Ruhe.cs).

		/// <summary>The held head box of this enemy, if any.</summary>
		internal static bool GehalteneBox(Player ziel, out EBodyPartColliderType typ)
		{
			bool hat = BoxHalter.Instanz.Gehalten(ziel, out int b);
			typ = (EBodyPartColliderType)b;
			return hat;
		}

		public static bool SichtbareBox(Player ziel, Camera kamera,
										out Vector3 mitte, out string name,
										EBodyPartColliderType[] reihenfolge = null, bool halten = true)
		{
			// Order of preference: by default AlleKopfboxen, with "Zone nach
			// Panzerung" the least armored box first.
			EBodyPartColliderType[] boxen = reihenfolge ?? AlleKopfboxen;
			// Persistence: the last chosen box of the SAME enemy stays
			// as long as it is exposed - otherwise the aim point jumps between
			// equally good boxes (Eyes/HeadCommon 6-11 cm) as soon as one flickers
			// at the cover edge. A new one is chosen only when it is covered
			// (BoxHalter, Ruhe.cs).
			if (halten && BoxHalter.Instanz.Gehalten(ziel, out int hid) && ziel?.PlayerBones?.BodyPartCollidersDictionary != null
				&& ziel.PlayerBones.BodyPartCollidersDictionary.TryGetValue((EBodyPartColliderType)hid, out var hb) && hb != null && hb.Collider != null)
			{
				Vector3 hp = BoxPunkt(hb);
				if (Sichtlinie(SichtStart(Spielzugriff.Ich, kamera), hp, ziel, out _, out _, out _))
				{
					mitte = hp;
					name = ((EBodyPartColliderType)hid).ToString();
					LetzteBoxlage = name + "=clear (held)";
					return true;
				}
			}
			mitte = Vector3.zero;
			name = "";
			try
			{
				PlayerBones knochen = ziel?.PlayerBones;
				Il2CppSystem.Collections.Generic.Dictionary<EBodyPartColliderType, BodyPartCollider> karte =
					knochen?.BodyPartCollidersDictionary;
				if (karte == null || kamera == null)
				{
					return false;
				}
				// From the fireport - the bullet starts there. Own colliders and
				// those of the enemy are skipped by Sichtlinie; no head start needed any more.
				Vector3 start = SichtStart(Spielzugriff.Ich, kamera);
				// The ENEMY's own colliders must not cover that enemy's own
				// head boxes. From behind, BackHead lies in front of Eyes, and a helmet
				// lies in front of everything - otherwise every box in turn counts as covered and the
				// fallback aims at the far side. Only world geometry may
				// block. PlayerBones keeps the list itself.
				Il2CppSystem.Collections.Generic.HashSet<Collider> eigene = knochen.BodyPartCollidersHashSet;
				// In addition to the game's list: everything hanging below the
				// enemy object. The list knows body parts and
				// armor plates - helmet, backpack and other gear are
				// not necessarily in it, but cover the head just the same.
				Transform zielWurzel = ziel?.Transform?.Original;

				Vector3 ersteMitte = Vector3.zero;
				string ersteName = "";
				bool hatErste = false;
				string lage = "";
				string blockierer = "";

				for (int i = 0; i < boxen.Length; i++)
				{
					if (!karte.TryGetValue(boxen[i], out var box) || box == null)
					{
						continue;
					}
					Collider collider = box.Collider;
					if (collider == null)
					{
						continue;
					}
					Vector3 ziel2 = BoxPunkt(box);
					if (!hatErste || boxen[i] == EBodyPartColliderType.HeadCommon)
					{
						// Fallback if in the end NO box is exposed: the
						// large head box.
						//
						// This used to be "the nearest one". That was well
						// meant - on a fleeing enemy the eyes are
						// on the far side - but wrong: the
						// nearest one was then NeckBack, that is 25 cm below the
						// center of the head. That meant aiming at nape and back.
						// HeadCommon is always the head regardless of the
						// viewing direction.
						ersteMitte = ziel2;
						ersteName = boxen[i].ToString();
						hatErste = true;
					}
					// To EXACTLY the point in the box; Sichtlinie skips the box itself and everything
					// on the enemy, everything else counts.
					bool frei = Sichtlinie(start, ziel2, ziel, out _, out var block, out _);
					if (!frei && blockierer.Length == 0 && block != null)
					{
						blockierer = block.name;
					}
					if (Einstellungen.Diagnose.Value)
					{
						lage += boxen[i] + (frei ? "=clear " : "=closed ");
					}
					if (frei)
					{
						mitte = ziel2;
						name = boxen[i].ToString();
						LetzteBoxlage = lage.TrimEnd();
						BoxHalter.Instanz.Merke(ziel, (int)boxen[i]);
						return true;
					}
				}

				LetzteBoxlage = lage.TrimEnd()
					+ ((blockierer.Length > 0) ? $" (blocked by {blockierer})" : "");
				if (hatErste)
				{
					// Not a single box exposed. Better to take the preferred one than
					// nothing at all - the general sight check would have
					// already sorted out the enemy if completely covered.
					mitte = ersteMitte;
					name = ersteName + "(covered)";
					return true;
				}
			}
			catch (Exception ex)
			{
				// Rather fall back to the previous aim point.
				LetzterBoxfehler = ex.GetType().Name + ": " + ex.Message;
			}
			return false;
		}

		/// <summary>
		/// Lists a player's head hitboxes including their poses. Meant only for
		/// diagnostics - so one can see which boxes a model has at all
		/// and how far their center lies above the head bone.
		/// </summary>
		public static string Kopfboxen(Player p)
		{
			try
			{
				PlayerBones knochen = p?.PlayerBones;
				Il2CppSystem.Collections.Generic.Dictionary<EBodyPartColliderType, BodyPartCollider> karte =
					knochen?.BodyPartCollidersDictionary;
				if (karte == null)
				{
					return "no bones";
				}
				Vector3 kopf = Vector3.zero;
				string kopfquelle = "head bone missing";
				try
				{
					if (knochen.Head != null)
					{
						kopf = knochen.Head.position;
						kopfquelle = "";
					}
				}
				catch (Exception ex2)
				{
					kopfquelle = "head bone throws " + ex2.GetType().Name;
				}

				string text = $"entries={karte.Count} {kopfquelle} ";
				for (int i = 0; i < AlleKopfboxen.Length; i++)
				{
					// Guard each box individually so that a broken one does not
					// swallow the whole report.
					try
					{
						if (!karte.TryGetValue(AlleKopfboxen[i], out var box))
						{
							text += AlleKopfboxen[i] + "=notInTable ";
							continue;
						}
						if (box == null)
						{
							text += AlleKopfboxen[i] + "=entry_null ";
							continue;
						}
						if (box.Collider == null)
						{
							text += AlleKopfboxen[i] + "=noCollider ";
							continue;
						}
						Vector3 vector = box.Center - kopf;
						text += $"{AlleKopfboxen[i]}={vector.y * 100f:+0;-0;0}cm/{vector.magnitude * 100f:0}cm"
								+ (box.Collider.enabled ? " " : "(off) ");
					}
					catch (Exception ex3)
					{
						text += AlleKopfboxen[i] + "=" + ex3.GetType().Name + " ";
					}
				}
				return text.TrimEnd();
			}
			catch (Exception ex)
			{
				return "Error: " + ex.Message;
			}
		}

		private static float Fallausgleich(Player ich, float entfernung)
		{
			LetzterFall = 0f;
			if (!Einstellungen.FallAusgleich.Value)
			{
				return 0f;
			}
			try
			{
				AmmoTemplate currentAmmoTemplate = Spielzugriff.Patrone(ich, out var weapon);
				if (weapon == null)
				{
					return 0f;
				}
				if (currentAmmoTemplate == null || currentAmmoTemplate.InitialSpeed < 1f)
				{
					return 0f;
				}
				int num = 0;
				SightComponent sightComponent = ich.ProceduralWeaponAnimation?.CurrentAimingMod;
				if (sightComponent != null)
				{
					num = sightComponent.GetCurrentOpticCalibrationDistance();
				}
				if (num <= 0)
				{
					num = 100;   // Fallback value - shows up in diagnostics as "Standard"
					LetzteEinschiessung = -100;
				}
				else
				{
					LetzteEinschiessung = num;
				}
				LetzteEntfernung = entfernung;
				Flugbahn flugbahn = Flugbahn.Fuer(currentAmmoTemplate, weapon.SpeedFactor);
				float num2 = flugbahn.Fall(entfernung);
				float num3 = flugbahn.Fall(num);
				FallBeiZiel = num2;
				FallBeiEinschuss = num3;
				Muendungstempo = currentAmmoTemplate.InitialSpeed * weapon.SpeedFactor;
				// HOW MUCH DROP MUST GO ON THE AIM POINT?
				//
				// That depends on WHAT ends up pointing at the aim point:
				//
				//  a) If the OPTIC points there (no muzzle compensation), the
				//     barrel already sits higher by itself due to the zeroing. Then
				//     only the rest is missing:  drop(target) - drop(zero)*target/zero.
				//
				//  b) If the MUZZLE points there, the elevation of the zeroing is
				//     already compensated out - the aim point has to carry the WHOLE
				//     drop:  drop(target).
				//
				// The recoil compensation measures the full angle between
				// camera and barrel direction and turns it away. With compensation 1
				// case b) therefore applies. So far we always computed per a) - and
				// thereby shot too low, all the more the closer the
				// zeroing was. With auto zeroing (zeroing = target distance)
				// the error was largest: nothing at all was compensated
				// there any more.
				// No longer "am I aiming down sights?", but "is the
				// muzzle being compensated?". Since compensation also happens from the hip,
				// these are two different questions -
				// and the old one gave too small a drop correction there.
				float anteil = Mathf.Clamp01(Rueckstoss.AktiverAnteil);
				NullungWirkt = 1f - anteil;
				return LetzterFall = num2 - NullungWirkt * num3 * (entfernung / Mathf.Max(1f, num));
			}
			catch
			{
				return 0f;
			}
		}

		// --- Lead probe ---------------------------------------------------
		// Measures whether the lead is right instead of believing it: at the time of
		// computation the predicted target position is remembered. One
		// flight time later it is compared with the actual one. The
		// error is measured along the direction of movement:
		//   positive = too much lead, negative = too little.
		private struct Probe
		{
			public float Faellig;

			public Vector3 Vorhergesagt;

			public Vector3 Richtung;

			public int Ziel;
		}

		private static readonly List<Probe> Proben = new List<Probe>(32);

		private static readonly List<float> Fehler = new List<float>(200);

		private static float _letzteProbe = -999f;

		public static string ProbeText = "";

		public static float LetzterBildvorhalt;

		private static void ProbeMerken(Player ziel, Vector3 vorhergesagt, Vector3 richtung, float flugzeit)
		{
			// At most ten probes per second - otherwise the list fills up
			// with almost identical measurements.
			if (Time.time - _letzteProbe < 0.1f || flugzeit <= 0.001f || Proben.Count > 24)
			{
				return;
			}
			_letzteProbe = Time.time;
			Proben.Add(new Probe
			{
				Faellig = Time.time + flugzeit,
				Vorhergesagt = vorhergesagt,
				Richtung = richtung,
				Ziel = ziel.GetHashCode()
			});
		}

		private static void ProbenEinloesen(Player ziel)
		{
			if (Proben.Count == 0)
			{
				return;
			}
			float jetzt = Time.time;
			int id = ziel.GetHashCode();
			for (int i = Proben.Count - 1; i >= 0; i--)
			{
				Probe pr = Proben[i];
				if (jetzt < pr.Faellig)
				{
					continue;
				}
				if (pr.Ziel == id)
				{
					float f = Vector3.Dot(pr.Vorhergesagt - ziel.Position, pr.Richtung);
					Fehler.Add(f);
					if (Fehler.Count > 200)
					{
						Fehler.RemoveAt(0);
					}
				}
				Proben.RemoveAt(i);
			}
			if (Fehler.Count >= 5)
			{
				float summe = 0f;
				float grosse = 0f;
				for (int k = 0; k < Fehler.Count; k++)
				{
					summe += Fehler[k];
					if (Fehler[k] > 0f)
					{
						grosse += 1f;
					}
				}
				float mittel = summe / Fehler.Count * 100f;
				ProbeText = $"{mittel:+0;-0} cm ({grosse / Fehler.Count * 100f:0}% too much, n={Fehler.Count})";
			}
		}

		public static Vector3 MitVorhalt(Player ich, Player ziel, Vector3 basis)
		{
			// Diagnostics only: record the state of this call (impact recording).
			VorhaltZiel = ziel;
			VorhaltBild = Time.frameCount;
			VorhaltBasis = basis;
			VorhaltVektor = Vector3.zero;
			VorhaltTempoGl = Vector3.zero;
			VorhaltTempoRoh = (ziel != null) ? WirklichesTempo(ziel) : Vector3.zero;
			VorhaltFlugzeit = 0f;
			VorhaltFall = 0f;
			if (ich == null || ziel == null)
			{
				return basis;
			}
			float num = Vector3.Distance(ich.Position, basis);
			if (num < 1f)
			{
				return basis;
			}
			// HOW STRONGLY TO SMOOTH? The lead computes distance = velocity x flight time
			// and thereby assumes a CONSTANT velocity during the
			// whole flight time. So what is needed is the mean velocity over
			// that window, not the instantaneous value. Bots step on the
			// spot and twitch sideways - the instantaneous value then lies
			// above the mean, and the lead comes out too large.
			// So we smooth at least over the flight time (at most
			// 0.15 s, otherwise it reacts too sluggishly). The configured value
			// remains the lower bound and can be raised further.
			float flugzeit = Flugzeit(ich, num);
			// LOWER BOUND of the smoothing, independent of the flight time.
			// At 35 m the flight time is only 0.05 s - the smoothing was
			// thereby practically off, the lead DIRECTION jittered, and the
			// aim point jumped faster than the tracking can follow.
			// Measured: 25-49 m had 0.332 degrees muzzle error, 50-99 m
			// only 0.020 - with 13 times higher target rotation at close range.
			// The AMOUNT of lead is right (probe -4 cm), only the unrest
			// was the problem.
			float glaettung = Mathf.Max(Einstellungen.VorhaltRuhe.Value,
										Mathf.Max(Einstellungen.VorhaltRuheMin.Value,
												  Mathf.Min(flugzeit, 0.15f)));
			Vector3 vector = Beruhigt(ziel, glaettung);
			LetztesTempo = new Vector3(vector.x, 0f, vector.z);
			VorhaltTempoGl = vector;
			VorhaltFlugzeit = flugzeit;
			float value = Einstellungen.VorhaltAbTempo.Value;
			bool flag = vector.sqrMagnitude < value * value;
			if (!Einstellungen.VorhaltAn.Value)
			{
				vector = Vector3.zero;
			}
			float fallDiag = Fallausgleich(ich, num);
			VorhaltFall = fallDiag;
			basis.y += fallDiag;
			if (flag || !Einstellungen.VorhaltAn.Value)
			{
				return basis;
			}
			float value2 = 1f - Einstellungen.VorhaltDaempfung.Value * LetzterWechsel;
			value2 = Mathf.Clamp01(value2);
			Vector3 vector2 = vector * flugzeit * Einstellungen.VorhaltFaktor.Value * value2;
			float value3 = Einstellungen.VorhaltHoechstens.Value;
			if (vector2.sqrMagnitude > value3 * value3)
			{
				vector2 = vector2.normalized * value3;
			}
			ProbenEinloesen(ziel);
			if (vector2.sqrMagnitude > 0.0001f)
			{
				// Root is compared against root - the head offset
				// cancels out. The probe measures ONLY the
				// ballistic lead; the frame lag below is added only
				// afterwards and would otherwise distort the measurement.
				ProbeMerken(ziel, ziel.Position + vector2, vector2.normalized, flugzeit);
			}

			// Compensate OWN lag: the aim point is created at the
			// start of the frame, the shot is fired later. At 43 ms and 7 degrees/s of
			// target rotation the target is then 0.3 degrees further on - measured as
			// a residual error that could not be removed otherwise.
			float bilder = (Einstellungen.Bildvorhalt != null) ? Einstellungen.Bildvorhalt.Value : 0f;
			if (bilder > 0.001f)
			{
				float dt = Mathf.Clamp(Time.smoothDeltaTime, 0.005f, 0.2f);
				LetzterBildvorhalt = vector.magnitude * dt * bilder;
				vector2 += vector * dt * bilder;
			}
			else
			{
				LetzterBildvorhalt = 0f;
			}
			// LEAD ONLY WHEN IT COUNTS: as long as the target moves less than
			// half a head radius until impact, the center of the head
			// hits anyway. A lead only adds unrest there. Faded in
			// softly, full from a whole head radius of displacement; it thus
			// depends on velocity, distance and projectile instead of meters.
			float noetig = Mathf.Clamp01((vector2.magnitude / KopfRadius - 0.5f) * 2f);
			noetig = noetig * noetig * (3f - 2f * noetig);
			vector2 *= noetig;
			LetzterBildvorhalt *= noetig;
			VorhaltVektor = vector2;
			return basis + vector2;
		}

		/// <summary>Half head width of the hitboxes (m).</summary>
		private const float KopfRadius = 0.075f;

		// Path segments from which the real velocity is measured. 0.05 s: short
		// enough for changes of direction, long enough against position jitter.
		private const float WegFenster = 0.05f;

		private const int WegPlaetze = 32;

		private sealed class Wegspur
		{
			public readonly Vector3[] Ort = new Vector3[WegPlaetze];

			public readonly float[] Zeit = new float[WegPlaetze];

			public int Anzahl;

			public int Naechster;

			public Vector3 Tempo;
		}

		private static readonly Dictionary<int, Wegspur> Wege = new Dictionary<int, Wegspur>();

		/// <summary>
		/// Velocity from the distance actually covered instead of from Player.Velocity.
		/// Player.Velocity is the INTENDED velocity: raid 23.12. (Sandbox, 8-9 m)
		/// a bot reported 1.4-3.2 m/s while stepping on the spot at
		/// 0.1 m/s. Turning along and lead pulled 13-23 cm past the head, three
		/// missed shots. Recomputed on all recordings, error (RMS)
		/// against the path of the next 34 ms: under 15 m 1.17 -> 0.16 m/s,
		/// all distances 0.96 -> 0.57 m/s.
		/// Without enough trail (new target) or on a jump, Player.Velocity applies.
		/// </summary>
		private static Vector3 WirklichesTempo(Player p)
		{
			int schluessel = p.GetHashCode();
			float jetzt = Time.time;
			if (!Wege.TryGetValue(schluessel, out var w))
			{
				if (Wege.Count > 64)
				{
					Wege.Clear();
				}
				w = new Wegspur();
				Wege[schluessel] = w;
			}
			if (w.Anzahl > 0)
			{
				float her = jetzt - w.Zeit[(w.Naechster + WegPlaetze - 1) % WegPlaetze];
				if (her <= 0f && her > -0.001f)
				{
					return w.Tempo;
				}
				if (her < 0f || her > 0.25f)
				{
					w.Anzahl = 0;
				}
			}
			Vector3 ort = p.Position;
			Vector3 tempo = p.Velocity;
			for (int i = 1; i <= w.Anzahl; i++)
			{
				int k = (w.Naechster + WegPlaetze - i) % WegPlaetze;
				float dt = jetzt - w.Zeit[k];
				// Take the oldest segment if the trail does not fill the window
				// at very high frame rates.
				if (dt >= WegFenster - 0.004f || i == WegPlaetze)
				{
					Vector3 gemessen = (ort - w.Ort[k]) / dt;
					if (gemessen.sqrMagnitude > 144f)
					{
						w.Anzahl = 0;
					}
					else
					{
						tempo = gemessen;
					}
					break;
				}
			}
			w.Ort[w.Naechster] = ort;
			w.Zeit[w.Naechster] = jetzt;
			w.Naechster = (w.Naechster + 1) % WegPlaetze;
			w.Anzahl = Mathf.Min(w.Anzahl + 1, WegPlaetze);
			w.Tempo = tempo;
			return tempo;
		}

		private static Vector3 Beruhigt(Player p, float glaettung)
		{
			Vector3 velocity = WirklichesTempo(p);
			if (Einstellungen.NurWaagerecht.Value)
			{
				velocity.y = 0f;
			}
			int hashCode = p.GetHashCode();
			float time = Time.time;
			if (Verlauf.TryGetValue(hashCode, out var value) && time - value.Zeit < 1f)
			{
				float num = Mathf.Max(0.0001f, time - value.Zeit);
				float value2 = glaettung;
				float t = ((value2 <= 0.001f) ? 1f : (1f - Mathf.Exp((0f - num) / value2)));
				float b = 0f;
				if (velocity.sqrMagnitude > 0.25f && value.Tempo.sqrMagnitude > 0.25f)
				{
					float num2 = Vector3.Dot(velocity.normalized, value.Tempo.normalized);
					b = Mathf.Clamp01((1f - num2) * 0.5f);
				}
				b = (LetzterWechsel = Mathf.Lerp(value.Wechsel, b, t));
				velocity = Vector3.Lerp(value.Tempo, velocity, t);
				Verlauf[hashCode] = new Glaettung
				{
					Tempo = velocity,
					Zeit = time,
					Wechsel = b
				};
				Aufraeumen(time);
				return velocity;
			}
			LetzterWechsel = 0f;
			Verlauf[hashCode] = new Glaettung
			{
				Tempo = velocity,
				Zeit = time,
				Wechsel = 0f
			};
			Aufraeumen(time);
			return velocity;
		}

		private static void Aufraeumen(float jetzt)
		{
			if (Verlauf.Count <= 32)
			{
				return;
			}
			List<int> list = new List<int>();
			foreach (KeyValuePair<int, Glaettung> item in Verlauf)
			{
				if (jetzt - item.Value.Zeit > 3f)
				{
					list.Add(item.Key);
				}
			}
			foreach (int item2 in list)
			{
				Verlauf.Remove(item2);
			}
		}

		internal static float Flugzeit(Player ich, float entfernung)
		{
			try
			{
				AmmoTemplate currentAmmoTemplate = Spielzugriff.Patrone(ich, out var weapon);
				if (weapon != null && currentAmmoTemplate != null && currentAmmoTemplate.InitialSpeed > 1f)
				{
					return Flugbahn.Fuer(currentAmmoTemplate, weapon.SpeedFactor).Zeit(entfernung);
				}
			}
			catch
			{
			}
			return entfernung / 850f;
		}
	}
	internal class Zielsuche
	{
		private struct Treffer
		{
			public Player Spieler;

			public Vector3 Punkt;

			public float Abstand;
		}

		private Player _gehalten;

		private float _seit;

		// Since when the held target has no longer been visible (-1 = visible).
		// A brief disappearance behind an edge does not drop the target
		// (otherwise the assist jumps to the next enemy and back
		// on reappearance).
		private float _verlustSeit = -1f;

		private const float SichtHalteSek = 0.5f;

		public int Gesamt;

		public int RausFraktion;

		public int RausFreund;

		public int RausEntfernung;

		public int RausHinterKamera;

		public int RausKeinKnochen;

		public int RausBlickfeld;

		public int RausSicht;

		public int Uebrig;

		public float NaechsterAbstand;

		public float NaechsterWinkel;

		// Limit that REALLY applied to the next enemy (degrees; -1 = pixel
		// limit), and that enemy's distance (m) - in meter mode it depends on it.
		public float NaechsterGrenze = -1f;

		public float NaechsterGrenzeEntf = -1f;

		public string LetztesHindernis = "";

		public Player Aktuell => _gehalten;

		/// <summary>
		/// Diagnostics (since 1.4.4): the limit that applied to the next enemy.
		/// "limit" before it is only the fixed degree setting of the old modes; with Soft Aim
		/// by mouse, the capture radius from the enemy's distance applies per enemy
		/// (Einstellungen.RadiusGrad, in meter mode e.g. 1 m -> 1.0 degrees at 95 m).
		/// </summary>
		internal static string GrenzeText(float grenze, float entfernung, float winkel)
		{
			if (grenze <= 0f || winkel < 0f)
			{
				return "";
			}
			string drin = (winkel <= grenze) ? "inside" : "outside";
			return FormattableString.Invariant($" (nearest enemy: limit {grenze:0.00}° at {entfernung:0} m = {entfernung * Mathf.Tan(grenze * 0.017453292f):0.00} m, {drin})");
		}

		/// <param name="position">Apex of the search cone.</param>
		/// <param name="forward">Axis of the search cone (normalized).</param>
		/// <param name="grenzeGrad">Opening of the cone in degrees; 0 = use the pixel setting
		/// "Blickfeld in Pixeln".</param>
		/// <param name="zonenRand">True = measure the distance to the EDGE of the nearest
		/// hit zone (head, torso, pelvis) instead of to the aim point - the same
		/// measure that Soft Aim by mouse computes with afterwards.</param>
		public bool Suchen(Player ich, Camera kamera, Vector3 position, Vector3 forward, float grenzeGrad, bool zonenRand, out Player ziel, out Vector3 zielpunkt)
		{
			ziel = null;
			zielpunkt = Vector3.zero;
			Il2CppSystem.Collections.Generic.List<Player> list = Spielzugriff.Welt?.AllAlivePlayersList;
			if (list == null || kamera == null)
			{
				return false;
			}
			float num = kamera.fieldOfView / (float)Mathf.Max(1, Screen.height);
			if (num <= 0f)
			{
				num = 0.05f;
			}
			float value = grenzeGrad;
			float value2 = Einstellungen.Blickfeld.Value;
			float value3 = Einstellungen.Reichweite.Value;
			Gesamt = (RausFraktion = (RausEntfernung = (RausHinterKamera = 0)));
			RausFreund = 0;
			RausKeinKnochen = (RausBlickfeld = (RausSicht = (Uebrig = 0)));
			NaechsterAbstand = -1f;
			NaechsterWinkel = -1f;
			NaechsterGrenze = -1f;
			NaechsterGrenzeEntf = -1f;
			Treffer treffer = default(Treffer);
			treffer.Abstand = float.MaxValue;
			Treffer treffer2 = default(Treffer);
			treffer2.Abstand = float.MaxValue;
			bool flag = false;
			foreach (Player item in list)
			{
				if (item == null || item == ich || item.HealthController == null || !item.HealthController.IsAlive)
				{
					continue;
				}
				Gesamt++;
				if (Einstellungen.NurFeinde.Value && !Spielzugriff.IstFeind(item, ich))
				{
					RausFreund++;
					continue;
				}
				if ((Einstellungen.ScavsAuslassen.Value && Spielzugriff.IstScav(item)) || (Einstellungen.PmcsAuslassen.Value && Spielzugriff.IstPmc(item)) || (Einstellungen.BosseAuslassen.Value && Spielzugriff.IstBoss(item)))
				{
					RausFraktion++;
					continue;
				}
				if (Vector3.Distance(ich.Position, item.Position) > value3)
				{
					RausEntfernung++;
					continue;
				}
				Vector3 vector = Zielpunkt.Fuer(item);
				if (vector == Vector3.zero)
				{
					RausKeinKnochen++;
					continue;
				}
				Vector3 vector2 = vector - position;
				if (Vector3.Dot(forward, vector2) <= 0f)
				{
					RausHinterKamera++;
					continue;
				}
				float num2 = Vector3.Angle(forward, vector2);
				// Limit PER ENEMY: with Soft Aim by mouse the capture radius from the enemy's
				// distance (Einstellungen.RadiusGrad), otherwise the fixed limit.
				float grenze = value;
				float grenzeEntf = vector2.magnitude;
				if (zonenRand)
				{
					grenze = Einstellungen.RadiusGrad(vector2.magnitude);
					if (Trefferzonen.KleinsterAbstand(item, position, forward, out var rand, out var zonenEntfernung))
					{
						num2 = rand;
						grenze = Einstellungen.RadiusGrad(zonenEntfernung);
						grenzeEntf = zonenEntfernung;
					}
				}
				float num3 = num2 / num;
				if (NaechsterAbstand < 0f || num3 < NaechsterAbstand)
				{
					NaechsterAbstand = num3;
					NaechsterWinkel = num2;
					NaechsterGrenze = (grenze > 0f) ? grenze : -1f;
					NaechsterGrenzeEntf = grenzeEntf;
				}
				if ((grenze > 0f) ? (num2 > grenze) : (num3 > value2))
				{
					RausBlickfeld++;
					continue;
				}
				// Check the AIM POINT first, not the chest. A sniper behind
				// a parapet shows only the head - the chest is covered,
				// and with the old check that sniper dropped out of the assist completely,
				// although the head was exposed and could be shot.
				// The body is now only checked as a substitute: if the head is
				// behind cover but the torso exposed, the enemy can still be
				// engaged. Thanks to short-circuit evaluation this still costs
				// only ONE ray per enemy in the normal case.
				// Since 1.4.6 plus the pelvis: head, chest, pelvis - at least one
				// must be visible (bushes cover now, see foliage).
				if (Einstellungen.NurSichtbare.Value
					&& !Sichtbar(position, vector, item)
					&& !Sichtbar(position, Zielpunkt.Koerper(item), item)
					&& !Sichtbar(position, Zielpunkt.Becken(item), item))
				{
					if (item != _gehalten)
					{
						RausSicht++;
						continue;
					}
					if (_verlustSeit < 0f)
					{
						_verlustSeit = Time.time;
					}
					if (Time.time - _verlustSeit > SichtHalteSek)
					{
						RausSicht++;
						continue;
					}
					// Held target only briefly covered: stays a candidate.
				}
				else if (item == _gehalten)
				{
					_verlustSeit = -1f;
				}
				Uebrig++;
				Treffer treffer3 = default(Treffer);
				treffer3.Spieler = item;
				treffer3.Punkt = vector;
				treffer3.Abstand = num3;
				Treffer treffer4 = treffer3;
				if (num3 < treffer.Abstand)
				{
					treffer = treffer4;
				}
				if (item == _gehalten)
				{
					treffer2 = treffer4;
					flag = true;
				}
			}
			if (treffer.Spieler == null)
			{
				_gehalten = null;
				_verlustSeit = -1f;
				return false;
			}
			if (flag && treffer2.Abstand <= treffer.Abstand + Einstellungen.Wechselvorsprung.Value)
			{
				ziel = treffer2.Spieler;
				zielpunkt = treffer2.Punkt;
				return true;
			}
			if (_gehalten != treffer.Spieler)
			{
				_gehalten = treffer.Spieler;
				_seit = Time.time;
				_verlustSeit = -1f;
			}
			ziel = treffer.Spieler;
			zielpunkt = treffer.Punkt;
			return true;
		}

		// Fixed buffer for the ray hits - RaycastAll would request new
		// memory every frame.
		private static readonly RaycastHit[] Strahltreffer = new RaycastHit[24];

		private bool Sichtbar(Vector3 start, Vector3 punkt, Player ziel)
		{
			if (Zielpunkt.Sichtlinie(start, punkt, ziel, out var grund, out var block, out _))
			{
				LetztesHindernis = "";
				return true;
			}
			LetztesHindernis = grund;
			return false;
		}

		public void Vergessen()
		{
			_gehalten = null;
			_verlustSeit = -1f;
		}
	}

	/// <summary>
	/// A hit zone of the enemy: hull (axis-aligned box in the world) around
	/// all colliders of a body part, shifted by lead and bullet drop,
	/// plus the point that is pulled towards.
	/// </summary>
	/// <summary>
	/// Enemy armor against one's own cartridge - the same calculation as the
	/// game (Player.ProceedDamageThroughArmor -> ArmorComponent.ShotMatches,
	/// ApplyDamage -> ShotSharedMethods.RealResistance(...).GetPenetrationChance):
	///  - worn armor: Inventory.GetPutOnArmorsNonAlloc (helmet incl. visor,
	///    vest, plates - all ArmorComponents in the armor slots),
	///  - a box is protected if ShotMatches(Box, 0) is true, a plate
	///    if ShotMatches(_, plate type) is true (ArmorComponent.cs),
	///  - penetration chance per part from durability, armor class and
	///    PenetrationPower of the loaded cartridge; destroyed parts
	///    (durability below 0.01) do not protect.
	/// A chest/back plate is hit BEFORE the body collider; both
	/// probabilities are multiplied. Ricochets off the helmet
	/// (Deflects) are not considered - the game's randomness.
	/// Cached per enemy, renewed on another target, another cartridge or
	/// after half a second (durability drops with every hit).
	/// </summary>
	internal static class Panzerung
	{
		private const EArmorPlateCollider PlattenVorn = EArmorPlateCollider.Plate_Granit_SAPI_chest | EArmorPlateCollider.Plate_Korund_chest;

		private const EArmorPlateCollider PlattenHinten = EArmorPlateCollider.Plate_Granit_SAPI_back | EArmorPlateCollider.Plate_6B13_back;

		private const EArmorPlateCollider PlattenSeite = EArmorPlateCollider.Plate_Granit_SSAPI_side_left_high
			| EArmorPlateCollider.Plate_Granit_SSAPI_side_left_low | EArmorPlateCollider.Plate_Granit_SSAPI_side_right_high
			| EArmorPlateCollider.Plate_Granit_SSAPI_side_right_low | EArmorPlateCollider.Plate_Korund_side_left_high
			| EArmorPlateCollider.Plate_Korund_side_left_low | EArmorPlateCollider.Plate_Korund_side_right_high
			| EArmorPlateCollider.Plate_Korund_side_right_low;

		private static readonly List<ArmorComponent> _liste = new List<ArmorComponent>(16);

		private static Il2CppSystem.Collections.Generic.List<ArmorComponent> _spielListe;

		/// <summary>The worn armor. 5.0: the game only fills its
		/// own list type, so let it fill that once and copy it over.</summary>
		private static void PanzerHolen(Player ziel, List<ArmorComponent> nach)
		{
			_spielListe ??= new Il2CppSystem.Collections.Generic.List<ArmorComponent>(16);
			_spielListe.Clear();
			ziel.Inventory.GetPutOnArmorsNonAlloc(_spielListe);
			nach.Clear();
			int anzahl = _spielListe.Count;
			for (int i = 0; i < anzahl; i++)
			{
				nach.Add(_spielListe[i]);
			}
			_spielListe.Clear();
		}

		private static int _ziel;

		private static string _munition = "";

		private static float _zeit = -99f;

		private static readonly float[] _kopf = new float[8];

		private static float _rumpfVorn, _rumpfHinten, _rumpfSeite, _beckenVorn, _beckenHinten;

		private static readonly float[] _bein = new float[4];

		private static readonly float[] _arm = new float[4];

		// Spread of one's own weapon (degrees, radius) and damage of the cartridge.
		private static float _streuung;

		private static float _schaden = 50f;

		public static float Streuung => _streuung;

		/// <summary>Hit probability per zone for the chosen zone (head, torso, pelvis, legs, arms).</summary>
		public static readonly float[] LetzteP = new float[5];

		private static float _pen;

		internal static readonly EBodyPartColliderType[] KopfReihenfolge = new EBodyPartColliderType[8];

		private static readonly int[] _index = new int[8];

		private static float Durch(EBodyPartColliderType typ, EArmorPlateCollider platte)
		{
			return Durch(_liste, _pen, typ, platte);
		}

		private static float Durch(List<ArmorComponent> liste, float pen, EBodyPartColliderType typ, EArmorPlateCollider platte)
		{
			float p = 1f;
			for (int i = 0; i < liste.Count; i++)
			{
				ArmorComponent a = liste[i];
				if (a == null || a.IsDestroyed || !a.ShotMatches(typ, platte))
				{
					continue;
				}
				float c = ShotSharedMethods.RealResistance(a.Repairable.Durability, a.Repairable.TemplateDurability, a.ArmorClass, pen)
					.GetPenetrationChance(pen);
				p *= Mathf.Clamp01(c / 100f);
			}
			return p;
		}

		private static float Platten(EArmorPlateCollider maske)
		{
			return Platten(_liste, _pen, maske);
		}

		private static float Platten(List<ArmorComponent> liste, float pen, EArmorPlateCollider maske)
		{
			// Only ONE plate sits at the spot; the weakest one present counts.
			float p = 1f;
			for (int bit = 1; bit <= 0x800; bit <<= 1)
			{
				EArmorPlateCollider e = (EArmorPlateCollider)bit;
				if ((maske & e) != 0)
				{
					float q = Durch(liste, pen, EBodyPartColliderType.None, e);
					if (q < 1f)
					{
						p = (p < 1f) ? Mathf.Max(p, q) : q;
					}
				}
			}
			return p;
		}

		private static void Bewerten(Player ich, Player ziel)
		{
			AmmoTemplate patrone = null;
			try
			{
				patrone = Spielzugriff.Patrone(ich, out _);
			}
			catch
			{
			}
			string mun = patrone?._id ?? "";
			int id = ziel.GetHashCode();
			if (id == _ziel && mun == _munition && Time.time - _zeit < 0.5f)
			{
				return;
			}
			_ziel = id;
			_munition = mun;
			_zeit = Time.time;
			_pen = (patrone != null) ? patrone.PenetrationPower : 30f;
			PanzerHolen(ziel, _liste);
			EBodyPartColliderType[] boxen = Zielpunkt.AlleKopfboxen;
			for (int i = 0; i < boxen.Length; i++)
			{
				_kopf[i] = Durch(boxen[i], (EArmorPlateCollider)0);
				_index[i] = i;
			}
			// Stable descending by penetration chance; a tie keeps the
			// previous preference (AlleKopfboxen).
			for (int i = 1; i < boxen.Length; i++)
			{
				int j = i;
				while (j > 0 && _kopf[_index[j]] > _kopf[_index[j - 1]])
				{
					int t = _index[j];
					_index[j] = _index[j - 1];
					_index[j - 1] = t;
					j--;
				}
			}
			for (int i = 0; i < boxen.Length; i++)
			{
				KopfReihenfolge[i] = boxen[_index[i]];
			}
			_rumpfVorn = Durch(EBodyPartColliderType.RibcageUp, (EArmorPlateCollider)0) * Platten(PlattenVorn);
			_rumpfHinten = Durch(EBodyPartColliderType.SpineTop, (EArmorPlateCollider)0) * Platten(PlattenHinten);
			_rumpfSeite = Durch(EBodyPartColliderType.RightSideChestUp, (EArmorPlateCollider)0) * Platten(PlattenSeite);
			_beckenVorn = Durch(EBodyPartColliderType.Pelvis, (EArmorPlateCollider)0);
			_beckenHinten = Durch(EBodyPartColliderType.PelvisBack, (EArmorPlateCollider)0);
			for (int i = 0; i < 4; i++)
			{
				_bein[i] = Durch(Trefferzonen.Beine[i], (EArmorPlateCollider)0);
				_arm[i] = Durch(Trefferzonen.Arme[i], (EArmorPlateCollider)0);
			}
			_schaden = (patrone != null) ? Mathf.Max(1f, patrone.Damage) : 50f;
			_streuung = StreuungBerechnen(ich.HandsController?.Item as Weapon, patrone);
		}

		/// <summary>
		/// Spread as angular radius (degrees). Evidence Player.FirearmController.Shot:
		///   direction x 100 + (CenterOfImpact) x AmmoFactor x overheating x
		///   GetBarrelDeviation() x WeaponSpread x random point in the unit sphere
		/// with CenterOfImpact = Weapon.GetTotalCenterOfImpact(false); the angle is
		/// atan(magnitude / 100). Overheating and double-action surcharge are left out.
		/// Checked 03.11. (Player.cs FirearmController.Shot, Weapon.cs 1088-1112):
		/// Shot takes (float_3 + num3) * ammoFactor * overheating *
		/// GetBarrelDeviation(weapon) * WeaponSpread; GetBarrelDeviation() already contains
		/// Buff.WeaponSpread once, Shot multiplies it a second time
		/// (0 -> 1). Without a repair buff it is 1, both drop out. float_3 =
		/// GetTotalCenterOfImpact(false) = CoI of the barrel * (1 - sum Accuracy/100).
		/// AmmoFactor: ammoAccr <= 0 -> (100 + |ammoAccr|) / 100, otherwise 100/(100+ammoAccr).
		/// </summary>
		private static Weapon _streuWaffe;

		private static string _streuPatrone = "";

		private static float _streuZeit = -99f;

		/// <summary>
		/// Refresh the spread independently of the zone selection. Until 03.11.
		/// ONLY Bewerten() set the value - and that only runs with "Zone nach Panzerung
		/// waehlen" = on. Kaan has that off, so the
		/// recording always reported streuung 0 (raid Customs 03.11.: 0 in every line,
		/// while the real deviation of kugel.dir against schuss.sd was 0.003-0.024 degrees).
		/// Same formula as Bewerten (StreuungBerechnen), so no change to
		/// the zone selection. At most 1x per s or on weapon/cartridge change
		/// (GetTotalCenterOfImpact runs through LINQ).
		/// </summary>
		internal static void StreuungAuffrischen(Player ich)
		{
			Weapon w = ich?.HandsController?.Item as Weapon;
			AmmoTemplate patrone = null;
			try
			{
				patrone = Spielzugriff.Patrone(ich, out _);
			}
			catch
			{
			}
			string mun = patrone?._id ?? "";
			float jetzt = Time.time;
			if (Spiel.Gleich(w, _streuWaffe) && string.Equals(mun, _streuPatrone) && jetzt - _streuZeit < 1f)
			{
				return;
			}
			_streuWaffe = w;
			_streuPatrone = mun;
			_streuZeit = jetzt;
			_streuung = StreuungBerechnen(w, patrone);
		}

		private static float StreuungBerechnen(Weapon w, AmmoTemplate patrone)
		{
			if (w == null)
			{
				return 0f;
			}
			float coi = w.GetTotalCenterOfImpact(includeAmmo: false) * ((patrone != null) ? patrone.AmmoFactor : 1f) * w.GetBarrelDeviation();
			double spread = 1.0;
			try
			{
				// The same component that Shot() gets via GetItemComponent<BuffComponent>().
				BuffComponent b = w.Buff;
				if (b != null && Math.Abs(b.WeaponSpread) > 1E-09)
				{
					spread = b.WeaponSpread;
				}
			}
			catch
			{
			}
			return Mathf.Atan(coi * (float)spread / 100f) * 57.29578f;
		}

		private static readonly List<ArmorComponent> _fremd = new List<ArmorComponent>(16);

		/// <summary>
		/// Penetration per zone for any enemy (for the recording),
		/// without touching the cache of the zone selection. werte: 8 head boxes
		/// (order Zielpunkt.AlleKopfboxen), then torso front, back, side,
		/// pelvis front, back - each 0..1.
		/// </summary>
		internal static void Auswerten(Player ziel, float pen, float[] werte)
		{
			PanzerHolen(ziel, _fremd);
			EBodyPartColliderType[] boxen = Zielpunkt.AlleKopfboxen;
			for (int i = 0; i < boxen.Length; i++)
			{
				werte[i] = Durch(_fremd, pen, boxen[i], (EArmorPlateCollider)0);
			}
			werte[8] = Durch(_fremd, pen, EBodyPartColliderType.RibcageUp, (EArmorPlateCollider)0) * Platten(_fremd, pen, PlattenVorn);
			werte[9] = Durch(_fremd, pen, EBodyPartColliderType.SpineTop, (EArmorPlateCollider)0) * Platten(_fremd, pen, PlattenHinten);
			werte[10] = Durch(_fremd, pen, EBodyPartColliderType.RightSideChestUp, (EArmorPlateCollider)0) * Platten(_fremd, pen, PlattenSeite);
			werte[11] = Durch(_fremd, pen, EBodyPartColliderType.Pelvis, (EArmorPlateCollider)0);
			werte[12] = Durch(_fremd, pen, EBodyPartColliderType.PelvisBack, (EArmorPlateCollider)0);
			_fremd.Clear();
		}

		/// <summary>Does one's own cartridge penetrate this head box at all?</summary>
		internal static bool Durchschlagbar(EBodyPartColliderType typ)
		{
			EBodyPartColliderType[] boxen = Zielpunkt.AlleKopfboxen;
			for (int i = 0; i < boxen.Length; i++)
			{
				if (boxen[i] == typ)
				{
					return _kopf[i] > 0f;
				}
			}
			return true;
		}

		private static float KopfDurch(string boxname)
		{
			string n = boxname;
			int klammer = n.IndexOf('(');
			if (klammer >= 0)
			{
				n = n.Substring(0, klammer);
			}
			EBodyPartColliderType[] boxen = Zielpunkt.AlleKopfboxen;
			for (int i = 0; i < boxen.Length; i++)
			{
				if (boxen[i].ToString() == n)
				{
					return _kopf[i];
				}
			}
			return 1f;
		}

		// Fixed sample set: projection of a uniform distribution in the
		// unit sphere (like Random.insideUnitSphere in Shot) and normal distribution.
		// Fixed so that the choice does not jitter from frame to frame.
		private const int Proben = 64;

		private static readonly Vector2[] _kugel = new Vector2[Proben];

		private static readonly Vector2[] _gauss = new Vector2[Proben];

		static Panzerung()
		{
			System.Random r = new System.Random(20261102);
			for (int i = 0; i < Proben; i++)
			{
				float x, y, z;
				do
				{
					x = (float)(r.NextDouble() * 2.0 - 1.0);
					y = (float)(r.NextDouble() * 2.0 - 1.0);
					z = (float)(r.NextDouble() * 2.0 - 1.0);
				}
				while (x * x + y * y + z * z > 1f);
				_kugel[i] = new Vector2(x, y);
				double u1 = 1.0 - r.NextDouble(), u2 = r.NextDouble();
				double m = Math.Sqrt(-2.0 * Math.Log(u1));
				_gauss[i] = new Vector2((float)(m * Math.Cos(2 * Math.PI * u2)), (float)(m * Math.Sin(2 * Math.PI * u2)));
			}
		}

		// Shapes of all hit colliders of the enemy (head 8, torso 8, pelvis 2,
		// legs 4, arms 4) with the value of a hit (penetration x weight).
		private const int MaxKollider = 26;

		private static readonly Vector3[] _fm = new Vector3[MaxKollider], _fa1 = new Vector3[MaxKollider], _fa2 = new Vector3[MaxKollider], _fa3 = new Vector3[MaxKollider];

		private static readonly float[] _fwert = new float[MaxKollider];

		private static readonly int[] _fzone = new int[MaxKollider];

		private static int _fanz;

		private static readonly Flaeche[] _fp = new Flaeche[MaxKollider];

		private static readonly bool[] _fok = new bool[MaxKollider];

		private static readonly float[] _ftiefe = new float[MaxKollider];

		private static void FormenSammeln(Player ziel, float rumpf, float becken)
		{
			_fanz = 0;
			Il2CppSystem.Collections.Generic.Dictionary<EBodyPartColliderType, BodyPartCollider> karte = ziel.PlayerBones?.BodyPartCollidersDictionary;
			if (karte == null)
			{
				return;
			}
			// Weight of a penetrating hit = reciprocal of the hits needed
			// to kill through this zone. Head (35 HP): one hit from 35 damage ->
			// min(1, damage/35). Chest (85 HP): 1/ceil(85/damage), at 52
			// damage 2 hits -> 0.5. Stomach, legs, arms do not kill by themselves, only
			// via damage spillover of destroyed parts: roughly 10 hits -> 0.1.
			// (Previously half weight ~0.4: with that, at 30 m the legs with
			// their high hit chance won against the head - raid 02.11., fight 006.)
			float wKopf = Mathf.Min(1f, _schaden / 35f);
			float wRumpf = 1f / Mathf.Max(1f, Mathf.Ceil(85f / Mathf.Max(1f, _schaden)));
			float wBecken = 0.1f;
			float wBein = 0.1f;
			float wArm = 0.1f;
			EBodyPartColliderType[] kopf = Zielpunkt.AlleKopfboxen;
			for (int i = 0; i < kopf.Length; i++)
			{
				FormDazu(karte, kopf[i], 0, _kopf[i] * wKopf);
			}
			for (int i = 0; i < Trefferzonen.Rumpf.Length; i++)
			{
				FormDazu(karte, Trefferzonen.Rumpf[i], 1, rumpf * wRumpf);
			}
			for (int i = 0; i < Trefferzonen.Becken.Length; i++)
			{
				FormDazu(karte, Trefferzonen.Becken[i], 2, becken * wBecken);
			}
			for (int i = 0; i < 4; i++)
			{
				FormDazu(karte, Trefferzonen.Beine[i], 3, _bein[i] * wBein);
				FormDazu(karte, Trefferzonen.Arme[i], 4, _arm[i] * wArm);
			}
		}

		private static void FormDazu(Il2CppSystem.Collections.Generic.Dictionary<EBodyPartColliderType, BodyPartCollider> karte, EBodyPartColliderType typ, int zone, float wert)
		{
			if (_fanz >= MaxKollider || !karte.TryGetValue(typ, out var box) || box == null)
			{
				return;
			}
			if (!Trefferzonen.Form(box.Collider, out _fm[_fanz], out _fa1[_fanz], out _fa2[_fanz], out _fa3[_fanz]))
			{
				return;
			}
			_fwert[_fanz] = wert;
			_fzone[_fanz] = zone;
			_fanz++;
		}

		/// <summary>
		/// Expected value of a shot aimed at punkt: samples of the
		/// deviation (weapon spread as uniform sphere distribution + measured
		/// aim unrest as normal distribution) in the image plane; per sample
		/// the FRONTMOST collider hit counts with its value. p = hit share per
		/// zone (head, torso, pelvis, legs, arms).
		/// </summary>
		private static float Erwartung(Vector3 start, Vector3 punkt, float[] p)
		{
			for (int z = 0; z < 5; z++)
			{
				p[z] = 0f;
			}
			Vector3 zu = punkt - start;
			if (zu.sqrMagnitude < 1E-04f || _fanz == 0)
			{
				return 0f;
			}
			Vector3 richtung = zu.normalized;
			float cos = Mathf.Max(0.1f, Mathf.Cos(Rueckstoss.Nicken(richtung) * 0.017453292f));
			for (int j = 0; j < _fanz; j++)
			{
				_fok[j] = Trefferzonen.ProjizierenForm(_fm[j], _fa1[j], _fa2[j], _fa3[j], start, richtung, cos, out _fp[j]);
				_ftiefe[j] = (_fm[j] - start).sqrMagnitude;
			}
			float rs = _streuung;
			float sigma = SoftAim.Unruhe;
			float wert = 0f;
			for (int i = 0; i < Proben; i++)
			{
				Vector2 o = _kugel[i] * rs + _gauss[i] * sigma;
				int best = -1;
				float tiefe = float.MaxValue;
				for (int j = 0; j < _fanz; j++)
				{
					if (!_fok[j] || _ftiefe[j] >= tiefe)
					{
						continue;
					}
					Trefferzonen.RandFlaeche(ref _fp[j], o, out var q);
					if (q <= 1f)
					{
						best = j;
						tiefe = _ftiefe[j];
					}
				}
				if (best >= 0)
				{
					wert += _fwert[best];
					p[_fzone[best]] += 1f;
				}
			}
			for (int z = 0; z < 5; z++)
			{
				p[z] /= Proben;
			}
			return wert / Proben;
		}

		private static readonly float[] _pTmp = new float[5];

		/// <summary>
		/// Picks the zone with the highest EXPECTED hit: for every freely
		/// visible zone (head: exposed head box in armor order;
		/// torso, pelvis, legs: line of sight from the fireport) the expected value
		/// of a shot there is computed (Erwartung) - including the
		/// hits that land in NEIGHBOR ZONES due to spread. At range, when the
		/// spread far exceeds the head, e.g. the unarmored
		/// torso or the legs win instead of the head this way; a chest plate that the cartridge
		/// does not penetrate counts 0 here.
		/// </summary>
		internal static Knochen Waehlen(Player ich, Player ziel, Camera kamera, out Vector3 punkt, out bool kopfZu)
		{
			punkt = Zielpunkt.Koerper(ziel);
			kopfZu = true;
			try
			{
				Bewerten(ich, ziel);
			}
			catch (Exception ex)
			{
				SoftAim.ZonenGrund = "armor not readable (" + ex.GetType().Name + ")";
				for (int i = 0; i < 8; i++)
				{
					KopfReihenfolge[i] = Zielpunkt.AlleKopfboxen[i];
					_kopf[i] = 1f;
				}
				_rumpfVorn = _rumpfHinten = _rumpfSeite = _beckenVorn = _beckenHinten = 1f;
				for (int i = 0; i < 4; i++)
				{
					_bein[i] = _arm[i] = 1f;
				}
			}
			// Facing of the enemy: from the front, from behind or from the side?
			Vector3 zuMir = ich.Position - ziel.Position;
			zuMir.y = 0f;
			Vector3 vorn = Quaternion.Euler(0f, ziel.Rotation.x, 0f) * Vector3.forward;
			float cosB = (zuMir.sqrMagnitude > 1E-04f) ? Vector3.Dot(vorn, zuMir.normalized) : 1f;
			string seite;
			float rumpf, becken;
			if (cosB > 0.5f)
			{
				seite = "front";
				rumpf = _rumpfVorn;
				becken = _beckenVorn;
			}
			else if (cosB < -0.5f)
			{
				seite = "back";
				rumpf = _rumpfHinten;
				becken = _beckenHinten;
			}
			else
			{
				seite = "side";
				rumpf = _rumpfSeite;
				becken = Mathf.Max(_beckenVorn, _beckenHinten);
			}
			Vector3 start = Zielpunkt.SichtStart(ich, kamera);
			FormenSammeln(ziel, rumpf, becken);

			// Candidates (head, torso, pelvis, legs) and their visibility.
			// Keep the head box only if it is not significantly better armored than
			// the best one (same 20 % rule as in the zone selection).
			bool halten = true;
			if (Zielpunkt.GehalteneBox(ziel, out var gehalten))
			{
				float bestK = 0f, diese = 0f;
				for (int i = 0; i < 8; i++)
				{
					bestK = Mathf.Max(bestK, _kopf[i]);
					if (Zielpunkt.AlleKopfboxen[i] == gehalten)
					{
						diese = _kopf[i];
					}
				}
				halten = diese * (1f + Vorsprung) >= bestK;
			}
			bool kopfFrei = Zielpunkt.SichtbareBox(ziel, kamera, out var boxmitte, out var boxname, KopfReihenfolge, halten)
							&& !boxname.EndsWith("(covered)");
			Vector3 rumpfPunkt = Zielpunkt.Koerper(ziel);
			Transform pb = ziel.PlayerBones?.Pelvis?.Original;
			Vector3 beckenPunkt = (pb != null) ? pb.position : ziel.Position;
			Vector3 beinPunkt = Trefferzonen.Huelle(ziel, Trefferzonen.Oberschenkel, out var bh) ? bh.center : ziel.Position;
			bool rumpfFrei = Zielpunkt.Sichtlinie(start, rumpfPunkt, ziel, out _, out _, out _);
			bool beckenFrei = Zielpunkt.Sichtlinie(start, beckenPunkt, ziel, out _, out _, out _);
			bool beinFrei = Zielpunkt.Sichtlinie(start, beinPunkt, ziel, out _, out _, out _);

			float eKopf = kopfFrei ? Erwartung(start, boxmitte, _pTmp) : -1f;
			float pKopfKopf = _pTmp[0];
			float eRumpf = rumpfFrei ? Erwartung(start, rumpfPunkt, _pTmp) : -1f;
			float eBecken = beckenFrei ? Erwartung(start, beckenPunkt, _pTmp) : -1f;
			float eBein = beinFrei ? Erwartung(start, beinPunkt, _pTmp) : -1f;

			// Allowed zones. Pelvis/legs locked -> only as a real fallback when
			// head AND torso are not possible (covered, locked or not
			// penetrable by the cartridge); then pelvis first, then legs.
			float dKopf = kopfFrei ? KopfDurch(boxname) : 0f;
			float dBein = Mathf.Max(Mathf.Max(_bein[0], _bein[1]), Mathf.Max(_bein[2], _bein[3]));
			bool kopfMoeglich = Einstellungen.Erlaubt(Knochen.Head) && eKopf >= 0f && dKopf > 0f;
			bool rumpfMoeglich = Einstellungen.Erlaubt(Knochen.Chest) && eRumpf >= 0f && rumpf > 0f;
			bool ausweich = !kopfMoeglich && !rumpfMoeglich;
			bool beckenMoeglich = eBecken >= 0f && becken > 0f;
			if (!Einstellungen.Erlaubt(Knochen.Head))
			{
				eKopf = -1f;
			}
			if (!Einstellungen.Erlaubt(Knochen.Chest))
			{
				eRumpf = -1f;
			}
			if (!Einstellungen.Erlaubt(Knochen.Pelvis) && !(ausweich && beckenMoeglich))
			{
				eBecken = -1f;
			}
			if (!Einstellungen.Erlaubt(Knochen.Legs) && !(ausweich && !beckenMoeglich && eBein >= 0f && dBein > 0f))
			{
				eBein = -1f;
			}
			AusweichAktiv = ausweich;
			Knochen wahl = Bestaendig(ziel, eKopf, eRumpf, eBecken, eBein);
			switch (wahl)
			{
			case Knochen.Head:
				punkt = boxmitte;
				break;
			case Knochen.Pelvis:
				punkt = beckenPunkt;
				break;
			case Knochen.Legs:
				punkt = beinPunkt;
				break;
			default:
				punkt = rumpfPunkt;
				break;
			}
			kopfZu = !kopfFrei;
			// Record the hit shares for the chosen zone (diagnostics).
			Erwartung(start, punkt, LetzteP);
			string grund = $"{wahl}" + (wahl == Knochen.Head ? $"/{boxname}" : "")
				+ $" [expectation head {Text(eKopf)}, torso {Text(eRumpf)}, pelvis {Text(eBecken)}, legs {Text(eBein)}; "
				+ $"smoothed {Text(_glatt[0])}/{Text(_glatt[1])}/{Text(_glatt[2])}/{Text(_glatt[3])}"
				+ ((_kand >= 0) ? $", switch to {(Knochen)_kand} in {Mathf.Max(0f, Mindestzeit - (Time.time - _kandSeit)):0.00} s" : "")
				+ (AusweichAktiv ? ", FALLBACK (head and torso not possible)" : "") + "; "
				+ $"P(head/torso/pelvis/legs/arms) {LetzteP[0] * 100f:0}/{LetzteP[1] * 100f:0}/{LetzteP[2] * 100f:0}/{LetzteP[3] * 100f:0}/{LetzteP[4] * 100f:0} %; "
				+ $"penetration head {(kopfFrei ? $"{KopfDurch(boxname) * 100f:0}%" : "covered")}, torso {seite} {rumpf * 100f:0}%, pelvis {becken * 100f:0}%; "
				+ $"spread {_streuung:0.000}°, unrest {SoftAim.Unruhe:0.000}°, pen {_pen:0}, damage {_schaden:0}]";
			SoftAim.ZonenGrund = grund;
			Zielpunkt.LetzteWahl = grund;
			return wahl;
		}

		// --- Persistence of the zone selection --------------------------------
		// Expected values per zone are smoothed (0.3 s); the current zone
		// stays until another one is better by VORSPRUNG AND stays so for
		// MINDESTZEIT. Reasoning from the recording 02.11. (166 m): the values were
		// close together (pelvis 0.21 / torso 0.16-0.25), jumped from frame to
		// frame by up to 0.04 (= 17 % of 0.24) and the fixed sample set has a
		// resolution of 1/64 per hit (about 8 % of 0.2). 20 % is above that;
		// 0.5 s is about 6 shots at the same point at 800 rounds/min.
		// Replayed: 13.9 switches/s -> 0.06/s (smoothing alone: 0.5/s).
		// If the current zone gets covered, switch immediately.
		private const float Glaettung = 0.3f;

		private const float Vorsprung = 0.2f;

		private const float Mindestzeit = 0.5f;

		private static readonly float[] _glatt = { -1f, -1f, -1f, -1f };

		private static Player _wahlZiel;

		private static int _akt = -1;

		private static int _kand = -1;

		private static float _kandSeit;

		private static readonly float[] _roh = new float[4];

		private static Knochen Bestaendig(Player ziel, float eKopf, float eRumpf, float eBecken, float eBein)
		{
			_roh[0] = eKopf;
			_roh[1] = eRumpf;
			_roh[2] = eBecken;
			_roh[3] = eBein;
			bool neu = !Spiel.Gleich(ziel, _wahlZiel) || _akt < 0;
			float t = 1f - Mathf.Exp((0f - Time.deltaTime) / Glaettung);
			for (int i = 0; i < 4; i++)
			{
				if (_roh[i] < 0f)
				{
					_glatt[i] = -1f;   // covered: drop it at once
				}
				else if (neu || _glatt[i] < 0f)
				{
					_glatt[i] = _roh[i];
				}
				else
				{
					_glatt[i] += (_roh[i] - _glatt[i]) * t;
				}
			}
			int best = 1;
			for (int i = 0; i < 4; i++)
			{
				if (_glatt[i] > _glatt[best])
				{
					best = i;
				}
			}
			if (neu)
			{
				_wahlZiel = ziel;
				_akt = best;
				_kand = -1;
			}
			else if (_glatt[_akt] < 0f)
			{
				_akt = best;
				_kand = -1;
			}
			else if (best != _akt && _glatt[best] >= _glatt[_akt] * (1f + Vorsprung) && _glatt[best] > _glatt[_akt])
			{
				// The timer runs as long as ANY other zone has the lead -
				// if two better zones alternate as "best", it does not
				// restart every time. The switch goes to the then best one.
				if (_kand < 0)
				{
					_kandSeit = Time.time;
				}
				_kand = best;
				if (Time.time - _kandSeit >= Mindestzeit)
				{
					_akt = best;
					_kand = -1;
				}
			}
			else
			{
				_kand = -1;
			}
			return (Knochen)_akt;
		}

		/// <summary>Head and torso not possible -> pelvis/legs admitted as fallback.</summary>
		public static bool AusweichAktiv;

		private static string Text(float e)
		{
			return (e < 0f) ? "covered" : e.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture);
		}
	}

	internal struct Zone
	{
		public string Name;

		public Vector3 Mitte;

		public Vector3 Halb;

		public Vector3 Ziel;

		// The real hit colliders of the zone (buffer, number valid) and the
		// lead/bullet drop offset by which they are measured shifted.
		public Collider[] Kollider;

		public int Anzahl;

		public Vector3 Versatz;
	}

	/// <summary>
	/// A hit collider as an area in the image plane (degrees): center M and the
	/// ellipse into which its INSCRIBED ellipsoid is projected (inverse
	/// shape matrix A, B, C). Inscribed means: if a point lies in the
	/// ellipse, the line of fire surely lies on the collider - "edge 0" is
	/// never claimed when the ray misses. Halb = smallest semi-axis.
	/// </summary>
	internal struct Flaeche
	{
		public Vector2 M;

		public float A;

		public float B;

		public float C;

		public float Halb;
	}

	/// <summary>
	/// The hit zones of an enemy and their angular distance to the line of fire.
	///
	/// Previously the distance to ONE point (the head box) was measured. At 3 m,
	/// however, the head is 8.5 degrees above the chest - whoever aimed at the body
	/// was thereby far outside any radius, although standing right in front of the
	/// hit zone. Now the distance to the EDGE of the zone is measured,
	/// as an angle - to the REAL hit colliders of the zone (Projizieren /
	/// RandFlaeche), not to a hull around all of them: the hull of the eight head and
	/// neck boxes was significantly larger than the hit area at medium range
	/// (raid 02.11.: 12 of 25 misses at 28-42 m reported "edge 0").
	/// The hull now serves only for distance and fallback aim point.
	/// </summary>
	internal static class Trefferzonen
	{
		internal static readonly EBodyPartColliderType[] Kopf =
		{
			EBodyPartColliderType.HeadCommon, EBodyPartColliderType.ParietalHead,
			EBodyPartColliderType.BackHead, EBodyPartColliderType.Ears,
			EBodyPartColliderType.Eyes, EBodyPartColliderType.Jaw,
			EBodyPartColliderType.NeckFront, EBodyPartColliderType.NeckBack
		};

		internal static readonly EBodyPartColliderType[] Rumpf =
		{
			EBodyPartColliderType.RibcageUp, EBodyPartColliderType.RibcageLow,
			EBodyPartColliderType.SpineTop, EBodyPartColliderType.SpineDown,
			EBodyPartColliderType.RightSideChestUp, EBodyPartColliderType.LeftSideChestUp,
			EBodyPartColliderType.RightSideChestDown, EBodyPartColliderType.LeftSideChestDown
		};

		internal static readonly EBodyPartColliderType[] Becken =
		{
			EBodyPartColliderType.Pelvis, EBodyPartColliderType.PelvisBack
		};

		internal static readonly EBodyPartColliderType[] Beine =
		{
			EBodyPartColliderType.LeftThigh, EBodyPartColliderType.RightThigh,
			EBodyPartColliderType.LeftCalf, EBodyPartColliderType.RightCalf
		};

		internal static readonly EBodyPartColliderType[] Oberschenkel =
		{
			EBodyPartColliderType.LeftThigh, EBodyPartColliderType.RightThigh
		};

		internal static readonly EBodyPartColliderType[] Arme =
		{
			EBodyPartColliderType.LeftUpperArm, EBodyPartColliderType.RightUpperArm,
			EBodyPartColliderType.LeftForearm, EBodyPartColliderType.RightForearm
		};

		/// <summary>Collider types per body part (zones that can be pulled towards).</summary>
		internal static EBodyPartColliderType[] Typen(Knochen k)
		{
			switch (k)
			{
			case Knochen.Head:
				return Kopf;
			case Knochen.Chest:
				return Rumpf;
			case Knochen.Pelvis:
				return Becken;
			default:
				return Beine;
			}
		}

		private static readonly Collider[] _suchPuffer = new Collider[8];

		/// <summary>Hull around all colliders of the given types.</summary>
		internal static bool Huelle(Player p, EBodyPartColliderType[] typen, out Bounds huelle)
		{
			huelle = default(Bounds);
			Il2CppSystem.Collections.Generic.Dictionary<EBodyPartColliderType, BodyPartCollider> karte = p?.PlayerBones?.BodyPartCollidersDictionary;
			if (karte == null)
			{
				return false;
			}
			bool hat = false;
			Vector3 ort = p.Position;
			for (int i = 0; i < typen.Length; i++)
			{
				if (!karte.TryGetValue(typen[i], out var box) || box == null || box.Collider == null)
				{
					continue;
				}
				Bounds b = box.Collider.bounds;
				// Do not include an unusable hull (colliders without extent or far
				// from the player).
				if (b.extents.sqrMagnitude < 1E-08f || (b.center - ort).sqrMagnitude > 9f)
				{
					continue;
				}
				if (!hat)
				{
					huelle = b;
					hat = true;
				}
				else
				{
					huelle.Encapsulate(b);
				}
			}
			return hat;
		}

		internal static bool Bilden(Player p, string name, EBodyPartColliderType[] typen, Vector3 versatz,
			Collider[] puffer, bool nurDurchschlagbar, out Zone zone)
		{
			zone = default(Zone);
			if (!Huelle(p, typen, out var b))
			{
				return false;
			}
			zone.Name = name;
			zone.Mitte = b.center + versatz;
			zone.Halb = b.extents;
			zone.Ziel = zone.Mitte;
			zone.Versatz = versatz;
			zone.Kollider = puffer;
			Il2CppSystem.Collections.Generic.Dictionary<EBodyPartColliderType, BodyPartCollider> karte = p.PlayerBones.BodyPartCollidersDictionary;
			Vector3 ort = p.Position;
			for (int i = 0; i < typen.Length && zone.Anzahl < puffer.Length; i++)
			{
				if (!karte.TryGetValue(typen[i], out var box) || box == null || box.Collider == null)
				{
					continue;
				}
				if ((box.Collider.bounds.center - ort).sqrMagnitude > 9f)
				{
					continue;
				}
				// With "Zone nach Panzerung": head boxes that one's own cartridge
				// does not penetrate (chance 0) are not a hit area.
				if (nurDurchschlagbar && !Panzerung.Durchschlagbar(typen[i]))
				{
					continue;
				}
				puffer[zone.Anzahl++] = box.Collider;
			}
			return zone.Anzahl > 0;
		}

		/// <summary>
		/// Projects a hit collider into the image plane around the line of fire.
		/// Box, capsule and sphere colliders via their own shape (inscribed
		/// ellipsoid: half extents of the box, for the capsule radius and half height),
		/// the semi-axes via Transform.TransformVector - that holds for any
		/// rotation and scaling of the bone. Other colliders via their bounds.
		/// The shape is not queried through physics, so it is also correct
		/// with disabled colliders.
		/// </summary>
		internal static bool Projizieren(Collider c, Vector3 versatz, Vector3 start, Vector3 richtung, float cos, out Flaeche f)
		{
			f = default(Flaeche);
			if (!Form(c, out var mitte, out var a1, out var a2, out var a3))
			{
				return false;
			}
			return ProjizierenForm(mitte + versatz, a1, a2, a3, start, richtung, cos, out f);
		}

		/// <summary>Like Projizieren, with the shape already determined (center, semi-axes).</summary>
		internal static bool ProjizierenForm(Vector3 mitte, Vector3 a1, Vector3 a2, Vector3 a3, Vector3 start, Vector3 richtung, float cos, out Flaeche f)
		{
			f = default(Flaeche);
			Vector2 m = Lage(start, richtung, cos, mitte);
			Vector2 v1 = Lage(start, richtung, cos, mitte + a1) - m;
			Vector2 v2 = Lage(start, richtung, cos, mitte + a2) - m;
			Vector2 v3 = Lage(start, richtung, cos, mitte + a3) - m;
			// Projection of the ellipsoid: shape matrix Q = sum v vT.
			float q00 = v1.x * v1.x + v2.x * v2.x + v3.x * v3.x + 1E-08f;
			float q01 = v1.x * v1.y + v2.x * v2.y + v3.x * v3.y;
			float q11 = v1.y * v1.y + v2.y * v2.y + v3.y * v3.y + 1E-08f;
			float det = q00 * q11 - q01 * q01;
			if (det <= 1E-14f)
			{
				return false;
			}
			f.M = m;
			f.A = q11 / det;
			f.B = (0f - q01) / det;
			f.C = q00 / det;
			float halbeSpur = 0.5f * (q00 + q11);
			float w = Mathf.Sqrt(Mathf.Max(0f, 0.25f * (q00 - q11) * (q00 - q11) + q01 * q01));
			f.Halb = Mathf.Sqrt(Mathf.Max(1E-08f, halbeSpur - w));
			return true;
		}

		/// <summary>
		/// Shape of a hit collider in world coordinates: center and the three
		/// semi-axis vectors of its inscribed ellipsoid (box: half extents,
		/// capsule: radius / half height, sphere: radius; otherwise axis-aligned bounds).
		/// </summary>
		internal static bool Form(Collider c, out Vector3 mitte, out Vector3 a1, out Vector3 a2, out Vector3 a3)
		{
			mitte = a1 = a2 = a3 = Vector3.zero;
			if (c == null)
			{
				return false;
			}
			Transform t = c.transform;
			if (c is BoxCollider box)
			{
				Vector3 h = box.size * 0.5f;
				mitte = t.TransformPoint(box.center);
				a1 = t.TransformVector(new Vector3(h.x, 0f, 0f));
				a2 = t.TransformVector(new Vector3(0f, h.y, 0f));
				a3 = t.TransformVector(new Vector3(0f, 0f, h.z));
			}
			else if (c is CapsuleCollider kapsel)
			{
				float r = kapsel.radius;
				float l = Mathf.Max(kapsel.height * 0.5f, r);
				Vector3 x = new Vector3(r, 0f, 0f);
				Vector3 y = new Vector3(0f, r, 0f);
				Vector3 z = new Vector3(0f, 0f, r);
				if (kapsel.direction == 0)
				{
					x.x = l;
				}
				else if (kapsel.direction == 1)
				{
					y.y = l;
				}
				else
				{
					z.z = l;
				}
				mitte = t.TransformPoint(kapsel.center);
				a1 = t.TransformVector(x);
				a2 = t.TransformVector(y);
				a3 = t.TransformVector(z);
			}
			else if (c is SphereCollider kugel)
			{
				float r = kugel.radius;
				mitte = t.TransformPoint(kugel.center);
				a1 = t.TransformVector(new Vector3(r, 0f, 0f));
				a2 = t.TransformVector(new Vector3(0f, r, 0f));
				a3 = t.TransformVector(new Vector3(0f, 0f, r));
			}
			else
			{
				Bounds bb = c.bounds;
				if (bb.extents.sqrMagnitude < 1E-08f)
				{
					return false;
				}
				mitte = bb.center;
				a1 = new Vector3(bb.extents.x, 0f, 0f);
				a2 = new Vector3(0f, bb.extents.y, 0f);
				a3 = new Vector3(0f, 0f, bb.extents.z);
			}
			return true;
		}

		/// <summary>
		/// Distance of point p (image plane) to the edge of the area, 0 = on it.
		/// Measured along the ray from the center - never smaller than the real
		/// distance, so it says "off" rather than "on".
		/// </summary>
		internal static float RandFlaeche(ref Flaeche f, Vector2 p, out float q)
		{
			Vector2 rel = p - f.M;
			q = Mathf.Sqrt(Mathf.Max(0f, f.A * rel.x * rel.x + 2f * f.B * rel.x * rel.y + f.C * rel.y * rel.y));
			if (q <= 1f)
			{
				return 0f;
			}
			return rel.magnitude * (1f - 1f / q);
		}

		/// <summary>
		/// Position of a world point relative to the line of fire in degrees, in the
		/// image plane: x = across (yaw times cos pitch, i.e. true angle),
		/// y = up (pitch, positive = lower, like Player.Rotation.y).
		/// </summary>
		internal static Vector2 Lage(Vector3 start, Vector3 richtung, float cosNicken, Vector3 punkt)
		{
			Vector3 zu = punkt - start;
			if (zu.sqrMagnitude < 1E-06f)
			{
				return Vector2.zero;
			}
			zu.Normalize();
			return new Vector2(
				Mathf.DeltaAngle(Rueckstoss.Gieren(richtung), Rueckstoss.Gieren(zu)) * cosNicken,
				Mathf.DeltaAngle(Rueckstoss.Nicken(richtung), Rueckstoss.Nicken(zu)));
		}

		/// <summary>
		/// Smallest edge distance (degrees) from an axis to head, torso or
		/// pelvis of the player, without lead. For the target search.
		/// </summary>
		internal static bool KleinsterAbstand(Player p, Vector3 start, Vector3 richtung, out float rand, out float entfernung)
		{
			rand = float.MaxValue;
			entfernung = 0f;
			float cos = Mathf.Max(0.1f, Mathf.Cos(Rueckstoss.Nicken(richtung) * 0.017453292f));
			bool hat = false;
			EBodyPartColliderType[][] alle = { Kopf, Rumpf, Becken, Beine };
			for (int i = 0; i < alle.Length; i++)
			{
				if (!Bilden(p, "", alle[i], Vector3.zero, _suchPuffer, false, out var z))
				{
					continue;
				}
				for (int j = 0; j < z.Anzahl; j++)
				{
					if (!Projizieren(z.Kollider[j], Vector3.zero, start, richtung, cos, out var f))
					{
						continue;
					}
					float r = RandFlaeche(ref f, Vector2.zero, out _);
					if (r < rand)
					{
						rand = r;
						entfernung = (z.Mitte - start).magnitude;
					}
					hat = true;
				}
			}
			return hat;
		}
	}

	/// <summary>
	/// Real Soft Aim: intercepts one's own mouse movement and bends it a
	/// bit towards the target. Never turns on its own - without mouse movement it does
	/// nothing.
	///
	/// THE MATH (in degrees, in the image plane around the line of fire):
	///   d    = mouse movement of this frame, as an angle
	///   zone = ellipse around a hit zone (head, torso, pelvis), distance
	///          delta to the EDGE of the zone, radius R from the edge
	///   prof = 1 - delta/R outside, inside min(1, angle to aim point /
	///          smaller semi-axis) - down to 0 toward the target center, so nothing sticks
	///   w    = strength x prof x min(1, 1 + cos phi), at most so much that
	///          the aim vector does not push beyond the aim point
	///   step = w x (direction to aim point) x |step| + (1 - w) x step
	///
	/// The DESIRED ZONE (body part) takes precedence. The nearest other
	/// zone pulls only as a fallback and is faded out by (1 - prof of the
	/// desired zone): at 3 m, on the chest, the head is out of reach and
	/// the torso helps; approaching the head, it takes over seamlessly.
	/// Without the precedence the torso, on a horizontal sweep past the head, pulled
	/// the movement downward (simulation: up to 0.7 degrees) - that would be sticking.
	///
	/// The movement of a frame is integrated as a SEGMENT in substeps,
	/// not evaluated only at its start. At 400 degrees/s and 60 fps one
	/// frame is 6.7 degrees long - longer than the window around the head; the math
	/// then saw the target at a single point, and the result depended on the
	/// frame rate (simulation: 10 m, 150 degrees/s: +0.61 degrees at 60 fps versus
	/// -0.01 at 144). With substeps: difference between 60/144/1000 fps
	/// below 0.05 degrees up to 150 degrees/s.
	///
	/// min(1, 1 + cos phi): when pulling away the attraction runs out - the
	/// movement is never reversed, one can always get away.
	/// </summary>
	internal static class SoftAim
	{
		internal static BepInEx.Logging.ManualLogSource Protokoll;

		private static Player _ziel;

		private static readonly Zone[] _zonen = new Zone[4];

		private static int _anzahl;

		// Index of the desired zone in _zonen, -1 = none (e.g. head covered).
		private static int _wunsch = -1;

		private static float _entfernung;

		// Turning along: target velocity (instantaneous, plus change of lead; since 1.4.4), fireport, smoothed
		// turn rates (degrees/s, rotation space of Player.Rotation: x across, y up).
		private const float MitRuhe = 0.08f;

		// From this mouse speed away from the zone, turning along is completely
		// released (as in the simulation core, "pulling away releases fully").
		private const float MitLoesen = 10f;

		private static Vector3 _zielTempo;

		private static Vector3 _start;

		private static Player _mitZiel;

		private static bool _mitHat;

		private static Vector2 _zielRateG;

		private static Vector2 _eigenRateG;

		private static Vector2 _letzteRotation;

		private static int _rotationBild = -99;

		public static Vector2 ZielRate;

		public static Vector2 MitGrad;

		// Lead of the last frame, for its change per second (since 1.4.4).
		private static Vector3 _vhLetzt;

		private static float _vhZeit;

		private static int _vhBild = -99;

		private static bool _vhHat;

		private static Vector3 _vhRate;

		// Upper limit of the lead change (m/s). Runners reach ~7 m/s; more
		// is no longer running but a jump in the calculation.
		private const float VorhaltAenderungMax = 10f;

		/// <summary>
		/// How fast the lead changes (m/s, world). 0 if one of the
		/// two leads is 0 (lead turns on or off: a jump, not a
		/// movement - jumps are picked up by the magnet), on a too large or missing
		/// time interval, and at most VorhaltAenderungMax.
		/// </summary>
		internal static Vector3 Vorhaltaenderung(Vector3 vorher, float tVorher, Vector3 jetzt, float tJetzt)
		{
			if (vorher.sqrMagnitude < 1E-06f || jetzt.sqrMagnitude < 1E-06f)
			{
				return Vector3.zero;
			}
			float dt = tJetzt - tVorher;
			if (dt <= 1E-04f || dt > 0.2f)
			{
				return Vector3.zero;
			}
			Vector3 r = (jetzt - vorher) / dt;
			if (r.sqrMagnitude > VorhaltAenderungMax * VorhaltAenderungMax)
			{
				r = r.normalized * VorhaltAenderungMax;
			}
			return r;
		}

		/// <summary>Magnification of the active optic in this frame (1 without optic/ADS).</summary>
		public static float Zoom = 1f;

		// Components of this frame's correction in degrees, rotation space of
		// Player.Rotation (x across, y up) - for the recording.
		public static Vector2 TeilAnz, TeilReib, TeilMag, TeilSchub, TeilMit;

		public static int TeilBild = -99;

		public static float WegSumme => _wegSumme;

		public static bool Geloest => _geloest;

		public static bool SchubAktiv => _schubBis > Time.time;

		public static float SchubRest => Mathf.Max(0f, _schubBis - Time.time);

		public static Player AktuellesZiel => _ziel;

		public static int WunschIndex => _wunsch;

		// Capture boost and release by distance.
		private static float _schubBis = -1f;

		private static bool _schubWar;

		private static float _wegSumme;

		private static bool _geloest;

		private static float _ruhe;

		private static void SchubLoesenZuruecksetzen()
		{
			_schubBis = -1f;
			_schubWar = false;
			_wegSumme = 0f;
			_geloest = false;
			_ruhe = 0f;
		}

		private static int _bild = -99;

		private static bool _fehlerGemeldet;

		// Diagnostics: state of the last intercepted frame.
		public static bool HatZiel;

		public static bool ImRadius;

		public static string ZoneName = "";

		public static float Rand = -1f;

		public static float RandWunsch = -1f;

		public static float Winkel = -1f;

		public static float Gewicht;

		public static float MagnetGrad;

		// Free zone (since 1.4.5): share 0..1 of the line (1 = deep enough in the
		// desired zone), share of frames in the free zone (sliding, 5 s) and the
		// hold point (offset line - aim point of the desired zone, image plane in degrees),
		// which the magnet holds in the free zone instead of the zone center.
		public static float Frei;

		private static float _freiQuote;

		private static bool _freiQuoteHat;

		private static bool _ankerHat;

		private static Vector2 _anker;

		private static int _ankerZone = -1;

		public static Vector2 RohGrad;

		public static Vector2 KorrGrad;

		private static int _diagBild = -99;

		// Work fields per frame (no memory allocation in the input path).
		// Per zone the projected hit colliders.
		private static readonly Flaeche[][] _f = { new Flaeche[8], new Flaeche[8], new Flaeche[8], new Flaeche[8] };

		private static readonly int[] _nf = new int[4];

		private static readonly float[] _klein = new float[4];

		private static readonly Vector2[] _a = new Vector2[4];

		// Capture radius (degrees) and distance (m, from the fireport) per zone.
		private static readonly float[] _r = new float[4];

		private static readonly float[] _e = new float[4];

		/// <summary>Sight to the desired zone in this frame (clear / through material / covered).</summary>
		public static string SichtGrund = "";

		/// <summary>
		/// Sight per zone (head, torso, pelvis, legs) in the last ZonenMerken:
		/// 1 clear, 2 clear through shootable material, 0 covered,
		/// -1 not present or not penetrable by the cartridge.
		/// </summary>
		public static readonly int[] SichtZonen = { -1, -1, -1, -1 };

		// Aim unrest: sliding average of the squared deviation of the
		// line of fire around its mean, relative to a fixed body point (0.5 s).
		private static float _winkelQ;

		private static bool _ruheHat;

		private static Player _ruheZiel;

		private static Vector2 _ruheMittel;

		/// <summary>Measured aim unrest per axis (degrees, 1 sigma).</summary>
		public static float Unruhe => Mathf.Sqrt(Mathf.Max(0f, _winkelQ) * 0.5f);

		public static float RadiusDiag = -1f;

		public static float RadiusMeterDiag = -1f;

		/// <summary>
		/// Store hit zones of the chosen enemy. wunsch = index of the
		/// zone of the body part, or -1.
		/// </summary>
		public static void Merken(Player ziel, Zone[] zonen, int anzahl, int wunsch, float entfernung, Vector3 zielTempo, Vector3 vorhalt)
		{
			if (!Spiel.Gleich(ziel, _mitZiel))
			{
				// New target: restart the smoothing of the turn rates - no
				// carry-over of the old turn rate, no spike.
				_mitZiel = ziel;
				_mitHat = false;
				_zielRateG = Vector2.zero;
				_vhHat = false;
				// Target change: the next entry into the capture area triggers the
				// capture boost, the release path starts at 0.
				SchubLoesenZuruecksetzen();
				_ruheHat = false;
				_ankerHat = false;
			}
			// TURNING ALONG FOLLOWS THE AIM POINT, NOT AN OLD VELOCITY (since 1.4.4).
			// Up to 1.4.3 the lead velocity arrived here (smoothed 0.12-0.15 s) and
			// was smoothed another 0.08 s below - together ~0.23 s old.
			// Raid 08.11. (Lighthouse, enemy sprints across at 89-95 m, zoom 6):
			// the enemy braked and turned, turning along kept going for 0.3 s at
			// +2.4 to +0.7 degrees/s in the old direction, the magnet pulled at -2.6
			// degrees/s against it, the line lay 0.15-0.19 degrees (25-30 cm) ahead of the
			// aim point -> shot 34 43 cm off. It was also missing that the
			// aim point moves due to the LEAD as well (lead grows when
			// starting to run, shrinks on braking/changing direction).
			// Now: instantaneous velocity + change of lead per second; the
			// smoothing (MitRuhe) remains once. Recomputed on all
			// recordings of the day: distance line-aim point on average (RMS)
			// 10.1 -> 9.0 cm, frames over 10 cm 15 -> 8 %; Lighthouse 9.9 -> 6.8 cm.
			float jetzt = Time.time;
			int bildJetzt = Time.frameCount;
			if (bildJetzt != _vhBild)
			{
				_vhRate = _vhHat ? Vorhaltaenderung(_vhLetzt, _vhZeit, vorhalt, jetzt) : Vector3.zero;
				_vhLetzt = vorhalt;
				_vhZeit = jetzt;
				_vhBild = bildJetzt;
				_vhHat = true;
			}
			_zielTempo = zielTempo + _vhRate;
			_ziel = ziel;
			_anzahl = Mathf.Min(anzahl, _zonen.Length);
			for (int i = 0; i < _anzahl; i++)
			{
				_zonen[i] = zonen[i];
			}
			_wunsch = wunsch;
			_entfernung = entfernung;
			_bild = Time.frameCount;
		}

		public static void Vergessen()
		{
			_ziel = null;
			_anzahl = 0;
			_bild = -99;
			// Without a target no turn rate from the target; start fresh on resuming.
			_mitZiel = null;
			_mitHat = false;
			_zielRateG = Vector2.zero;
			ZielRate = Vector2.zero;
			MitGrad = Vector2.zero;
			SchubLoesenZuruecksetzen();
		}

		public static bool ImAnschlag(Player p)
		{
			return p?.HandsController != null && p.HandsController.IsAiming;
		}

		public static string ZonenGrund = "";

		public static string WaffeGrund = "";

		public static Vector2 RcsGrad;

		// Recoil compensation: window from one's own shot, deflection at
		// window start, sum applied so far (degrees, rotation space).
		private static bool _rcsFenster;

		private static bool _rcsSpitze;

		private static bool _rcsStartOffen;

		private static Vector2 _rcsStart;

		private static Vector2 _rcsSumme;


		/// <summary>
		/// Is a firearm ready to fire in the hands? Evidenced in Player.cs,
		/// Player.FirearmController:
		///  - HandsController is a FirearmController (knife, grenade, empty
		///    hands, healing/using have their own controller classes),
		///  - CurrentOperation is Idling, a fire operation
		///    (FireOperationBase) or RechamberOperation (cycling the bolt between
		///    two shots); reloading (BaseReloadOperation, InsertMag,
		///    PullOutMag, LoadCartridge...), malfunction (MalfunctionOperation),
		///    weapon switch (Remove/SpawnOperation), modding attachments etc. thereby
		///    drop out,
		///  - IsInInteraction() = left hand busy (checking magazine/ammo
		///    runs as an animation during Idling),
		///  - Weapon.MalfState.State == None (jammed weapon),
		///  - no grenade launcher (different ballistics).
		/// </summary>
		public static bool WaffeBereit(Player ich, out string grund)
		{
			grund = "";
			try
			{
				if (!(ich?.HandsController is Player.FirearmController fc))
				{
					grund = "no firearm";
				}
				else if (!(fc.Item is Weapon w))
				{
					grund = "no weapon";
				}
				else if (Einstellungen.Klasse(w) == Waffenklasse.Werfer)
				{
					grund = "grenade launcher";
				}
				else if (!(fc.CurrentOperation is Player.FirearmController.Idling)
						 && !(fc.CurrentOperation is Player.FirearmController.FireOperationBase)
						 && !(fc.CurrentOperation is Player.FirearmController.RechamberOperation))
				{
					grund = fc.CurrentOperation?.GetType().Name ?? "no operation";
				}
				else if (fc.IsInInteraction())
				{
					grund = "hand busy";
				}
				else if (w.MalfState.State != Weapon.EMalfunctionState.None)
				{
					grund = "malfunction " + w.MalfState.State;
				}
			}
			catch (Exception ex)
			{
				grund = ex.GetType().Name;
			}
			WaffeGrund = grund;
			return grund.Length == 0;
		}

		public static void RcsVergessen()
		{
			_rcsFenster = false;
			_rcsSumme = Vector2.zero;
			RcsGrad = Vector2.zero;
		}

		/// <summary>
		/// Own turn rate from the change of Player.Rotation between two
		/// consecutive frames (includes mouse, assist and recoil
		/// compensation), smoothed with 0.08 s. Every frame from the mouse hook.
		/// </summary>
		public static void EigeneDrehungMessen(Player ich)
		{
			Vector2 rot = ich.Rotation;
			float dt = Time.deltaTime;
			if (Time.frameCount == _rotationBild + 1 && dt > 0f)
			{
				Vector2 delta = new Vector2(Mathf.DeltaAngle(_letzteRotation.x, rot.x),
											Mathf.DeltaAngle(_letzteRotation.y, rot.y));
				// The rotation that the assist ITSELF contributed in the last frame
				// (magnet, boost, turning along) does not count as "own" rotation.
				// Otherwise turning along is matched against itself: in equilibrium only
				// 0.7/1.7 = 41 % of the target speed, the magnet has to carry
				// the rest with lag (recording Interchange 03.11., 37 m, 6x,
				// enemy running 3-4 degrees/s: distance median 0.43, 90 % 1.16 degrees).
				if (Einstellungen.MitOhneHilfe.Value && TeilBild == Time.frameCount - 1)
				{
					delta -= TeilMag + TeilSchub + TeilMit;
				}
				Vector2 rate = delta / dt;
				float t = 1f - Mathf.Exp((0f - dt) / MitRuhe);
				_eigenRateG += (rate - _eigenRateG) * t;
			}
			else
			{
				_eigenRateG = Vector2.zero;
			}
			_letzteRotation = rot;
			_rotationBild = Time.frameCount;
		}

		/// <summary>
		/// Turn rate of the line fireport -> aim point (degrees/s, rotation space: x =
		/// yaw, y = pitch positive downward). Computed from the RELATIVE
		/// velocity (target velocity incl. lead change, see Merken, minus own velocity):
		///   yaw'   = (rz vx - rx vz) / (rx^2 + rz^2)
		///   pitch' = -(vy |r|^2 - ry (r.v)) / (|r|^2 h),  h = sqrt(rx^2 + rz^2)
		/// This is exactly the change of direction due to movement - jumps of the
		/// aim point (other head box, lead on/off, zone change, teleport)
		/// do not enter and create no spike.
		/// </summary>
		private static Vector2 Drehrate(Vector3 punkt, Vector3 relTempo)
		{
			Vector3 r = punkt - _start;
			float h2 = r.x * r.x + r.z * r.z;
			float r2 = r.sqrMagnitude;
			if (h2 < 0.01f || r2 < 0.01f)
			{
				return Vector2.zero;
			}
			float h = Mathf.Sqrt(h2);
			float gieren = (r.z * relTempo.x - r.x * relTempo.z) / h2;
			float nicken = 0f - (relTempo.y * r2 - r.y * Vector3.Dot(r, relTempo)) / (r2 * h);
			return new Vector2(gieren, nicken) * 57.29578f;
		}

		/// <summary>From the shot hook: own shot fired.</summary>
		public static void EigenerSchuss()
		{
			if (!_rcsFenster)
			{
				_rcsFenster = true;
				_rcsSpitze = false;
				_rcsStartOffen = true;
				_rcsSumme = Vector2.zero;
			}
		}

		/// <summary>
		/// Recoil deflection of the bullet path in the rotation space of Player.Rotation
		/// (degrees, across/up) - ONLY the recoil, not sway or walking.
		/// Evidence ProceduralWeaponAnimation.ApplyComplexRotation:
		///   r = Shootingg.CurrentRecoilEffect.GetHandRotationRecoil()
		///     + WeaponRecoilEffect.GetRotationRecoil()
		///   (with ShotNeedsFovAdjustments x and z: atan(tan(.) x compensation),
		///   compensation = Player.RibcageScaleCurrentTarget, Player.cs:26023/26029)
		///   DeferredRotate: WeaponRootAnim is rotated by Quaternion.Euler(rotation x r).
		/// Here that rotation is undone on WeaponDirection; both
		/// directions run through AdjustShotVectors as in the shot, the difference is
		/// the deflection. WeaponRootAnim.rotation serves as the current rotation (in
		/// the game: the rotation just before) - second order error.
		/// </summary>
		private static bool RueckstossAuslenkung(Player ich, out Vector2 auslenkung)
		{
			auslenkung = Vector2.zero;
			if (!(ich?.HandsController is Player.FirearmController fc))
			{
				return false;
			}
			var pwa = ich.ProceduralWeaponAnimation;
			var effekt = pwa?.Shootingg?.CurrentRecoilEffect;
			Transform wurzel = pwa?.HandsContainer?.WeaponRootAnim;
			if (effekt == null || wurzel == null)
			{
				return false;
			}
			Vector3 r = effekt.GetHandRotationRecoil() + effekt.WeaponRecoilEffect.GetRotationRecoil();
			float kompensation = ich.RibcageScaleCurrentTarget;
			if (pwa.ShotNeedsFovAdjustments && kompensation < 1f)
			{
				r.x = Mathf.Atan(Mathf.Tan(r.x * 0.017453292f) * kompensation) * 57.29578f;
				r.z = Mathf.Atan(Mathf.Tan(r.z * 0.017453292f) * kompensation) * 57.29578f;
			}
			Quaternion drehung = Quaternion.Euler(wurzel.rotation * r);
			Vector3 mit = fc.WeaponDirection;
			if (mit.sqrMagnitude < 1E-06f)
			{
				return false;
			}
			Vector3 ohne = Quaternion.Inverse(drehung) * mit;
			Vector3 o1 = fc.FireportPosition;
			Vector3 o2 = o1;
			fc.AdjustShotVectors(ref o1, ref mit);
			fc.AdjustShotVectors(ref o2, ref ohne);
			mit.Normalize();
			ohne.Normalize();
			auslenkung = new Vector2(Mathf.DeltaAngle(Rueckstoss.Gieren(ohne), Rueckstoss.Gieren(mit)),
									 Mathf.DeltaAngle(Rueckstoss.Nicken(ohne), Rueckstoss.Nicken(mit)));
			return true;
		}

		/// <summary>
		/// Recoil compensation via mouse movement. Active only in the window from one's
		/// own shot (SchussAbgriff) until the recoil deflection has
		/// decayed, never while sprinting (MovementContext.IsSprintEnabled). The applied
		/// sum is always exactly -share x (deflection now - deflection at
		/// window start): counteracting on the kick, on spring-back giving back exactly
		/// as much as was compensated - never more; when the
		/// window closes the rest is returned. No net offset.
		/// Returns mouse input units (like d in Korrigieren).
		/// </summary>
		public static Vector2 RcsSchritt(Player ich)
		{
			RcsGrad = Vector2.zero;
			float px = Mathf.Clamp01(Einstellungen.RcsQuer.Value / 100f);
			float py = Mathf.Clamp01(Einstellungen.RcsHoch.Value / 100f);
			bool sprint = false;
			try
			{
				sprint = ich.MovementContext != null && ich.MovementContext.IsSprintEnabled;
			}
			catch
			{
			}
			if ((px <= 0f && py <= 0f) || sprint || !_rcsFenster)
			{
				// While sprinting (or switched off) close the window without
				// giving back - the recoil then stays as in the game.
				_rcsFenster = false;
				_rcsSumme = Vector2.zero;
				return Vector2.zero;
			}
			if (!RueckstossAuslenkung(ich, out var a))
			{
				_rcsFenster = false;
				_rcsSumme = Vector2.zero;
				return Vector2.zero;
			}
			if (_rcsStartOffen)
			{
				// First frame after the shot: remember the reference (the kick only comes
				// with the next frame of the weapon animation).
				_rcsStartOffen = false;
				_rcsStart = a;
				_rcsSumme = Vector2.zero;
				return Vector2.zero;
			}
			Vector2 ziel = new Vector2((0f - px) * (a.x - _rcsStart.x), (0f - py) * (a.y - _rcsStart.y));
			Vector2 schritt = ziel - _rcsSumme;
			_rcsSumme = ziel;
			Vector2 rest = a - _rcsStart;
			if (rest.magnitude > 0.005f)
			{
				_rcsSpitze = true;
			}
			else if (_rcsSpitze)
			{
				// Decayed: return the small remainder and close.
				schritt -= _rcsSumme;
				_rcsSumme = Vector2.zero;
				_rcsFenster = false;
			}
			RcsGrad = schritt;
			MovementState zustand = ich.CurrentManagedState;
			float k = ich.GetRotationMultiplier() * ((zustand != null) ? zustand.StateSensitivity : 1f);
			return (k > 1E-06f) ? (schritt / k) : Vector2.zero;
		}

		private static string Kopfzeile(Player ich)
		{
			Einstellungen.Werte w = Einstellungen.Aktiv();
			bool feind = _ziel != null && Spielzugriff.IstFeind(_ziel, ich);
			return $"weapon {w.Klasse}{(w.Eigen ? " (own values)" : "")}, "
				+ ((WaffeGrund.Length == 0) ? "ready" : ("not ready: " + WaffeGrund))
				+ (_ziel != null ? $", enemy {(feind ? "yes" : "no")}" : "")
				+ $", zone choice {ZonenGrund}, RCS {RcsGrad.x:0.000}/{RcsGrad.y:0.000}°"
				+ $", tracking {MitGrad.x:0.0}/{MitGrad.y:0.0}°/s (aim line {ZielRate.x:0.0}/{ZielRate.y:0.0}°/s, own {_eigenRateG.x:0.0}/{_eigenRateG.y:0.0}°/s)"
				+ ((_schubBis > Time.time) ? $", boost yes ({_schubBis - Time.time:0.00} s)" : ", boost no")
				+ $", release travel {_wegSumme:0.00}° {(_geloest ? "released" : "not released")}";
		}

		/// <summary>
		/// Profile of a zone at point p: 0 outside the radius, otherwise
		/// 1 - delta/R (outside) or min(1, angle to aim point / smaller
		/// semi-axis) (inside). Returns the direction to the aim point and its
		/// angular distance.
		/// </summary>
		private static float Profil(int i, Vector2 p, out Vector2 e, out float winkel, out float innen, out float rand)
		{
			float radius = _r[i];
			e = Vector2.zero;
			rand = ZonenRand(i, p, out var drin);
			Vector2 zumZiel = _a[i] - p;
			winkel = zumZiel.magnitude;
			innen = 0f;
			if (rand >= radius || winkel < 1E-06f)
			{
				return 0f;
			}
			e = zumZiel / winkel;
			if (!drin)
			{
				innen = 1f - rand / radius;
				return innen;
			}
			innen = 1f;
			return Mathf.Min(1f, winkel / _klein[i]);
		}

		/// <summary>
		/// Smallest edge distance of point p to the hit colliders of the zone;
		/// drin = p demonstrably lies on one of them.
		/// </summary>
		private static float ZonenRand(int i, Vector2 p, out bool drin)
		{
			drin = false;
			float rand = float.MaxValue;
			Flaeche[] fl = _f[i];
			for (int j = 0; j < _nf[i]; j++)
			{
				float r = Trefferzonen.RandFlaeche(ref fl[j], p, out var q);
				if (q <= 1f)
				{
					drin = true;
					return 0f;
				}
				if (r < rand)
				{
					rand = r;
				}
			}
			return rand;
		}

		/// <summary>
		/// Determine the position of the line of fire relative to the stored zones:
		/// fills the work fields (_m, _h, _a) and the diagnostic values. False
		/// if there is no fresh target or no firearm.
		/// </summary>
		private static bool LageBestimmen(Player ich, out float cos, out float kleinste)
		{
			cos = 1f;
			kleinste = float.MaxValue;
			HatZiel = false;
			ImRadius = false;
			ZoneName = "";
			Rand = -1f;
			RandWunsch = -1f;
			Winkel = -1f;
			// Target search (Update) and input both run in Unity's Update
			// step, in unspecified order. A target from this or
			// the previous frame counts; anything older is discarded.
			if (_ziel == null || _anzahl == 0 || Time.frameCount - _bild > 1
				|| _ziel.HealthController == null || !_ziel.HealthController.IsAlive)
			{
				return false;
			}
			if (!Rueckstoss.Schusslinie(ich, out var start, out var richtung))
			{
				return false;
			}
			_start = start;
			HatZiel = true;
			RadiusDiag = -1f;
			RadiusMeterDiag = -1f;
			cos = Mathf.Max(0.1f, Mathf.Cos(Rueckstoss.Nicken(richtung) * 0.017453292f));
			for (int i = 0; i < _anzahl; i++)
			{
				_e[i] = (_zonen[i].Mitte - start).magnitude;
				_r[i] = Einstellungen.RadiusGrad(_e[i]);
				_a[i] = Trefferzonen.Lage(start, richtung, cos, _zonen[i].Ziel);
				_nf[i] = 0;
				_klein[i] = float.MaxValue;
				Zone z = _zonen[i];
				for (int j = 0; j < z.Anzahl && j < _f[i].Length; j++)
				{
					if (Trefferzonen.Projizieren(z.Kollider[j], z.Versatz, start, richtung, cos, out var f))
					{
						_f[i][_nf[i]++] = f;
						_klein[i] = Mathf.Min(_klein[i], f.Halb);
					}
				}
				if (_nf[i] == 0)
				{
					// No collider projectable: the zone does not count in this frame.
					_r[i] = 0f;
					_klein[i] = 0.01f;
				}
				kleinste = Mathf.Min(kleinste, _klein[i]);
			}
			// Leading zone by the same rule as the math: the
			// desired zone if it lies within the radius, otherwise the nearest.
			int fuehrt = -1;
			float naechste = float.MaxValue;
			for (int i = 0; i < _anzahl; i++)
			{
				float r = ZonenRand(i, Vector2.zero, out _);
				if (i == _wunsch)
				{
					RandWunsch = r;
				}
				else if (r < naechste)
				{
					naechste = r;
					fuehrt = i;
				}
			}
			if (_wunsch >= 0 && _wunsch < _anzahl && (RandWunsch < _r[_wunsch] || fuehrt < 0))
			{
				fuehrt = _wunsch;
			}
			if (fuehrt >= 0)
			{
				ZoneName = _zonen[fuehrt].Name;
				Rand = (fuehrt == _wunsch) ? RandWunsch : naechste;
				Winkel = _a[fuehrt].magnitude;
				RadiusDiag = _r[fuehrt];
				RadiusMeterDiag = _e[fuehrt] * Mathf.Tan(_r[fuehrt] * 0.017453292f);
			}
			ImRadius = fuehrt >= 0 && Rand >= 0f && Rand < _r[fuehrt];
			// Aim unrest: position of the line of fire relative to a FIXED body point
			// (center of the torso hull without lead), measured as deviation around its
			// sliding mean (0.5 s). Previously the residual error to the aim point
			// of the leading zone was taken - that jumps on every zone or
			// head box choice, and this jump counted as "unrest" and in turn changed
			// the choice via the hit shares (feedback, raid 02.11.:
			// 13.9 zone switches/s at 166 m). The fixed point does not depend
			// on the choice; what remains is sway, breathing, recoil.
			{
				int bezug = -1;
				for (int i = 0; i < _anzahl; i++)
				{
					if (_zonen[i].Name == "Chest")
					{
						bezug = i;
					}
				}
				if (bezug < 0)
				{
					bezug = 0;
				}
				Vector2 lage = Trefferzonen.Lage(start, richtung, cos, _zonen[bezug].Mitte - _zonen[bezug].Versatz);
				float tq = 1f - Mathf.Exp((0f - Time.deltaTime) / 0.5f);
				if (!_ruheHat || !Spiel.Gleich(_ruheZiel, _ziel))
				{
					_ruheHat = true;
					_ruheZiel = _ziel;
					_ruheMittel = lage;
				}
				else
				{
					_ruheMittel += (lage - _ruheMittel) * tq;
					_winkelQ += ((lage - _ruheMittel).sqrMagnitude - _winkelQ) * tq;
				}
			}
			return true;
		}

		/// <summary>
		/// Bends the mouse movement d (input units, sign as passed to
		/// Player.Rotate) towards the target and adds the hold magnet.
		/// True if d was changed.
		/// </summary>
		public static bool Korrigieren(Player ich, ref Vector2 d)
		{
			Gewicht = 0f;
			MagnetGrad = 0f;
			Frei = 0f;
			RohGrad = Vector2.zero;
			KorrGrad = Vector2.zero;
			_diagBild = Time.frameCount;
			TeilAnz = TeilReib = TeilMag = TeilSchub = TeilMit = Vector2.zero;
			TeilBild = Time.frameCount;
			Vector2 anzW = Vector2.zero, reibW = Vector2.zero;
			if (!LageBestimmen(ich, out var cos, out var kleinste))
			{
				_ankerHat = false;
				return false;
			}
			// Input -> degrees: exactly the conversion from MovementState.ClampRotation
			// (ApplyExternalSense = GetRotationMultiplier, times StateSensitivity).
			MovementState zustand = ich.CurrentManagedState;
			float k = ich.GetRotationMultiplier() * ((zustand != null) ? zustand.StateSensitivity : 1f);
			RohGrad = d * k;
			KorrGrad = RohGrad;
			float dt = Time.deltaTime;
			if (k <= 1E-06f || dt <= 0f)
			{
				return false;
			}
			Einstellungen.Werte werte = Einstellungen.Aktiv();
			float magnetMax = Mathf.Max(0f, werte.Magnet);
			// Magnification of the active optic (SightComponent.GetCurrentOpticZoom).
			Zoom = 1f;
			try
			{
				if (ImAnschlag(ich))
				{
					SightComponent glas = ich.ProceduralWeaponAnimation?.CurrentAimingMod;
					if (glas != null)
					{
						Zoom = Mathf.Max(1f, glas.GetCurrentOpticZoom());
					}
				}
			}
			catch
			{
			}
			float zoomTeiler = (Einstellungen.DeckelDurchZoom.Value) ? Zoom : 1f;
			float schubMax = Mathf.Max(magnetMax, werte.SchubMax / zoomTeiler);
			float mitDeckel = Mathf.Max(magnetMax, werte.MitDeckel / zoomTeiler);
			float zugDeckel = Mathf.Max(magnetMax, Einstellungen.SoftDeckel.Value / zoomTeiler);
			bool bewegt = d.x != 0f || d.y != 0f;
			if (!bewegt && magnetMax <= 0f && werte.MitAnteil <= 0f)
			{
				// No mouse movement, no magnet, no turning along - do nothing.
				return false;
			}

			// Into the image plane (true angles): across times cos(pitch).
			Vector2 dW = new Vector2(d.x * k * cos, d.y * k);
			float laenge = dW.magnitude;
			Vector2 dRicht = bewegt ? (dW / laenge) : Vector2.zero;
			float staerke = Mathf.Clamp01(werte.Staerke);
			// Friction is a share of the movement; through an optic, however, the area in
			// which it acts becomes larger by the magnification, and every fine correction
			// there is slowed. Therefore divided by the zoom (simulation 6x:
			// swallowed own movement 32 -> 19 %, head when tracking the same).
			float reibungMax = Mathf.Clamp01(werte.Reibung) / Mathf.Max(1f, Zoom);
			Vector2 p = Vector2.zero;

			// --- 1. Bend one's own movement (only if the mouse moves) ---
			if (bewegt)
			{
				// Substeps: a quarter of the smallest zone semi-axis, at most 64.
				float schritt = Mathf.Max(0.005f, 0.25f * kleinste);
				int n = Mathf.Clamp(Mathf.CeilToInt(laenge / schritt), 1, 64);
				float l = laenge / n;
				bool ersterSchritt = true;
				for (int s = 0; s < n; s++)
				{
					// Desired zone with precedence ...
					float profW = 0f, innenW = 0f, winkelW = 0f;
					Vector2 eW = Vector2.zero;
					if (_wunsch >= 0 && _wunsch < _anzahl)
					{
						profW = Profil(_wunsch, p, out eW, out winkelW, out innenW, out _);
					}
					// ... and the nearest other zone as fallback.
					float profR = 0f, innenR = 0f, winkelR = 0f, randR = float.MaxValue;
					Vector2 eR = Vector2.zero;
					for (int i = 0; i < _anzahl; i++)
					{
						if (i == _wunsch)
						{
							continue;
						}
						float pr = Profil(i, p, out var ei, out var wi, out var ii, out var ri);
						if (pr > 0f && ri < randR)
						{
							randR = ri;
							profR = pr;
							eR = ei;
							winkelR = wi;
							innenR = ii;
						}
					}
					profR *= 1f - profW;
					// Free zone: deep in the desired zone, attraction and friction
					// do not act, towards the edge (safety margin) they fade back in.
					float fr = 1f - FreiAnteil(p);
					profW *= fr;
					profR *= fr;

					Vector2 st = dRicht * l;
					// Friction: slow the share across or away from the leading zone,
					// never the share towards it.
					if (reibungMax > 0f && (profW > 0f || profR > 0f))
					{
						bool wFuehrt = profW >= profR;
						Vector2 e = wFuehrt ? eW : eR;
						float f = reibungMax * (wFuehrt ? innenW : innenR) * fr;
						Vector2 hin = e * Mathf.Max(0f, Vector2.Dot(st, e));
						Vector2 vorReib = st;
						st = hin + (st - hin) * (1f - f);
						reibW += st - vorReib;
					}
					Vector2 vorZug = st;
					float ls = st.magnitude;
					if (ls > 1E-09f && (profW > 0f || profR > 0f))
					{
						float wW = Mathf.Min(staerke * profW * Mathf.Min(1f, 1f + Vector2.Dot(dRicht, eW)), winkelW / ls);
						float wR = Mathf.Min(staerke * profR * Mathf.Min(1f, 1f + Vector2.Dot(dRicht, eR)), winkelR / ls);
						float summe = wW + wR;
						Vector2 zug = eW * wW + eR * wR;
						if (summe > 1f)
						{
							zug /= summe;
							summe = 1f;
						}
						if (ersterSchritt)
						{
							Gewicht = summe;
						}
						st = zug * ls + (1f - summe) * st;
					}
					anzW += st - vorZug;
					ersterSchritt = false;
					p += st;
				}
				// Cap for the change of one's own movement, in degrees per second.
				Vector2 aenderung = p - dW;
				float deckel = zugDeckel * dt;
				float betrag = aenderung.magnitude;
				if (betrag > deckel && betrag > 0f)
				{
					p = dW + aenderung * (deckel / betrag);
					anzW *= deckel / betrag;
					reibW *= deckel / betrag;
				}
			}

			// --- Turn rate of the aim line (for release by distance and turning along) ---
			ZielRate = Vector2.zero;
			{
				int fz = (_wunsch >= 0 && _wunsch < _anzahl) ? _wunsch : 0;
				Vector3 rel = _zielTempo - ich.Velocity;
				Vector2 roh = Drehrate(_zonen[fz].Ziel, rel);
				float t = 1f - Mathf.Exp((0f - dt) / MitRuhe);
				if (!_mitHat)
				{
					_zielRateG = Vector2.zero;
					_mitHat = true;
				}
				_zielRateG += (roh - _zielRateG) * t;
				ZielRate = _zielRateG;
			}

			// --- Release by distance and capture boost (desired zone) --------------
			// Path away from the zone: sum = max(0, sum x e^(-dt/0.5) + away), counted only
			// within the capture area. away = mouse path away from the zone - but only as far as
			// it is ALSO that relative to the target's movement (the smaller of the two):
			// whoever tracks a running enemy and is ahead of the head center
			// moves "away" in absolute terms, not relatively; whoever lags behind moves
			// "away" relatively, not absolutely. Neither is pulling away (simulation: otherwise
			// 30 m running 66 -> 55 % and 10 m 98 -> 84 %). Towards the zone it decays.
			// From the threshold on released (magnet, turning along, boost off), back on below
			// half of it. Capture boost: entry into the capture area -> higher magnet cap
			// for the duration; abort at >= 10 degrees/s away from the zone or
			// when released.
			{
				float innenS = 0f;
				Vector2 eS = Vector2.zero;
				float profS = 0f;
				if (_wunsch >= 0 && _wunsch < _anzahl)
				{
					profS = Profil(_wunsch, Vector2.zero, out eS, out _, out innenS, out _);
				}
				float schwelle = Mathf.Max(0f, Einstellungen.SoftLoesenWeg.Value);
				if (schwelle > 0f)
				{
					float weg = 0f;
					if (profS > 0f && bewegt)
					{
						Vector2 zielWeg = new Vector2(_zielRateG.x * cos, _zielRateG.y) * dt;
						float absolut = 0f - Vector2.Dot(dW, eS);
						float relativ = 0f - Vector2.Dot(dW - zielWeg, eS);
						weg = (absolut > 0f) ? Mathf.Max(0f, Mathf.Min(absolut, relativ)) : absolut;
						// In screen measure: at magnification Z the same hand movement is
						// only 1/Z degrees - the 2 degree threshold practically never released at 6x
						// (recording Sandbox 02.11.: 0 frames released). Simulation 6x:
						// swallowed own movement 90 -> 32 %, head when tracking the same.
						weg *= Mathf.Max(1f, Zoom);
					}
					_wegSumme = Mathf.Max(0f, _wegSumme * Mathf.Exp((0f - dt) / 0.5f) + weg);
					if (_wegSumme >= schwelle)
					{
						_geloest = true;
					}
					else if (_wegSumme < schwelle * 0.5f)
					{
						_geloest = false;
					}
					// Mouse calm -> grab again at once (not only after decaying).
					_ruhe = bewegt ? 0f : _ruhe + dt;
					float wieder = Einstellungen.SoftWiedergreifen.Value;
					if (_geloest && !bewegt && wieder > 0f && _ruhe >= wieder)
					{
						_geloest = false;
						_wegSumme = 0f;
					}
				}
				else
				{
					_wegSumme = 0f;
					_geloest = false;
				}
				bool imBereich = innenS > 0f;
				if (imBereich && !_schubWar && schubMax > 0f && werte.SchubDauer > 0f)
				{
					_schubBis = Time.time + werte.SchubDauer;
				}
				_schubWar = imBereich;
				if (_schubBis > Time.time && bewegt && laenge / dt >= MitLoesen && profS > 0f && Vector2.Dot(dW, eS) < 0f)
				{
					_schubBis = -1f;
				}
				if (_geloest)
				{
					_schubBis = -1f;
					magnetMax = 0f;
				}
				else if (_schubBis > Time.time)
				{
					magnetMax = Mathf.Max(magnetMax, schubMax);
				}
			}

			// --- 2. Hold magnet: also with a still mouse ---------------------------
			// What is measured is the real line of fire (fireport + barrel direction after
			// AdjustShotVectors) - recoil and sway are already in it.
			// The magnet brings it back to the target with the time constant; that is
			// the recoil and sway compensation of this mode, without an offset calculation
			// beside it (only the old modes needed those, because they set the
			// CAMERA). Exponential: never goes past the aim point,
			// independent of the frame rate.
			// Whoever pulls away from the target weakens it: weight 1 - (1 - g) x
			// min(1, mouse speed / cap), g = min(1, 1 + cos phi).
			// --- Free zone: update the hold point -------------------------------
			// If the predicted impact lies deep enough in the desired zone,
			// the magnet holds the line at the point where the player put it:
			// the hold point moves with one's OWN mouse movement (dW, without assist
			// and without RCS) and stays in the free zone. Recoil and sway
			// are not in dW - the magnet still brings those back, but to the
			// hold point instead of the zone center. Kaan 08.11.: "tried to readjust
			// myself, got pulled back". Simulation 30 m, still mouse,
			// full auto: head 98 % without free zone, 92 % with free zone without hold point,
			// 96 % with hold point.
			bool ankerWirkt = FreizoneSchritt(dW, dt);

			Vector2 magnet = Vector2.zero;
			if (magnetMax > 0f)
			{
				float tau = Mathf.Max(0.01f, werte.MagnetZeit);
				float anteil = 1f - Mathf.Exp((0f - dt) / tau);
				float tempo = laenge / dt;
				float innenW = 0f, winkelW = 0f;
				Vector2 eW = Vector2.zero;
				if (_wunsch >= 0 && _wunsch < _anzahl)
				{
					Profil(_wunsch, Vector2.zero, out eW, out winkelW, out innenW, out _);
				}
				if (ankerWirkt)
				{
					HaltZiel(out eW, out winkelW);
				}
				float innenR = 0f, winkelR = 0f, randR = float.MaxValue;
				Vector2 eR = Vector2.zero;
				for (int i = 0; i < _anzahl; i++)
				{
					if (i == _wunsch)
					{
						continue;
					}
					float pr = Profil(i, Vector2.zero, out var ei, out var wi, out var ii, out var ri);
					if (pr > 0f && ri < randR)
					{
						randR = ri;
						eR = ei;
						winkelR = wi;
						innenR = ii;
					}
				}
				innenR *= 1f - innenW;
				magnet = Weichen(MagnetTeil(eW, winkelW, innenW, anteil, magnetMax, dt, dRicht, tempo)
					+ MagnetTeil(eR, winkelR, innenR, anteil, magnetMax, dt, dRicht, tempo), dW, dt, cos);
				MagnetGrad = magnet.magnitude / dt;
				// Share of the capture boost: difference to the normal cap.
				float normal = Mathf.Max(0f, werte.Magnet);
				if (magnetMax > normal)
				{
					Vector2 ohneSchub = Weichen(MagnetTeil(eW, winkelW, innenW, anteil, normal, dt, dRicht, tempo)
						+ MagnetTeil(eR, winkelR, innenR, anteil, normal, dt, dRicht, tempo), dW, dt, cos);
					TeilSchub = new Vector2((magnet - ohneSchub).x / cos, (magnet - ohneSchub).y);
					TeilMag = new Vector2(ohneSchub.x / cos, ohneSchub.y);
				}
				else
				{
					TeilMag = new Vector2(magnet.x / cos, magnet.y);
				}
			}

			// --- 3. Turning along for moving targets ----------------------------
			// m = share x (turn rate to target - own turn rate), both smoothed
			// (0.08 s), times the falloff of the zone as for the magnet (inside 1, down to
			// 0 at the radius edge; fallback zone with (1 - falloff of the desired zone)),
			// capped; released when pulling away FROM THE ZONE:
			//   x (1 - (1 - g) x min(1, mouse speed / 10 degrees/s)),
			//   g = min(1, 1 + cos(mouse direction, direction to zone)).
			Vector2 mit = Vector2.zero;
			if (werte.MitAnteil > 0f && mitDeckel > 0f && !_geloest)
			{
				float innenW = 0f;
				Vector2 eW = Vector2.zero;
				if (_wunsch >= 0 && _wunsch < _anzahl)
				{
					Profil(_wunsch, Vector2.zero, out eW, out _, out innenW, out _);
				}
				float innenR = 0f, randR = float.MaxValue;
				Vector2 eR = Vector2.zero;
				for (int i = 0; i < _anzahl; i++)
				{
					if (i == _wunsch)
					{
						continue;
					}
					float pr = Profil(i, Vector2.zero, out var ei, out _, out var ii, out var ri);
					if (pr > 0f && ri < randR)
					{
						randR = ri;
						eR = ei;
						innenR = ii;
					}
				}
				float verlauf = innenW + innenR * (1f - innenW);
				if (verlauf > 0f)
				{
					// Only along the movement of the TARGET (with sign): with a standing
					// target the difference was = -own turn rate and slowed every own
					// movement (simulation: 37 % of every sweep movement; recording
					// Sandbox: 164 frames against the movement). Across the target movement
					// and with a resting target there is no turning along; tracking unchanged.
					Vector2 diff = Vector2.zero;
					float zr = _zielRateG.magnitude;
					if (zr > 1E-03f)
					{
						Vector2 zrRicht = _zielRateG / zr;
						diff = zrRicht * Vector2.Dot(_zielRateG - _eigenRateG, zrRicht) * Mathf.Min(1f, zr / 1f);
					}
					// Into the image plane (across times cos pitch) like the mouse movement.
					Vector2 rate = new Vector2(diff.x * cos, diff.y) * (Mathf.Clamp01(werte.MitAnteil) * verlauf);
					float betrag = rate.magnitude;
					if (betrag > mitDeckel)
					{
						rate *= mitDeckel / betrag;
					}
					if (bewegt)
					{
						Vector2 e = (innenW > 0f) ? eW : eR;
						float g = Mathf.Min(1f, 1f + Vector2.Dot(dRicht, e));
						// This is the "never against one's own movement": whoever pulls away from the
						// zone releases it. NO additional clipping
						// against the mouse direction - after the enemy cuts back, the hand
						// still moves in the old direction, and exactly then turning
						// along helps (simulation zigzag 30 m: 28 -> 34 % with it,
						// only 29 % with clipping; turning away unchanged).
						rate *= 1f - (1f - g) * Mathf.Min(1f, (laenge / dt) / MitLoesen);
					}
					mit = rate * dt;
				}
			}
			MitGrad = new Vector2(mit.x / Mathf.Max(0.1f, cos), mit.y) / dt;
			TeilMit = new Vector2(mit.x / cos, mit.y);
			TeilAnz = new Vector2(anzW.x / cos, anzW.y);
			TeilReib = new Vector2(reibW.x / cos, reibW.y);

			Vector2 ergebnis = p + magnet + mit;
			Vector2 r2 = new Vector2(ergebnis.x / (k * cos), ergebnis.y / k);
			if (float.IsNaN(r2.x) || float.IsNaN(r2.y) || float.IsInfinity(r2.x) || float.IsInfinity(r2.y))
			{
				return false;
			}
			if (r2 == d)
			{
				return false;
			}
			d = r2;
			KorrGrad = r2 * k;
			return true;
		}

		/// <summary>
		/// Free zone: 1 if point p (image plane, relative to the line of fire) lies at least
		/// the safety margin deep inside a hit collider of the
		/// desired zone; soft (smoothstep) down to 0 towards the edge, 0 outside.
		/// Depth per collider = (1 - q) x smallest semi-axis: the point lies on
		/// the ellipse shrunk by q, whose distance to the edge is at least
		/// (1 - q) x smallest semi-axis. Margin = share of the zone width
		/// (2 x largest of the smallest semi-axes), at least 2 cm at the target,
		/// at most 90 % of half the width.
		/// </summary>
		internal static float FreiAnteil(Vector2 p)
		{
			if (!Einstellungen.SoftFreizone.Value || _wunsch < 0 || _wunsch >= _anzahl || _nf[_wunsch] == 0)
			{
				return 0f;
			}
			Flaeche[] fl = _f[_wunsch];
			float halbMax = 0f, tiefe = 0f;
			for (int j = 0; j < _nf[_wunsch]; j++)
			{
				halbMax = Mathf.Max(halbMax, fl[j].Halb);
				Trefferzonen.RandFlaeche(ref fl[j], p, out var q);
				if (q < 1f)
				{
					tiefe = Mathf.Max(tiefe, (1f - q) * fl[j].Halb);
				}
			}
			if (tiefe <= 0f)
			{
				return 0f;
			}
			float zweiCm = Mathf.Atan2(0.02f, Mathf.Max(0.5f, _e[_wunsch])) * 57.29578f;
			float rand = Mathf.Max(2f * halbMax * Mathf.Clamp(Einstellungen.SoftFreizoneRand.Value, 0f, 45f) / 100f, zweiCm);
			rand = Mathf.Min(rand, 0.9f * halbMax);
			if (rand <= 1E-06f)
			{
				return 1f;
			}
			float u = Mathf.Clamp01(tiefe / rand);
			return u * u * (3f - 2f * u);
		}

		/// <summary>
		/// Free zone per frame: determine Frei at the line, move the hold point with
		/// one's own mouse movement dW (image plane, degrees) and keep it in the
		/// free zone, count the share of frames. True = the magnet holds
		/// on the hold point (HaltZiel) instead of the aim point.
		/// </summary>
		internal static bool FreizoneSchritt(Vector2 dW, float dt)
		{
			Frei = FreiAnteil(Vector2.zero);
			bool wirkt = false;
			if (Frei > 0f && _wunsch >= 0 && _wunsch < _anzahl)
			{
				if (!_ankerHat || _ankerZone != _wunsch)
				{
					_anker = -_a[_wunsch];
					_ankerHat = true;
					_ankerZone = _wunsch;
				}
				_anker += dW;
				AnkerBegrenzen();
				wirkt = true;
			}
			else
			{
				_ankerHat = false;
			}
			if (Einstellungen.SoftFreizone.Value && dt > 0f)
			{
				float tq = 1f - Mathf.Exp((0f - dt) / 5f);
				float drin = (Frei >= 0.999f) ? 1f : 0f;
				_freiQuote = _freiQuoteHat ? (_freiQuote + (drin - _freiQuote) * tq) : drin;
				_freiQuoteHat = true;
			}
			return wirkt;
		}

		/// <summary>
		/// Direction and angle the magnet pulls to in the free zone: the
		/// hold point, softly back to the aim point towards the edge of the free zone
		/// (Frei -> 0 at the zone edge, no jump).
		/// </summary>
		internal static void HaltZiel(out Vector2 e, out float winkel)
		{
			Vector2 zuHalt = _a[_wunsch] + _anker * Frei;
			winkel = zuHalt.magnitude;
			e = (winkel > 1E-06f) ? (zuHalt / winkel) : Vector2.zero;
		}

		/// <summary>
		/// Keep the hold point in the free zone: if it lies outside, it is shortened
		/// towards the aim point until it is fully free again (bisection).
		/// </summary>
		private static void AnkerBegrenzen()
		{
			Vector2 ziel = _a[_wunsch];
			if (FreiAnteil(ziel + _anker) >= 0.999f)
			{
				return;
			}
			float lo = 0f, hi = 1f;
			for (int k = 0; k < 8; k++)
			{
				float m = 0.5f * (lo + hi);
				if (FreiAnteil(ziel + _anker * m) >= 0.999f)
				{
					lo = m;
				}
				else
				{
					hi = m;
				}
			}
			_anker *= lo;
		}

		/// <summary>
		/// Magnet with one's own mouse active: if the hand moves relative to the target
		/// faster than "Magnet weicht eigener Maus ab" (screen measure: degrees/s x
		/// zoom), the magnet's share AGAINST this movement is removed;
		/// across it, it keeps pulling. With a still/trembling mouse unchanged.
		/// </summary>
		private static Vector2 Weichen(Vector2 magnet, Vector2 dW, float dt, float cos)
		{
			float schwelle = Einstellungen.MagnetWeicht.Value;
			if (schwelle <= 0f || dt <= 0f || magnet == Vector2.zero)
			{
				return magnet;
			}
			// Only when one's OWN mouse is really steering. Previously only the
			// movement relative to the target was checked: with a still mouse and an enemy running
			// across (Interchange 08.11.: 3.5 degrees/s x zoom 6 = 21 > 10) the still
			// hand counted as "steering away", and the magnet lost exactly its pull to the target -
			// the line fell up to 1 degree (45 cm at 24 m) behind the head.
			if (dW.magnitude / dt * Mathf.Max(1f, Zoom) < schwelle)
			{
				return magnet;
			}
			Vector2 zielWeg = new Vector2(_zielRateG.x * cos, _zielRateG.y) * dt;
			Vector2 u = dW - zielWeg;
			float lu = u.magnitude;
			if (lu <= 1E-09f || lu / dt * Mathf.Max(1f, Zoom) < schwelle)
			{
				return magnet;
			}
			Vector2 uh = u / lu;
			float gegen = Vector2.Dot(magnet, uh);
			return (gegen < 0f) ? (magnet - uh * gegen) : magnet;
		}

		/// <summary>
		/// One magnet contribution (degrees, image plane) towards a zone: step to the
		/// aim point = min(cap x dt, angle x (1 - e^(-dt/tau))), times falloff
		/// (1 inside, down to 0 at the radius edge) and times the fade when pulling away.
		/// </summary>
		private static Vector2 MagnetTeil(Vector2 e, float winkel, float verlauf, float anteil, float max, float dt, Vector2 mausRicht, float mausTempo)
		{
			if (verlauf <= 0f || winkel <= 0f)
			{
				return Vector2.zero;
			}
			float nachlass = 1f;
			if (mausTempo > 0f)
			{
				float g = Mathf.Min(1f, 1f + Vector2.Dot(mausRicht, e));
				nachlass = 1f - (1f - g) * Mathf.Min(1f, mausTempo / max);
			}
			float schritt = Mathf.Min(max * dt, winkel * anteil) * verlauf * nachlass;
			return e * schritt;
		}

		/// <summary>Determine the pose fresh at the moment of the shot (for the recording).</summary>
		public static void SchussLage(Player ich)
		{
			LageBestimmen(ich, out _, out _);
		}

		/// <summary>
		/// One log line per shot (from the shot hook). Computes the
		/// pose fresh, at the moment of the shot.
		/// </summary>
		public static string Schusszeile(Player ich, Camera kamera)
		{
			bool lage = LageBestimmen(ich, out _, out _);
			string kamText = "";
			if (kamera != null && Rueckstoss.Schusslinie(ich, out _, out var richtung))
			{
				Vector3 blick = kamera.transform.forward;
				kamText = $" | muzzle vs. camera {Mathf.DeltaAngle(Rueckstoss.Gieren(blick), Rueckstoss.Gieren(richtung)):0.00}°/"
					+ $"{Mathf.DeltaAngle(Rueckstoss.Nicken(blick), Rueckstoss.Nicken(richtung)):0.00}°";
			}
			string zielText = !lage ? "no target"
				: $"{_entfernung:0.0} m, zone {ZoneName}, edge {Rand:0.000}°, angle to aim point {Winkel:0.000}°, in radius {(ImRadius ? "yes" : "no")} (radius {RadiusDiag:0.00}° = {RadiusMeterDiag:0.00} m, {Einstellungen.SoftRadiusArt.Value})"
				  + ((_wunsch >= 0) ? $", desired zone {_zonen[_wunsch].Name} edge {RandWunsch:0.000}°" : "")
				  + $", sight {SichtGrund}"
				  + $", drop compensation {Zielpunkt.LetzterFall * 100f:0} cm = {Mathf.Atan2(Zielpunkt.LetzterFall, Mathf.Max(1f, Zielpunkt.LetzteEntfernung)) * 57.29578f:0.000}° at {Zielpunkt.LetzteEntfernung:0} m"
				  + $", spread {Panzerung.Streuung:0.000}°, unrest {Unruhe:0.000}°";
			return $"[Zielhilfe] SHOT t={Time.time:0.000} frame={Time.frameCount} | {Kopfzeile(ich)} | {zielText}"
				+ $" | mouse raw {RohGrad.x:0.000}/{RohGrad.y:0.000}° -> corrected {KorrGrad.x:0.000}/{KorrGrad.y:0.000}° ({Time.frameCount - _diagBild} frame(s) ago)"
				+ $" | magnet {MagnetGrad:0.0}°/s, weight {Gewicht:0.00}, free zone {Frei:0.00}" + kamText
				+ (ImAnschlag(ich) ? " | ADS" : " | hip");
		}

		public static string Diagnose()
		{
			if (Time.frameCount - _diagBild > 1)
			{
				return " | SOFT AIM MOUSE: input not queried | " + Kopfzeile(Spielzugriff.Ich);
			}
			if (!HatZiel)
			{
				return " | SOFT AIM MOUSE: no target | " + Kopfzeile(Spielzugriff.Ich);
			}
			return $" | SOFT AIM MOUSE: {Kopfzeile(Spielzugriff.Ich)} | {_entfernung:0.0} m, zone {ZoneName}, edge {Rand:0.000}° "
				+ ((RandWunsch >= 0f && _wunsch >= 0) ? $"(desired zone {_zonen[_wunsch].Name} {RandWunsch:0.000}°) " : "(desired zone missing) ")
				+ $"in radius {(ImRadius ? "yes" : "no")} (radius {RadiusDiag:0.00}° = {RadiusMeterDiag:0.00} m from edge, {Einstellungen.SoftRadiusArt.Value}), "
				+ $"angle to aim point {Winkel:0.000}°, weight {Gewicht:0.00}, magnet {MagnetGrad:0.0}°/s, "
				+ (Einstellungen.SoftFreizone.Value
					? $"free zone {Frei:0.00} ({_freiQuote * 100f:0} % of frames, 5 s){(_ankerHat ? $", hold point {_anker.magnitude:0.000}° from aim point" : "")}, "
					: "free zone off, ")
				+ $"mouse raw {RohGrad.x:0.000}/{RohGrad.y:0.000}° -> corrected {KorrGrad.x:0.000}/{KorrGrad.y:0.000}°";
		}

		public static void FehlerMelden(Exception ex)
		{
			if (!_fehlerGemeldet)
			{
				_fehlerGemeldet = true;
				Protokoll?.LogWarning("[Zielhilfe] Soft Aim (mouse): " + ex);
			}
		}
	}

	internal delegate void AchsenUebersetzer(ref float[] axes);

	/// <summary>
	/// The hook for the mouse movement.
	///
	/// Looked up in the game (Assembly-CSharp 4.1.6): InputManager collects the
	/// axes (EAxis: MoveX, MoveY, TurnX=2, TurnY=3, LookX=4, LookY=5, LeanX)
	/// and sends them through GamePlayerOwner.TranslateAxes ->
	/// PlayerOwner.TranslateAxes -> MoveInputTranslator.TranslateAxes, and there:
	///   _controller.Rotate(new Vector2(_xDirection * axes[2], _yDirection * axes[3]));
	/// Player.Rotate -> MovementState.Rotate -> ClampRotation (times
	/// GetRotationMultiplier and StateSensitivity) -> MovementContext.Rotation +=.
	/// A prefix here thus sees exactly the player's mouse rotation - not that
	/// of the bots (they call Player.Rotate from BotSteering directly) and not
	/// looking around with the middle mouse button (axes[4]/[5] -> Player.Look). With
	/// inventory/menu open, UIScreen.TranslateAxes sets axes = null, the
	/// chain ends before.
	/// </summary>
	internal class MausEingabe : ModulePatch
	{
		protected override MethodBase GetTargetMethod()
		{
			return AccessTools.Method(typeof(MoveInputTranslator), nameof(MoveInputTranslator.TranslateAxes));
		}

		[PatchPrefix]
		internal static void Vorher(MoveInputTranslator __instance, ref Il2CppStructArray<float> axes)
		{
			try
			{
				if (axes == null || axes.Length < 4 || __instance == null)
				{
					return;
				}
				if (__instance._controller != null && __instance._controller.IsYourPlayer)
				{
					Aufzeichnung.MausRoh(axes[2], axes[3], __instance._xDirection, __instance._yDirection);
				}
				if (!Einstellungen.An.Value || Einstellungen.Art.Value != Zielmodus.SoftAimMouse || AfkWache.Aktiv)
				{
					return;
				}
				Player ich = __instance._controller;
				if (ich == null || !ich.IsYourPlayer || ich.MovementContext == null
					|| ich.MovementContext.IsAxesIgnored)
				{
					return;
				}
				if (!Spielzugriff.ImRaid || !Spiel.Gleich(Spielzugriff.Ich, ich))
				{
					return;
				}
				if (Einstellungen.SoftNurAnschlag.Value && !SoftAim.ImAnschlag(ich))
				{
					return;
				}
				SoftAim.EigeneDrehungMessen(ich);
				if (!SoftAim.WaffeBereit(ich, out _))
				{
					SoftAim.RcsVergessen();
					return;
				}
				int sx = __instance._xDirection;
				int sy = __instance._yDirection;
				Vector2 d = new Vector2(sx * axes[2], sy * axes[3]);
				bool geaendert = SoftAim.Korrigieren(ich, ref d);
				// Recoil compensation: independent of the target, added AFTER the
				// correction - it is not an own mouse movement and is neither
				// bent nor slowed.
				Vector2 rcs = SoftAim.RcsSchritt(ich);
				if (rcs != Vector2.zero)
				{
					d += rcs;
					geaendert = true;
				}
				if (geaendert)
				{
					// _xDirection/_yDirection are +1 or -1 - they are their
					// own reciprocal.
					axes[2] = sx * d.x;
					axes[3] = sy * d.y;
				}
				Aufzeichnung.MausFertig(axes[2], axes[3]);
			}
			catch (Exception ex)
			{
				SoftAim.FehlerMelden(ex);
			}
		}
	}
	/// <summary>
	/// One log line per shot (only with "Diagnose ins Protokoll").
	/// Player.FirearmController.Shot is the place where the game sets the bullet's
	/// start and direction (Player.cs, FirearmController.Shot ->
	/// AdjustShotVectors -> InitiateShot); the prefix sees the same state.
	/// </summary>
	internal class SchussAbgriff : ModulePatch
	{
		protected override MethodBase GetTargetMethod()
		{
			// Shot is not virtual.
			return AccessTools.Method(typeof(Player.FirearmController), nameof(Player.FirearmController.Shot),
				new[] { typeof(Weapon), typeof(Ammo), typeof(int), typeof(bool) });
		}

		[PatchPrefix]
		internal static void Vorher(Player.FirearmController __instance, Weapon weapon, Ammo ammo)
		{
			try
			{
				Player ich = Spielzugriff.Ich;
				if (ich == null || !Spiel.Gleich(ich.HandsController, __instance))
				{
					return;
				}
				// Opens the window of the recoil compensation (independent of
				// the diagnostics).
				SoftAim.EigenerSchuss();
				// Before remembering: what did the plugin compute with until just now?
				AmmoTemplate benutzt = Spielzugriff.Patrone(ich, out _);
				AmmoTemplate vorhergesagt = Spielzugriff.Vorhersage(ich);
				Spielzugriff.Gefeuert(weapon, ammo);
				KugelAbgriff.Erwartet = true;
				// File for the impact (target, head/torso, applied lead) -
				// diagnostics only, Einschlag.cs.
				int nr = Einschlaege.Schuss(ich);
				Aufzeichnung.Schuss(ich, weapon, ammo?.Template as AmmoTemplate, benutzt, vorhergesagt, nr);
				if (!Einstellungen.Diagnose.Value || !Einstellungen.An.Value
					|| Einstellungen.Art.Value != Zielmodus.SoftAimMouse)
				{
					return;
				}
				Panzerung.StreuungAuffrischen(ich);
				SoftAim.Protokoll?.LogInfo(SoftAim.Schusszeile(ich, Spielzugriff.Kamera) + Einschlaege.VorhaltText(nr));
			}
			catch (Exception ex)
			{
				SoftAim.FehlerMelden(ex);
			}
		}
	}

	/// <summary>
	/// One log line per hit of one's OWN bullet on a body. With it
	/// every SCHUSS line can afterwards be matched to a hit (time) -
	/// or to none. BodyPartCollider.ApplyHit is the place where the
	/// game passes the hit on to the player; ArmorPlateCollider
	/// overrides it for the armor plates and does not call the base.
	/// </summary>
	internal class TrefferAbgriff : ModulePatch
	{
		private readonly MethodBase _ziel;

		public TrefferAbgriff(MethodBase ziel)
		{
			_ziel = ziel;
		}

		protected override MethodBase GetTargetMethod()
		{
			return _ziel;
		}

		/// <summary>ApplyHit of this class - only if it declares it itself.</summary>
		internal static MethodBase Ziel(Type klasse)
		{
			return AccessTools.DeclaredMethod(klasse, nameof(BodyPartCollider.ApplyHit),
				new[] { typeof(DamageInfo), typeof(ShotId) });
		}

		[PatchPostfix]
		// 5.0-CHECK: DamageInfo and ShotId are structs, ApplyHit itself returns
		// one - whether the hook passes that through cleanly under IL2CPP only
		// a raid will show (hits on the player and on bots, without a crash).
		internal static void Nachher(BodyPartCollider __instance, DamageInfo damageInfo)
		{
			try
			{
				Player ich = Spielzugriff.Ich;
				if (ich == null)
				{
					return;
				}
				Player opfer = __instance.playerBridge?.iPlayer as Player;
				Player schuetze = damageInfo.Player?.iPlayer as Player;
				if (Spiel.Gleich(opfer, ich))
				{
					// AFK watch: whoever hits me becomes the attacker.
					AfkWache.Getroffen(schuetze);
					Aufzeichnung.GetroffenWorden(ich, __instance, schuetze);
					return;
				}
				if (damageInfo.Player == null || schuetze != ich)
				{
					return;
				}
				Aufzeichnung.Treffer(ich, __instance, opfer);
				if (!Einstellungen.Diagnose.Value || Einstellungen.Art.Value != Zielmodus.SoftAimMouse)
				{
					return;
				}
				string platte = (__instance is ArmorPlateCollider ap) ? (" plate " + ap.ArmorPlateColliderType) : "";
				SoftAim.Protokoll?.LogInfo($"[Zielhilfe] HIT t={Time.time:0.000} frame={Time.frameCount} | {__instance.BodyPartColliderType}{platte}"
					+ $" | on {(opfer != null ? opfer.Profile?.Nickname : "?")}"
					+ ((opfer != null) ? $" at {Vector3.Distance(ich.Position, opfer.Position):0.0} m" : ""));
			}
			catch (Exception ex)
			{
				SoftAim.FehlerMelden(ex);
			}
		}
	}
	/// <summary>
	/// Impacts of one's OWN bullets in the environment (wall, floor, cover).
	/// Evidence EFT.Ballistics.Shot.HandleCollision: on every impact it sets
	/// HittedBallisticCollider and the hit point and at the end calls
	/// CreateFragments(), which decides the outcome: BulletState StopHit =
	/// stopped, RicochetHit = ricocheted, FragmentationHit/DeviationHit or
	/// still Flying = penetrated. A postfix thus sees collider, place and
	/// outcome. Runs only on impacts (not per flight step); own bullets
	/// via Shot.PlayerRaidId; only the FIRST impact per shot (FireIndex,
	/// main bullet without Parent). Body hits are already there as TREFFER.
	/// </summary>
	internal class EinschlagAbgriff : ModulePatch
	{
		protected override MethodBase GetTargetMethod()
		{
			return AccessTools.Method(typeof(EFT.Ballistics.Shot), nameof(EFT.Ballistics.Shot.HandleCollision));
		}

		private static readonly HashSet<int> _gesehen = new HashSet<int>();

		private static int _ichId;

		private static Player _ichFuer;

		[PatchPostfix]
		internal static void Nachher(EFT.Ballistics.Shot __instance)
		{
			try
			{
				if (__instance == null)
				{
					return;
				}
				Player ich = Spielzugriff.Ich;
				if (ich == null)
				{
					return;
				}
				if (!Spiel.Gleich(_ichFuer, ich))
				{
					_ichFuer = ich;
					_ichId = ich.RaidId;
					_gesehen.Clear();
				}
				// 5.0-CHECK: the bullet now only knows the shooter's raid number
				// (formerly PlayerProfileID). Equated with Player.RaidId by name.
				if (__instance.PlayerRaidId != _ichId)
				{
					return;
				}
				// Every impact of one's own bullet, including bodies and fragments
				// (Einschlag.cs, EINSCHLAG line and "ergebnis" per shot).
				Einschlaege.Kollision(__instance);
				if (__instance.Parent != null)
				{
					return;
				}
				if (_gesehen.Contains(__instance.FireIndex))
				{
					return;
				}
				if (_gesehen.Count > 512)
				{
					_gesehen.Clear();
				}
				_gesehen.Add(__instance.FireIndex);
				BallisticCollider bc = __instance.HittedBallisticCollider;
				if (bc is BodyPartCollider)
				{
					return;
				}
				bool diag = Einstellungen.Diagnose.Value;
				bool aufz = Einstellungen.KampfAufzeichnung.Value;
				if (!diag && !aufz)
				{
					return;
				}
				Vector3 punkt = __instance.HitPoint;
				Collider kol = __instance.HitCollider;
				string name = (kol != null) ? kol.name : "?";
				string material = (bc != null) ? bc.TypeOfMaterial.ToString() : "?";
				EFT.Ballistics.Shot.EBulletState zustand = __instance.BulletState;
				bool abgeprallt = zustand == EFT.Ballistics.Shot.EBulletState.RicochetHit;
				bool durch = zustand != EFT.Ballistics.Shot.EBulletState.StopHit && !abgeprallt;
				float entfernung = Vector3.Distance(ich.Position, punkt);
				Player ziel = SoftAim.AktuellesZiel;
				float vorZiel = (ziel != null) ? Vector3.Distance(punkt, Zielpunkt.Koerper(ziel)) : -1f;
				// Since 03.11. Einschlag.cs writes the EINSCHLAG line in the log,
				// one per shot (with shot number, including bodies and misses).
				if (aufz)
				{
					Aufzeichnung.Einschlag(name, material, durch, abgeprallt, punkt, entfernung, vorZiel);
				}
			}
			catch (Exception ex)
			{
				SoftAim.FehlerMelden(ex);
			}
		}
	}
	/// <summary>
	/// End of a bullet: BallisticsCalculator.UpdateShots returns finished bullets
	/// (IsShotAndParentFinished, all fragments done) via Shot.Release to
	/// Shot.ReturnShotToPool; there PrepareToPool afterwards clears
	/// PlayerProfileID, PositionHistory and Fragments. The prefix thus sees the
	/// main bullet complete one last time - even one that never
	/// hit anything. Runs for all bullets of all players, hence immediate
	/// exit if no own file is open.
	/// </summary>
	internal class KugelEndeAbgriff : ModulePatch
	{
		protected override MethodBase GetTargetMethod()
		{
			return AccessTools.Method(typeof(EFT.Ballistics.Shot), nameof(EFT.Ballistics.Shot.ReturnShotToPool));
		}

		[PatchPrefix]
		internal static void Vorher(EFT.Ballistics.Shot shot)
		{
			try
			{
				Einschlaege.Freigabe(shot);
			}
			catch (Exception ex)
			{
				SoftAim.FehlerMelden(ex);
			}
		}
	}

	/// <summary>
	/// Real start direction of the bullet WITH spread. Evidence Player.FirearmController
	/// .Shot: after AdjustShotVectors, direction x 100 + spread x
	/// random point is formed and passed as shotDirection to InitiateShot.
	/// 5.0: InitiateShot is no longer virtual and ClientFirearmController
	/// no longer overrides it - one target is enough.
	/// Only the first call per shot is counted.
	/// </summary>
	internal class KugelAbgriff : ModulePatch
	{
		internal static bool Erwartet;

		protected override MethodBase GetTargetMethod()
		{
			return AccessTools.Method(typeof(Player.FirearmController), nameof(Player.FirearmController.InitiateShot));
		}

		[PatchPrefix]
		internal static void Vorher(Player.FirearmController __instance, Ammo ammo, Vector3 shotPosition, Vector3 shotDirection)
		{
			try
			{
				// AFK watch: other players' bullets passing close by me
				// (near misses) likewise make the shooter the attacker.
				if (AfkWache.Aktiv)
				{
					AfkWache.FremdeKugel(__instance, shotPosition, shotDirection);
				}
				if (!Erwartet)
				{
					return;
				}
				Player ich = Spielzugriff.Ich;
				if (ich == null || !Spiel.Gleich(ich.HandsController, __instance))
				{
					return;
				}
				Erwartet = false;
				Aufzeichnung.Kugelstart(shotPosition, shotDirection, ammo);
				Einschlaege.Kugel(shotPosition, shotDirection);
			}
			catch (Exception ex)
			{
				SoftAim.FehlerMelden(ex);
			}
		}
	}

	/// <summary>5.0: carries Update/LateUpdate/OnDestroy for the plugin.</summary>
	internal sealed class ZielhilfeHost : MonoBehaviour
	{
		internal static MainPlugin Plugin;

		public ZielhilfeHost(IntPtr pointer) : base(pointer) { }

		private void Update() => Plugin?.Update();

		private void LateUpdate() => Plugin?.LateUpdate();

		private void OnDestroy() => Plugin?.OnDestroy();
	}

	/// <summary>Are these the same game object? 5.0: the wrappers around an object
	/// can change, a reference comparison is no good - the pointer counts.</summary>
	internal static class Spiel
	{
		internal static bool Gleich(object a, object b)
		{
			if (a is Il2CppObjectBase x && b is Il2CppObjectBase y)
			{
				return x.Pointer == y.Pointer;
			}
			return ReferenceEquals(a, b);
		}
	}
}
