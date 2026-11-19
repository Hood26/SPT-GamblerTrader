using System.Text.Json;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Enums;

namespace SPT_GamblerTrader_CSharp;

public class Price(GamblerData gamblerData)
{
    private readonly GamblerData gamblerData = gamblerData;
    // hold the average price per tier of all containers
    public Dictionary<string, List<double>> containerAveragePrices = [];
    // hold the price per tier of gambling_loadout_mystery_box
    List<double> loadoutPricesPerTier = [];
    // holds the price of the container for all loyalty level. Progressive containers have a list of prices per loyalty index
    public Dictionary<string, List<double>> loyaltyLevelPrices = [];

    public void GeneratecontainerPrices()
    {
        var options = new JsonSerializerOptions
        {
            WriteIndented = true
        };
        var config = gamblerData.config;
        var containerData = gamblerData.LootBoxData;

        // Price testing
        //WeaponMysteryPriceGenerate();

        // Test Containers
        //string testName = "gambling_ammo_12/70";
        //var testProps = config.Items[testName];
        //containerAveragePrices.Add(testName, GetAverageItemcontainerAveragePrices(testName));

        // Weapon Preset Testing
        //string testName = "gambling_weapon_mystery_box";
        //var testProps = config.Items[testName];
        //containerAveragePrices.Add(testName, GetPresetContainerAveragePrices(testName));

        //gamblerData.logger.Info("\n\n\nNUMBER2\n\n\n");

        //string testName2 = "gambling_late_game_weapon_mystery_box";
        //var testProps2 = config.Items[testName2];
        //containerAveragePrices.Add(testName2, GetRewardcontainerAveragePrices(testName2));

        // Helmet Testing
        //string testName = "gambling_armor_mystery_box";
        //var testProps = config.Items[testName];
        //containerAveragePrices.Add(testName, GetPresetContainerAveragePrices(testName));

        foreach (var (name, props) in config.Items)
        {
            if (!props.enable || !props.sold_by_trader || !containerData.Containers.ContainsKey(name) || props.manual_pricing) continue;

            var currentRewards =  containerData.Containers[name];
            //gamblerData.logger.Success($"{name}");

            // iterate over each index and average the price per index
            if (currentRewards.RewardType == "Item" && currentRewards.RewardContainer is null)
            {
                //currentPrices = GetItemcontainerAveragePrices(name);
                containerAveragePrices.Add(name, GetAverageItemcontainerAveragePrices(name));
            }
            // find the index of the original container and get the average price
            else if (currentRewards.RewardType == "Item" && currentRewards.RewardContainer is not null)
            {
                containerAveragePrices.Add(name, GetRewardcontainerAveragePrices(name));
            }
            else if (currentRewards.RewardType == "Preset" && currentRewards.RewardContainer is null)
            {
                containerAveragePrices.Add(name, GetPresetContainerAveragePrices(name));
            }
            else if (currentRewards.RewardType == "Preset" && currentRewards.RewardContainer is not null)
            {
                containerAveragePrices.Add(name, GetRewardcontainerAveragePrices(name));
            }
        }
        

        //gamblerData.logger.Success("Printing Container Average Prices...");
        //gamblerData.logger.Info($"{JsonSerializer.Serialize(containerAveragePrices, options)}");
        GenerateOddsPrices();
        //gamblerData.logger.Success("Iterating throught Loadouts...");
        
        foreach (var (name, props) in config.Items)
        {

            if (!props.enable || !props.sold_by_trader || !containerData.Containers.ContainsKey(name) || props.manual_pricing) continue;

            var currentRewards = containerData.Containers[name];

            // only for gambling_loadout_mystery_box currently...
            if (currentRewards.RewardType == "Container" && currentRewards.RewardContainer is null)
            {
                //gamblerData.logger.Success($"loadout name = {name}");
                SetLoadoutPrice(name);
            }
            else if (currentRewards.RewardType == "Container" && currentRewards.RewardContainer is not null)
            {
                //gamblerData.logger.Info($"Setting container price {name}");
                SetLoadoutRewardsContainerPrice(name);
            }
        }
        

        //gamblerData.logger.Info("GerneratecontainerAveragePrices...");
        //gamblerData.logger.Info($"{loyaltyLevelPrices.Count}");
        gamblerData.logger.Info($"{JsonSerializer.Serialize(loyaltyLevelPrices, options)}");

        //gamblerData.logger.Success("Weapon Mystery Box Prices per tier:");
        //gamblerData.logger.Info($"{JsonSerializer.Serialize(containerAveragePrices["gambling_weapon_mystery_box"], options)}");
    }

