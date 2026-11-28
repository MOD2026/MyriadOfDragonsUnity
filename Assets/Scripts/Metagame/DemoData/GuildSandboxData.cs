namespace MyriadOfDragons.Metagame.DemoData
{
    /// <summary>
    /// CR-566: closed-test (sandbox) guild data for the Guild Landing's Store and Embassy Help screens. CLOSED-TEST DATA: nothing here comes from a server or a real DTO; the real Cc10 DTOs are untouched.
    /// Store: the six demo items (their ids and availability are the demo guild snapshot's, DemoCc10FrontierGateway.Guild.cs) with a sandbox price in Guild Contribution, a stock and a weekly limit.
    /// Embassy: the eight help requests of MS_OUT/guild_demo_data.json (embassy_requests), as given.
    /// </summary>
    public static class GuildSandboxData
    {
        public struct StoreItem { public string Id; public int Price, Stock, WeeklyLimit; }

        /// <summary>Prices from the BS price table. Stock and the weekly limit are sandbox figures: an item the demo snapshot marks unavailable has stock 0.</summary>
        public static readonly StoreItem[] Store =
        {
            new StoreItem { Id = "Gold Bundle",      Price = 600,  Stock = 12, WeeklyLimit = 2 },
            new StoreItem { Id = "Materials Bundle", Price = 400,  Stock = 0,  WeeklyLimit = 2 },
            new StoreItem { Id = "Relocation Writ",  Price = 800,  Stock = 5,  WeeklyLimit = 1 },
            new StoreItem { Id = "Guild Badge",      Price = 300,  Stock = 20, WeeklyLimit = 3 },
            new StoreItem { Id = "Guild Banner",     Price = 500,  Stock = 0,  WeeklyLimit = 1 },
            new StoreItem { Id = "Spell Book",       Price = 1000, Stock = 3,  WeeklyLimit = 1 },
        };

        public static bool TryStore(string itemId, out StoreItem item)
        {
            foreach (StoreItem s in Store) if (s.Id == itemId) { item = s; return true; }
            item = default;
            return false;
        }

        public struct EmbassyRequest { public string Requester, Kind, Target; public int Level, MinutesLeft; public bool Helped; }

        public static readonly EmbassyRequest[] Embassy =
        {
            new EmbassyRequest { Requester = "DemoAster",  Kind = "building", Target = "Castle",             Level = 2, MinutesLeft = 18, Helped = false },
            new EmbassyRequest { Requester = "DemoBirch",  Kind = "building", Target = "Barracks",           Level = 3, MinutesLeft = 26, Helped = true  },
            new EmbassyRequest { Requester = "DemoCinder", Kind = "research", Target = "Academy Research I",  Level = 1, MinutesLeft = 12, Helped = false },
            new EmbassyRequest { Requester = "DemoDawn",   Kind = "building", Target = "Academy",            Level = 2, MinutesLeft = 31, Helped = false },
            new EmbassyRequest { Requester = "DemoEmber",  Kind = "research", Target = "Academy Research II", Level = 1, MinutesLeft = 9,  Helped = true  },
            new EmbassyRequest { Requester = "DemoFable",  Kind = "building", Target = "Quarry",             Level = 4, MinutesLeft = 22, Helped = false },
            new EmbassyRequest { Requester = "DemoGrove",  Kind = "building", Target = "Storage",            Level = 2, MinutesLeft = 15, Helped = true  },
            new EmbassyRequest { Requester = "DemoHarbor", Kind = "research", Target = "Academy Research III", Level = 1, MinutesLeft = 37, Helped = false },
        };
    }
}
