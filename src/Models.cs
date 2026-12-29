using System;
using System.Collections.Generic;

namespace TarkovOverlay
{
    // Tarkov keeps a separate character, and tarkov.dev separate prices, for each of these
    public static class GameModes
    {
        public const string Season = "pvp-season";

        public static string Label(string mode)
        {
            return mode == "pve" ? "PvE" : mode == Season ? "PvP season" : "PvP";
        }

        // From the name in Tarkov's logs; null when it is not known
        public static string FromCharacter(string character)
        {
            return character == "regular" || character == "pve" ? character : character != null && character.StartsWith("pvpseason") ? Season : null;
        }
    }

    public class FleaItemResult
    {
        public string Id { get; set; }
        public string Name { get; set; }
        public string ShortName { get; set; }
        public int LastLowPrice { get; set; }
        public bool FleaClosed { get; set; } // Players cannot sell on this flea market yet
        public int FleaEuros { get; set; } // What LastLowPrice is in the game, on a flea market that only takes euros
        public int Low24hPrice { get; set; }
        public int Avg24hPrice { get; set; }
        public int BasePrice { get; set; }
        public int LastOfferCount { get; set; }
        public DateTime? LastScanUtc { get; set; }

        public int BestTraderPriceRub { get; set; }
        public int BestTraderNativePrice { get; set; }
        public string BestTraderCurrency { get; set; }
        public string BestTraderName { get; set; }

        // Gun & Weapon Mod / Mechanic trade properties
        public bool IsGun { get; set; }
        public bool IsPreset { get; set; }
        public bool IsWeaponMod { get; set; }
        public int MechanicPriceRub { get; set; }
        public int MechanicDefaultBuildPriceRub { get; set; }
        public int DefaultModCount { get; set; }

        public int Width { get; set; }
        public int Height { get; set; }
        public bool IsFleaBanned { get; set; }
        public int StackMax { get; set; }   // Above 1 for ammo and money
        public int GridWidth { get; set; }  // Inside of a container, 0 for other items
        public int GridHeight { get; set; }

        public int Slots
        {
            get
            {
                int s = Width * Height;
                return s > 0 ? s : 1;
            }
        }

        // Most recent lowest active offer being listed on the Flea Market
        public int FleaSellPrice
        {
            get
            {
                if (IsFleaBanned) return 0;
                if (LastLowPrice > 0) return LastLowPrice;
                return Low24hPrice;
            }
        }

        // Flea listing fee for one unit at FleaSellPrice (filled in by TarkovApiService; base rate, no hideout/skill discount)
        public int FleaFeeRub { get; set; }

        // What actually lands in your stash after paying the listing fee. Can be negative on badly overpriced junk.
        public int FleaNetPrice
        {
            get { return FleaSellPrice - FleaFeeRub; }
        }

        public bool IsLiveFleaOffer
        {
            get { return !IsFleaBanned && LastLowPrice > 0; }
        }

        public bool HasFleaPrice
        {
            get { return !IsFleaBanned && FleaSellPrice > 0; }
        }

        // For base guns (non-presets), use the default assembled build Mechanic price if higher than bare receiver.
        // Presets already have their full assembled Mechanic price in BestTraderPriceRub / MechanicPriceRub.
        public int EffectiveBestTraderPriceRub
        {
            get
            {
                int best = BestTraderPriceRub;
                if (IsGun && !IsPreset && MechanicDefaultBuildPriceRub > best)
                {
                    return MechanicDefaultBuildPriceRub;
                }
                return best;
            }
        }

        public string EffectiveBestTraderName
        {
            get
            {
                if (IsGun && !IsPreset && MechanicDefaultBuildPriceRub > 0 && MechanicDefaultBuildPriceRub >= BestTraderPriceRub)
                {
                    return DefaultModCount > 0 ? string.Format("Mechanic (stock+{0})", DefaultModCount) : "Mechanic";
                }
                return BestTraderName;
            }
        }

        public bool HasTraderPrice
        {
            get { return EffectiveBestTraderPriceRub > 0 && !string.IsNullOrEmpty(EffectiveBestTraderName); }
        }

