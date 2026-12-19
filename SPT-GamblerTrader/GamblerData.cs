using SPTarkov.Common.Models.Logging;
using SPTarkov.Server.Core.Helpers.Items;
using SPTarkov.Server.Core.Helpers.Profile;
using SPTarkov.Server.Core.Helpers.Server;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Profile;
using SPTarkov.Server.Core.Models.Spt.Tables;
using SPTarkov.Server.Core.Services.Commerce;
using SPTarkov.Server.Core.Services.Locales;
using SPTarkov.Server.Core.Services.Modding;
using SPTarkov.Server.Core.Utils;
namespace SPT_GamblerTrader_CSharp;

public class GamblerData(
    ModHelper modHelper,
    ProfileHelper profileHelper,
    ItemHelper itemHelper,
    InventoryHelper inventoryHelper,
    TemplateTable templateTable,
    TradersTable traderTable,
    FluentTraderAssortCreator assortCreator, 
    Config config, 
    LootBoxInfo lootBoxInfo, 
    LootBoxData lootBoxData, 
    WeaponMods weaponModData,
    ISptLogger<GamblerTrader> logger,
    MongoId traderId,
    MailSendService mailSendService,
    HttpResponseUtil httpResponseUtil,
    ServerLocalisationService serverLocalisationService,
    ProfileDataService profileDataService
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
    public readonly MailSendService mailSendService = mailSendService;
    public readonly HttpResponseUtil httpResponseUtil = httpResponseUtil;
    public readonly ServerLocalisationService serverLocalisationService = serverLocalisationService;
    public readonly ProfileDataService profileDataService = profileDataService;
    public string? originalContainerName = null;
    public Price? price = null;
}