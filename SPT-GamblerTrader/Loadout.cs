using SPT_GamblerTrader_CSharp;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Eft.Inventory;

public class Loadout(GamblerData gamblerData, Gamble gamble)
{
    private readonly GamblerData gamblerData = gamblerData;
    private readonly Gamble gamble = gamble;
    private readonly LoadoutUtil util = new(gamblerData.logger, gamblerData.templateTable, gamble);
    // Keeps track of vest storage for magazines. 1 = filled slot
    private int[]? vestStorageFilledSlots;
    private List<string> loadoutTpls = [];
    private string? rewardContainer;
    private int rewardIndex;
    //private bool helmetHasHeadset = false;

    public void GenerateLoadout()
    {
        var isProgressive = false;
        rewardIndex = gamble.GetIndex(true);
        if (rewardIndex == -1) return;
        var containerProps = gamblerData.LootBoxData.Containers[gamble.containerName];
        gamble.containerName = containerProps.RewardContainer ?? gamble.containerName;
        var amountOfRewardContainers = gamblerData.LootBoxData.Containers[gamble.containerName].Rewards[rewardIndex].Count();
        rewardContainer = gamble.containerName;
        int vestIndex = 0;
        bool isArmoredRig = false;
        string armorContainer = "", vestContainer = "";
        for (int i = 0; i < amountOfRewardContainers; i++)
        {
            // Handles premium loadout. Randomized between Mid Game & Late Game each piece of loadout generation
            if(gamblerData.originalContainerName == "gambling_premium_loadout_mystery_box")
            {
                //gamblerData.logger.Success("Premium loadout detected! randomizing index per item...");
                rewardIndex = RandomPremiumRewardIndex();
                //gamblerData.logger.Success($"new index = {rewardIndex}");
            }
            gamble.containerName = gamblerData.LootBoxData.Containers[rewardContainer].Rewards[rewardIndex].ElementAt(i).Item;
            gamble.OpenReward();

            if (gamble.containerName.Contains("armor"))
            {
                if (util.IsArmoredRig(gamble.presetCreator.baseTpl))
                {
                    isArmoredRig = true;
                    armorContainer = gamble.containerName;
                    vestIndex = i;
                    i++; // Skip vest generation
                }
                else
                {
                    vestContainer = gamblerData.LootBoxData.Containers[rewardContainer].Rewards[rewardIndex].ElementAt(i+1).Item;
                    vestIndex = i + 1;
                }
            }
            loadoutTpls.Add(gamble.presetCreator.baseTpl);
        }

        ProcessHeadwear();

        var caliberName = gamble.presetCreator.caliber;;
        var magazineTpl = gamble.presetCreator.magazineTpl;
        var magazineCapacity = gamble.presetCreator.magazineCapacity;
        var vestTpl = gamble.itemsWithModsToAdd[vestIndex][0].Template;
        var vestId = gamble.itemsWithModsToAdd[vestIndex][0].Id;
        // Used to keep information of what slots are filled
        var rigProps = util.GetItemProps(vestTpl);
        vestStorageFilledSlots = new int[rigProps.Properties.Grids.Count()];
        // Determine ammunition from weapon calibor
        gamble.containerName = "gambling_ammo_" + caliberName;
        int ammoIndex = util.LoadoutAmmoMap(rewardIndex);
        var chosenAmmo = gamble.GetReward(ammoIndex);
        var ammoTpl = chosenAmmo?.Item;

        // Store ammo in rig if magazine can only be chambered
        if (gamble.presetCreator.isBadMagazine || gamble.presetCreator.isBadWeapon)
        {
            //gamblerData.logger.Error("ISBADAMMO!!!!!!!!!!!!!!!!!!!!!!!!");
            MongoId firstAmmoId = new();
            int ammoSlotId = StorageItemIndex(ammoTpl, vestTpl);
            vestStorageFilledSlots[ammoSlotId] = 1; // index is filled with an item
            ammoSlotId += 1; // vests count from 1 instead of 0 for some reason, so we must add 1 to result
            string slot = util.SetSlotId(vestTpl, ammoSlotId);
            Item vestAmmo = gamble.NewItem(ammoTpl, firstAmmoId, magazineCapacity * 4, vestId, slot.ToString());
            gamble.itemsWithModsToAdd[vestIndex].Add(vestAmmo);

        }
        else // Store magazines in rig
        {
            // Reroll armored rig or vest if the magazine doesn't fit
            while (StorageItemIndex(magazineTpl, vestTpl) == -1)
            {
                gamble.itemsWithModsToAdd[vestIndex].Clear();
                if (isArmoredRig)
                {
                    gamble.containerName = armorContainer;
                }
                else
                {
                    gamble.containerName = vestContainer;
                }
                var currentIndex = gamble.GetIndex(isProgressive);
                var reward = gamble.GetReward(currentIndex);
                if (isArmoredRig)
                {
                    var newPresetCreator = new PresetCreator(gamblerData);
                    var armoredRigPreset = newPresetCreator.CreatePreset(reward, gamble.containerName, currentIndex); // index does nothing...
                    gamble.itemsWithModsToAdd[vestIndex] = armoredRigPreset;
                    
                }
                else
                {
                    MongoId newVestId = new();
                    var newVest = new List<Item> { gamble.NewItem(reward.Item, newVestId, 1) };
                    gamble.itemsWithModsToAdd[vestIndex] = newVest;
                }

                vestTpl = gamble.itemsWithModsToAdd[vestIndex][0].Template;
                vestId = gamble.itemsWithModsToAdd[vestIndex][0].Id;
                rigProps = util.GetItemProps(vestTpl);
                vestStorageFilledSlots = new int[rigProps.Properties.Grids.Count()];
            }

            AddMagazineToRig(vestTpl, vestId, vestIndex, ammoTpl, magazineTpl, magazineCapacity);
            if (!gamble.presetCreator.isDrumMagazine)
            {
                AddMagazineToRig(vestTpl, vestId, vestIndex, ammoTpl, magazineTpl, magazineCapacity);
                if(rewardIndex > 1) // Mid & Late Game Loadouts
                {
                    AddMagazineToRig(vestTpl, vestId, vestIndex, ammoTpl, magazineTpl, magazineCapacity);
                }
            }
        }
        // Add ammo to weapon
        if (!gamble.presetCreator.isBadWeapon)
        {
            MongoId weaponMagazineAmmoId = new();
            Item weaponMagazineAmmo = gamble.NewItem(ammoTpl, weaponMagazineAmmoId, magazineCapacity, gamble.presetCreator.magazineId, "cartridges");
            gamble.itemsWithModsToAdd[0].Add(weaponMagazineAmmo);
            
        }

        // Add Grenades to rig
        List<MongoId> badRigs = ["628cd624459354321c4b7fa2"]; // Tasmanian Tiger SK plate carrier (MultiCam Black)
        gamble.containerName = "gambling_loadout_grenade";
        var grenadeReward = gamble.GetReward(rewardIndex);
        if (grenadeReward is not null)
        {
            AddItemToRig(vestTpl, vestId, vestIndex, grenadeReward.Item);
            var extraGrenadeRoll = gamble.RandomRoll();
            if (rewardIndex == 2 && !badRigs.Contains(vestTpl))
            {
                if (extraGrenadeRoll > 50)
                {
                    AddItemToRig(vestTpl, vestId, vestIndex, grenadeReward.Item);
                }
            }
            else if (rewardIndex == 3 && !badRigs.Contains(vestTpl))
            {
                if (extraGrenadeRoll > 25)
                {
                    AddItemToRig(vestTpl, vestId, vestIndex, grenadeReward.Item);
                }
            }
        }

        var backpack = gamble.itemsWithModsToAdd[(int)LoadoutIndex.Backpack];
        var backpackId = gamble.itemsWithModsToAdd[(int)LoadoutIndex.Backpack][0].Id;
        var backpackTpl = gamble.itemsWithModsToAdd[(int)LoadoutIndex.Backpack][0].Template;
        var tables = gamblerData.templateTable;

        // In the future... instead of ids should use backpack size
        MongoId slingBackpack = "5ab8f04f86f774585f4237d8";
        MongoId vkbpBackpack  = "5ab8ee7786f7742d8f33f0b9";

        // Add Meds to Backpack
        // This is garbage code but fuck it
        if(backpackTpl == slingBackpack)
        {
            int bandageChance = Random.Shared.Next(2);
            gamble.containerName = "gambling_loadout_heavy_bandage";
            var heavyBleedReward = gamble.GetReward(rewardIndex);
            AddItemToBackpack(heavyBleedReward.Item, backpackTpl, backpackId, 0, 0, ItemRotation.Horizontal);
            if (bandageChance == 0)
            {
                AddItemToBackpack(heavyBleedReward.Item, backpackTpl, backpackId, 0, 1, ItemRotation.Horizontal);
            }

            gamble.containerName = "gambling_loadout_light_bandage";
            var lightBleedReward = gamble.GetReward(rewardIndex);
            AddItemToBackpack(lightBleedReward.Item, backpackTpl, backpackId, 1, 0, ItemRotation.Horizontal);
            if (bandageChance == 0) // Army bandage
            {
                AddItemToBackpack(lightBleedReward.Item, backpackTpl, backpackId, 0, 1, ItemRotation.Horizontal);
            }

            gamble.containerName = "gambling_loadout_splint";
            var splingReward = gamble.GetReward(rewardIndex);
            AddItemToBackpack(lightBleedReward.Item, backpackTpl, backpackId, 1, 1, ItemRotation.Horizontal);

            gamble.containerName = "gambling_loadout_healing";
            var healingReward = gamble.GetReward(rewardIndex);
            ItemRotation healingRotation = ItemRotation.Horizontal;
            if (healingReward.Item == "590c661e86f7741e566b646a") // Car first aid kit
            {
                healingRotation = ItemRotation.Vertical;
            }
            AddItemToBackpack(healingReward.Item, backpackTpl, backpackId, 2, 0, healingRotation);
            if (healingReward.Item == "5755356824597772cb798962") // AI-2 medkit
            {
                AddItemToBackpack(healingReward.Item, backpackTpl, backpackId, 2, 1, ItemRotation.Horizontal);
            }
        }
        else if (backpackTpl == vkbpBackpack)
        {
            gamble.containerName = "gambling_loadout_heavy_bandage";
            var heavyBleedReward = gamble.GetReward(rewardIndex);
            AddItemToBackpack(heavyBleedReward.Item, backpackTpl, backpackId, 0, 0, ItemRotation.Horizontal);
            if (heavyBleedReward.Item != "5e8488fa988a8701445df1e4") // CALOK-B
            {
                AddItemToBackpack(heavyBleedReward.Item, backpackTpl, backpackId, 0, 1, ItemRotation.Horizontal);
            }

            gamble.containerName = "gambling_loadout_light_bandage";
            var lightBleedReward = gamble.GetReward(rewardIndex);
            AddItemToBackpack(lightBleedReward.Item, backpackTpl, backpackId, 1, 0, ItemRotation.Horizontal);
            if (lightBleedReward.Item != "5751a25924597722c463c472") // Army bandage
            {
                AddItemToBackpack(lightBleedReward.Item, backpackTpl, backpackId, 1, 1, ItemRotation.Horizontal);
            }

            gamble.containerName = "gambling_loadout_healing";
            var healingReward = gamble.GetReward(rewardIndex);
            ItemRotation healingRotation = ItemRotation.Horizontal;
            if (healingReward.Item == "590c661e86f7741e566b646a") // Car first aid kit
            {
                healingRotation = ItemRotation.Vertical;
            }
            AddItemToBackpack(healingReward.Item, backpackTpl, backpackId, 2, 0, healingRotation);
            if (healingReward.Item == "5755356824597772cb798962") // AI-2 medkit
            {
                AddItemToBackpack(healingReward.Item, backpackTpl, backpackId, 2, 1, ItemRotation.Horizontal);
            }

            gamble.containerName = "gambling_loadout_splint";
            var splingReward = gamble.GetReward(rewardIndex);
            AddItemToBackpack(splingReward.Item, backpackTpl, backpackId, 3, 0, ItemRotation.Horizontal);
            AddItemToBackpack(splingReward.Item, backpackTpl, backpackId, 3, 1, ItemRotation.Horizontal);
        }
        else
        {
            gamble.containerName = "gambling_loadout_heavy_bandage";
            var heavyBleedReward = gamble.GetReward(rewardIndex);
            bool heavybleadStack = false, lightbleedStack = false;
            AddItemToBackpack(heavyBleedReward.Item, backpackTpl, backpackId, 0, 0, ItemRotation.Horizontal);
            if(heavyBleedReward.Item != "5e8488fa988a8701445df1e4") // CALOK-B
            {
                heavybleadStack = true;
                AddItemToBackpack(heavyBleedReward.Item, backpackTpl, backpackId, 0, 1, ItemRotation.Horizontal);
            }

            gamble.containerName = "gambling_loadout_light_bandage";
            var lightBleedReward = gamble.GetReward(rewardIndex);
            AddItemToBackpack(lightBleedReward.Item, backpackTpl, backpackId, 1, 0, ItemRotation.Horizontal);
            if (lightBleedReward.Item != "5751a25924597722c463c472") // Army bandage
            {
                lightbleedStack = true;
                AddItemToBackpack(lightBleedReward.Item, backpackTpl, backpackId, 1, 1, ItemRotation.Horizontal);
            }

            gamble.containerName = "gambling_loadout_healing";
            var healingReward = gamble.GetReward(rewardIndex);
            ItemRotation healingRotation = ItemRotation.Horizontal;
            if(healingReward.Item == "590c661e86f7741e566b646a") // Car first aid kit
            {
            healingRotation = ItemRotation.Vertical; 
            }
            AddItemToBackpack(healingReward.Item, backpackTpl, backpackId, 2, 0, healingRotation);
            if (healingReward.Item == "5755356824597772cb798962") // AI-2 medkit
            {
                AddItemToBackpack(healingReward.Item, backpackTpl, backpackId, 2, 1, ItemRotation.Horizontal);
            }

            gamble.containerName = "gambling_loadout_splint";
            var splingReward = gamble.GetReward(rewardIndex);
            //AddItemToBackpack(splingReward.Item, backpackTpl, backpackId, 0, 4, "Horizontal");

            //gamblerData.logger.Success($"heavyBleadStack = {heavybleadStack} lightBleadStack = {lightbleedStack}");
            if(heavybleadStack) AddItemToBackpack(splingReward.Item, backpackTpl, backpackId, 0, 2, ItemRotation.Horizontal);
            else AddItemToBackpack(splingReward.Item, backpackTpl, backpackId, 0, 1, ItemRotation.Horizontal);

            if(heavyBleedReward.Item != "5e8488fa988a8701445df1e4") // CALOK-B
            {
                if (lightbleedStack) AddItemToBackpack(splingReward.Item, backpackTpl, backpackId, 1, 2, ItemRotation.Horizontal);
                else AddItemToBackpack(splingReward.Item, backpackTpl, backpackId, 1, 1, ItemRotation.Horizontal);
            }
        }
        CleanLoadout();
    }