    // returns a list containing the average price per tier of a "Preset" only container
    // has to handle weapons, armors, and helmets
    private List<double> GetPresetContainerAveragePrices(string containerName)
    {
        gamblerData.logger.Success($"GetPresetContainerAveragePrices() name = {containerName}");
        List<string> badHelmetSlots = ["helmet_top", "helmet_back", "helmet_ears", "Helmet_top", "Helmet_back", "Helmet_ears"];
        List<string> badArmorSlots = ["Soft_armor_front", "soft_armor_front",  "Soft_armor_back", "soft_armor_back", "Soft_armor_left", "soft_armor_left", "Soft_armor_right", "soft_armor_right", "Groin", "Groin_back", "Collar", "Shoulder_l", "Shoulder_r"];
        // contains all the prices for every item for all tiers
        List<List<double>> allItemPrices = [];
        var containerData = gamblerData.LootBoxData;
        foreach (var rewards in containerData.Containers[containerName].Rewards) // tiers
        {
            // prices of a containers current index
            List<double> currentIndexPrices = [];
            foreach (var reward in rewards) // presets
            {
                double sumPresetPrice = 0;
                var items = reward.Items;
                int indexCount = 0; // Test code for pricing per weapon type: AR, smg, pistol,...
                gamblerData.logger.Success("\nNext Preset...\n");
                foreach (var item in items) // preset items
                {
                    if (containerName.Contains("helmet")) //bad helmet slots
                    {
                        if (badHelmetSlots.Contains(item.slotId)) continue;
                    }
                    else if (containerName.Contains("armor")) //bad armor slots
                    {
                        if (badArmorSlots.Contains(item.slotId)) continue;
                    }
                    else if (containerName.Contains("weapon")) // default attachments
                    {
                        // TEST CODE (REMOVE) for pricing per weapon type: AR, smg, pistol,...
                        //var tables = gamblerData.templateTable;
                        //var parent = tables.Items[item._tpl].Parent;
                        //if(indexCount == 0 && parent != "5447b6254bdc2dc3278b4568") break; // Snipers
                        // TEST CODE (REMOVE)

                        if (gamblerData.config.weapon_base_attachments.Contains(item._tpl)) continue;
                    }
                    var currentPrice = GetItemPrice(item._tpl, IsAmmo(containerName), containerName);
                    gamblerData.logger.Info($"price for item {GetItemDbName(item._tpl)} tpl = {item._tpl} price = {currentPrice}");
                    sumPresetPrice += currentPrice;
                    indexCount++;
                }
                //gamblerData.logger.Info($"\n");

                // TEST CODE (REMOVE) for pricing per weapon type: AR, smg, pistol,...
                /*
                if(sumPresetPrice != 0)
                {
                    currentIndexPrices.Add(sumPresetPrice); // add preset price to current tier
                    continue;
                }
                */
                // TEST CODE (REMOVE)

                // REMOVE IF TESTING PRICES PER WEAPON TYPE
                currentIndexPrices.Add(sumPresetPrice); // add preset price to current tier
            }
            //gamblerData.logger.Info($"\n");
            gamblerData.logger.Info($"count = {currentIndexPrices.Count}");

            //gamblerData.logger.Info($"\n");
            gamblerData.logger.Info($"{containerName} Prices for index = {string.Join(", ", currentIndexPrices)}");
            allItemPrices.Add(currentIndexPrices); // add all current tiered prices
        }

        // Now need to iterate over allItemPrices and average the price over the amount of presets
        List<double> averageTieredPrices = [];
        foreach (var items in allItemPrices)
        {
            var sum = items.Sum();
            var count = items.Count;
            averageTieredPrices.Add(sum / count);
        }
        return averageTieredPrices;
    }

