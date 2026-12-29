namespace SPT_GamblerTrader_CSharp;
using SPTarkov.Common.Models.Logging;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Spt.Tables;

public class LoadoutUtil(ISptLogger<GamblerTrader> logger, TemplateTable templateTable, Gamble gamble)
{
    private ISptLogger<GamblerTrader> logger = logger;
    private TemplateTable templateTable = templateTable;
    private Gamble gamble = gamble;

    public bool IsCompatible(MongoId current, MongoId next)
    {
        if (current.ToString() == "6ac9b184f5a77694015816bf" || next.ToString() == "6ac9b184f5a77694015816bf") return true;
        bool currentisFound = templateTable.Items.TryGetValue(current, out var currentItem);
        if (currentisFound)
        {
            var conflictingItems = currentItem?.Properties?.ConflictingItems;
            if (conflictingItems.Contains(next))
            {
                //logger.Success($"current item {current} contains incompatibility with {next}");
                return false;
            }
        }
        bool nextisFound = templateTable.Items.TryGetValue(next, out var nextItem);
        if (nextisFound)
        {
            var conflictingItems = nextItem?.Properties?.ConflictingItems;
            if (conflictingItems.Contains(current))
            {
                //logger.Success($"current item {next} contains incompatibility with {current}");
                return false;
            }
        }
        return true;
    }

    // Determines if helmet attachments blocks the ability to equip earpieces
    public bool HelmetBlocksEarPiece(List<Item> helmetPreset)
    {
        foreach (var currentHelmetPart in helmetPreset)
        {
            bool isFound = templateTable.Items.TryGetValue(currentHelmetPart.Template, out var item);
            if (isFound)
            {
                if (item?.Properties?.BlocksEarpiece == true)
                {
                    //logger.Success($"helmet {currentHelmetPart} blocks ear piece!");
                    return true;
                }
                ;
            }
        }
        return false;
    }

    public bool HelmetBlocksFacecover(MongoId itemTpl)
    {
        bool isFound = templateTable.Items.TryGetValue(itemTpl, out var item);
        if (isFound)
        {
            if (item?.Properties?.BlocksFaceCover == true) return true;
        }
        return false;
    }

    public bool FacecoverBlocksHeadwear(MongoId itemTpl)
    {
        bool isFound = templateTable.Items.TryGetValue(itemTpl, out var item);
        if (isFound)
        {
            if (item?.Properties?.BlocksHeadwear == true) return true;
        }
        return false;
    }


    public int LoadoutAmmoMap(int index)
    {
        Dictionary<int, int> ammo = new()
        {
            {0, 0}, // scav Loadout -> scav ammo
            {1, 0}, // Early Game Loadout - > Early Game ammo
            {2, 1}, // Mid Game Loadout -> Mid Game ammo
            {3, 2}, // Late Game Loadout -> Late Game ammo
            {4, 2}  // Cursed Loadout -> Mid Game Ammo (probably change this in the future to add randomness)
                    //   - Might want to have this depend on the weapon generated. Late game weapon should have
                    //     Late game ammo.
        };
        bool isFound = ammo.TryGetValue(index, out int value);
        if (!isFound)
        {
            //logger.Error($"[Gambler Trader] LoadoutAmmoMap() Invalid index value! Index = {index}");
        }
        return value;
    }

    /* WTT Backport not needed in 5.0
    public bool IsWttBackportCustomSlotVest(MongoId itemTpl)
    {
        MongoId[] wttItems =
        [
           "693fd13aa490096a05028cc8", // Tac-Kek JayPC plate carrier (OD Green)
           "693fd1200ec97e98040bd3f9", // Tac-Kek JayPC plate carrier (Black)
           "693fd0e9deee848f70054999", // Crye Precision JPC Plate Carrier (MultiCam)
           "68948ad72c87773b9f06d73f", // 6B45 armored rig (General Purpose)
           "689479cb47e5acd1e10be986", // Ferro Concepts FCPC V5 Plate Carrier (Black Division)
           "68947a4be4bf255d1b0ca746", // First Spear Siege-R Optimized M.A.S.S. Plate Carrier (Black Division)
           "689479eb30cc5ba7be00f5ff", // Spiritus Systems LV-119 Plate Carrier (Black Division V2)
           "689479a4a733b1602007e2eb", // Spiritus Systems LV-119 Plate Carrier (Black Division V1)
           "68948b118c57a8a52301d7ae", // 6B45 armored rig (Assault)
           "68948aebd8f2b85fb705e2b0", // 6B45 armored rig (Medic)
        ];

        if (wttItems.Contains(itemTpl))
        {
            return true;
        }
        return false;
    }
    */

    public string SetSlotId(MongoId vestTpl, int slotId)
    {
        /* WTT Backport not needed in 5.0
        if (IsWttBackportCustomSlotVest(vestTpl))
        {
            return $"GridView ({slotId})";
        }
        */
        return slotId.ToString();
    }

    public bool IsArmoredRig(MongoId id)
    {
        //var db = gamblerData.templateTable;
        bool isFound = templateTable.Items.TryGetValue(id, out var item);
        if (isFound)
        {
            if (item.Properties?.Grids.Count() != 0)
            {
                return true;
            }
        }
        return false;
    }
    public TemplateItem? GetItemProps(MongoId id)
    {
        
        if (!gamble.IsValidItem(id)) return null;
        //var db = gamblerData.templateTable;
        var item = templateTable.Items[id];
        return item;
    }
}