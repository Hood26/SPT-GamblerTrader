using System.Reflection;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.Controllers;
using SPTarkov.Server.Core.DI;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common;
using SPTarkov.Server.Core.Models.Eft.Inventory;
using SPTarkov.Server.Core.Models.Eft.ItemEvent;
using SPTarkov.Server.Core.Utils;
using SPTarkov.Server.Core.Routers;
using SPTarkov.Server.Core.Utils.Cloners;
using SPTarkov.Server.Core.Models.Spt.Config;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using Path = System.IO.Path;
using SPTarkov.Server.Core.Helpers.Traders;
using SPTarkov.Reflection.Patching;
using SPTarkov.Common.Models.Logging;
using SPTarkov.Server.Core.Helpers.Server;
using SPTarkov.Server.Core.Services.Modding;
using SPTarkov.Server.Core.Services.Modding.Custom;
using SPTarkov.Server.Core.Models.Spt.Tables;
using HoodsEnergyDrinks_CSharp;
using SPTarkov.Server.Core.Helpers.Profile;
using SPTarkov.Server.Core.Helpers.Items;
using SPTarkov.Server.Core.Services.Commerce;
using SPTarkov.Server.Core.Services.Locales;
using SPTarkov.Server.Core.Models.Enums;
namespace SPT_GamblerTrader_CSharp;