    // Handles and rerolls any incompatible helmets, headsets, and earpieces
    private void ProcessHeadwear()
    {
        int maxRolls = 0;
        int maxAttempts = 8;
        //var helmetTpl = gamble.itemsWithModsToAdd[(int)LoadoutIndex.Helmet][0].Template;
        var headsetTpl = gamble.itemsWithModsToAdd[(int)LoadoutIndex.Headset][0].Template;
        var facecoverTpl = gamble.itemsWithModsToAdd[(int)LoadoutIndex.Facecover][0].Template;
        bool helmetHasHeadset = util.HelmetBlocksEarPiece(gamble.itemsWithModsToAdd[(int)LoadoutIndex.Helmet]);
        //bool facecoverBlocksHelmet = FacecoverBlocksHeadwear(gamble.itemsWithModsToAdd[(int)LoadoutIndex.Facecover][0].Template);
        if (helmetHasHeadset) // Helmet already has headset integrated
        {
            gamble.itemsWithModsToAdd[(int)LoadoutIndex.Headset].Clear();
        }
        else // Reroll Earpiece if it is incompatible with helmet
        {
            foreach (var currentItem in gamble.itemsWithModsToAdd[(int)LoadoutIndex.Helmet])
            {
                if (maxRolls > maxAttempts) break;

                var currentHelmetItemTpl = currentItem.Template;
                while (!util.IsCompatible(currentHelmetItemTpl, headsetTpl))
                {
                    // Probably no possible working combination
                    if (maxRolls > maxAttempts)
                    {
                        //gamblerData.logger.Error("No Possible Headset combination!");
                        gamble.itemsWithModsToAdd[(int)LoadoutIndex.Headset].Clear();
                        headsetTpl = "6ac9b184f5a77694015816bf";
                        break;
                    }
                    //gamblerData.logger.Error("Rerolling Incompatible Headset!");
                    RerollItem((int)LoadoutIndex.Headset);
                    headsetTpl = gamble.itemsWithModsToAdd[(int)LoadoutIndex.Headset][0].Template;
                    maxRolls++;
                }
            }
        }
        maxRolls = 0;
        foreach (var currentItem in gamble.itemsWithModsToAdd[(int)LoadoutIndex.Helmet])
        {
            if (maxRolls > maxAttempts) break;

            var currentHelmetItemTpl = currentItem.Template;
            while (!util.IsCompatible(facecoverTpl, currentHelmetItemTpl) || !util.IsCompatible(headsetTpl, facecoverTpl) || util.FacecoverBlocksHeadwear(facecoverTpl) || util.HelmetBlocksFacecover(currentHelmetItemTpl))
            {
                // Probably no possible working combination
                if(maxRolls > maxAttempts)
                {
                    //.logger.Error("No Possible Facecover combination!");
                    gamble.itemsWithModsToAdd[(int)LoadoutIndex.Facecover].Clear();
                    break;
                }
                //gamblerData.logger.Error("Rerolling Incompatible Facecover!");
                RerollItem((int)LoadoutIndex.Facecover);
                facecoverTpl = gamble.itemsWithModsToAdd[(int)LoadoutIndex.Facecover][0].Template;
                maxRolls++;
                //gamblerData.logger.Error($"Updating Maxrolls = {maxRolls}");
            }
            
        }


        //var testFacecover = "68bee23f6b0736bebc012add"; // DevTaс Samurai Menpo Mask (Purple)
        //var testHelmet = "5f60b34a41e30a4ab12a6947"; // Galvion Caiman Hybrid helmet (Grey)
        //gamblerData.logger.Success($"compatibility = {IsCompatible(testFacecover, testHelmet)}");
    }

