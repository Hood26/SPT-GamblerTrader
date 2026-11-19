using SPT_GamblerTrader_CSharp;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Enums;

namespace HoodsEnergyDrinks_CSharp;

class GamblerTraderHelper(GamblerData gamblerData)
{
    private readonly GamblerData gamblerData = gamblerData;

    public void AddSingleItemToTrader(string traderId)
    {
        //gamblerData.logger.Success($"Adding mystery boxes to Gambler LoyaltyLvl = {gamblerData.loyaltyLevel}");
        foreach (var (name, props) in gamblerData.lootBoxInfo.Items)
        {
            //gamblerData.logger.Info($"Adding {name} to trader with id {traderId}");
            var itemProps = gamblerData.config.Items[name];
            var currencyType = getCurrencyType(itemProps.trader_currency_type);
            if (itemProps.enable && itemProps.sold_by_trader)
            {
                var newItem = gamblerData.assortCreator.CreateSingleAssortItem(props._id)
                    //.AddUnlimitedStackCount()
                    //.AddStackCount(0) //use this for items that aren't unlocked yet
                    .AddBuyRestriction(itemProps.trader_stock)
                    .AddLoyaltyLevel(1);
                if (itemProps.barter is not null)
                {
                    foreach (var (item, amount) in itemProps.barter)
                    {
                        newItem.AddBarterCost(item, amount);
                    }
                }
                else
                {
                    if (itemProps.progressive)
                    {
                        newItem.AddMoneyCost(currencyType, itemProps.progressive_prices[gamblerData.loyaltyLevel-1]);
                    }
                    else
                    {
                        newItem.AddMoneyCost(currencyType, itemProps.trader_price_roubles);
                    }
                }
                
                if(gamblerData.loyaltyLevel >= gamblerData.config.Items[name].loyalty_level)
                {
                    //gamblerData.logger.Success($"unlimited stacks for {name} for current loyalty = {gamblerData.loyaltyLevel}");
                    newItem.AddUnlimitedStackCount();
                }
                else
                {
                    //gamblerData.logger.Error($"loyalty too low for {name} for current loyalty = {gamblerData.loyaltyLevel}");
                    newItem.AddStackCount(0);
                }
                
                newItem.Export(traderId);
            }
        }
    }

        // Defaults to Roubles if currencyType is invalid
    public MongoId getCurrencyType(string currencyType)
    {
        Dictionary<string, MongoId> currencyTypes =  new()
        {
            {"roubles", Money.ROUBLES},
            {"dollars", Money.DOLLARS},
            {"euros", Money.EUROS}
        };

        if(currencyTypes.TryGetValue(currencyType, out var result))
        {
            return result;
        }

        return Money.ROUBLES;
    }
}