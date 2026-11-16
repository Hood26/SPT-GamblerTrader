using SPTarkov.Common.Models.Logging;
using SPTarkov.Server.Core.Helpers.Items;
using SPTarkov.Server.Core.Helpers.Profile;
using SPTarkov.Server.Core.Helpers.Server;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Profile;
using SPTarkov.Server.Core.Models.Spt.Tables;

namespace SPT_GamblerTrader_CSharp;

public class GamblerData(
    ModHelper modHelper,
    ProfileHelper profileHelper,
    ItemHelper itemHelper,
    InventoryHelper inventoryHelper,
    //DatabaseServer db, 
    //DatabaseService ds,
    TemplateTable templateTable,
    TradersTable traderTable,
    FluentTraderAssortCreator assortCreator, 
    Config config, 
    LootBoxInfo lootBoxInfo, 
    LootBoxData lootBoxData, 
    WeaponMods weaponModData,
    ISptLogger<GamblerTrader> logger,
    MongoId traderId
    )
{
    //public PmcData? pmcData;
    public MongoId sessionId;
    public int loyaltyLevel = 1;
    public SptProfile? profileData;
    public readonly ModHelper modHelper = modHelper;
    public readonly ProfileHelper profileHelper = profileHelper;
    public readonly ItemHelper itemHelper = itemHelper;
    public readonly InventoryHelper inventoryHelper = inventoryHelper;
    public readonly TemplateTable templateTable = templateTable;
    public readonly TradersTable traderTable = traderTable;
    public readonly FluentTraderAssortCreator assortCreator = assortCreator;
    public readonly Config config = config;
    public readonly LootBoxInfo lootBoxInfo = lootBoxInfo;
    public readonly LootBoxData LootBoxData = lootBoxData;
    public readonly WeaponMods weaponModData = weaponModData;
    public readonly ISptLogger<GamblerTrader> logger = logger;
    public readonly MongoId traderId = traderId;
    public string? orginalContainerName = null;
    public Price? price = null;
}