using SPTarkov.Server.Core.Models.Common;

namespace SPT_GamblerTrader_CSharp;

public class Config
{
    public required int trader_update_min_time { get; set; }
    public required int trader_update_max_time { get; set; }
    public required Dictionary<string, ConfigProps> Items { get; set; }
    public required List<string> weapon_base_attachments { get; set; }
    public required Dictionary<MongoId, int> override_prices { get; set; }
}

public class ConfigProps
{
    public bool enable { get; set; }
    public bool progressive { get; set; }
    public int[]? progressive_prices { get; set; }
    public bool manual_pricing { get; set; }
    public bool sold_by_trader { get; set; }
    public bool flea_banned { get; set; }
    public bool found_in_raid_status { get; set; }
    public int trader_price_roubles { get; set; }
    public string trader_currency_type { get; set; } = "roubles";
    public int flea_price_roubles { get; set; }
    public int handbook_price_roubles { get; set; }
    public int trader_stock { get; set; }
    public int loyalty_level { get; set; }
    public float profit_percentage { get; set; }
    public Dictionary<string, int>? barter { get; set; }
    public int[]? amount_generated { get; set; }
    public required List<Dictionary<string, float>> odds { get; set; }
}

public class ProgressiveProps
{
    public required int[] loyalty_prices { get; set; }
}