using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Eft.Inventory;
namespace SPT_GamblerTrader_CSharp;

public class Gamble(GamblerData gamblerData, string containerName)
{
    private readonly GamblerData _gamblerData = gamblerData;
    public readonly PresetCreator presetCreator = new(gamblerData);
    public string containerName = containerName;
    public string? previousItemId;
    public AddItemsDirectRequest newItemsRequest = new()
    {
        ItemsWithModsToAdd = [],
        FoundInRaid = true,
        UseSortingTable = true
    };
    public List<List<Item>> itemsWithModsToAdd = new();

    public void NewGamble()
    {
        List<Item> items = [];

        if (containerName.Contains("loadout"))
        {
            //OpenLoadout();
            Loadout loadout = new Loadout(_gamblerData, this);
            loadout.GenerateLoadout();
        }
        else
        {
            OpenReward();
        }
        newItemsRequest.ItemsWithModsToAdd = itemsWithModsToAdd;
        newItemsRequest.FoundInRaid = _gamblerData.config.Items[containerName].found_in_raid_status;
    }


    // Opens a singular randomly chosen reward from a lootbox
    public void OpenReward()
    {
        var containerProps = _gamblerData.LootBoxData.Containers[containerName];
        var isProgressive = _gamblerData.config.Items[containerName].progressive;
        int rewardIndex = GetIndex(isProgressive);
        if (rewardIndex == -1) return;
        var reward = GetReward(rewardIndex);
        MongoId newItemId = new(); 
        string[] cursedLootBox = ["gambling_cursed_loadout_mystery_box", "gambling_cursed_weapon_mystery_box"];

        if (reward is null)
        {
            //_gamblerData.logger.Error($"[Gambler Trader] OpenReward() No valid reward found for index '{rewardIndex}'");
            return;
        }
        if (containerProps.RewardType == "Preset" && containerName == "gambling_weapon_mystery_box" && cursedLootBox.Contains(_gamblerData.originalContainerName))
        {
            reward = GetReward(4); // meme weapon index
            var preset = presetCreator.CreatePreset(reward, containerName, 4);
            itemsWithModsToAdd.Add(preset);
        }
        else if (containerProps.RewardType == "Preset")
        {
            // reward is a deterministic weapon that is that wrong type
            while (IsWrongDeterministicLoadoutWeapon(reward))
            {
                reward = GetReward(rewardIndex);
            }
            var preset = presetCreator.CreatePreset(reward, containerName, rewardIndex);
            itemsWithModsToAdd.Add(preset);
        }
        else if (reward.Item is not null)
        {
            if (IsStackable(reward.Item))
            {
                itemsWithModsToAdd.Add(new List<Item> { NewItem(reward.Item, newItemId, reward.Amount) });
            }
            else
            {
                for (var i = 0; i < reward.Amount; i++)
                {
                    itemsWithModsToAdd.Add(new List<Item> { NewItem(reward.Item, newItemId, 1) });
                    newItemId = new();
                }
            }
        }
    }

    // Returns only one rewards from a containers list of possible rewards
    public LootBoxData.Reward? GetReward(int index)
    {
        var containers = _gamblerData.LootBoxData.Containers;
        var rewards = containers[containerName].Rewards[index];
        // Reward can be from a mod that may not be installed and must be validated
        int randomRewardIndex = Random.Shared.Next(0, rewards.Count);
        _gamblerData.logger.Debug($"[Gambler Trader] GetReward() chosen index = {randomRewardIndex} from rarity index {index} from container {containerName} has {rewards.Count} possible rewards");

        if (rewards[randomRewardIndex] is null) 
        {
            return null;
        }

        else if(containers[containerName].RewardType == "Preset") return rewards[randomRewardIndex];

        else if(IsValidItem(rewards[randomRewardIndex].Item))
        {
            var reward = rewards[randomRewardIndex];
            var amountGenerated = _gamblerData.config.Items[containerName].amount_generated;
            if (amountGenerated is not null)
            {
                var randomIndex = Random.Shared.Next(0, amountGenerated.Length);
                reward.Amount = amountGenerated[randomIndex];
            }
            return reward;
        }
        //_gamblerData.logger.Info($"[Gambler Trader] GetReward() Invalid Item = {rewards[randomRewardIndex].Item}");
        return null;
    }