[Injectable(TypePriority = OnLoadOrder.TraderRegistration)]
public class GamblerTrader(
    ISptLogger<GamblerTrader> logger,
    ModHelper modHelper,
    ProfileHelper profileHelper,
    ItemHelper itemHelper,
    InventoryHelper inventoryHelper,
    TemplateTable templateTable,
    TraderConfig traderConfig,
    TradersTable traderTable,
    ImageRouter imageRouter,
    RagfairConfig ragfairConfig,
    TimeUtil timeUtil,
    ICloner cloner,
    FluentTraderAssortCreator assortCreator,
    AddCustomTraderHelper addCustomTraderHelper,
    CustomItemService customItemService,
    MailSendService mailSendService,
    HttpResponseUtil httpResponseUtil,
    ServerLocalisationService serverLocalisationService,
    ProfileDataService profileDataService
) : IOnLoad
{

    private static GamblerData? gamblerData;

    public async Task OnLoadAsync(CancellationToken cancellationToken)
    {
        new GamblerOpenRandomLootContainerPatch().Enable();
        new LevelUpPatch().Enable();
        var pathToMod = modHelper.GetAbsolutePathToModFolder(Assembly.GetExecutingAssembly());
        var configPath = System.IO.Path.GetFullPath(System.IO.Path.Combine(pathToMod, "config"));
        var lootBoxPath = Path.GetFullPath(Path.Combine(pathToMod, "lootbox-data"));
        var config = modHelper.GetJsonDataFromFile<Config>(configPath, "config.jsonc");
        var lootBoxInfo = modHelper.GetJsonDataFromFile<LootBoxInfo>(lootBoxPath, "lootBoxInfo.json");
        var lootBoxData = modHelper.GetJsonDataFromFile<LootBoxData>(lootBoxPath, "lootBoxData.jsonc");
        var weaponModData = modHelper.GetJsonDataFromFile<WeaponMods>(lootBoxPath, "WeaponMods.jsonc");
        var traderImagePath = Path.Combine(pathToMod, "res/gambler.jpg");
        var traderBase = modHelper.GetJsonDataFromFile<TraderBase>(pathToMod, "db/base.json");
        imageRouter.AddRoute(traderBase.Avatar.Replace(".jpg", ""), traderImagePath);
        addCustomTraderHelper.SetTraderUpdateTime(traderConfig, traderBase, config.trader_update_min_time, config.trader_update_max_time);
        ragfairConfig.Traders.TryAdd(traderBase.Id, true);
        addCustomTraderHelper.AddTraderWithEmptyAssortToDb(traderBase);
        addCustomTraderHelper.AddTraderToLocales(traderBase, "Gambler", "Welcome warrior! I have many loot boxes for sale if you wish to try your luck.");
        GamblerTrader.gamblerData = new GamblerData(modHelper, profileHelper, itemHelper, inventoryHelper, templateTable, traderTable, assortCreator, config, lootBoxInfo, lootBoxData, weaponModData, logger, traderBase.Id, mailSendService, httpResponseUtil, serverLocalisationService, profileDataService);
        lootBoxInfo.DescEvaluation(config, gamblerData);
        var itemCreator = new ItemCreator(gamblerData);
        itemCreator.BuildItems(customItemService);
        //gamblerData.price = new(gamblerData);
        //gamblerData.price.GeneratecontainerPrices();
        var gamblerTraderHelper = new GamblerTraderHelper(gamblerData);
        gamblerTraderHelper.AddSingleItemToTrader(gamblerData.traderId);

        // Flea Ban Container
        foreach (var (name, props) in gamblerData.lootBoxInfo.Items)
        {
            var itemConfig = gamblerData.config.Items[name];
            if (itemConfig.flea_banned)
            {
                if (ragfairConfig is not null)
                {
                    //gamblerData.logger.Info($"Flea Banned {props._id}");
                    ragfairConfig.Dynamic.Blacklist.Custom.Add(props._id);
                }
            }
        }
        await SendDailyFreeLoadoutAsync(cancellationToken);

        logger.Success("[Gambler Trader] Loaded Successfully!");
    }

    // Sends the player a free gambling_loadout_mystery_box via mail once every 24 hours.
    // The last-send timestamp is stored per-profile through ProfileDataService.
    private async Task SendDailyFreeLoadoutAsync(CancellationToken cancellationToken)
    {
        var data = gamblerData;
        if (data is null) return;

        try
        {
            var profiles = data.profileHelper.GetProfiles();
            if (profiles.Count == 0)
            {
                data.logger.Info("[Gambler Trader] No profiles found on file; skipping daily free loadout.");
                return;
            }

            const string dailyLoadoutKey = "HoodsGamblerTrader_daily_loadout";
            const long oneDayInSeconds = 24L * 60 * 60;
            var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();

            foreach (var (profileId, _) in profiles)
            {
                var lastSent = 0L;
                if (data.profileDataService.ProfileDataExists(profileId.ToString(), dailyLoadoutKey))
                {
                    lastSent = await data.profileDataService.GetProfileDataAsync<long>(profileId, dailyLoadoutKey, cancellationToken);
                }

                if (now - lastSent < oneDayInSeconds)
                {
                    continue;
                }

                var boxTemplate = data.lootBoxInfo.Items["gambling_loadout_mystery_box"]._id;
                var dailyLoadoutBox = new Item
                {
                    Template = boxTemplate,
                    Id = new MongoId(),
                    ParentId = "hideout",
                    SlotId = "hideout",
                    Upd = new() { StackObjectsCount = 1 }
                };

                var message = "Warrior! Here's your free daily loadout - on the house. Try your luck!";

                data.mailSendService.SendDirectNpcMessageToPlayer(
                    profileId,
                    data.traderId.ToString(),
                    MessageType.NpcTraderMessage,
                    message,
                    new List<Item> { dailyLoadoutBox },
                    null,
                    null,
                    null
                );

                await data.profileDataService.SaveProfileDataAsync(profileId, dailyLoadoutKey, now, cancellationToken);

                data.logger.Success($"[Gambler Trader] Sent daily free loadout to profile {profileId}.");
            }
        }
        catch (Exception ex)
        {
            data.logger.Error($"[Gambler Trader] Daily free loadout failed: {ex.Message}");
        }
    }

    [Injectable(TypePriority = -1)]
    public class GetSessionIdRouter : StaticRouter
    {
        public GetSessionIdRouter(JsonUtil jsonUtil) : base(jsonUtil, [
            new RouteAction<EmptyRequestData>(
                "/client/survey",
                async (url, info, sessionID, output, CancellationToken) => {
                    //gamblerData.logger.Success($"sessionId = {sessionID}");
                    gamblerData.sessionId = sessionID;
                    var loyaltyLevel = GetLoyaltyLevel(sessionID);
                    gamblerData.loyaltyLevel = loyaltyLevel;
                    // Loyalty level is not default. Gambler needs update stored loyalty lvl and refresh assort 
                    RefreshTraderAssort();
                    //if(gamblerData.loyaltyLevel != 1) {
                        //RefreshTraderAssort();
                    //}
                    return output;
                }
            )
        ])
        {}
    }

    [Injectable(TypePriority = OnLoadOrder.Preload)]
    public class LevelUpPatch : AbstractPatch
    {
        protected override MethodBase? GetTargetMethod()
        {
            var tradertHelper = typeof(TraderHelper);
            return tradertHelper.GetMethod(
                "LevelUp",
                [
                    typeof(MongoId),
                    typeof(PmcData)
                ]
            );
        }

        [PatchPrefix]
        public static bool Prefix(
            MongoId traderId,
            PmcData pmcData
        )
        {
            // Checks if Gambler leveled up and refreshes assort
            if(traderId == gamblerData.traderId)
            {
                var originalLevel = gamblerData.loyaltyLevel;
                var loyaltyLevels = gamblerData.traderTable.GetTrader(traderId).Base.LoyaltyLevels;
                var targetLevel = 0;
                foreach (var loyaltyLevel in loyaltyLevels)
                {
                    if (
                        loyaltyLevel.MinLevel <= pmcData.Info.Level
                        && loyaltyLevel.MinSalesSum <= pmcData.TradersInfo[traderId].SalesSum
                        && loyaltyLevel.MinStanding <= pmcData.TradersInfo[traderId].Standing
                        && targetLevel < 4
                    )
                    {
                        targetLevel++;
                    }
                }
                if (targetLevel > originalLevel)
                {
                    gamblerData.loyaltyLevel++;
                    RefreshTraderAssort();
                    
                }
            }
            // run original TraderHelper.LevelUp()
            return true;
        }
    }

    public static void RefreshTraderAssort()
    {
        ClearAssort();
        var gamblerTraderHelper = new GamblerTraderHelper(gamblerData);
        if(gamblerData.price is null)
        {
            //gamblerData.price = new(gamblerData);
            //gamblerData.price.GeneratecontainerPrices();
        }
        // Will automatically update prices by checking new Loyalty Level
        gamblerTraderHelper.AddSingleItemToTrader(gamblerData.traderId);
    }

    public static void ClearAssort()
    {
        var databaseService = gamblerData.traderTable;
        var trader = databaseService?.GetTrader(gamblerData.traderId);
        trader.Assort.Items = [];
        trader.Assort.BarterScheme = [];
        trader.Assort.LoyalLevelItems = [];
    }

    public static int GetLoyaltyLevel(MongoId sessionId)
    {
        //gamblerData.logger.Success($"GetLoyaltyLevel()...");
        var profileHelper = gamblerData.profileHelper;
        var profileData = profileHelper?.GetFullProfile(sessionId);
        /*
        if(profileData.CharacterData.PmcData.TradersInfo is null)
        {
            // Profile has just been created
            // Could cause an issue if the profile is a dev profile...
            gamblerData.logger.Info($"GetLoyaltyLevel() returning level {1}");
            return 1;
        }
        */
        var gamblerTrader = profileData?.CharacterData?.PmcData?.TradersInfo[gamblerData.traderId];
        var loyaltyLevel = gamblerTrader.LoyaltyLevel;
        var standing = gamblerTrader.Standing;
        // Handles developer character creation
        //if(loyaltyLevel == 1 && standing == 6)
        if(standing == 6)
        {
            //gamblerData.logger.Success($"GetLoyaltyLevel() Returning 4 for dev character");
            return 4;
        }
        //gamblerData.logger.Info($"GetLoyaltyLevel() returning level {(int)loyaltyLevel}");
        return (int)loyaltyLevel;
    }

    [Injectable(TypePriority = OnLoadOrder.Preload)]
    public class GamblerOpenRandomLootContainerPatch : AbstractPatch
    {
        protected override MethodBase? GetTargetMethod()
        {
            var inventoryController = typeof(InventoryController);
            return inventoryController.GetMethod(
                "OpenRandomLootContainer",
                [
                    typeof(PmcData),
                    typeof(OpenRandomLootContainerRequestData),
                    typeof(MongoId),
                    typeof(ItemEventRouterResponse)
                ]
            );
        }

        [PatchPrefix]
        public static bool Prefix(
            PmcData pmcData,
            OpenRandomLootContainerRequestData request,
            MongoId sessionId,
            ItemEventRouterResponse output
        )
        {
            var logger = gamblerData.logger;
            var itemHelper = gamblerData.itemHelper;
            var inventoryHelper = gamblerData.inventoryHelper;
            var openedItem = pmcData.Inventory.Items.FirstOrDefault(x => x.Id == request.Item);
            // Error handling if another prefix patch handled the container already
            if (openedItem is null) return true;
            var containerDetails = itemHelper.GetItem(openedItem.Template);
            var isGamblingContainer = containerDetails.Value.Properties.Name;
            if (isGamblingContainer.Contains("gambling_"))
            {
                AddItemsDirectRequest newItemsRequest = new()
                {
                    ItemsWithModsToAdd = [],
                    FoundInRaid = true,
                    UseSortingTable = true
                };

                // Prevent original OpenRandomLootContainer from running 
                if (gamblerData is null) return false;

                Gamble gamble = new Gamble(GamblerTrader.gamblerData, isGamblingContainer);
                gamble.NewGamble();

                if (gamble.newItemsRequest?.ItemsWithModsToAdd?.Count() != 0)
                {
                    newItemsRequest.ItemsWithModsToAdd = gamble.newItemsRequest.ItemsWithModsToAdd;
                    newItemsRequest.FoundInRaid = gamble.newItemsRequest?.FoundInRaid;
                    if (inventoryHelper.CanPlaceItemsInInventory(sessionId, newItemsRequest.ItemsWithModsToAdd))
                    {
                        inventoryHelper.RemoveItem(pmcData, request.Item, sessionId, output);
                        inventoryHelper.AddItemsToStash(sessionId, newItemsRequest, pmcData, output);
                        /* // How to send messages from trader to player
                        gamblerData.mailSendService.SendDirectNpcMessageToPlayer(
                            sessionId,
                            gamblerData.traderId.ToString(),
                            MessageType.NpcTraderMessage,
                            //gamble.manifestText,
                            null
                        );
                        */
                    }
                    else
                    {
                        gamblerData.httpResponseUtil.AppendErrorToOutput(
                            output,
                            gamblerData.serverLocalisationService.GetText("inventory-no_stash_space"),
                            BackendErrorCodes.NotEnoughSpace
                        );
                    }
                }
                else // reward was nothing
                {
                    inventoryHelper.RemoveItem(pmcData, request.Item, sessionId, output);
                }
                //gamblerData.logger.Success($"LoyaltyLvl = {gamblerData.loyaltyLevel}");
                // reset to its null state for next loadout generation
                gamblerData.originalContainerName = null;
                return false;
            }
            // run original OpenRandomLootContainer
            return true;
        }
    }
}
