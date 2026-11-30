using System;
using System.Collections.Generic;
using System.Linq;
using BepInEx.Configuration;
using SeaPower;

namespace ASWAutoHunt
{
    // Auto Fix / Auto Prosecute switches for automatic contact response, globally and per aircraft.
    // The global values (saved in the config file) are the defaults: an aircraft takes them the first time the mod sees it
    // (its flight creation, in practice), and can then be overridden from its own ASW menu. Changing a global value moves
    // every aircraft that still had the old global value to the new one; aircraft the player set differently keep theirs.
    // Auto Prosecute never changes the game's weapons status: an attack needs Auto Prosecute AND weapons Free, and
    // weapons Hold still stops all automatic response (see ContactResponse).
    public static class AswSettings
    {
        private sealed class Flags
        {
            public bool Fix;
            public bool Prosecute;
        }

        private static ConfigEntry<bool> _globalFix;
        private static ConfigEntry<bool> _globalProsecute;
        private static readonly Dictionary<ObjectBase, Flags> PerAircraft = new Dictionary<ObjectBase, Flags>();

        // Raised after any switch changes, so menus built once (the bottom bar) can relabel their entries.
        public static event Action Changed;

        public static bool GlobalFix => _globalFix?.Value ?? true;
        public static bool GlobalProsecute => _globalProsecute?.Value ?? true;

        // Binds the global switches in the mod's config file. Input: the open config file. Both default to on.
        public static void Bind(ConfigFile cfg)
        {
            _globalFix = cfg.Bind("Contact response", "AutoFix", true,
                "Default for new aircraft: automatically fix (DICASS cluster or dipping sonar) sub contacts that are not yet classified friendly. Also switchable in game: ASW Pattern > All aircraft.");
            _globalProsecute = cfg.Bind("Contact response", "AutoProsecute", true,
                "Default for new aircraft: automatically attack a well-fixed HOSTILE sub contact. The aircraft must also be weapons Free. Also switchable in game: ASW Pattern > All aircraft.");
            ModLog.Info($"Contact response defaults: AutoFix={GlobalFix} AutoProsecute={GlobalProsecute}");
        }

        // Starts tracking an aircraft with the current global values; does nothing if it is already tracked.
        // Called from every aircraft's update, so a new flight picks up the globals in force when it appears.
        public static void Track(ObjectBase o)
        {
            if (o == null || PerAircraft.ContainsKey(o)) return;
            PerAircraft[o] = new Flags { Fix = GlobalFix, Prosecute = GlobalProsecute };
        }

        // The aircraft's own switches (tracked on first use, so they are never missing).
        public static bool AutoFix(ObjectBase o) => FlagsOf(o).Fix;

        public static bool AutoProsecute(ObjectBase o) => FlagsOf(o).Prosecute;

        // Per-aircraft override from its ASW menu. Inputs: the aircraft and the new value.
        public static void SetFix(ObjectBase o, bool on)
        {
            FlagsOf(o).Fix = on;
            ModLog.Event($"ASW auto fix {(on ? "on" : "off")}: {o.getUIDAndName()}");
            Changed?.Invoke();
        }

        public static void SetProsecute(ObjectBase o, bool on)
        {
            FlagsOf(o).Prosecute = on;
            ModLog.Event($"ASW auto prosecute {(on ? "on" : "off")}: {o.getUIDAndName()} weapons={o._weaponStatus}");
            Changed?.Invoke();
        }

        // Global change: aircraft that still had the old global value follow it; overridden aircraft keep theirs.
        public static void SetGlobalFix(bool on)
        {
            if (_globalFix == null || on == _globalFix.Value) return;
            int moved = Follow(f => f.Fix, (f, v) => f.Fix = v, _globalFix.Value, on);
            _globalFix.Value = on;
            ModLog.Event($"ASW auto fix (all aircraft) {(on ? "on" : "off")}: {moved} aircraft switched");
            Changed?.Invoke();
        }

        public static void SetGlobalProsecute(bool on)
        {
            if (_globalProsecute == null || on == _globalProsecute.Value) return;
            int moved = Follow(f => f.Prosecute, (f, v) => f.Prosecute = v, _globalProsecute.Value, on);
            _globalProsecute.Value = on;
            ModLog.Event($"ASW auto prosecute (all aircraft) {(on ? "on" : "off")}: {moved} aircraft switched");
            Changed?.Invoke();
        }

        // Moves every tracked aircraft whose value equals oldValue to newValue, forgetting destroyed ones.
        // Returns how many aircraft were switched.
        private static int Follow(Func<Flags, bool> get, Action<Flags, bool> set, bool oldValue, bool newValue)
        {
            foreach (ObjectBase dead in PerAircraft.Keys.Where(k => k == null || k.IsDestroyed).ToList()) PerAircraft.Remove(dead);
            int moved = 0;
            foreach (Flags f in PerAircraft.Values)
            {
                if (get(f) != oldValue) continue;
                set(f, newValue);
                moved++;
            }

            return moved;
        }

        private static Flags FlagsOf(ObjectBase o)
        {
            Track(o);
            return PerAircraft[o];
        }
    }
}