    //  Returns the index that an item can fit inside of storage container (Rig)
    //  Returns -1 when an item cannot fit inside a storage container
    private int StorageItemIndex(MongoId itemTpl, MongoId storageItemTpl)
    {
        if (!gamble.IsValidItem(itemTpl) || !gamble.IsValidItem(storageItemTpl))
        {
            //gamblerData.logger.Info($"Invalid Item is either {itemTpl} or {storageItemTpl}");
            throw new InvalidOperationException("[Gambler Trader] StorageItemIndex() arguments contain an invalid item tpl!");
        }
        //var db = gamblerData.templateTable;
        var tables = gamblerData.templateTable;
        var itemProps = tables.Items[itemTpl];
        int? itemWidth, itemHeight;
        if (itemTpl == "5cc70093e4a949033c734312") // p90 50rd Magazine is Vertical
        {
            itemWidth = itemProps?.Properties?.Height;
            itemHeight = itemProps?.Properties?.Width;
        }
        else
        {
            itemWidth = itemProps?.Properties?.Width;
            itemHeight = itemProps?.Properties?.Height;
        }
        var storageItemProps = tables.Items[storageItemTpl];
        var storageItemGrids = storageItemProps?.Properties?.Grids;

        for (var i = 0; i < storageItemGrids?.Count(); i++)
        {
            var currentIndex = storageItemGrids.ElementAt(i);
            var currentIndexHeight = currentIndex?.Properties?.CellsV;
            var currentIndexWidth = currentIndex?.Properties?.CellsH;

            if (itemHeight <= currentIndexHeight && itemWidth <= currentIndexWidth && vestStorageFilledSlots[i] != 1)
            {
                return i;
            }
        }
        //gamblerData.logger.Error("StorageItemIndex returned -1!!!");
        return -1;
    }