    // returns a list containing the average price per tier of an "Item" only container
    private List<double> GetAverageItemcontainerAveragePrices(string containerName)
    {
        // contains all the prices for every item for all tiers
        List<List<double>> allItemPrices = [];
        var containerData = gamblerData.LootBoxData;
        // iterate over the current tiered rewards and get price of all rewards per tier
        foreach (var rewards in containerData.Containers[containerName].Rewards)
        {
            // prices of a containers current index
            List<double> currentIndexPrices = [];
            foreach (var reward in rewards)
            {
                currentIndexPrices.Add(GetItemPrice(reward.Item, IsAmmo(containerName), containerName));
            }
            //gamblerData.logger.Info($"{containerName} Prices for index = {string.Join(", ", currentIndexPrices)}");
            allItemPrices.Add(currentIndexPrices);
        }
        // iterate over currentIndexPrices and average the price over the amount of items.
        List<double> averageTieredPrices = [];
        foreach (var items in allItemPrices)
        {
            var sum = items.Sum();
            var count = items.Count;
            averageTieredPrices.Add(sum / count);
        }
        return averageTieredPrices;
    }

    private double GetItemPrice(MongoId item, bool isAmmo, string containerName)
    {
        var itemHelper = gamblerData.itemHelper;
        var containerConfig = gamblerData.config.Items[containerName];
        // will have to add overridePrices at some point after testing the prices...
        if(gamblerData.config.override_prices.TryGetValue(item, out var overridePrice))
        {
            if(isAmmo)
            {
                int average = containerConfig.amount_generated.Sum();
                int count = containerConfig.amount_generated.Count();
                return overridePrice * (average / count);
            }
            else return overridePrice;
        }

        var traderPrice = GetTraderAssortPrice(item);
        var dynamicPrice = itemHelper.GetDynamicItemPrice(item); // will be null if not found
        double fleaPrice;
        // setup flea price
        if(dynamicPrice is null) fleaPrice = 0;
        else fleaPrice = (double)dynamicPrice;

        double price;
        if (traderPrice != 0 && fleaPrice == 0)
        {
            price = traderPrice;
        }
        else if (traderPrice == 0 && fleaPrice != 0)
        {
            price = fleaPrice;
        }
        else
        {
            price = Math.Min(traderPrice, fleaPrice);
        }

        if (price == 0)
        {
            // Item is not sold by trader or flea, must use handbook price. Nuclear option... Handbook sucks...
            price = itemHelper.GetItemMaxPrice(item);
            //gamblerData.logger.Error($"{item} only has handbook price = {price}");
        }

        if (isAmmo)
        {
            //gamblerData.logger.Success($"item {item} has price = {price * 30.5}");
            //return price;
            //return price * 30.5;
            int average = containerConfig.amount_generated.Sum();
            int count = containerConfig.amount_generated.Count();
            //gamblerData.logger.Success($"average amount = {average/count}");
            return price * (average/count);
            //int amount = average
            //int amount = containerConfig.amount_generated.Sum()/containerConfig.amount_generated.Count;
        }
        else
        {
            return price;
        }
    } 

    private double GetTraderAssortPrice(MongoId item)
    {
        var tables = gamblerData.traderTable;
        double price = 0;

        // multiple traders can sell the same item. have to keep track and compare which trader sells the item cheaper
        foreach (var traderId in traderIds.Keys)
        {
            var traderAssort = tables[traderId].Assort;
            foreach (var currentAssortItem in traderAssort.Items)
            {
                if(currentAssortItem.Template == item && currentAssortItem.SlotId == "hideout")
                {
                    var id = currentAssortItem.Id;
                    var currentPrice = (double)traderAssort.BarterScheme[id][0][0].Count;
                    var barterTpl = traderAssort.BarterScheme[id][0][0].Template;

                    if (barterTpl == Money.ROUBLES)
                    {
                        if(price == 0 || currentPrice < price) price = currentPrice;
                    }
                    else if (currencyPrices.TryGetValue(barterTpl, out var currencyPrice))
                    {
                        currentPrice *= currencyPrice;
                        if (price == 0 || currentPrice < price) price = currentPrice;
                    }
                    else continue; // not a valid assort item???
                }
            }
        }
        return price;
        //return 0; // no trader sells the item
    }

