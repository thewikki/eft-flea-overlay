using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading.Tasks;

namespace TarkovOverlay
{
    public struct WorldPoint2D
    {
        public double X;
        public double Z;
        public WorldPoint2D(double x, double z) { X = x; Z = z; }
    }

    public class MapExtractPoint
    {
        public string Name { get; set; }
        public string GameName { get; set; } // Its name in the game's files
        public string Faction { get; set; } // "pmc", "scav", "shared" or "transit"
        public double X { get; set; }
        public double Y { get; set; }
        public double Z { get; set; }
        public string Note { get; set; } // What it needs; empty when it is simply open
        public List<MapSwitch> Switches { get; set; }

        public MapExtractPoint()
        {
            Note = "";
            Switches = new List<MapSwitch>();
        }
    }

    public class MapSwitch
    {
        public string Name { get; set; }
        public double X { get; set; }
        public double Y { get; set; }
        public double Z { get; set; }
    }

    // All containers of one kind on a map
    public class LootPlace
    {
        public double X;
        public double Y;
        public double Z;
        public MapFloor Floor; // Null on a map with one level
    }

    public class MapLootGroup
    {
        public string Name { get; set; }
        public List<LootPlace> Points { get; set; }

        public MapLootGroup()
        {
            Points = new List<LootPlace>();
        }
    }

    public class MapSpawnPoint
    {
        public string ZoneName { get; set; }
        public bool IsPmc { get; set; }
        public double X { get; set; }
        public double Y { get; set; }
        public double Z { get; set; }
    }

    public class MapUnSpawn
    {
        public string Kind { get; set; } // "soldier", "response", "sniper" or "security"
        public double X { get; set; }
        public double Z { get; set; }
    }

    public class MapHazardZone
    {
        public string HazardType { get; set; } // "minefield", "sniper"
        public double X { get; set; }
        public double Z { get; set; }
        public List<WorldPoint2D> Outline { get; set; }

        public MapHazardZone()
        {
            Outline = new List<WorldPoint2D>();
        }
    }

    public class MapBossZone
    {
        public string BossName { get; set; }
        public string ZoneName { get; set; }
        public double SpawnChance { get; set; }
        public double X { get; set; }
        public double Z { get; set; }
    }

    public class MapTaskSpot
    {
        public string QuestId { get; set; }
        public string TaskName { get; set; }
        public string ObjectiveText { get; set; }
        public string QuestItemName { get; set; }
        public string Kind { get; set; } // "quest_item", "plant_mark", "visit", "extract"
        public bool Optional { get; set; } // The quest can be finished without it
        public bool NoPlace { get; set; } // The quest is for this map (or any map), but not for one spot on it
        public double X { get; set; }
        public double Y { get; set; }
        public double Z { get; set; }
        public List<WorldPoint2D> Outline { get; set; }
        public List<string> Needs { get; set; } // Keys and items to bring; empty when you can just go and do it

        public MapTaskSpot()
        {
            Outline = new List<WorldPoint2D>();
            Needs = new List<string>();
        }

        public string UniqueKey
        {
            get { return (TaskName ?? "") + "|" + (ObjectiveText ?? ""); }
        }
    }

    public class MapLock
    {
        public bool IsTrunk { get; set; }
        public double X { get; set; }
        public double Y { get; set; }
        public double Z { get; set; }
    }

    public class MapKey
    {
        public string Id { get; set; }
        public string Name { get; set; }
        public string ShortName { get; set; }
        public string Description { get; set; } // Says which room or building it opens
        public List<MapLock> Locks { get; set; }
        public List<QuestInfo> OpensForQuests { get; set; }  // Quests that need the door it opens
        public List<QuestInfo> HandInQuests { get; set; }    // Quests that only want the key itself

        public MapKey()
        {
            Locks = new List<MapLock>();
            OpensForQuests = new List<QuestInfo>();
            HandInQuests = new List<QuestInfo>();
        }

        public bool IsQuestKey
        {
            get { return OpensForQuests.Count > 0 || HandInQuests.Count > 0; }
        }

        public string QuestText(Func<QuestInfo, bool> include)
        {
            List<string> opens = new List<string>(), handIn = new List<string>(), parts = new List<string>();
            foreach (QuestInfo q in OpensForQuests) if (include(q)) opens.Add(q.Name);
            foreach (QuestInfo q in HandInQuests) if (include(q)) handIn.Add(q.Name);
            if (opens.Count > 0) parts.Add("Quest: " + string.Join(", ", opens));
            if (handIn.Count > 0) parts.Add("Find or hand in for: " + string.Join(", ", handIn));
            return string.Join(" · ", parts);
        }
    }

    public class TarkovMapData
    {
        public string Id { get; set; }
        public string Name { get; set; }
        public string NormalizedName { get; set; }
        public double CoordinateRotationDeg { get; set; }
        public List<MapExtractPoint> Extracts { get; set; }
        public List<MapSpawnPoint> PmcSpawns { get; set; }
        public List<MapUnSpawn> UnSpawns { get; set; }
        public List<MapHazardZone> Hazards { get; set; }
        public List<MapBossZone> BossZones { get; set; }
        public List<MapTaskSpot> Tasks { get; set; }
        public List<MapTaskSpot> AnyMapTasks { get; set; } // Quests that are not tied to a map, shared by all maps
        public List<MapKey> Keys { get; set; }
        public List<MapExtractPoint> Transits { get; set; }
        public List<MapLootGroup> Loot { get; set; }
        // A task that can be done at several places counts once, and optional steps do not count
        public int TaskCount
        {
            get
            {
                HashSet<string> keys = new HashSet<string>();
                foreach (MapTaskSpot t in Tasks) if (!t.Optional) keys.Add(t.UniqueKey);
                return keys.Count;
            }
        }

        public Dictionary<string, QuestInfo> Quests { get; set; } // Every quest in the game, shared by all maps

        public TarkovMapData()
        {
            Extracts = new List<MapExtractPoint>();
            PmcSpawns = new List<MapSpawnPoint>();
            UnSpawns = new List<MapUnSpawn>();
            Hazards = new List<MapHazardZone>();
            BossZones = new List<MapBossZone>();
            Tasks = new List<MapTaskSpot>();
            AnyMapTasks = new List<MapTaskSpot>();
            Keys = new List<MapKey>();
            Transits = new List<MapExtractPoint>();
            Loot = new List<MapLootGroup>();
            Quests = new Dictionary<string, QuestInfo>();
        }

        // Convert raw Unity world (X, Z) into North-Up 2D map coordinates (eastX, northY)
        public void WorldToNorthUp(double worldX, double worldZ, out double eastX, out double northY)
        {
            double rad = CoordinateRotationDeg * Math.PI / 180.0;
            double cos = Math.Cos(rad);
            double sin = Math.Sin(rad);
            eastX = worldX * cos - worldZ * sin;
            northY = worldX * sin + worldZ * cos;
        }

        // Convert Unity world yaw (degrees clockwise from +Z) into true North-Up compass bearing [0, 360).
        // Because WorldToNorthUp rotates (x, z) by +CoordinateRotationDeg:
        //   east  = sin(yaw)*cos(rot) - cos(yaw)*sin(rot) = sin(yaw - rot)
        //   north = sin(yaw)*sin(rot) + cos(yaw)*cos(rot) = cos(yaw - rot)
        public double WorldYawToCompassBearing(double worldYawDeg)
        {
            double bearing = (worldYawDeg - CoordinateRotationDeg) % 360.0;
            if (bearing < 0) bearing += 360.0;
            return bearing;
        }
    }