    // Returns the rewarding index in a container for a randomized roll
    // Default return -1 if Index could not be found.
    public int GetIndex(bool isProgressive)
    {
        float roll = RandomRoll();
        //_gamblerData.logger.Success($"GetIndex() roll = {roll}");
        int loyaltyLevel = 0;
        if(_gamblerData.originalContainerName is null) _gamblerData.originalContainerName = containerName;
        var isOriginalProgressive = _gamblerData.config.Items[_gamblerData.originalContainerName].progressive;
        if(isOriginalProgressive && containerName == _gamblerData.originalContainerName)
        {
            loyaltyLevel = _gamblerData.loyaltyLevel - 1;
            //_gamblerData.logger.Success($"Progressive LL = {loyaltyLevel} for container {containerName}");
        }
        //else _gamblerData.logger.Success($"NOT Progressive LL = {loyaltyLevel} for container {containerName}");

        var itemProps = _gamblerData.config.Items[containerName].odds[loyaltyLevel];

        float sum = 0;
        for (int i = 0; i < itemProps.Count; i++)
        {
            var currentOddsDictionary = itemProps;
            var item = currentOddsDictionary.ElementAt(i);
            //_gamblerData.logger.Info($"current odds = {item.Value}");
            sum += item.Value;
            //_gamblerData.logger.Success($"roll = {roll} sum = {sum}");
            if (roll <= sum)
            {
                var rewardContainer = _gamblerData.LootBoxData.Containers[containerName].RewardContainer;
                if (rewardContainer is null) return i;
                // Handles if RewardContainer is not the current container
                containerName = rewardContainer; // Set container to rewarding container
                var rewardContainerOdds = _gamblerData.config.Items[rewardContainer].odds[loyaltyLevel];
                for (int j = 0; j < rewardContainerOdds.Count; j++)
                {
                    var currentOdds = rewardContainerOdds.ElementAt(j);
                    //_gamblerData.logger.Info($"current odds.key = {currentOdds.Key} item.Key = {item.Key}");
                    if (currentOdds.Key == item.Key)
                    {
                        _gamblerData.logger.Debug($"[Gambler Trader] GetIndex() returning {j} for {containerName}");
                        return j;
                        
                    }
                }
            }
        }
        //_gamblerData.logger.Error($"[Gambler Trader] GetIndex() Could not find index returned -1 for container {containerName}");
        return -1;
    }