        public bool IsSellableAnywhere
        {
            get { return HasFleaPrice || HasTraderPrice; }
        }

        public int HighestSellPrice
        {
            get { return Math.Max(0, Math.Max(HasFleaPrice ? FleaNetPrice : 0, EffectiveBestTraderPriceRub)); }
        }

        public int BestPricePerSlot
        {
            get { return HighestSellPrice / Slots; }
        }

        public bool TraderBeatsFlea
        {
            get
            {
                if (!HasTraderPrice) return false;
                if (!HasFleaPrice) return true;
                return EffectiveBestTraderPriceRub >= FleaNetPrice;
            }
        }
    }

    public class ModdedGunMechanicResult
    {
        public FleaItemResult BaseGun { get; set; }
        public List<FleaItemResult> DetectedMods { get; set; }
        public int BaseGunMechanicRub { get; set; }
        public int ModsMechanicRub { get; set; }
        public int TotalMechanicRub { get { return BaseGunMechanicRub + ModsMechanicRub; } }

        public ModdedGunMechanicResult()
        {
            DetectedMods = new List<FleaItemResult>();
        }
    }

    public class OverlayState
    {
        public double Left { get; set; }
        public double Top { get; set; }
        public double Width { get; set; }
        public double Height { get; set; }
        public double Opacity { get; set; }
        public string GameMode { get; set; } // "regular" (PvP), "pvp-season" or "pve"
        public string CharacterSeen { get; set; } // The character GameMode was last set for
        public int HighlightPerSlotThreshold { get; set; }
        public string SelectedMapName { get; set; }
        public bool AutoDeleteScreenshots { get; set; }
        public double MapWidth { get; set; }  // 0 = size the map window automatically
        public double MapHeight { get; set; }
        public bool HoverPricesEnabled { get; set; } // Off by default: the map is the main feature
        public bool GunPricesEnabled { get; set; }   // Mechanic's price for a gun in an open Inspect window
        public List<string> PinnedTasks { get; set; }
        public List<string> RecentSearches { get; set; }
        public bool LootLegendHidden { get; set; }
        public bool MapNamesHidden { get; set; }
        public bool RememberButtons { get; set; } // Keep the map buttons as they were at the last start
        public List<string> LayersOn { get; set; }
        public bool HideFinishedQuests { get; set; } // In the Items list
        public List<string> LootTypes { get; set; } // Container kinds shown by the loot layer

        public bool LootNearMe { get; set; }      // All loot in view while zoomed in on your position
        public bool TasksAllMaps { get; set; }   // Before TaskMaps: the Tasks list also has the quests of the other maps
        public List<string> TaskMaps { get; set; } // Whose quests are listed: "all", "auto" (the open map), or "none" and map names
        public double SheetHeight { get; set; }  // The bottom panel; 0 = size it automatically
        public double SheetLeft { get; set; }    // Room left free beside it
        public double SheetRight { get; set; }
        public bool OptionalQuestSteps { get; set; } // Also list the steps a quest can be finished without
        public bool ScavExtractsOnMap { get; set; } // Also while the list shows only PMC extracts

        public string MapKeyName { get; set; } // Shows and hides the map from anywhere; none by default
        public bool WelcomeSeen { get; set; } // The Getting started panel was closed once

        public OverlayState()
        {
            Left = 24;
            Top = 24;
            Width = 400;
            Height = 460;
            Opacity = 0.96;
            GameMode = "regular";
            HighlightPerSlotThreshold = 20000;
            SelectedMapName = "Customs";
            AutoDeleteScreenshots = false;
            HoverPricesEnabled = false;
            PinnedTasks = new List<string>();
            RecentSearches = new List<string>();
            RememberButtons = true;
            LootNearMe = true;
            TasksAllMaps = true;
            ScavExtractsOnMap = true;
            LayersOn = new List<string> { "mines" };
            LootTypes = new List<string>
            {
                "Safe", "Bank safe", "Weapon box", "Technical supply crate", "Medcase", "PC block", "Ground cache", "Buried barrel cache"
            };
        }
    }
}