    private void RerollItem(int loadoutIndex)
    {
        gamble.itemsWithModsToAdd[loadoutIndex].Clear();
        gamble.containerName = gamblerData.LootBoxData.Containers[rewardContainer].Rewards[rewardIndex].ElementAt(loadoutIndex).Item;
        var isProgressive = false;
        var currentIndex = gamble.GetIndex(isProgressive);
        var reward = gamble.GetReward(rewardIndex);
        MongoId newItemtId = new();
        var newItem = new List<Item> { gamble.NewItem(reward.Item, newItemtId, 1) };
        gamble.itemsWithModsToAdd[loadoutIndex] = newItem;
    }

    private void AddItemToRig(MongoId vestTpl, MongoId vestId, int vestIndex, MongoId newItemTpl)
    {
        //gamblerData.logger.Info($"AddItemToRig() vestTpl = {vestTpl} vestIndex = {vestIndex} newItemTpl = {newItemTpl}");
        int currentSlotId = StorageItemIndex(newItemTpl, vestTpl);
        if (currentSlotId == -1) return;
        string slot = util.SetSlotId(vestTpl, currentSlotId + 1);
        if(currentSlotId >= vestStorageFilledSlots.Length)
        {
            //gamblerData.logger.Error($"vestStorrageFilledSlots index out of bounds... for vestTpl = {vestTpl} vestIndex = {vestIndex} newItemTpl = {newItemTpl}");
            return; // index is out of bounds. Temporary fix for crashes will have to investigate issue...
            // this probably doesn't even work so fix needed in future for whatever combinations still crash during unboxing.
            // chances are very low but possible
        }
        vestStorageFilledSlots[currentSlotId] = 1;
        MongoId newItemId = new();
        int amountGenerated = 1;
        Item item = gamble.NewItem(newItemTpl, newItemId, amountGenerated, vestId, slot);
        gamble.itemsWithModsToAdd[vestIndex].Add(item);

    }