    private bool IsWrongDeterministicLoadoutWeapon(LootBoxData.Reward? reward)
    {
        var loadoutMap = new Dictionary<string, MongoId>
        {
            {"gambling_assault_rifle_loadout_mystery_box", "5447b5f14bdc2d61278b4567"},
            {"gambling_ar_weapon_mystery_box", "5447b5f14bdc2d61278b4567"},
            {"gambling_smg_loadout_mystery_box", "5447b5e04bdc2d62278b4567"},
            {"gambling_smg_weapon_mystery_box", "5447b5e04bdc2d62278b4567"},
            {"gambling_dmr_loadout_mystery_box", "5447b6194bdc2d67278b4567"},
            {"gambling_dmr_weapon_mystery_box", "5447b6194bdc2d67278b4567"},
            {"gambling_pistol_loadout_mystery_box", "5447b5cf4bdc2d65278b4567"},
            {"gambling_pistol_weapon_mystery_box", "5447b5cf4bdc2d65278b4567"},
            {"gambling_shotgun_loadout_mystery_box", "5447b6094bdc2dc3278b4567"},
            {"gambling_shotgun_weapon_mystery_box", "5447b6094bdc2dc3278b4567"},
            {"gambling_lmg_loadout_mystery_box", "5447bed64bdc2d97278b4568"},
            {"gambling_lmg_weapon_mystery_box", "5447bed64bdc2d97278b4568"},
            {"gambling_sniper_loadout_mystery_box", "5447b6254bdc2dc3278b4568"},
            {"gambling_sniper_weapon_mystery_box", "5447b6254bdc2dc3278b4568"},
            // need to handle cursed loadouts...
        };
        string originalContainerName = _gamblerData.originalContainerName;
        if(!loadoutMap.ContainsKey(originalContainerName))
        {
            //_gamblerData.logger.Error($"Container is not the correct container = {originalContainerName}");
            return false;
        }

        var build = reward.Items;
        var baseTpl = build[0]._tpl;
        if(!IsWeapon(baseTpl))
        {
            //_gamblerData.logger.Error($"Is not a weapon");
            return false;
        }

        if (loadoutMap.TryGetValue(originalContainerName, out MongoId correctWeaponType))
        {
            var currentWeaponType = GetWeaponType(baseTpl);
            //_gamblerData.logger.Success($"currentWeaponType = {currentWeaponType} correctWeaponType = {correctWeaponType}");
            if (currentWeaponType != correctWeaponType)
            {
                //_gamblerData.logger.Error($"Is Correct Weapon Type for {originalContainerName}");
                //_gamblerData.logger.Error($"returning true...\n\n");
                return true;
            }
        }
        //_gamblerData.logger.Error($"Is Wrong Weapon Type for {originalContainerName}");
        return false;
    }

    private bool IsWeapon(MongoId tpl)
    {
        var templateTable = _gamblerData.templateTable;
        var parentTpl = templateTable.Items[tpl].Parent;
        var parentItem = templateTable.Items[parentTpl];
        if (parentItem.Parent == "5422acb9af1c889c16000029") // weapon id
        {
            //gamblerData.logger.Success("currentItem is a weapon!");
            return true;
        }
        return false;
    }

    private MongoId GetWeaponType(MongoId tpl)
    {
        var templateTable = _gamblerData.templateTable;
        var item = templateTable.Items[tpl];
        return item.Parent;
    }

    public bool IsValidItem(MongoId? id) 
    {
        if (id is null) return true; // null items like coinflips are valid
        if (_gamblerData.templateTable.Items.TryGetValue((MongoId)id, out _)) return true;
        return false;
    }

    public bool IsStackable(MongoId id)
    {
        var db = _gamblerData.templateTable;
        var item = _gamblerData.templateTable.Items[id];
        if (item.Properties?.StackMaxSize > 1) return true;
        return false;
    }

    // Returns a random float between 0-100
    public float RandomRoll()
    {
        return MathF.Round(Random.Shared.NextSingle() * (100.0f - 0.0f) + 0.0f, 2);
    }

    public Item NewItem(MongoId tpl, MongoId id, int amount = 1, string parentId = "hideout", string slotId = "hideout")
    {
        Item item;
        if(tpl == "5cc70093e4a949033c734312") // p90 50rd Magazine is Vertical
        {
            item = new()
            {
                Template = tpl,
                Id = id,
                ParentId = parentId,
                SlotId = slotId,
                Location = new ItemLocation
                {
                  X = 0,
                  Y = 0,
                  R = ItemRotation.Vertical
                },
                Upd = new() { StackObjectsCount = amount > 0 ? amount : 1 }
            };
        }
        else
        {
            item = new()
            {
                Template = tpl,
                Id = id,
                ParentId = parentId,
                SlotId = slotId,
                Upd = new() { StackObjectsCount = amount > 0 ? amount : 1 }
            };
            
        }

        //_gamblerData.logger.Info($"tpl = {tpl}\n id = {id}\n parentId = {"hideout"}\n slotId = {slotId}\n\n ");
        return item;
    }
}
