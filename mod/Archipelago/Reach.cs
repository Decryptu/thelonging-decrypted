using System;
using System.Collections.Generic;
using TheLongingDecrypted.Generated;

namespace TheLongingDecrypted.Archipelago
{
    /// <summary>
    /// Which places the received items open up. Mirrors rules.py and regions.py of the APWorld; keep both in step.
    /// </summary>
    public sealed class Reach
    {
        private readonly SlotConfig _config;
        private readonly Func<string, int> _count;

        /// <param name="config">Options of the active slot.</param>
        /// <param name="count">How many copies of a named item this slot was sent.</param>
        public Reach(SlotConfig config, Func<string, int> count)
        {
            _config = config;
            _count = count;
        }

        public bool Open(LocationRegistryEntry place) => Missing(place).Count == 0;

        /// <summary>The items still needed for a place. Empty when it is within reach.</summary>
        public List<string> Missing(LocationRegistryEntry place)
        {
            var missing = new List<string>();
            NeedRegion(place.Region, missing);
            foreach (string requirement in place.Requires)
            {
                switch (requirement)
                {
                    case "mattock_1":
                        NeedMattocks(1, missing);
                        break;
                    case "mattock_2":
                        NeedMattocks(2, missing);
                        break;
                    case "giant_spores":
                        NeedSpores(missing);
                        break;
                    case "moss_10":
                        Need(_config.ShuffleMushroomsAndMoss, "Cavern Moss", 10, missing);
                        break;
                    case "sulfur":
                        if (_config.ShuffleCoalAndSulfur)
                        {
                            Need(true, "Sulfur", 1, missing);
                        }
                        else
                        {
                            NeedRegion("Crystal Cavern & Mines", missing);
                            NeedMattocks(1, missing);
                        }
                        break;
                    case "instrument_3":
                        Need(_config.ShuffleInstrumentParts, "Musical Instrument Part", 3, missing);
                        break;
                    case "paper":
                        Need(_config.ShuffleHomeComfort, "Drawing Paper", 1, missing);
                        break;
                }
            }
            return missing;
        }

        /// <summary>The items still needed to finish. Crystals and books are counted by the hunt itself.</summary>
        public List<string> MissingForGoal(string goal)
        {
            var missing = new List<string>();
            switch (goal)
            {
                case "wake_the_king":
                    NeedMattocks(1, missing);
                    NeedGate(missing);
                    break;
                case "escape_surface":
                    NeedRegion("The Well & Surface", missing);
                    break;
                case "secret_ending":
                    NeedRegion("Secret Tower", missing);
                    NeedKey(missing);
                    break;
                case "crystal_book_hunt":
                    if (_config.RequiredCrystals == 0 && _config.RequiredBooks == 0)
                    {
                        NeedRegion("The Library", missing);
                        NeedRegion("Crystal Cavern & Mines", missing);
                        NeedMattocks(1, missing);
                    }
                    break;
                default:
                    // Any ending: the one that needs the least.
                    foreach (string ending in new[] { "wake_the_king", "escape_surface", "secret_ending" })
                    {
                        var needed = MissingForGoal(ending);
                        if (missing.Count == 0 || needed.Count < missing.Count)
                        {
                            missing = needed;
                        }
                        if (missing.Count == 0)
                        {
                            break;
                        }
                    }
                    break;
            }
            return missing;
        }

        private void NeedRegion(string region, List<string> missing)
        {
            switch (region)
            {
                case "Mystery Rooms":
                case "Secret Hall":
                    NeedKey(missing);
                    break;
                case "The Library":
                    Need(_config.ShuffleMattocksAndKeys, "Library Door Pass", 1, missing);
                    break;
                case "Mushroom Groves":
                case "Crystal Cavern & Mines":
                    NeedGate(missing);
                    break;
                case "Secret Tower":
                case "The Well & Surface":
                    NeedGate(missing);
                    NeedSpores(missing);
                    break;
            }
        }

        private void NeedKey(List<string> missing) => Need(_config.ShuffleMattocksAndKeys, "Secret Key", 1, missing);

        private void NeedGate(List<string> missing) => Need(_config.ShuffleMattocksAndKeys, "Surface Gate Pass", 1, missing);

        private void NeedSpores(List<string> missing)
        {
            Need(_config.ShuffleMattocksAndKeys || _config.ShuffleMushroomsAndMoss, "Giant Mushroom Spores", 1, missing);
        }

        private void NeedMattocks(int amount, List<string> missing) => Need(_config.ShuffleMattocksAndKeys, "Mattock", amount, missing);

        private void Need(bool shuffled, string item, int amount, List<string> missing)
        {
            int left = shuffled ? amount - _count(item) : 0;
            if (left <= 0)
            {
                return;
            }
            string line = left == 1 ? item : $"{item} x{left}";
            if (!missing.Contains(line))
            {
                missing.Add(line);
            }
        }
    }
}
