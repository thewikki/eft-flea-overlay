using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading.Tasks;

namespace TarkovOverlay
{
    public class CatalogRefreshResult
    {
        public bool Changed;
        public List<FleaItemResult> Items;
    }

    public static class TarkovApiService
    {
        private const string UsdItemId = "5696686a4bdc2da3298b456a";
        private const string EurItemId = "569668774bdc2da2298b4568";
        private const string MechanicTraderId = "5a7c2eca46aef81a7ca2145d";

        private class CatalogCache
        {
            public DateTime LoadedUtc;
            public DateTime LastCheckUtc;
            public string ItemsETag;
            public Dictionary<string, string> Translations;
            public List<FleaItemResult> Items;
            public double UsdToRub = 168.0;
            public double EurToRub = 185.0;
        }

        private static readonly Dictionary<string, CatalogCache> _catalogs = new Dictionary<string, CatalogCache>();
        private static readonly Dictionary<string, Task<CatalogRefreshResult>> _inFlight = new Dictionary<string, Task<CatalogRefreshResult>>();
        private static readonly object _lock = new object();

        // All 9 Tarkov traders + fallback map
        private static readonly Dictionary<string, string> TraderNames = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "54cb50c76803fa8b248b4571", "Prapor" },
            { "54cb57776803fa99248b456e", "Therapist" },
            { "579dc571d53a0658a154fbec", "Fence" },
            { "58330581ace78e27b8b10cee", "Skier" },
            { "5935c25fb3acc3127c3d8cd9", "Peacekeeper" },
            { "5a7c2eca46aef81a7ca2145d", "Mechanic" },
            { "5ac3b934156ae10c4430e83c", "Ragman" },
            { "5c0647fdd443bc2504c2d371", "Jaeger" },
            { "6617beeaa9cfa777ca915b7c", "Ref" },
            { "638f541a29ffd1183d187f57", "Lightkeeper" },
            { "656f0f98d80a697f855d34b1", "BTR Driver" }
        };

        public static string TraderName(string id)
        {
            string name;
            return id != null && TraderNames.TryGetValue(id, out name) ? name : "";
        }

        public static double GetUsdToRubRate(string gameMode)
        {
            string mode = NormalizeMode(gameMode);
            lock (_lock)
            {
                CatalogCache cached;
                if (_catalogs.TryGetValue(mode, out cached) && cached.UsdToRub > 10.0)
                {
                    return cached.UsdToRub;
                }
            }
            return 168.0;
        }

        public static double GetEurToRubRate(string gameMode)
        {
            string mode = NormalizeMode(gameMode);
            lock (_lock)
            {
                CatalogCache cached;
                if (_catalogs.TryGetValue(mode, out cached) && cached.EurToRub > 10.0)
                {
                    return cached.EurToRub;
                }
            }
            return 185.0;
        }

        public static async Task<List<FleaItemResult>> EnsureCatalogLoadedAsync(string gameMode, bool forceRefresh)
        {
            CatalogRefreshResult res = await RefreshIfChangedAsync(gameMode, forceRefresh, 0.0);
            return res.Items;
        }

        // Fast conditional refresh using HTTP ETag (If-None-Match):
        // - Returns 304 Not Modified (0 bytes, ~80ms) if json.tarkov.dev has no newer scan yet
        // - Downloads & parses ONLY when json.tarkov.dev publishes newer Flea/Trader prices (reusing cached items_en)
        public static Task<CatalogRefreshResult> RefreshIfChangedAsync(string gameMode, bool forceDownload, double minCheckCooldownSeconds)
        {
            string mode = NormalizeMode(gameMode);

            lock (_lock)
            {
                CatalogCache cached;
                bool hasCache = _catalogs.TryGetValue(mode, out cached) && cached.Items != null && cached.Items.Count > 0;

                if (hasCache && !forceDownload && minCheckCooldownSeconds > 0.0)
                {
                    if ((DateTime.UtcNow - cached.LastCheckUtc).TotalSeconds < minCheckCooldownSeconds)
                    {
                        return Task.FromResult(new CatalogRefreshResult { Changed = false, Items = cached.Items });
                    }
                }

                Task<CatalogRefreshResult> existingTask;
                if (_inFlight.TryGetValue(mode, out existingTask))
                {
                    return existingTask;
                }

                string existingEtag = (hasCache && !forceDownload) ? cached.ItemsETag : null;
                Dictionary<string, string> existingTranslations = hasCache ? cached.Translations : null;
                List<FleaItemResult> existingItems = hasCache ? cached.Items : null;

                Task<CatalogRefreshResult> fetchTask = Task.Run(delegate
                {
                    try
                    {
                        string newEtag;
                        double usdRate;
                        double eurRate;
                        Dictionary<string, string> translations;
                        List<FleaItemResult> loaded;
                        try
                        {
                            loaded = FetchCatalogIfModified(
                                mode,
                                existingEtag,
                                existingTranslations,
                                out newEtag,
                                out usdRate,
                                out eurRate,
                                out translations);
                        }
                        catch (Exception)
                        {
                            if (existingItems == null) throw;
                            // Keep the prices that were loaded before, and do not ask again right away
                            lock (_lock) _catalogs[mode].LastCheckUtc = DateTime.UtcNow;
                            return new CatalogRefreshResult { Changed = false, Items = existingItems };
                        }

                        lock (_lock)
                        {
                            CatalogCache entry;
                            if (!_catalogs.TryGetValue(mode, out entry))
                            {
                                entry = new CatalogCache();
                                _catalogs[mode] = entry;
                            }
                            entry.LastCheckUtc = DateTime.UtcNow;

                            if (loaded == null)
                            {
                                // 304 Not Modified — keep existing catalog intact
                                return new CatalogRefreshResult { Changed = false, Items = existingItems };
                            }

                            entry.LoadedUtc = DateTime.UtcNow;
                            entry.ItemsETag = newEtag;
                            entry.Translations = translations;
                            entry.Items = loaded;
                            entry.UsdToRub = usdRate;
                            entry.EurToRub = eurRate;
                            return new CatalogRefreshResult { Changed = true, Items = loaded };
                        }
                    }
                    finally
                    {
                        lock (_lock)
                        {
                            _inFlight.Remove(mode);
                        }
                    }
                });

                _inFlight[mode] = fetchTask;
                return fetchTask;
            }
        }

        private static List<FleaItemResult> FetchCatalogIfModified(
            string mode,
            string ifNoneMatchEtag,
            Dictionary<string, string> cachedTranslations,
            out string responseEtag,
            out double usdToRub,
            out double eurToRub,
            out Dictionary<string, string> translations)
        {
            responseEtag = ifNoneMatchEtag;
            usdToRub = 168.0;
            eurToRub = 185.0;
            translations = cachedTranslations;



            Task<string> enTask = null;
            if (translations == null || translations.Count == 0)
            {
                enTask = Task.Run(delegate { return Http.GetData(mode, "items_en"); });
            }

            string newEtag;
            bool notModified;
            string itemsJson = Http.GetDataIfChanged(mode, "items", ifNoneMatchEtag, out newEtag, out notModified);
            if (notModified)
            {
                return null;
            }
            if (!string.IsNullOrEmpty(newEtag))
            {
                responseEtag = newEtag;
            }


            if (enTask != null)
            {
                string enJson = enTask.GetAwaiter().GetResult();
                translations = new Dictionary<string, string>(StringComparer.Ordinal);
                Dictionary<string, object> enRoot = Json.ParseObject(enJson);
                if (enRoot != null && enRoot.ContainsKey("data") && enRoot["data"] is Dictionary<string, object>)
                {
                    Dictionary<string, object> enData = (Dictionary<string, object>)enRoot["data"];
                    foreach (KeyValuePair<string, object> kv in enData)
                    {
                        if (kv.Value != null)
                        {
                            translations[kv.Key] = kv.Value.ToString();
                        }
                    }
                }
            }
            if (translations == null) translations = new Dictionary<string, string>(StringComparer.Ordinal);

            List<FleaItemResult> results = new List<FleaItemResult>(5000);
            Dictionary<string, object> root = Json.ParseObject(itemsJson);
            if (root == null || !root.ContainsKey("data") || !(root["data"] is Dictionary<string, object>))
            {
                return results;
            }

            Dictionary<string, object> data = (Dictionary<string, object>)root["data"];
            if (!data.ContainsKey("items") || !(data["items"] is Dictionary<string, object>))
            {
                return results;
            }

            Dictionary<string, object> itemsMap = (Dictionary<string, object>)data["items"];

            double parsedUsd = ExtractCurrencyBuyRate(itemsMap, UsdItemId);
            if (parsedUsd > 10.0) usdToRub = parsedUsd;
            double parsedEur = ExtractCurrencyBuyRate(itemsMap, EurItemId);
            if (parsedEur > 10.0) eurToRub = parsedEur;

            double offerFeeRate = 0.05;
            double requirementFeeRate = 0.05;
            Dictionary<string, object> fleaMarket = data.ContainsKey("fleaMarket") ? data["fleaMarket"] as Dictionary<string, object> : null;
            if (fleaMarket != null)
            {
                offerFeeRate = GetRate(fleaMarket, "sellOfferFeeRate", offerFeeRate);
                requirementFeeRate = GetRate(fleaMarket, "sellRequirementFeeRate", requirementFeeRate);
            }
            // The flea market of the PvP season only takes euros
            ArrayList currencies = fleaMarket != null && fleaMarket.ContainsKey("allowedCurrencies") ? fleaMarket["allowedCurrencies"] as ArrayList : null;
            bool euros = currencies != null && currencies.Count == 1 && Convert.ToString(currencies[0]) == "EUR";

            Dictionary<string, FleaItemResult> byId = new Dictionary<string, FleaItemResult>(StringComparer.OrdinalIgnoreCase);

            foreach (KeyValuePair<string, object> kv in itemsMap)
            {
                Dictionary<string, object> item = kv.Value as Dictionary<string, object>;
                if (item == null) continue;

                string itemId = GetString(item, "id");
                if (string.IsNullOrEmpty(itemId)) itemId = kv.Key;

                string nameKey = GetString(item, "name");
                string shortKey = GetString(item, "shortName");
                string resolvedName = ResolveTranslation(translations, nameKey, GetString(item, "normalizedName"));
                string resolvedShort = ResolveTranslation(translations, shortKey, resolvedName);
                if (string.IsNullOrEmpty(resolvedName)) continue;

                FleaItemResult r = new FleaItemResult();
                r.Id = itemId;
                r.Name = resolvedName;
                r.ShortName = resolvedShort;
                r.LastLowPrice = GetInt(item, "lastLowPrice");
                r.Low24hPrice = GetInt(item, "low24hPrice");
                r.Avg24hPrice = GetInt(item, "avg24hPrice");
                r.BasePrice = GetInt(item, "basePrice");
                r.LastOfferCount = GetInt(item, "lastOfferCount");
                if (euros) ReadEuroPrice(item, r, eurToRub);
                r.LastScanUtc = ParseUtcDate(GetString(item, "lastScan"));
                r.Width = Math.Max(1, GetInt(item, "width"));
                r.Height = Math.Max(1, GetInt(item, "height"));
                r.StackMax = GetInt(item, "stackMaxSize");

                if (item.ContainsKey("types") && item["types"] is ArrayList)
                {
                    ArrayList types = (ArrayList)item["types"];
                    foreach (object t in types)
                    {
                        if (t == null) continue;
                        string ts = t.ToString();
                        if (ts == "container") ReadGrid(item, r);
                        if (string.Equals(ts, "noFlea", StringComparison.OrdinalIgnoreCase)) r.IsFleaBanned = true;
                        else if (string.Equals(ts, "gun", StringComparison.OrdinalIgnoreCase)) r.IsGun = true;
                        else if (string.Equals(ts, "preset", StringComparison.OrdinalIgnoreCase)) { r.IsGun = true; r.IsPreset = true; }
                        else if (string.Equals(ts, "mods", StringComparison.OrdinalIgnoreCase) || string.Equals(ts, "pistolGrip", StringComparison.OrdinalIgnoreCase) || string.Equals(ts, "suppressor", StringComparison.OrdinalIgnoreCase)) r.IsWeaponMod = true;
                    }
                }

                r.FleaFeeRub = CalculateFleaFee(r.BasePrice, r.FleaSellPrice, offerFeeRate, requirementFeeRate);

                int bestTraderRub = 0;
                int bestTraderNative = 0;
                string bestTraderCurrency = "RUB";
                string bestTraderName = "";
                int mechanicRub = 0;

                if (item.ContainsKey("sellToTrader") && item["sellToTrader"] is ArrayList)
                {
                    ArrayList sellList = (ArrayList)item["sellToTrader"];
                    foreach (object sObj in sellList)
                    {
                        Dictionary<string, object> offer = sObj as Dictionary<string, object>;
                        if (offer == null) continue;

                        int priceRub = GetInt(offer, "priceRUB");
                        int nativePrice = GetInt(offer, "price");
                        if (priceRub <= 0) priceRub = nativePrice;

                        string traderId = GetString(offer, "trader");
                        if (string.Equals(traderId, MechanicTraderId, StringComparison.OrdinalIgnoreCase))
                        {
                            if (priceRub > mechanicRub) mechanicRub = priceRub;
                        }

                        if (priceRub > bestTraderRub)
                        {
                            bestTraderRub = priceRub;
                            bestTraderNative = nativePrice > 0 ? nativePrice : priceRub;
                            string cur = GetString(offer, "currency");
                            bestTraderCurrency = string.IsNullOrEmpty(cur) ? "RUB" : cur.ToUpperInvariant();

                            string tName;
                            if (!TraderNames.TryGetValue(traderId, out tName))
                            {
                                tName = "Trader";
                            }
                            bestTraderName = tName;
                        }
                    }
                }

                r.BestTraderPriceRub = bestTraderRub;
                r.BestTraderNativePrice = bestTraderNative;
                r.BestTraderCurrency = bestTraderCurrency;
                r.BestTraderName = bestTraderName;
                r.MechanicPriceRub = mechanicRub;

                byId[itemId] = r;
                results.Add(r);
            }

            // After a wipe nobody can sell on the season flea market for a while; a stray offer is not a price then
            if (euros && results.FindAll(delegate(FleaItemResult r) { return r.FleaEuros > 0; }).Count < 50)
            {
                foreach (FleaItemResult r in results)
                {
                    r.FleaClosed = true;
                    r.FleaEuros = r.LastLowPrice = r.FleaFeeRub = 0;
                }
            }

            // Sum default gun build Mechanic price ONLY for base guns (!IsPreset)
            foreach (KeyValuePair<string, object> kv in itemsMap)
            {
                Dictionary<string, object> item = kv.Value as Dictionary<string, object>;
                if (item == null) continue;

                string itemId = GetString(item, "id");
                if (string.IsNullOrEmpty(itemId)) itemId = kv.Key;

                FleaItemResult r;
                if (!byId.TryGetValue(itemId, out r) || !r.IsGun || r.IsPreset) continue;

                int totalMech = r.MechanicPriceRub;
                int modCount = 0;

                if (item.ContainsKey("containsItems") && item["containsItems"] is ArrayList)
                {
                    ArrayList parts = (ArrayList)item["containsItems"];
                    foreach (object pObj in parts)
                    {
                        Dictionary<string, object> partRef = pObj as Dictionary<string, object>;
                        if (partRef == null) continue;

                        string partId = GetString(partRef, "item");
                        int count = Math.Max(1, GetInt(partRef, "count"));
                        FleaItemResult partItem;
                        if (!string.IsNullOrEmpty(partId) && byId.TryGetValue(partId, out partItem))
                        {
                            int partMech = partItem.MechanicPriceRub > 0 ? partItem.MechanicPriceRub : partItem.BestTraderPriceRub;
                            totalMech += partMech * count;
                            modCount += count;
                        }
                    }
                }

                if (totalMech > 0)
                {
                    r.MechanicDefaultBuildPriceRub = totalMech;
                    r.DefaultModCount = modCount;
                }
            }

            return results;
        }

        // In the season file only lastLowPrice is in euros; low24hPrice still holds rouble prices of the normal flea market.
        // Before players could sell there, the only "offers" were the traders' own, which say nothing about what you can get.
        private static void ReadEuroPrice(Dictionary<string, object> item, FleaItemResult r, double eurToRub)
        {
            int euros = r.LastLowPrice, traders = 0;
            bool isTrader = false;
            ArrayList offers = item.ContainsKey("buyFromTrader") ? item["buyFromTrader"] as ArrayList : null;
            if (offers != null) foreach (object o in offers)
            {
                Dictionary<string, object> offer = o as Dictionary<string, object>;
                if (offer == null || GetString(offer, "currency") != "EUR") continue;
                traders++;
                if (Math.Abs(GetInt(offer, "price") - euros) <= 1) isTrader = true;
            }
            if (isTrader && r.LastOfferCount <= traders) euros = 0;
            r.FleaEuros = euros;
            r.LastLowPrice = (int)Math.Min(int.MaxValue / 2, Math.Round(euros * eurToRub));
            r.Low24hPrice = 0;
            r.Avg24hPrice = 0;
        }

        private static void ReadGrid(Dictionary<string, object> item, FleaItemResult r)
        {
            Dictionary<string, object> props = item.ContainsKey("properties") ? item["properties"] as Dictionary<string, object> : null;
            ArrayList grids = props != null && props.ContainsKey("grids") ? props["grids"] as ArrayList : null;
            if (grids == null || grids.Count != 1) return;
            Dictionary<string, object> grid = grids[0] as Dictionary<string, object>;
            r.GridWidth = GetInt(grid, "width");
            r.GridHeight = GetInt(grid, "height");
        }

        // Community-documented Flea fee formula for a single item:
        // VO*Ti*4^PO + VR*Tr*4^PR, PO=log10(VO/VR), PR=log10(VR/VO), the positive exponent is raised to 1.08
        public static int CalculateFleaFee(int basePrice, int askingPrice, double offerRate, double requirementRate)
        {
            if (basePrice <= 0 || askingPrice <= 0) return 0;
            double vo = basePrice;
            double vr = askingPrice;
            double po = Math.Log10(vo / vr);
            double pr = Math.Log10(vr / vo);
            if (vr >= vo) pr = Math.Pow(pr, 1.08);
            else po = Math.Pow(po, 1.08);
            double fee = vo * offerRate * Math.Pow(4.0, po) + vr * requirementRate * Math.Pow(4.0, pr);
            return fee >= int.MaxValue / 2 ? int.MaxValue / 2 : (int)Math.Round(fee);
        }

        private static double GetRate(Dictionary<string, object> dict, string key, double fallback)
        {
            if (!dict.ContainsKey(key) || dict[key] == null) return fallback;
            try
            {
                double v = Convert.ToDouble(dict[key], CultureInfo.InvariantCulture);
                return v >= 0.0 && v < 1.0 ? v : fallback;
            }
            catch { return fallback; }
        }

        private static double ExtractCurrencyBuyRate(Dictionary<string, object> itemsMap, string itemId)
        {
            if (itemsMap == null || !itemsMap.ContainsKey(itemId)) return 0;
            Dictionary<string, object> item = itemsMap[itemId] as Dictionary<string, object>;
            if (item == null) return 0;

            if (item.ContainsKey("buyFromTrader") && item["buyFromTrader"] is ArrayList)
            {
                ArrayList buyList = (ArrayList)item["buyFromTrader"];
                foreach (object bObj in buyList)
                {
                    Dictionary<string, object> offer = bObj as Dictionary<string, object>;
                    if (offer == null) continue;
                    // Skip currency-for-currency offers (e.g. euros sold for dollars), which are not a rouble rate
                    if (!string.Equals(GetString(offer, "currency"), "RUB", StringComparison.OrdinalIgnoreCase)) continue;
                    int rub = GetInt(offer, "priceRUB");
                    if (rub <= 0) rub = GetInt(offer, "price");
                    if (rub > 10) return rub;
                }
            }

            int baseP = GetInt(item, "basePrice");
            return baseP > 10 ? baseP : 0;
        }

        private static DateTime? ParseUtcDate(string iso)
        {
            if (string.IsNullOrEmpty(iso)) return null;
            DateTime dt;
            if (DateTime.TryParse(iso, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out dt))
            {
                return dt;
            }
            return null;
        }

        private static string ResolveTranslation(Dictionary<string, string> map, string key, string fallback)
        {
            if (!string.IsNullOrEmpty(key))
            {
                string val;
                if (map.TryGetValue(key, out val) && !string.IsNullOrEmpty(val))
                {
                    return val;
                }
            }
            return fallback ?? "";
        }

        internal static string NormalizeMode(string gameMode)
        {
            return gameMode == "pve" || gameMode == GameModes.Season ? gameMode : "regular";
        }

        private static string GetString(Dictionary<string, object> dict, string key)
        {
            if (dict == null || !dict.ContainsKey(key) || dict[key] == null) return "";
            return dict[key].ToString();
        }

        private static int GetInt(Dictionary<string, object> dict, string key)
        {
            if (dict == null || !dict.ContainsKey(key) || dict[key] == null) return 0;
            int val;
            if (int.TryParse(dict[key].ToString(), out val)) return val;
            double dval;
            if (double.TryParse(dict[key].ToString(), NumberStyles.Any, CultureInfo.InvariantCulture, out dval))
            {
                return (int)Math.Round(dval);
            }
            return 0;
        }
    }
}