    // Sets the the price in loyaltyLevelPrices for the loadout container by using the already determined prices of its rewards
    private void SetLoadoutPrice(string containerName)
    {
        var containerData = gamblerData.LootBoxData;
        // iterate though the rewards per tier and evaluate the average price per tier
        foreach (var rewards in containerData.Containers[containerName].Rewards) // tiers
        {
            double sum = 0;
            foreach (var reward in rewards)
            {
                double rewardPrice = loyaltyLevelPrices[reward.Item][0]; // 0th index as all the rewards have no progression
                sum += rewardPrice;
            }
            loadoutPricesPerTier.Add(sum);
        }
        // iterate through odds evalute final price with loadoutPricesPerTier
        List<double> currentOddsPrices = [];
        var containerConfig = gamblerData.config.Items[containerName];
        foreach (var currentOdds in containerConfig.odds)
        {
            double sum = 0;
            int index = 0;

            foreach (var (oddsName, odds) in currentOdds)
            {
                sum += loadoutPricesPerTier[index] * (odds / 100);
                index++;
            }
            currentOddsPrices.Add(sum);
        }
        loyaltyLevelPrices.Add(containerName, currentOddsPrices);
    }

    // iterates through containerAveragePrices and evaluates loyaltyLevelPrices from the container odds to generate the full price of the container per loyalty level.
    private void GenerateOddsPrices()
    {
    gamblerData.logger.Success("GenerateOddsPrices...");
        foreach (var (name, tieredPrices) in containerAveragePrices)
        {
            gamblerData.logger.Info($"current name = {name}");
            List<double> currentOddsPrices = [];
            var containerConfig = gamblerData.config.Items[name];
            foreach (var currentOdds in containerConfig.odds)
            {
                double sum = 0;
                int tieredPricesIndex = 0;
                //var currentTieredPrices = containerAveragePrices[name];

                foreach (var (oddsName, odds) in currentOdds)
                {
                    /*
                    var options = new JsonSerializerOptions
                    {
                        WriteIndented = true
                    };
                    gamblerData.logger.Success($"current oddsName = {oddsName} odds = {odds}");
                    gamblerData.logger.Success($"current tieredPricesIndex = {tieredPricesIndex}");
                    gamblerData.logger.Success($"current tieredPrices = ...");
                    gamblerData.logger.Info($"{JsonSerializer.Serialize(tieredPrices, options)}");
                    */

                    sum += tieredPrices[tieredPricesIndex] * (odds / 100);
                    //gamblerData.logger.Success($"sum = {sum} from {tieredPrices[tieredPricesIndex]} * {odds/100}");
                    tieredPricesIndex++;
                }
                //int roundedSum = RoundedSum(sum);
                //currentOddsPrices.Add(roundedSum);
                currentOddsPrices.Add(sum);

                //gamblerData.logger.Success($"{name} currentOddsPrices = {string.Join(", ", currentOddsPrices)}");
            }
            //gamblerData.logger.Success($"{name} currentOddsPrices = {string.Join(", ", currentOddsPrices)}");
            loyaltyLevelPrices.Add(name, currentOddsPrices);
        }
    }

    // Iterates over the container config and returns the index for the oddsName
    private int GetContainerConfigIndex(string name, string oddsName)
    {
        var config = gamblerData.config;
        // only select the first index as we don't care for possible progressive odds
        var itemOdds = config.Items[name].odds[0];

        for (int i = 0; i < itemOdds.Count; i++)
        {
            string currentOddsName = itemOdds.ElementAt(i).Key;
            if(oddsName == currentOddsName) return i;
        }

        throw new Exception($"Could not find the odds index for container {name} at oddsName {oddsName}");
        return -1;
    }

    // Loadout container has a parent RewardsContainer and prices have to be retrieve from
    // need to handle deterministic weapons at some point...
    private void SetLoadoutRewardsContainerPrice(string containerName)
    {
        var currentRewards = gamblerData.LootBoxData.Containers[containerName];
        // loop over rewards as we want to be able to handle progressive loadout
        List<double> prices = [];
        foreach (var currentItem in currentRewards.Rewards)
        {
            var rewardContainer = currentRewards.RewardContainer;
            var oddsName = currentItem[0].Item;
            int index = GetContainerConfigIndex(rewardContainer, oddsName);
            double currentPrice = loadoutPricesPerTier[index];

            /*
            if(containerAveragePrices.TryGetValue(rewardContainer, out var rewards))
            {
                currentPrice = rewards[index];
            }
            else
            {
                throw new Exception($"{containerName} not found in containerAveragePrices!!!");
            }
            */


            //var currentPrice = containerAveragePrices[rewardContainer][index];
            prices.Add(currentPrice);
        }
        //containerAveragePrices.Add(containerName, prices);
        loyaltyLevelPrices.Add(containerName, prices);
    }

