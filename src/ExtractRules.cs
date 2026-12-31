using System;
using System.Collections.Generic;

namespace TarkovOverlay
{
    // What each extract needs, from the Escape from Tarkov Wiki (26 Dec 2026).
    // tarkov.dev has no requirements, and it links the switches of a map to every extract on it.
    internal static class ExtractRules
    {
        private const string GreenFlares = "Only open while green flares burn there";
        private const string Climb = "Needs a Red Rebel ice pick and paracord, and no body armor";

        private const string NotOnWiki = "Not on the wiki, so it may need something";

        private static readonly Dictionary<string, string> Notes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "customs|Old Gas Station|pmc", GreenFlares },
            { "customs|Smugglers' Boat", "Needs the note with code word Voron" },
            { "customs|Smugglers' Bunker (ZB-1012)", "Needs the note with code word Voron" },
            { "customs|ZB-1013", "Pull the power lever in Warehouse 4, then open the door with the ZB-1013 key" },
            { "woods|Railway Bridge to Tarkov", "Needs the Woods minefield map" },
            { "woods|RUAF Gate", GreenFlares },
            { "woods|ZB-014", GreenFlares + "; the door needs the ZB-014 key" },
            { "woods|ZB-016", GreenFlares },
            { "shoreline|Climber's Trail", Climb },
            { "shoreline|Mountain Bunker", "Needs the note with code word Heartbeat" },
            { "shoreline|Pier Boat", GreenFlares },
            { "interchange|Saferoom Exfil", "Turn on the power station, flush the urinal in Burger Spot, swipe the Object #11SR keycard, then lock the door from inside" },
            { "reserve|Armored Train", "Arrives with 16 to 12 minutes left and stays 7 minutes" },
            { "reserve|Bunker Hermetic Door", "Pull the lever in the shack west of the white pawn barracks; open for 4 minutes" },
            { "reserve|Cliff Descent", Climb },
            { "reserve|D-2", "Turn on the power in the bunker, then press the button by the sliding door" },
            { "reserve|Exit to Woods", "Needs the Reserve minefield map" },
            { "reserve|Sewer Manhole", "No backpack allowed" },
            { "streets-of-tarkov|Courtyard", GreenFlares },
            { "streets-of-tarkov|Smugglers' Basement", "Needs the note with code word Onyx" },
            { "lighthouse|Armored Train", "Arrives with 20 to 15 minutes left and stays 7 minutes" },
            { "lighthouse|Mountain Pass", Climb },
            { "lighthouse|Passage by the Lake", "Needs the Lighthouse minefield map" },
            { "factory|Cellars", "Needs the Factory emergency exit key" },
            { "factory|Med Tent Gate", "Needs the Factory emergency exit key" },
            { "factory|Smugglers' Passage", "Needs the note with code word Ark" },
            { "ground-zero|Tartowers Sales Office", "Needs the note with code word Adaptation" },
            { "the-lab|Cargo Elevator", "Restore power in basement room G1 first" },
            { "the-lab|Main Elevator", "Restore power in the basement, opposite room R4, first" },
            { "the-lab|Medical Block Elevator", "Restore power in basement room G6 first" },
            { "the-lab|Hangar Gate", "Open the gate in cabin B24, second floor of the hangar" },
            { "the-lab|Parking Gate", "Open the gate in room Y21, second floor" },
            { "the-lab|Sewage Conduit", "Lower the water in basement room B1; takes about 80 seconds" },
            { "the-lab|Ventilation Shaft", "No backpack allowed" },
            { "the-labyrinth|Ariadne's Path", "Needs the Ariadne symbol key" },
            { "the-labyrinth|The Way Up", "Only opens 15 minutes after the raid starts" },
            { "icebreaker|Helicopter", "Fire a green flare in the flare area; costs 2,400 euros per player" },
            { "customs|RUAF Roadblock", NotOnWiki },
            { "woods|Village Ford", NotOnWiki },
            { "woods|Abandoned UN Post", NotOnWiki },
            { "ground-zero|UN Roadblock South", NotOnWiki },
            { "ground-zero|Meat Truck Hatch", NotOnWiki },
            { "shoreline|Rock Passage", NotOnWiki },
            { "shoreline|CCP Temporary", NotOnWiki },
            { "shoreline|Cliff Descent", NotOnWiki },
            { "interchange|Exit to Railway", NotOnWiki },
            { "interchange|Roadside Pipeline", NotOnWiki },
            { "interchange|Hole in the Fence", NotOnWiki },
            { "streets-of-tarkov|Scav Checkpoint", NotOnWiki },
            { "lighthouse|Passage to Shoreline", NotOnWiki },
            { "factory|Gate 2", NotOnWiki }
        };

        // Only in the PvP season (patch 1.4.0.0); these go before the notes above
        private static readonly Dictionary<string, string> SeasonNotes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "woods|Outskirts|pmc", "Needs a GPS navigator on you in the PvP season; Ragman sells it" },
            { "shoreline|Tunnel|pmc", "Needs Intellect level 7 in the PvP season" }
        };

        private static readonly Dictionary<string, string[]> SwitchNames = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
        {
            { "customs|ZB-1013", new string[] { "ZB-013 Power Switch" } },
            { "interchange|Saferoom Exfil", new string[] { "Mall Main Power Switch", "Saferoom Exfil Unlock Switch", "Saferoom Exfil Switch" } },
            { "reserve|Bunker Hermetic Door", new string[] { "Bunker Hermetic Door Power Switch" } },
            { "reserve|D-2", new string[] { "D-2 Power Switch", "D-2 Door Switch" } },
            { "the-lab|Cargo Elevator", new string[] { "Cargo Elevator Power Button", "Cargo Elevator Call Button", "Cargo Elevator Extract Button" } },
            { "the-lab|Main Elevator", new string[] { "Main Elevator Power Button", "Main Elevator Call Button", "Main Elevator Extract Button" } },
            { "the-lab|Medical Block Elevator", new string[] { "Med Elevator Power Button", "Med Elevator Call Button", "Med Elevator Extract Button" } },
            { "the-lab|Hangar Gate", new string[] { "Hangar Gate Switch" } },
            { "the-lab|Parking Gate", new string[] { "Parking Gate Switch" } },
            { "the-lab|Sewage Conduit", new string[] { "Water Level Switch", "Sewage Conduit Pump Button" } }
        };

        public static string NoteFor(string mode, string map, string name, string faction)
        {
            string note;
            if (mode == GameModes.Season && SeasonNotes.TryGetValue(map + "|" + name + "|" + faction, out note)) return note;
            if (Notes.TryGetValue(map + "|" + name + "|" + faction, out note) || Notes.TryGetValue(map + "|" + name, out note)) return note;
            if (name.StartsWith("UN ", StringComparison.Ordinal) && name.EndsWith("V-Ex", StringComparison.Ordinal)) return "Costs 150 euros for each player in the PvP season, by tarkov.dev; it leaves once";
            if (name.IndexOf("V-Ex", StringComparison.OrdinalIgnoreCase) >= 0) return "Costs roubles for each player: 5,000 by the wiki, 20,000 by tarkov.dev, and your Scav karma changes it; 4 players at most, and it leaves once";
            if (name.IndexOf("(Flare)", StringComparison.OrdinalIgnoreCase) >= 0) return "Fire a green flare into the sky in the flare area";
            if (name.IndexOf("(Co-op)", StringComparison.OrdinalIgnoreCase) >= 0) return "A PMC and a Scav must leave together";
            return "";
        }

        // The word beside its name on the map, for what you must have brought with you
        public static string TagFor(string note)
        {
            if (note.IndexOf("roubles", StringComparison.OrdinalIgnoreCase) >= 0 || note.IndexOf("euros", StringComparison.OrdinalIgnoreCase) >= 0) return "MONEY";
            if (note.IndexOf(" GPS", StringComparison.Ordinal) >= 0) return "GPS";
            if (note.IndexOf("Intellect level 7", StringComparison.Ordinal) >= 0) return "INTELLECT 7";
            if (note.IndexOf(" keycard", StringComparison.OrdinalIgnoreCase) >= 0) return "KEYCARD";
            if (note.IndexOf(" key", StringComparison.OrdinalIgnoreCase) >= 0) return "KEY";
            return "";
        }

        public static string[] SwitchesFor(string map, string name)
        {
            string[] names;
            return SwitchNames.TryGetValue(map + "|" + name, out names) ? names : new string[0];
        }

        public static IEnumerable<string> AllKeys
        {
            get
            {
                foreach (string k in Notes.Keys) yield return k;
                foreach (string k in SeasonNotes.Keys) yield return k;
                foreach (string k in SwitchNames.Keys) yield return k;
            }
        }
    }
}
