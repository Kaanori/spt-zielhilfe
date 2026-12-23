// ---------------------------------------------------------------
//  Calm at the aim point (since 1.4.1) - pure logic without Unity, so that the
//  offline test (Zielhilfe-QuickSetupTest/) can check it via reflection.
//
//  The target selection ("Visible" head box, chest fallback) runs anew
//  every frame. If sight flickers at the edge of cover, the aim point jumps
//  back and forth between two spots - the line of fire moves along, the
//  burst is aborted or misses. Two small state
//  holders bring calm:
//
//    BoxHalter  - the once chosen head box stays as long as it is clear;
//                 a new one is chosen only once it is covered.
//    Debouncing - sight state per hit zone (head/torso/pelvis/legs) for
//                 Soft Aim by mouse: a zone only counts as blocked once it
//                 has been blocked for a while, and only as clear again once it has
//                 been clear for a while - otherwise the attraction switches with every
//                 flicker between head and torso.
//    ZonenRuhe  - head <-> chest (head covered): switch only after a short
//                 time, not on every flicker. During a
//                 burst the switch is locked.
//
//  Both holders apply per target: a different target resets them.
// ---------------------------------------------------------------
using System;

namespace Zielhilfe
{
	/// <summary>Remembers per target the last chosen clear head box (as an int ID).</summary>
	internal sealed class BoxHalter
	{
		internal static readonly BoxHalter Instanz = new BoxHalter();

		private object _ziel;

		private int _box;

		private bool _hat;

		internal void Vergessen()
		{
			_ziel = null;
			_hat = false;
		}

		/// <summary>The held box of this target, if any.</summary>
		internal bool Gehalten(object ziel, out int box)
		{
			box = _box;
			return _hat && Spiel.Gleich(_ziel, ziel);
		}

		internal void Merke(object ziel, int box)
		{
			_ziel = ziel;
			_box = box;
			_hat = true;
		}

		/// <summary>
		/// Chooses the box: the held one as long as it is clear (and holding applies),
		/// otherwise the first clear one in order. -1 if none is clear.
		/// The sight check is passed as a function, so that only what is
		/// necessary gets checked (every check is a ray).
		/// </summary>
		internal int Waehle(object ziel, int[] reihenfolge, Func<int, bool> frei, bool halten = true)
		{
			if (halten && Gehalten(ziel, out int h) && frei(h))
			{
				return h;
			}
			for (int i = 0; i < reihenfolge.Length; i++)
			{
				if (frei(reihenfolge[i]))
				{
					Merke(ziel, reihenfolge[i]);
					return reihenfolge[i];
				}
			}
			return -1;
		}
	}

	/// <summary>
	/// Head, or chest if the head is covered. It only switches to the chest target
	/// once the head has been covered for <see cref="Abwurf"/> seconds in a row,
	/// back to the head only after <see cref="Rueck"/> seconds of being clear in a row.
	/// On the first frame of a target the actual state applies immediately.
	/// </summary>
	internal sealed class ZonenRuhe
	{
		internal static readonly ZonenRuhe Instanz = new ZonenRuhe();

		/// <summary>Head must be covered this long before switching to the chest.</summary>
		internal const float Abwurf = 0.2f;

		/// <summary>Head must be clear this long before switching back from the chest.</summary>
		internal const float Rueck = 0.35f;

		/// <summary>Do not switch during a burst (the aim point stays).</summary>
		internal bool Gesperrt;

		private object _ziel;

		private bool _brust;

		private bool _erzwungen;

		private bool _frei;

		private float _seit;

		internal void Vergessen()
		{
			_ziel = null;
			_brust = false;
			_erzwungen = false;
			Gesperrt = false;
		}

		private void Neu(object ziel, float jetzt, bool kopfFrei)
		{
			_ziel = ziel;
			_brust = !kopfFrei;
			_erzwungen = false;
			_frei = kopfFrei;
			_seit = jetzt;
		}

		/// <summary>
		/// Per frame. Returns whether the chest should be aimed at.
		/// <paramref name="erlaubt"/> = the setting "Fall back to chest" -
		/// unless the AFK guard has forced the chest (<see cref="Erzwinge"/>).
		/// </summary>
		internal bool Schritt(object ziel, float jetzt, bool kopfFrei, bool erlaubt)
		{
			if (!Spiel.Gleich(_ziel, ziel))
			{
				Neu(ziel, jetzt, kopfFrei);
			}
			else if (!Gesperrt)
			{
				if (kopfFrei != _frei)
				{
					_frei = kopfFrei;
					_seit = jetzt;
				}
				float dauer = jetzt - _seit;
				if (!_brust && !kopfFrei && dauer >= Abwurf)
				{
					_brust = true;
				}
				else if (_brust && kopfFrei && dauer >= Rueck)
				{
					_brust = false;
					_erzwungen = false;
				}
			}
			return _brust && (erlaubt || _erzwungen);
		}

		/// <summary>
		/// The line of fire to the head is proven to be blocked (AFK guard): from now on chest,
		/// even if "Fall back to chest" is off, until the head has been clear long enough again.
		/// </summary>
		internal void Erzwinge(object ziel, float jetzt)
		{
			if (Gesperrt)
			{
				return;
			}
			if (!Spiel.Gleich(_ziel, ziel))
			{
				Neu(ziel, jetzt, false);
			}
			_brust = true;
			_erzwungen = true;
			_frei = false;
			_seit = jetzt;
		}
	}

	/// <summary>
	/// Target selection of the AFK guard with time memory, without Unity: how long has the
	/// current target already not been visible? Passes on to <see cref="AfkVorrang"/>.
	/// </summary>
	internal sealed class VerlustZaehler
	{
		private float _verloren;

		/// <summary>Seconds in a row without a line of fire to the current target.</summary>
		internal float Verloren => _verloren;

		internal void Zuruecksetzen()
		{
			_verloren = 0f;
		}

		/// <summary>Per frame. Returns whether the target is still held (loss not longer than haltezeit).</summary>
		internal bool Schritt(float dt, bool frei, float haltezeit)
		{
			_verloren = frei ? 0f : _verloren + Math.Max(0f, dt);
			return _verloren <= haltezeit;
		}
	}

	/// <summary>
	/// Debounced true/false state per target (e.g. "zone clear"): only switches
	/// once the raw value has been different for the respective time in a row. On the first
	/// frame of a target the raw value applies immediately.
	/// </summary>
	internal sealed class Entprellung
	{
		private object _ziel;

		private bool _stand;

		private bool _roh;

		private float _seit;

		internal bool Stand => _stand;

		internal void Vergessen()
		{
			_ziel = null;
		}

		/// <param name="einschalt">Seconds that raw == true must hold until true applies.</param>
		/// <param name="ausschalt">Seconds that raw == false must hold until false applies.</param>
		internal bool Schritt(object ziel, float jetzt, bool roh, float einschalt, float ausschalt)
		{
			if (!Spiel.Gleich(_ziel, ziel))
			{
				_ziel = ziel;
				_stand = roh;
				_roh = roh;
				_seit = jetzt;
				return _stand;
			}
			if (roh != _roh)
			{
				_roh = roh;
				_seit = jetzt;
			}
			if (roh != _stand && jetzt - _seit >= (roh ? einschalt : ausschalt))
			{
				_stand = roh;
			}
			return _stand;
		}
	}
}