    private void AddMagazineToRig(MongoId vestTpl, MongoId vestId, int vestIndex, MongoId ammoTpl, MongoId magazineTpl, int magazineCapacity)
    {
        //gamblerData.logger.Info($"AddItemToRig() vestTpl = {vestTpl} vestIndex = {vestIndex} magazineTple = {magazineTpl} ammoTpl = {ammoTpl}");
        int currentSlotId = StorageItemIndex(magazineTpl, vestTpl);
        if (currentSlotId == -1) return;
        string slot = util.SetSlotId(vestTpl, currentSlotId + 1);
        //gamblerData.logger.Info($"AddItemToRig() currentSlotId = {currentSlotId}");
        vestStorageFilledSlots[currentSlotId] = 1;
        MongoId magazineId = new(), ammoId = new();
        int amountGenerated = 1;
        Item magazine = gamble.NewItem(magazineTpl, magazineId, amountGenerated, vestId, slot);
        Item magazineAmmo = gamble.NewItem(ammoTpl, ammoId, magazineCapacity, magazineId, "cartridges");
        gamble.itemsWithModsToAdd[vestIndex].Add(magazine);
        gamble.itemsWithModsToAdd[vestIndex].Add(magazineAmmo);
    }

    // randomize premium loadout index each roll (2-3)
    private int RandomPremiumRewardIndex()
    {
        return Random.Shared.Next(2, 4);
    }