    public static class MapDataService
    {
        private static readonly HashSet<string> MainMapNormalizedNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "customs", "woods", "shoreline", "interchange", "reserve",
            "streets-of-tarkov", "lighthouse", "factory", "ground-zero", "the-lab",
            "the-labyrinth", "terminal", "icebreaker"
        };

        private static readonly Dictionary<string, string> BossFriendlyNames = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "bossBully", "Reshala" },
            { "bossKojaniy", "Shturman" },
            { "bossSanitar", "Sanitar" },
            { "bossGluhar", "Glukhar" },
            { "bossKilla", "Killa" },
            { "bossTagilla", "Tagilla" },
            { "bossBoar", "Kaban" },
            { "bossKolontay", "Kollontay" },
            { "bossKnight", "The Goons" },
            { "bossZryachiy", "Zryachiy" },
            { "sectantPriest", "Cultists" },
            { "exUsecFree", "Rogues" },
            { "PmcBot", "Raiders" }
        };

        private static readonly Dictionary<string, List<TarkovMapData>> _cachedMaps = new Dictionary<string, List<TarkovMapData>>();
        private static readonly object _lock = new object();

        public static Task<List<TarkovMapData>> LoadMapsAsync(string gameMode)
        {
            string mode = TarkovApiService.NormalizeMode(gameMode);
            lock (_lock)
            {
                List<TarkovMapData> cached;
                if (_cachedMaps.TryGetValue(mode, out cached) && cached.Count > 0)
                {
                    return Task.FromResult(cached);
                }
            }

            return Task.Run(delegate
            {
                Task<string> mapsTask = Task.Run(delegate { return Http.GetData(mode, "maps"); });
                Task<string> enTask = Task.Run(delegate { return Http.GetData(mode, "maps_en"); });
                Task<string> tasksTask = Task.Run(delegate { try { return Http.GetData(mode, "tasks"); } catch { return null; } });
                Task<string> tasksEnTask = Task.Run(delegate { try { return Http.GetData(mode, "tasks_en"); } catch { return null; } });
                Task<string> itemsEnTask = Task.Run(delegate { try { return Http.GetData(mode, "items_en"); } catch { return null; } });
                Task.WaitAll(mapsTask, enTask, tasksTask, tasksEnTask, itemsEnTask);


                Dictionary<string, string> en = ParseStringTable(enTask.Result);
                Dictionary<string, string> itemsEn = ParseStringTable(itemsEnTask.Result);
                List<TarkovMapData> result = new List<TarkovMapData>();
                Dictionary<string, TarkovMapData> mapById = new Dictionary<string, TarkovMapData>(StringComparer.OrdinalIgnoreCase);
                Dictionary<string, TarkovMapData> mapByNorm = new Dictionary<string, TarkovMapData>(StringComparer.OrdinalIgnoreCase);

                Dictionary<string, object> root = Json.ParseObject(mapsTask.Result);
                if (root == null || !root.ContainsKey("data") || !(root["data"] is Dictionary<string, object>)) return result;
                Dictionary<string, object> data = (Dictionary<string, object>)root["data"];
                if (!data.ContainsKey("maps") || !(data["maps"] is Dictionary<string, object>)) return result;

                Dictionary<string, object> mapsDict = (Dictionary<string, object>)data["maps"];
                Dictionary<string, string> lootNames = ReadLootNames(data, en);
                foreach (KeyValuePair<string, object> kv in mapsDict)
                {
                    Dictionary<string, object> m = kv.Value as Dictionary<string, object>;
                    if (m == null) continue;

                    string norm = GetString(m, "normalizedName");
                    string id = GetString(m, "id");

                    // Map Ground Zero 21+ & Night Factory IDs onto their primary visual map so tasks match too!
                    if (string.Equals(norm, "ground-zero-21", StringComparison.OrdinalIgnoreCase))
                    {
                        TarkovMapData gz;
                        if (mapByNorm.TryGetValue("ground-zero", out gz) && !string.IsNullOrEmpty(id))
                        {
                            mapById[id] = gz;
                        }
                        continue;
                    }
                    if (string.Equals(norm, "night-factory", StringComparison.OrdinalIgnoreCase))
                    {
                        TarkovMapData fac;
                        if (mapByNorm.TryGetValue("factory", out fac) && !string.IsNullOrEmpty(id))
                        {
                            mapById[id] = fac;
                        }
                        continue;
                    }

                    if (!MainMapNormalizedNames.Contains(norm)) continue;

                    TarkovMapData md = new TarkovMapData();
                    md.Id = id;
                    md.NormalizedName = norm;
                    md.Name = ResolveEn(en, GetString(m, "name"), norm);
                    md.CoordinateRotationDeg = GetDouble(m, "coordinateToCardinalRotation");
                    // The Labyrinth picture is turned differently from the data; N/E/S/W should match what you see
                    if (norm == "the-labyrinth") md.CoordinateRotationDeg = MapImageService.GetMeta(norm).CoordinateRotationDeg;

                    // 1. Extracts
                    if (m.ContainsKey("extracts") && m["extracts"] is ArrayList)
                    {
                        foreach (object exObj in (ArrayList)m["extracts"])
                        {
                            Dictionary<string, object> ex = exObj as Dictionary<string, object>;
                            if (ex == null || !ex.ContainsKey("position") || !(ex["position"] is Dictionary<string, object>)) continue;
                            Dictionary<string, object> pos = (Dictionary<string, object>)ex["position"];

                            string rawExName = GetString(ex, "name");
                            MapExtractPoint ep = new MapExtractPoint
                            {
                                Name = ResolveEn(en, rawExName, rawExName),
                                GameName = rawExName.Trim(),
                                Faction = GetString(ex, "faction").ToLowerInvariant(),
                                X = GetDouble(pos, "x"),
                                Y = GetDouble(pos, "y"),
                                Z = GetDouble(pos, "z")
                            };
                            if (string.IsNullOrEmpty(ep.Faction)) ep.Faction = "shared";
                            md.Extracts.Add(ep);
                        }
                    }

                    AddUnSpawns(md, m);

                    // 2. PMC Spawns
                    if (m.ContainsKey("spawns") && m["spawns"] is ArrayList)
                    {
                        foreach (object spObj in (ArrayList)m["spawns"])
                        {
                            Dictionary<string, object> sp = spObj as Dictionary<string, object>;
                            if (sp == null || !sp.ContainsKey("position") || !(sp["position"] is Dictionary<string, object>)) continue;

                            bool isPmc = false;
                            if (sp.ContainsKey("sides") && sp["sides"] is ArrayList)
                            {
                                foreach (object s in (ArrayList)sp["sides"])
                                {
                                    if (s != null && (string.Equals(s.ToString(), "pmc", StringComparison.OrdinalIgnoreCase) || string.Equals(s.ToString(), "all", StringComparison.OrdinalIgnoreCase)))
                                    {
                                        isPmc = true;
                                        break;
                                    }
                                }
                            }
                            if (!isPmc) continue;

                            bool isPlayer = true;
                            if (sp.ContainsKey("categories") && sp["categories"] is ArrayList)
                            {
                                isPlayer = false;
                                foreach (object c in (ArrayList)sp["categories"])
                                {
                                    if (c != null && (string.Equals(c.ToString(), "player", StringComparison.OrdinalIgnoreCase) || string.Equals(c.ToString(), "all", StringComparison.OrdinalIgnoreCase)))
                                    {
                                        isPlayer = true;
                                        break;
                                    }
                                }
                            }
                            if (!isPlayer) continue;

                            Dictionary<string, object> pos = (Dictionary<string, object>)sp["position"];
                            md.PmcSpawns.Add(new MapSpawnPoint
                            {
                                ZoneName = CleanZoneName(GetString(sp, "zoneName")),
                                IsPmc = true,
                                X = GetDouble(pos, "x"),
                                Y = GetDouble(pos, "y"),
                                Z = GetDouble(pos, "z")
                            });
                        }
                    }

                    // 3. Hazards (Minefields & Sniper Borders)
                    if (m.ContainsKey("hazards") && m["hazards"] is ArrayList)
                    {
                        foreach (object hzObj in (ArrayList)m["hazards"])
                        {
                            Dictionary<string, object> hz = hzObj as Dictionary<string, object>;
                            if (hz == null) continue;
                            string hType = GetString(hz, "hazardType").ToLowerInvariant();
                            if (hType != "minefield" && hType != "sniper") continue;

                            MapHazardZone zone = new MapHazardZone { HazardType = hType };
                            if (hz.ContainsKey("position") && hz["position"] is Dictionary<string, object>)
                            {
                                Dictionary<string, object> pos = (Dictionary<string, object>)hz["position"];
                                zone.X = GetDouble(pos, "x");
                                zone.Z = GetDouble(pos, "z");
                            }
                            if (hz.ContainsKey("outline") && hz["outline"] is ArrayList)
                            {
                                foreach (object ptObj in (ArrayList)hz["outline"])
                                {
                                    Dictionary<string, object> pt = ptObj as Dictionary<string, object>;
                                    if (pt != null) zone.Outline.Add(new WorldPoint2D(GetDouble(pt, "x"), GetDouble(pt, "z")));
                                }
                            }
                            if (zone.Outline.Count >= 3) md.Hazards.Add(zone);
                        }
                    }

                    // 4. Boss Spawn Zones
                    if (m.ContainsKey("bosses") && m["bosses"] is ArrayList)
                    {
                        HashSet<string> seenBossZones = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                        foreach (object bObj in (ArrayList)m["bosses"])
                        {
                            Dictionary<string, object> boss = bObj as Dictionary<string, object>;
                            if (boss == null) continue;
                            string mob = GetString(boss, "mob");
                            string friendly;
                            if (!BossFriendlyNames.TryGetValue(mob, out friendly)) continue;
                            double chance = GetDouble(boss, "spawnChance");
                            if (chance <= 0) continue;

                            if (!boss.ContainsKey("spawnLocations") || !(boss["spawnLocations"] is ArrayList)) continue;
                            foreach (object slObj in (ArrayList)boss["spawnLocations"])
                            {
                                Dictionary<string, object> sl = slObj as Dictionary<string, object>;
                                if (sl == null || !sl.ContainsKey("positions") || !(sl["positions"] is ArrayList)) continue;
                                ArrayList pts = (ArrayList)sl["positions"];
                                if (pts.Count == 0) continue;

                                double sumX = 0, sumZ = 0;
                                int cnt = 0;
                                foreach (object ptObj in pts)
                                {
                                    Dictionary<string, object> pt = ptObj as Dictionary<string, object>;
                                    if (pt == null) continue;
                                    sumX += GetDouble(pt, "x");
                                    sumZ += GetDouble(pt, "z");
                                    cnt++;
                                }
                                if (cnt == 0) continue;

                                double cx = sumX / cnt;
                                double cz = sumZ / cnt;
                                string zName = CleanZoneName(GetString(sl, "name"));
                                string dedupKey = friendly + "|" + Math.Round(cx / 25.0) + "|" + Math.Round(cz / 25.0);
                                if (!seenBossZones.Add(dedupKey)) continue;

                                md.BossZones.Add(new MapBossZone
                                {
                                    BossName = friendly,
                                    ZoneName = zName,
                                    SpawnChance = chance,
                                    X = cx,
                                    Z = cz
                                });
                            }
                        }
                    }

                    AddKeys(md, m, itemsEn);
                    AddSwitchesAndTransits(mode, md, m, en);
                    AddLoot(md, m, lootNames);

                    result.Add(md);
                    if (!string.IsNullOrEmpty(id)) mapById[id] = md;
                    mapByNorm[norm] = md;
                }

                // Second pass to make sure Ground Zero 21+ / Night Factory IDs bind even if ordered before base map
                foreach (KeyValuePair<string, object> kv in mapsDict)
                {
                    Dictionary<string, object> m = kv.Value as Dictionary<string, object>;
                    if (m == null) continue;
                    string norm = GetString(m, "normalizedName");
                    string id = GetString(m, "id");
                    // UN soldiers appear only on the level 21+ version of Ground Zero
                    if (string.Equals(norm, "ground-zero-21", StringComparison.OrdinalIgnoreCase) && mapByNorm.ContainsKey("ground-zero")) AddUnSpawns(mapByNorm["ground-zero"], m);
                    if (string.IsNullOrEmpty(id) || mapById.ContainsKey(id)) continue;
                    if (string.Equals(norm, "ground-zero-21", StringComparison.OrdinalIgnoreCase) && mapByNorm.ContainsKey("ground-zero"))
                        mapById[id] = mapByNorm["ground-zero"];
                    else if (string.Equals(norm, "night-factory", StringComparison.OrdinalIgnoreCase) && mapByNorm.ContainsKey("factory"))
                        mapById[id] = mapByNorm["factory"];
                }

                // 5. Tasks & Quest Item Building Highlights
                if (!string.IsNullOrEmpty(tasksTask.Result))
                {
                    try
                    {
                        AttachTasksToMaps(tasksTask.Result, tasksEnTask.Result, mapById, itemsEn);
                    }
                    catch { }
                    try
                    {
                        AttachQuestsToKeys(tasksTask.Result, tasksEnTask.Result, result, itemsEn);
                    }
                    catch { }
                }

                string[] order = new string[]
                {
                    "customs", "woods", "ground-zero", "shoreline", "interchange",
                    "reserve", "streets-of-tarkov", "lighthouse", "factory", "the-lab",
                    "the-labyrinth", "terminal", "icebreaker"
                };
                result.Sort(delegate(TarkovMapData a, TarkovMapData b)
                {
                    int ia = Array.IndexOf(order, a.NormalizedName);
                    int ib = Array.IndexOf(order, b.NormalizedName);
                    if (ia < 0) ia = 99;
                    if (ib < 0) ib = 99;
                    return ia.CompareTo(ib);
                });

                lock (_lock)
                {
                    _cachedMaps[mode] = result;
                }
                return result;
            });
        }

        // UN soldiers of the PvP season. Places of one kind within 50 m of each other become one mark, at the busiest place
        private static void AddUnSpawns(TarkovMapData md, Dictionary<string, object> map)
        {
            List<MapUnSpawn> left = new List<MapUnSpawn>();
            foreach (object raw in GetList(map, "spawns"))
            {
                Dictionary<string, object> sp = raw as Dictionary<string, object>;
                Dictionary<string, object> pos = sp != null && sp.ContainsKey("position") ? sp["position"] as Dictionary<string, object> : null;
                if (pos == null) continue;
                foreach (object c in GetList(sp, "categories"))
                {
                    string kind;
                    switch (Convert.ToString(c).ToLowerInvariant())
                    {
                        case "season02untar": kind = "soldier"; break;
                        case "season02untarqrf": kind = "response"; break;
                        case "season02untarsniper": kind = "sniper"; break;
                        case "season02untarsecurity": kind = "security"; break;
                        default: continue;
                    }
                    left.Add(new MapUnSpawn { Kind = kind, X = GetDouble(pos, "x"), Z = GetDouble(pos, "z") });
                }
            }
            while (left.Count > 0)
            {
                MapUnSpawn best = null;
                int most = 0;
                foreach (MapUnSpawn a in left)
                {
                    int near = left.FindAll(delegate(MapUnSpawn b) { return IsSameArea(a, b); }).Count;
                    if (near > most) { most = near; best = a; }
                }
                md.UnSpawns.Add(best);
                left.RemoveAll(delegate(MapUnSpawn b) { return IsSameArea(best, b); });
            }
        }

        private static bool IsSameArea(MapUnSpawn a, MapUnSpawn b)
        {
            double dx = a.X - b.X, dz = a.Z - b.Z;
            return a.Kind == b.Kind && dx * dx + dz * dz < 50.0 * 50.0;
        }

        private static void AddSwitchesAndTransits(string mode, TarkovMapData md, Dictionary<string, object> map, Dictionary<string, string> en)
        {
            Dictionary<string, MapSwitch> switches = new Dictionary<string, MapSwitch>(StringComparer.OrdinalIgnoreCase);
            foreach (object raw in GetList(map, "switches"))
            {
                Dictionary<string, object> s = raw as Dictionary<string, object>;
                if (s == null || !s.ContainsKey("position") || !(s["position"] is Dictionary<string, object>)) continue;
                Dictionary<string, object> pos = (Dictionary<string, object>)s["position"];
                string name = ResolveEn(en, GetString(s, "name"), "");
                switches[name] = new MapSwitch { Name = name, X = GetDouble(pos, "x"), Y = GetDouble(pos, "y"), Z = GetDouble(pos, "z") };
            }
            foreach (MapExtractPoint ex in md.Extracts)
            {
                ex.Note = ExtractRules.NoteFor(mode, md.NormalizedName, ex.Name, ex.Faction);
                foreach (string name in ExtractRules.SwitchesFor(md.NormalizedName, ex.Name))
                {
                    MapSwitch sw;
                    if (switches.TryGetValue(name, out sw)) ex.Switches.Add(sw);
                }
            }

            foreach (object raw in GetList(map, "transits"))
            {
                Dictionary<string, object> t = raw as Dictionary<string, object>;
                if (t == null || !t.ContainsKey("position") || !(t["position"] is Dictionary<string, object>)) continue;
                Dictionary<string, object> pos = (Dictionary<string, object>)t["position"];
                md.Transits.Add(new MapExtractPoint
                {
                    Name = ResolveEn(en, GetString(t, "description"), "Transit"),
                    Faction = "transit",
                    X = GetDouble(pos, "x"),
                    Y = GetDouble(pos, "y"),
                    Z = GetDouble(pos, "z")
                });
            }
        }

        private static Dictionary<string, string> ReadLootNames(Dictionary<string, object> data, Dictionary<string, string> en)
        {
            Dictionary<string, string> names = new Dictionary<string, string>();
            if (!data.ContainsKey("lootContainers") || !(data["lootContainers"] is Dictionary<string, object>)) return names;
            foreach (KeyValuePair<string, object> kv in (Dictionary<string, object>)data["lootContainers"])
            {
                Dictionary<string, object> c = kv.Value as Dictionary<string, object>;
                if (c != null) names[kv.Key] = ResolveEn(en, GetString(c, "name"), GetString(c, "normalizedName"));
            }
            return names;
        }

        private static void AddLoot(TarkovMapData md, Dictionary<string, object> map, Dictionary<string, string> lootNames)
        {
            // Several container IDs share one name, such as the four sizes of weapon box
            Dictionary<string, MapLootGroup> groups = new Dictionary<string, MapLootGroup>(StringComparer.OrdinalIgnoreCase);
            foreach (string listName in new string[] { "lootContainers", "lootLoose" })
            {
                foreach (object raw in GetList(map, listName))
                {
                    Dictionary<string, object> c = raw as Dictionary<string, object>;
                    if (c == null || !c.ContainsKey("position") || !(c["position"] is Dictionary<string, object>)) continue;
                    string name;
                    if (listName == "lootLoose") name = "Loose loot";
                    else if (!lootNames.TryGetValue(GetString(c, "lootContainer"), out name) || string.IsNullOrEmpty(name)) continue;
                    MapLootGroup g;
                    if (!groups.TryGetValue(name, out g))
                    {
                        groups[name] = g = new MapLootGroup { Name = name };
                        md.Loot.Add(g);
                    }
                    Dictionary<string, object> pos = (Dictionary<string, object>)c["position"];
                    LootPlace at = new LootPlace { X = GetDouble(pos, "x"), Y = GetDouble(pos, "y"), Z = GetDouble(pos, "z") };
                    at.Floor = MapFloors.At(md.NormalizedName, at.X, at.Y, at.Z);
                    g.Points.Add(at);
                }
            }
            md.Loot.Sort(delegate(MapLootGroup a, MapLootGroup b) { return string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase); });
        }

        private static void AddKeys(TarkovMapData md, Dictionary<string, object> map, Dictionary<string, string> itemsEn)
        {
            if (!map.ContainsKey("locks") || !(map["locks"] is ArrayList)) return;
            Dictionary<string, MapKey> byId = new Dictionary<string, MapKey>();
            foreach (object raw in (ArrayList)map["locks"])
            {
                Dictionary<string, object> lk = raw as Dictionary<string, object>;
                if (lk == null || !lk.ContainsKey("position") || !(lk["position"] is Dictionary<string, object>)) continue;
                string id = GetString(lk, "key");
                string name = ResolveEn(itemsEn, id + " Name", "");
                if (string.IsNullOrEmpty(id) || string.IsNullOrEmpty(name)) continue;

                MapKey key;
                if (!byId.TryGetValue(id, out key))
                {
                    key = new MapKey
                    {
                        Id = id,
                        Name = name,
                        ShortName = ResolveEn(itemsEn, id + " ShortName", name),
                        Description = ResolveEn(itemsEn, id + " Description", "")
                    };
                    byId[id] = key;
                    md.Keys.Add(key);
                }
                Dictionary<string, object> pos = (Dictionary<string, object>)lk["position"];
                key.Locks.Add(new MapLock
                {
                    IsTrunk = GetString(lk, "lockType") == "trunk",
                    X = GetDouble(pos, "x"),
                    Y = GetDouble(pos, "y"),
                    Z = GetDouble(pos, "z")
                });
            }
        }

        private static void AttachQuestsToKeys(string tasksJson, string tasksEnJson, List<TarkovMapData> maps, Dictionary<string, string> itemsEn)
        {
            Dictionary<string, List<MapKey>> keys = new Dictionary<string, List<MapKey>>();
            foreach (TarkovMapData md in maps)
            {
                foreach (MapKey k in md.Keys)
                {
                    if (!keys.ContainsKey(k.Id)) keys[k.Id] = new List<MapKey>();
                    keys[k.Id].Add(k);
                }
            }

            Dictionary<string, string> ten = ParseStringTable(tasksEnJson);
            Dictionary<string, object> root = Json.ParseObject(tasksJson);
            Dictionary<string, object> tasks = (Dictionary<string, object>)((Dictionary<string, object>)root["data"])["tasks"];
            Dictionary<string, QuestInfo> quests = new Dictionary<string, QuestInfo>();
            foreach (TarkovMapData md in maps) md.Quests = quests;
            foreach (KeyValuePair<string, object> kv in tasks)
            {
                Dictionary<string, object> task = kv.Value as Dictionary<string, object>;
                if (task == null) continue;
                string name = ResolveEn(ten, GetString(task, "name"), "");
                if (string.IsNullOrEmpty(name)) continue;

                QuestInfo quest = new QuestInfo { Id = kv.Key, Name = name };
                quests[kv.Key] = quest;
                quest.Trader = TarkovApiService.TraderName(GetString(task, "trader"));
                quest.Side = GetString(task, "factionName") == "Any" ? "" : GetString(task, "factionName");
                quest.MinLevel = (int)GetDouble(task, "minPlayerLevel");
                AddItemNeeds(quest, task, ten, itemsEn);
                foreach (object reqRaw in GetList(task, "taskRequirements"))
                {
                    Dictionary<string, object> req = reqRaw as Dictionary<string, object>;
                    if (req == null) continue;
                    ArrayList status = GetList(req, "status");
                    if (status.Count == 1 && "complete".Equals(status[0])) quest.NeedsDone.Add(GetString(req, "task"));
                }

                HashSet<string> opens = new HashSet<string>(), handIn = new HashSet<string>();
                foreach (object needed in GetList(task, "neededKeys"))
                {
                    Dictionary<string, object> group = needed as Dictionary<string, object>;
                    if (group != null) CollectIds(GetList(group, "keys"), opens);
                }
                foreach (object objRaw in GetList(task, "objectives"))
                {
                    Dictionary<string, object> obj = objRaw as Dictionary<string, object>;
                    if (obj == null) continue;
                    CollectIds(GetList(obj, "requiredKeys"), opens);
                    // Longer lists mean "any item of this kind", which does not make one key a quest key
                    ArrayList items = GetList(obj, "items");
                    if (items.Count <= 3) CollectIds(items, handIn);
                }

                foreach (string id in opens)
                {
                    if (keys.ContainsKey(id)) foreach (MapKey k in keys[id]) k.OpensForQuests.Add(quest);
                }
                foreach (string id in handIn)
                {
                    if (!opens.Contains(id) && keys.ContainsKey(id)) foreach (MapKey k in keys[id]) k.HandInQuests.Add(quest);
                }
            }
        }

        private static void AddItemNeeds(QuestInfo quest, Dictionary<string, object> task, Dictionary<string, string> ten, Dictionary<string, string> itemsEn)
        {
            List<QuestItemNeed> finds = new List<QuestItemNeed>();
            foreach (object raw in GetList(task, "objectives"))
            {
                Dictionary<string, object> obj = raw as Dictionary<string, object>;
                if (obj == null) continue;
                string type = GetString(obj, "type");
                // Not sellItem: those accept thousands of different items
                string kind = type == "giveItem" ? "hand" : type == "plantItem" ? "place" : type == "findItem" ? "find" : null;
                HashSet<string> ids = new HashSet<string>();
                CollectIds(GetList(obj, "items"), ids);
                if (kind == null || ids.Count == 0) continue;
                (kind == "find" ? finds : quest.Items).Add(new QuestItemNeed
                {
                    Id = GetString(obj, "id"),
                    Kind = kind,
                    ItemIds = new List<string>(ids),
                    Text = ResolveEn(ten, GetString(obj, "description"), ""),
                    Count = Math.Max(1, (int)GetDouble(obj, "count")),
                    FoundInRaid = "True".Equals(GetString(obj, "foundInRaid"), StringComparison.OrdinalIgnoreCase),
                    Optional = IsOptional(obj)
                });
            }
            // "Find 3" and "Hand over 3" are the same three items
            foreach (QuestItemNeed find in finds)
            {
                QuestItemNeed same = quest.Items.Find(delegate(QuestItemNeed n) { return n.Kind != "find" && n.ItemIds.Exists(find.ItemIds.Contains); });
                if (same == null)
                {
                    quest.Items.Add(find);
                    continue;
                }
                same.FoundInRaid |= find.FoundInRaid;
                // The hand-over text is often only "Hand over the items"
                if (same.IsAnyOfKind && find.Text.Length > 0) same.Text = find.Text;
            }

            List<List<string>> keyGroups = new List<List<string>>();
            HashSet<string> known = new HashSet<string>();
            foreach (object raw in GetList(task, "objectives"))
            {
                Dictionary<string, object> obj = raw as Dictionary<string, object>;
                if (obj != null) foreach (object group in GetList(obj, "requiredKeys")) AddKeyGroup(group, keyGroups, known);
            }
            foreach (object raw in GetList(task, "neededKeys"))
            {
                Dictionary<string, object> group = raw as Dictionary<string, object>;
                if (group != null) AddKeyGroup(GetList(group, "keys"), keyGroups, known);
            }
            foreach (List<string> ids in keyGroups)
            {
                quest.Items.Add(new QuestItemNeed { Id = quest.Id + "/key/" + ids[0], Kind = "key", ItemIds = ids, Count = 1, Text = "" });
            }

            foreach (QuestItemNeed n in quest.Items)
            {
                if (n.IsAnyOfKind) continue;
                List<string> names = new List<string>();
                foreach (string id in n.ItemIds)
                {
                    string name = ResolveEn(itemsEn, id + " Name", "");
                    if (name.Length > 0 && !names.Contains(name)) names.Add(name);
                }
                if (names.Count > 0) n.Text = string.Join(" or ", names);
            }
        }

        private static void AddKeyGroup(object group, List<List<string>> groups, HashSet<string> known)
        {
            HashSet<string> ids = new HashSet<string>();
            CollectIds(group is ArrayList ? (ArrayList)group : new ArrayList { group }, ids);
            ids.ExceptWith(known);
            if (ids.Count == 0) return;
            known.UnionWith(ids);
            groups.Add(new List<string>(ids));
        }

        private static ArrayList GetList(Dictionary<string, object> dict, string key)
        {
            object v;
            return dict.TryGetValue(key, out v) && v is ArrayList ? (ArrayList)v : new ArrayList();
        }

        // Alternatives are nested one level deeper: [["key1", "key2"]]
        private static void CollectIds(ArrayList list, HashSet<string> output)
        {
            foreach (object o in list)
            {
                if (o is ArrayList) CollectIds((ArrayList)o, output);
                else if (o is string) output.Add((string)o);
            }
        }

        private static void AttachTasksToMaps(string tasksJson, string tasksEnJson, Dictionary<string, TarkovMapData> mapById, Dictionary<string, string> itemsEn)
        {
            Dictionary<string, string> ten = ParseStringTable(tasksEnJson);
            Dictionary<string, object> root = Json.ParseObject(tasksJson);
            if (root == null || !root.ContainsKey("data") || !(root["data"] is Dictionary<string, object>)) return;
            Dictionary<string, object> data = (Dictionary<string, object>)root["data"];

            // Build questItem ID -> English name lookup
            Dictionary<string, string> questItemNames = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            if (data.ContainsKey("questItems") && data["questItems"] is Dictionary<string, object>)
            {
                foreach (KeyValuePair<string, object> kv in (Dictionary<string, object>)data["questItems"])
                {
                    Dictionary<string, object> qi = kv.Value as Dictionary<string, object>;
                    if (qi == null) continue;
                    string qNameKey = GetString(qi, "name");
                    questItemNames[kv.Key] = ResolveEn(ten, qNameKey, qNameKey);
                }
            }

            if (!data.ContainsKey("tasks") || !(data["tasks"] is Dictionary<string, object>)) return;
            Dictionary<string, object> tasksDict = (Dictionary<string, object>)data["tasks"];

            List<MapTaskSpot> anyMap = new List<MapTaskSpot>();
            foreach (TarkovMapData m in mapById.Values) m.AnyMapTasks = anyMap;
            Dictionary<string, HashSet<string>> dedupPerMap = new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase);

            foreach (KeyValuePair<string, object> kv in tasksDict)
            {
                Dictionary<string, object> task = kv.Value as Dictionary<string, object>;
                if (task == null) continue;
                string taskName = ResolveEn(ten, GetString(task, "name"), "");
                if (string.IsNullOrEmpty(taskName)) continue;
                if (!task.ContainsKey("objectives") || !(task["objectives"] is ArrayList)) continue;
                AddExtractSpots(task, kv.Key, taskName, ten, mapById, itemsEn);

                foreach (object objRaw in (ArrayList)task["objectives"])
                {
                    Dictionary<string, object> obj = objRaw as Dictionary<string, object>;
                    if (obj == null) continue;

                    string objType = GetString(obj, "type");
                    bool optional = IsOptional(obj);
                    string desc = ResolveEn(ten, GetString(obj, "description"), "");
                    string qItemId = GetString(obj, "questItem");
                    string qItemName = "";
                    if (!string.IsNullOrEmpty(qItemId))
                    {
                        questItemNames.TryGetValue(qItemId, out qItemName);
                    }

                    List<string> needs = NeedsOf(obj, itemsEn, qItemName);
                    string kind = "visit";
                    if (string.Equals(objType, "findQuestItem", StringComparison.OrdinalIgnoreCase) || !string.IsNullOrEmpty(qItemName))
                        kind = "quest_item";
                    else if (string.Equals(objType, "plantItem", StringComparison.OrdinalIgnoreCase) ||
                             string.Equals(objType, "plantQuestItem", StringComparison.OrdinalIgnoreCase) ||
                             string.Equals(objType, "mark", StringComparison.OrdinalIgnoreCase))
                        kind = "plant_mark";

                    // A) Possible quest item spawn locations
                    if (obj.ContainsKey("possibleLocations") && obj["possibleLocations"] is ArrayList)
                    {
                        foreach (object locRaw in (ArrayList)obj["possibleLocations"])
                        {
                            Dictionary<string, object> loc = locRaw as Dictionary<string, object>;
                            if (loc == null) continue;
                            string mapId = GetString(loc, "map");
                            TarkovMapData targetMap;
                            if (!mapById.TryGetValue(mapId, out targetMap)) continue;
                            if (!loc.ContainsKey("positions") || !(loc["positions"] is ArrayList)) continue;
                            ArrayList positions = (ArrayList)loc["positions"];
                            if (positions.Count == 0) continue;

                            // Compute centroid + bounding polygon if multiple spawn spots in same room/building
                            double sumX = 0, sumY = 0, sumZ = 0;
                            double minX = double.MaxValue, maxX = double.MinValue, minZ = double.MaxValue, maxZ = double.MinValue;
                            int cnt = 0;
                            foreach (object pRaw in positions)
                            {
                                Dictionary<string, object> p = pRaw as Dictionary<string, object>;
                                if (p == null) continue;
                                double px = GetDouble(p, "x"), py = GetDouble(p, "y"), pz = GetDouble(p, "z");
                                sumX += px; sumY += py; sumZ += pz;
                                if (px < minX) minX = px; if (px > maxX) maxX = px;
                                if (pz < minZ) minZ = pz; if (pz > maxZ) maxZ = pz;
                                cnt++;
                            }
                            if (cnt == 0) continue;

                            double cx = sumX / cnt, cy = sumY / cnt, cz = sumZ / cnt;
                            if (!AddDedupKey(dedupPerMap, targetMap.NormalizedName, taskName, desc, cx, cz)) continue;

                            MapTaskSpot spot = new MapTaskSpot
                            {
                                QuestId = kv.Key,
                                TaskName = taskName,
                                ObjectiveText = desc,
                                QuestItemName = qItemName ?? "",
                                Optional = optional,
                                Needs = needs,
                                Kind = "quest_item",
                                X = cx,
                                Y = cy,
                                Z = cz
                            };
                            // Give quest item building spots a visible room footprint pad (>= 6m)
                            double halfW = Math.Max(4.5, (maxX - minX) * 0.5 + 3.0);
                            double halfH = Math.Max(4.5, (maxZ - minZ) * 0.5 + 3.0);
                            spot.Outline.Add(new WorldPoint2D(cx - halfW, cz - halfH));
                            spot.Outline.Add(new WorldPoint2D(cx + halfW, cz - halfH));
                            spot.Outline.Add(new WorldPoint2D(cx + halfW, cz + halfH));
                            spot.Outline.Add(new WorldPoint2D(cx - halfW, cz + halfH));

                            targetMap.Tasks.Add(spot);
                        }
                    }

                    // B) Task building / area zones with exact building outlines
                    if (obj.ContainsKey("zones") && obj["zones"] is ArrayList)
                    {
                        foreach (object zRaw in (ArrayList)obj["zones"])
                        {
                            Dictionary<string, object> z = zRaw as Dictionary<string, object>;
                            if (z == null) continue;
                            string mapId = GetString(z, "map");
                            TarkovMapData targetMap;
                            if (!mapById.TryGetValue(mapId, out targetMap)) continue;
                            if (!z.ContainsKey("position") || !(z["position"] is Dictionary<string, object>)) continue;

                            Dictionary<string, object> pos = (Dictionary<string, object>)z["position"];
                            double cx = GetDouble(pos, "x");
                            double cy = GetDouble(pos, "y");
                            double cz = GetDouble(pos, "z");

                            if (!AddDedupKey(dedupPerMap, targetMap.NormalizedName, taskName, desc, cx, cz)) continue;

                            MapTaskSpot spot = new MapTaskSpot
                            {
                                QuestId = kv.Key,
                                TaskName = taskName,
                                ObjectiveText = desc,
                                QuestItemName = qItemName ?? "",
                                Optional = optional,
                                Needs = needs,
                                Kind = kind,
                                X = cx,
                                Y = cy,
                                Z = cz
                            };

                            if (z.ContainsKey("outline") && z["outline"] is ArrayList)
                            {
                                foreach (object oRaw in (ArrayList)z["outline"])
                                {
                                    Dictionary<string, object> op = oRaw as Dictionary<string, object>;
                                    if (op != null) spot.Outline.Add(new WorldPoint2D(GetDouble(op, "x"), GetDouble(op, "z")));
                                }
                            }
                            if (spot.Outline.Count < 3)
                            {
                                spot.Outline.Add(new WorldPoint2D(cx - 4.5, cz - 4.5));
                                spot.Outline.Add(new WorldPoint2D(cx + 4.5, cz - 4.5));
                                spot.Outline.Add(new WorldPoint2D(cx + 4.5, cz + 4.5));
                                spot.Outline.Add(new WorldPoint2D(cx - 4.5, cz + 4.5));
                            }

                            targetMap.Tasks.Add(spot);
                        }
                    }
                }
                AddTasksWithoutPlace(task, kv.Key, taskName, ten, mapById, anyMap);
                AddNeedsWithoutPlace(task, kv.Key, ten, mapById, anyMap, itemsEn);
            }
        }

        // What you must have with you for one step of a quest
        private static List<string> NeedsOf(Dictionary<string, object> obj, Dictionary<string, string> itemsEn, string questItem)
        {
            List<string> needs = new List<string>();
            string type = GetString(obj, "type");
            foreach (object group in GetList(obj, "requiredKeys")) AddNeed(needs, group is ArrayList ? (ArrayList)group : new ArrayList { group }, itemsEn, "a key", 1);
            string marker = GetString(obj, "markerItem");
            if (!string.IsNullOrEmpty(marker)) AddNeed(needs, new ArrayList { marker }, itemsEn, "a marker", 1);
            if (type == "plantItem") AddNeed(needs, GetList(obj, "items"), itemsEn, "an item to leave there", (int)GetDouble(obj, "count"));
            if (type == "plantQuestItem") needs.Add(string.IsNullOrEmpty(questItem) ? "a quest item" : questItem);
            if (type == "useItem") AddNeed(needs, GetList(obj, "useAny"), itemsEn, "an item to use there", 1);
            AddNeed(needs, GetList(obj, "usingWeapon"), itemsEn, "certain weapons", 1);
            if (GetList(obj, "wearing").Count > 0) needs.Add("certain gear");
            return needs;
        }

        private static void AddNeed(List<string> needs, ArrayList list, Dictionary<string, string> itemsEn, string otherwise, int count)
        {
            if (list.Count == 0) return;
            HashSet<string> ids = new HashSet<string>();
            CollectIds(list, ids);
            List<string> names = new List<string>();
            foreach (string id in ids)
            {
                string name = ResolveEn(itemsEn, id + " Name", "");
                if (name.Length > 0 && !names.Contains(name)) names.Add(name);
            }
            string text = names.Count == 0 || names.Count > 2 ? otherwise : (count > 1 ? count + "× " : "") + string.Join(" or ", names);
            if (!needs.Contains(text)) needs.Add(text);
        }

        // A line without a spot can hold several steps, and needs what each of them needs
        private static void AddNeedsWithoutPlace(Dictionary<string, object> task, string id, Dictionary<string, string> ten, Dictionary<string, TarkovMapData> mapById, List<MapTaskSpot> anyMap, Dictionary<string, string> itemsEn)
        {
            List<MapTaskSpot> spots = anyMap.FindAll(delegate(MapTaskSpot t) { return t.QuestId == id; });
            foreach (TarkovMapData map in new HashSet<TarkovMapData>(mapById.Values)) spots.AddRange(map.Tasks.FindAll(delegate(MapTaskSpot t) { return t.QuestId == id && t.NoPlace; }));
            foreach (MapTaskSpot spot in spots)
            {
                List<string> steps = new List<string>(spot.ObjectiveText.Split(new string[] { " · " }, StringSplitOptions.RemoveEmptyEntries));
                foreach (object raw in GetList(task, "objectives"))
                {
                    Dictionary<string, object> obj = raw as Dictionary<string, object>;
                    if (obj == null || IsOptional(obj) || !steps.Contains(ResolveEn(ten, GetString(obj, "description"), ""))) continue;
                    foreach (string need in NeedsOf(obj, itemsEn, "")) if (!spot.Needs.Contains(need)) spot.Needs.Add(need);
                }
            }
        }

        // "Use the paid vehicle extraction": the spot is that extract
        private static void AddExtractSpots(Dictionary<string, object> task, string id, string taskName, Dictionary<string, string> ten, Dictionary<string, TarkovMapData> mapById, Dictionary<string, string> itemsEn)
        {
            foreach (object raw in GetList(task, "objectives"))
            {
                Dictionary<string, object> obj = raw as Dictionary<string, object>;
                string exit = obj == null ? "" : GetString(obj, "exitName").Trim();
                if (exit.Length == 0) continue;
                foreach (TarkovMapData map in MapsOf(obj, mapById))
                {
                    MapExtractPoint ex = map.Extracts.Find(delegate(MapExtractPoint e) { return string.Equals(e.GameName, exit, StringComparison.OrdinalIgnoreCase); });
                    if (ex == null) continue;
                    List<string> needs = NeedsOf(obj, itemsEn, "");
                    if (!string.IsNullOrEmpty(ex.Note)) needs.Add(ex.Note);
                    map.Tasks.Add(new MapTaskSpot { QuestId = id, TaskName = taskName, ObjectiveText = ResolveEn(ten, GetString(obj, "description"), ""), QuestItemName = "", Kind = "extract", Optional = IsOptional(obj), Needs = needs, X = ex.X, Y = ex.Y, Z = ex.Z });
                }
            }
        }

        private static bool IsOptional(Dictionary<string, object> obj)
        {
            return "True".Equals(GetString(obj, "optional"), StringComparison.OrdinalIgnoreCase);
        }

        private static List<TarkovMapData> MapsOf(Dictionary<string, object> obj, Dictionary<string, TarkovMapData> mapById)
        {
            List<TarkovMapData> maps = new List<TarkovMapData>();
            foreach (object id in GetList(obj, "maps"))
            {
                TarkovMapData m;
                if (id is string && mapById.TryGetValue((string)id, out m) && !maps.Contains(m)) maps.Add(m);
            }
            return maps;
        }

        // One line for a quest on each map where it has something to do but no spot, such as "eliminate 5 Scavs on Customs"
        private static void AddTasksWithoutPlace(Dictionary<string, object> task, string id, string taskName, Dictionary<string, string> ten, Dictionary<string, TarkovMapData> mapById, List<MapTaskSpot> anyMap)
        {
            Dictionary<TarkovMapData, List<string>> texts = new Dictionary<TarkovMapData, List<string>>();
            Dictionary<TarkovMapData, List<string>> required = new Dictionary<TarkovMapData, List<string>>();
            List<string> all = new List<string>(), allRequired = new List<string>();
            foreach (object raw in GetList(task, "objectives"))
            {
                Dictionary<string, object> obj = raw as Dictionary<string, object>;
                if (obj == null) continue;
                string text = ResolveEn(ten, GetString(obj, "description"), "");
                bool optional = IsOptional(obj);
                if (text.Length > 0 && !all.Contains(text)) all.Add(text);
                if (text.Length > 0 && !optional && !allRequired.Contains(text)) allRequired.Add(text);
                foreach (TarkovMapData map in MapsOf(obj, mapById))
                {
                    if (!texts.ContainsKey(map)) texts[map] = new List<string>();
                    if (text.Length > 0 && !texts[map].Contains(text)) texts[map].Add(text);
                    if (text.Length == 0 || optional) continue;
                    if (!required.ContainsKey(map)) required[map] = new List<string>();
                    if (!required[map].Contains(text)) required[map].Add(text);
                }
            }
            TarkovMapData own;
            if (texts.Count == 0 && mapById.TryGetValue(GetString(task, "map"), out own)) texts[own] = all;

            // Where only optional steps have a spot, the steps that must be done get a line of their own: the optional ones can be hidden
            bool requiredPlaced = false;
            foreach (TarkovMapData map in mapById.Values) requiredPlaced |= map.Tasks.Exists(delegate(MapTaskSpot t) { return t.QuestId == id && !t.Optional; });
            foreach (TarkovMapData map in mapById.Values)
            {
                List<MapTaskSpot> spots = map.Tasks.FindAll(delegate(MapTaskSpot t) { return t.QuestId == id; });
                if (spots.Count == 0 || spots.Exists(delegate(MapTaskSpot t) { return !t.Optional; })) continue;
                List<string> must;
                if (!required.TryGetValue(map, out must)) must = requiredPlaced || required.Count > 0 ? null : allRequired;
                if (must == null || must.Count == 0) continue;
                map.Tasks.Add(new MapTaskSpot { QuestId = id, TaskName = taskName, ObjectiveText = string.Join(" · ", must), QuestItemName = "", Kind = "visit", NoPlace = true });
            }

            bool placed = false;
            foreach (TarkovMapData map in mapById.Values) placed |= map.Tasks.Exists(delegate(MapTaskSpot t) { return t.QuestId == id; });
            foreach (KeyValuePair<TarkovMapData, List<string>> kv in texts)
            {
                if (kv.Key.Tasks.Exists(delegate(MapTaskSpot t) { return t.QuestId == id; })) continue;
                kv.Key.Tasks.Add(new MapTaskSpot { QuestId = id, TaskName = taskName, ObjectiveText = string.Join(" · ", kv.Value), QuestItemName = "", Kind = "visit", NoPlace = true });
            }
            if (texts.Count == 0 && !placed) anyMap.Add(new MapTaskSpot { QuestId = id, TaskName = taskName, ObjectiveText = string.Join(" · ", all), QuestItemName = "", Kind = "visit", NoPlace = true });
        }

        private static bool AddDedupKey(Dictionary<string, HashSet<string>> dedupPerMap, string norm, string taskName, string desc, double cx, double cz)
        {
            HashSet<string> set;
            if (!dedupPerMap.TryGetValue(norm, out set))
            {
                set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                dedupPerMap[norm] = set;
            }
            string key = taskName + "|" + desc + "|" + Math.Round(cx / 8.0) + "|" + Math.Round(cz / 8.0);
            return set.Add(key);
        }

        // Bulletproof screenshot map resolver that prevents jumping to a different map when moving mid-raid!
        // Because Tarkov maps share overlapping (X, Z) coordinates around (-300..300, -300..250):
        //  1) If the user is already on a map (locked via EFT log, manual click, or earlier spawn pin in this raid)
        //     AND the new (X, Z) is inside that map's real bounds -> ALWAYS stay on the current map!
        //  2) Only auto-detect across all maps when starting a new raid, unlocked & out-of-bounds, or no active map.
        public static TarkovMapData ResolveMapForScreenshot(
            List<TarkovMapData> maps,
            TarkovMapData currentMap,
            bool mapLocked,
            DateTime? lastPinUtc,
            double x,
            double y,
            double z,
            out bool switchedMap,
            out string detectReason)
        {
            switchedMap = false;
            detectReason = "LOCKED";
            if (maps == null || maps.Count == 0) return currentMap;

            bool withinCurrentBounds = false;
            if (currentMap != null)
            {
                MapVisualMeta curMeta = MapImageService.GetMeta(currentMap.NormalizedName);
                withinCurrentBounds = (curMeta == null) || curMeta.ContainsWorldPoint(x, z, 30.0);
            }

            // RULE 1: If locked onto current map (from EFT log, manual click, or raid start) and inside its bounds -> NEVER switch!
            if (currentMap != null && mapLocked && withinCurrentBounds)
            {
                detectReason = "MAP LOCKED";
                return currentMap;
            }

            // RULE 2: Even if unlocked, if we already pinned on this map within the last 35 minutes (same raid!)
            // and the new position is still inside this map's bounds -> stay on the current map!
            if (currentMap != null && withinCurrentBounds && lastPinUtc.HasValue && (DateTime.UtcNow - lastPinUtc.Value).TotalMinutes <= 35.0)
            {
                detectReason = "SAME RAID";
                return currentMap;
            }

            // RULE 3: Fresh raid or moved outside current map bounds -> auto-detect across all maps
            TarkovMapData bestSpawnMap = null;
            double bestSpawnDist = double.MaxValue;
            foreach (TarkovMapData m in maps)
            {
                MapVisualMeta meta = MapImageService.GetMeta(m.NormalizedName);
                if (meta != null && !meta.ContainsWorldPoint(x, z, 25.0)) continue;

                foreach (MapSpawnPoint sp in m.PmcSpawns)
                {
                    double dx = x - sp.X;
                    double dy = (y - sp.Y) * 2.5; // Strong elevation weight separates maps with overlapping X/Z!
                    double dz = z - sp.Z;
                    double dist = Math.Sqrt(dx * dx + dy * dy + dz * dz);
                    if (dist < bestSpawnDist)
                    {
                        bestSpawnDist = dist;
                        bestSpawnMap = m;
                    }
                }
            }

            if (bestSpawnMap != null && bestSpawnDist <= 45.0)
            {
                switchedMap = (currentMap == null || !string.Equals(bestSpawnMap.NormalizedName, currentMap.NormalizedName, StringComparison.OrdinalIgnoreCase));
                detectReason = "AUTO-DETECTED";
                return bestSpawnMap;
            }

            // If we are inside currentMap's bounds and didn't hit an unmistakable spawn on another map, keep currentMap!
            if (currentMap != null && withinCurrentBounds)
            {
                detectReason = "CURRENT MAP";
                return currentMap;
            }

            // Fallback: check which map bounds contain (X, Z) and pick closest landmark
            List<TarkovMapData> bounded = new List<TarkovMapData>();
            foreach (TarkovMapData m in maps)
            {
                MapVisualMeta meta = MapImageService.GetMeta(m.NormalizedName);
                if (meta != null && meta.ContainsWorldPoint(x, z, 25.0)) bounded.Add(m);
            }
            if (bounded.Count == 1)
            {
                switchedMap = (currentMap == null || !string.Equals(bounded[0].NormalizedName, currentMap.NormalizedName, StringComparison.OrdinalIgnoreCase));
                detectReason = "BOUNDS MATCH";
                return bounded[0];
            }

            TarkovMapData bestLandmarkMap = null;
            double bestLandmarkDist = double.MaxValue;
            foreach (TarkovMapData m in bounded)
            {
                double minD = double.MaxValue;
                foreach (MapSpawnPoint sp in m.PmcSpawns)
                {
                    double dx = x - sp.X, dy = (y - sp.Y) * 2.5, dz = z - sp.Z;
                    double d = Math.Sqrt(dx * dx + dy * dy + dz * dz);
                    if (d < minD) minD = d;
                }
                foreach (MapExtractPoint ex in m.Extracts)
                {
                    double dx = x - ex.X, dy = (y - ex.Y) * 2.5, dz = z - ex.Z;
                    double d = Math.Sqrt(dx * dx + dy * dy + dz * dz);
                    if (d < minD) minD = d;
                }
                if (minD < bestLandmarkDist)
                {
                    bestLandmarkDist = minD;
                    bestLandmarkMap = m;
                }
            }

            if (bestLandmarkMap != null && bestLandmarkDist <= 280.0)
            {
                switchedMap = (currentMap == null || !string.Equals(bestLandmarkMap.NormalizedName, currentMap.NormalizedName, StringComparison.OrdinalIgnoreCase));
                detectReason = "AUTO-DETECTED";
                return bestLandmarkMap;
            }

            detectReason = "MANUAL MAP";
            return currentMap;
        }

        public static string CleanZoneName(string zone)
        {
            if (string.IsNullOrEmpty(zone)) return "";
            string s = zone.Trim();
            Guid g;
            if (Guid.TryParse(s, out g)) return "";
            if (s.StartsWith("Zone", StringComparison.OrdinalIgnoreCase) && s.Length > 4)
            {
                s = s.Substring(4);
            }
            StringBuilder sb = new StringBuilder(s.Length + 6);
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (c == '_') { sb.Append(' '); continue; }
                if (i > 0 && char.IsUpper(c) && char.IsLower(s[i - 1])) sb.Append(' ');
                sb.Append(c);
            }
            return sb.ToString().Trim();
        }

        private static Dictionary<string, string> ParseStringTable(string json)
        {
            Dictionary<string, string> en = new Dictionary<string, string>(StringComparer.Ordinal);
            if (string.IsNullOrEmpty(json)) return en;
            Dictionary<string, object> root = Json.ParseObject(json);
            if (root != null && root.ContainsKey("data") && root["data"] is Dictionary<string, object>)
            {
                foreach (KeyValuePair<string, object> kv in (Dictionary<string, object>)root["data"])
                {
                    if (kv.Value != null) en[kv.Key] = kv.Value.ToString();
                }
            }
            return en;
        }

        private static string ResolveEn(Dictionary<string, string> en, string key, string fallback)
        {
            if (!string.IsNullOrEmpty(key))
            {
                string v;
                if (en.TryGetValue(key, out v) && !string.IsNullOrEmpty(v)) return v;
            }
            return fallback ?? "";
        }

        private static string GetString(Dictionary<string, object> dict, string key)
        {
            if (dict == null || !dict.ContainsKey(key) || dict[key] == null) return "";
            return dict[key].ToString();
        }

        private static double GetDouble(Dictionary<string, object> dict, string key)
        {
            if (dict == null || !dict.ContainsKey(key) || dict[key] == null) return 0;
            double d;
            if (double.TryParse(dict[key].ToString(), NumberStyles.Any, CultureInfo.InvariantCulture, out d)) return d;
            return 0;
        }
    }
}