    // Container has a parent RewardContainer and prices have to retrieved from already calculated prices
    private List<double> GetRewardcontainerAveragePrices(string containerName)
    {
        gamblerData.logger.Success($"GetRewardcontainerAveragePrices()... containerName = {containerName}");
        var currentRewards = gamblerData.LootBoxData.Containers[containerName];
        // loop over rewards as we want to be able to handle premium contains that have two rewards
        List<double> prices = [];
        foreach (var currentItem in currentRewards.Rewards)
        {
            var rewardContainer = currentRewards.RewardContainer;
            var oddsName = currentItem[0].Item;
            int index = GetContainerConfigIndex(rewardContainer, oddsName);
            double currentPrice = containerAveragePrices[rewardContainer][index];
            prices.Add(currentPrice);
        }
        return prices;
    }

    private string GetItemDbName(MongoId tpl)
    {
        var tables = gamblerData.templateTable;
        var item = tables.Items[tpl];
        return item.Properties.Name;
    }

    private int RoundedSum(double sum)
    {
        int roundedSum;
        if (sum < 15000)       roundedSum = (int)Math.Floor(sum / 500) * 500;
        else if (sum < 100000) roundedSum = (int)Math.Floor(sum / 1000) * 1000;
        else if(sum < 300000)  roundedSum = (int)Math.Floor(sum / 5000) * 5000;
        else                   roundedSum = (int)Math.Floor(sum / 5000) * 5000;
        return roundedSum;
    }


    private readonly Dictionary<MongoId, string> traderIds = new()
    {
        {"58330581ace78e27b8b10cee", "skier"},
        {"54cb50c76803fa8b248b4571", "Prapor"},
        {"5c0647fdd443bc2504c2d371", "Jaegor"},
        {"5a7c2eca46aef81a7ca2145d", "Mechanic"},
        {"5935c25fb3acc3127c3d8cd9", "Peacekeeper"},
        {"5ac3b934156ae10c4430e83c", "Ragman"}
    };

    /*
    readonly Dictionary<string, MongoId> currencyTypes = new()
        {
            { Money.ROUBLES, "Roubles" },
            { Money.DOLLARS, "Dollars" },
            { Money.EUROS, "Euros" }
        };
    */
    readonly Dictionary<string, double> currencyPrices = new()
        {
            { Money.DOLLARS, 136 },
            { Money.EUROS, 158 }
        };
    private static bool IsAmmo(string containerName)
    {
        if(containerName.Contains("ammo")) return true;
        return false;
    }

    private void WeaponMysteryPriceGenerate()
    {
        Dictionary<string, int[]> containers = new()
        {
          { "Pistol", new [] { 90414, 66351, 28983, 31426 } },
          { "Shotgun", new[] { 128500, 98820, 45446, 33559 } },
          { "SMG", new[] { 170327, 116243, 65990, 53427 } },
          { "Assault Rifle", new[] { 244056, 164619, 75960, 69858 } },
          { "Sniper", new[] { 217125, 132851, 79773, 61758} },
          { "DMR", new[] { 318379, 194458, 104140, 90106 } }
        };

        foreach (var (name, values) in containers)
        {
            double LL4 = ((values[0] * .60) + (values[1] * .30) + (values[2] * .075) + (values[3] * .025));
            double LL3 = ((values[0] * .10) + (values[1] * .60) + (values[2] * .25) + (values[3] * .05));
            double LL2 = (values[1] * .10) + (values[2] * .60) + (values[3] * .30);
            double LL1 = (values[2] * .40) + (values[3] * .60);
            gamblerData.logger.Success($"\n{name}:");
            gamblerData.logger.Success($"LL4: = {LL4}");
            gamblerData.logger.Success($"LL3: = {LL3}");
            gamblerData.logger.Success($"LL2: = {LL2}");
            gamblerData.logger.Success($"LL1: = {LL1}");
            
        }
        gamblerData.logger.Success($"\n");

        //Wallet Prices
        var euroPrice = (10000 * 0.015) + (5000 * 0.035) + (2500 * 0.05) + (1000 * .10) + (500 * .15) + (250 * .25) + (100 * .25) + (50 * .15);
        gamblerData.logger.Success($"Euro wallet price = {euroPrice}");

        var roublePrice = (2000000 * 0.025) + (1000000 * 0.050) + (500000 * 0.075) + (250000 * .10) + (100000 * .25) + (50000 * .25) + (25000 * .15) + (10000 * .10);
        gamblerData.logger.Success($"Rouble wallet price = {roublePrice}");



    }

}