    // Cleans up any leftover loadout indexes that have been removed. 
    private void CleanLoadout()
    {
        List<List<Item>>? items = new();

        foreach(var item in gamble.itemsWithModsToAdd)
        {
            if(item.Count != 0)
            {
                items.Add(item);
            }
        }
        gamble.itemsWithModsToAdd = items;
    }

    private void AddItemToBackpack(MongoId tpl, string backpackTpl, string backpackId, int xLocation, int yLocation, ItemRotation rotation)
    {
        

        var tables = gamblerData.templateTable;
        var backpackTemplate = tables.Items[backpackTpl];
        int largestGrid = GetLargestBackpackGrid(backpackTemplate.Id);
        string slotId = backpackTemplate.Properties.Grids.ElementAt(largestGrid).Name;

        Item item = new()
        {
            Template = tpl,
            Id = new(),
            ParentId = backpackId,
            SlotId = slotId,
            Location = new ItemLocation
            {
                X = xLocation,
                Y = yLocation,
                R = rotation
            },
            Upd = new() { StackObjectsCount = 1 }
        };
        gamble.itemsWithModsToAdd[(int)LoadoutIndex.Backpack].Add(item);
    }

    private int GetLargestBackpackGrid(MongoId backpackTpl)
    {
        if(backpackTpl == "656e0436d44a1bb4220303a0") return 0; // Mystery Ranch SATL Bridger Assault Pack (Foliage)
        var tables = gamblerData.templateTable;
        var backpackGrids= tables.Items[backpackTpl].Properties.Grids;

        List<int> gridSlots = [];

        foreach (var grid in backpackGrids)
        {
            gridSlots.Add((int)grid.Properties.CellsH * (int)grid.Properties.CellsV);
        }

        var maxSize = 0;
        foreach(int gridSize in gridSlots)
        {
            if(gridSize > maxSize) maxSize = gridSize;
        }
        return gridSlots.IndexOf(maxSize);
    }

    public enum LoadoutIndex
    {
        Weapon = 0,
        Helmet = 1,
        Headset = 2,
        Facecover = 3,
        Backpack = 4,
        Armor = 5,
        Vest = 6,
    }
}