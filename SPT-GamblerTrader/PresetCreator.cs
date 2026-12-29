using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
namespace SPT_GamblerTrader_CSharp;

public class PresetCreator(GamblerData gamblerData)
{
    private readonly GamblerData gamblerData = gamblerData;
    public bool isDrumMagazine, isBadMagazine, isBadWeapon;
    public int magazineCapacity = 5;
    public string caliber, magazineTpl, magazineId = "";
    public MongoId baseTpl, baseId;
    // used as the tier when indexing into attachment randomization
    private string containerName;
    private int rarityIndex;

    public List<Item> CreatePreset(LootBoxData.Reward reward, string containerName, int rarityIndex)
    {
        this.rarityIndex = rarityIndex;
        this.containerName = containerName;
        return GenerateItem(reward);
    }

    private List<Item> GenerateItem(LootBoxData.Reward reward)
    {
        List<Item> item = [];
        Dictionary<string, string> parentIdMap = []; // Map new id to original to stop collisions
        var build = reward.Items;
        MongoId randomId = new(); // New Item baseId;
        baseId = new(); // Id of the base attachment that all other attachments apply to
        baseTpl = build[0]._tpl;
        var itemHelper = gamblerData.itemHelper;
        var isWeapon = IsWeapon();

        if (isWeapon)
        {
            // isMemeWeapon
            if(containerName == "gambling_weapon_mystery_box" && rarityIndex == 4)
            {
                //gamblerData.logger.Error("isMemeWeapon! Skipping attachment randomization!");
            }
            else
            {
                var presetModRandomizer = new PresetModRandomizer(gamblerData, containerName, build, rarityIndex);
                build = presetModRandomizer.RandomizeAttachments();
            }
        }

        for (int i = 0; i < build.Count; i++)
        {
            var currentItem = build[i];
            if (i == 0)
            {
                //baseTpl = currentItem._tpl;
                baseId = currentItem._id;
                parentIdMap.Add(baseId, randomId);

                item.Add(new Item
                {
                    Id = randomId,
                    Template = currentItem._tpl
                });

            }
            else
            {
                MongoId newId = new();
                // Every _id is mapped to a newly generated _id, so every item is unique and doesn"t _id collide
                if (!parentIdMap.TryGetValue(currentItem._id, out _))
                {
                    parentIdMap.Add(currentItem._id, newId);
                }
                // Attachments with parents that are not the base Item
                if (currentItem.parentId != baseId)
                {
                    item.Add(new Item
                    {
                        Id = newId,
                        Template = currentItem._tpl,
                        ParentId = parentIdMap[currentItem.parentId],
                        SlotId = currentItem.slotId,
                        Upd = currentItem.upd != null
                            ? new Upd { Togglable = new UpdTogglable { On = true }}
                            : null
                    });
                }
                else
                {
                    if(currentItem.slotId == "mod_magazine")
                    {
                        magazineTpl = currentItem._tpl;
                        magazineId = newId;
                        isDrumMagazine = IsDrumMagazine();
                        isBadMagazine = IsBadMagazine();
                        var magazineInfo =  itemHelper?.GetItem(magazineTpl);
                        magazineCapacity = (int)magazineInfo?.Value?.Properties?.Cartridges?.ElementAt(0).MaxCount;
                    }

                    item.Add(new Item
                    {
                        Id = newId,
                        Template = currentItem._tpl,
                        ParentId = randomId,
                        SlotId = currentItem.slotId,
                        Upd = currentItem.upd != null
                            ? new Upd { Togglable = new UpdTogglable { On = true }}
                            : null
                    });
                }
            }
        }

        // need to check if weapon has no internal magazine
        if (isWeapon)
        {
            isBadWeapon = IsBadWeapon();
            //gamblerData.logger.Info($"IsBadWeapon = {isBadWeapon}");
        }

        var itemInfo = itemHelper?.GetItem(item[0].Template);
        var bsgCaliber = itemInfo?.Value?.Properties?.AmmoCaliber;
        if (bsgCaliber is not null)
        {
            caliber = CaliberConverter(bsgCaliber);
        }
        return item;
    }

    private bool IsDrumMagazine()
    {
        var itemHelper = gamblerData.itemHelper;
        var itemInfo = itemHelper?.GetItem(magazineTpl);
        if(itemInfo?.Value?.Properties?.Height == 2 && itemInfo?.Value?.Properties?.Width == 2) return true;
        return false;
    }

    private bool IsWeapon()
    {
        var tables = gamblerData.templateTable;
        var parentTpl = tables.Items[baseTpl].Parent;
        var parentItem = tables.Items[parentTpl];
        if (parentItem.Parent == "5422acb9af1c889c16000029") // weapon id
        {
            //gamblerData.logger.Success("currentItem is a weapon!");
            return true;
        }
        return false;

    }

    private bool IsBadWeapon()
    {
        //gamblerData.logger.Info($"IsBadWeapon() baseId = {baseTpl}");
        MongoId[] badWeapons =
        [
            "61f7c9e189e6fb1a5e3ea78d", // MP-18
            "5580223e4bdc2d1c128b457f", // MP-43-1C 12ga double-barrel shotgun
            "64748cb8de82c85eaf0a273a"  // MP-43 12ga sawed-off double-barrel shotgun
        ];

        if(badWeapons.Contains(baseTpl)) return true;
        return false;
    }

    // Magazine that cannot be stored in rig for loadout generator
    private bool IsBadMagazine()
    {
        MongoId[] badMagazines =
        [
            "625ff2ccb8c587128c1a01dd", // Benelli M3 Super 90 12ga 5-shell magazine cap
            "6259bdcabd28e4721447a2aa", // Benelli M3 Super 90 12ga 7-shell magazine
            "625ff3046d721f05d93bf2ee", // Benelli M3 Super 90 12ga Toni System 11-shell magazine
            "625ff31daaaa8c1130599f64", // Benelli M3 Super 90 12ga Toni System 13-shell magazine
            "625ff2eb9f5537057932257d", // Benelli M3 Super 90 12ga Toni System 9-shell magazine
            "669fcb6ed34f850baaa66446", // Browning Auto-5 12ga 4-shell magazine cap
            "6840eb96a62a326f79b6f8e8", // Browning Auto-5 12ga extended 5-shell magazine cap (Camo)
            "5f647d9f8499b57dc40ddb93", // KS-23M 23x75 3-shell magazine cap
            "5e87080c81c4ed43e83cefda", // Mossberg 590A1 12ga 8-shell magazine cap
            "55d484b44bdc2d1d4e8b456d", // MP-133 12ga 6-shell magazine
            "55d485804bdc2d8c2f8b456b", // MP-133 12ga 8-shell magazine
            "56deee15d2720bee328b4567", // MP-153 12ga 4-shell magazine cap
            "5882163e24597758206fee8c", // MP-153 12ga 5-shell magazine
            "5882163824597757561aa922", // MP-153 12ga 6-shell magazine
            "5882163224597757561aa920", // MP-153 12ga 7-shell magazine
            "56deeefcd2720bc8328b4568", // MP-153 12ga 8-shell magazine
            "6076c87f232e5a31c233d50e", // MP-155 12ga 6-shell magazine
            "633ec6ee025b096d320a3b15", // RSh-12 12.7x55 5-round cylinder
            "5ae0973a5acfc4001562206c", // Mosin Rifle 7.62x54R 5-round magazine
            "587df3a12459772c28142567", // SKS 7.62x39 10-round internal box magazine
            "67c5424826265106dd0697a4", // MXLR .308 ME 5-round magazine
            "5a78830bc5856700137e4c90", // M870 12ga 7-shell magazine
            "5a7882dcc5856700177af662", // M870 12ga 4-shell magazine cap
            "5a78832ec5856700155a6ca3", // M870 M870 12ga 10-shell magazine
            "619f54a1d25cbd424731fb99", // Chiappa Rhino .357 6-round cylinder
            "624c3074dbbd335e8e6becf3", // Chiappa Rhino 9x19 6-round cylinder
        ];

        if(badMagazines.Contains(magazineTpl)) return true;
        return false;
    }

    private string? CaliberConverter(string currentCaliber)
    {
        //gamblerData.logger.Info($"[Gambler Trader] CaliberConverter() Caliber to input = {currentCaliber}");
        
        // There are more calibers that need to be inserted...
        Dictionary<string, string> calibers = new()
        {
            {"Caliber762x25TT", "7.62x25"},
            {"Caliber9x18PM", "9x18"},
            {"Caliber9x18PMM", "9x18"},
            {"Caliber9x19PARA", "9x19"},
            {"Caliber9x21", "9x21"},
            {"Caliber9x33R", ".357"},
            {"Caliber1143x23ACP", ".45"},
            {"Caliber46x30", "4.6x30"},
            {"Caliber57x28", "5.7x28"},
            {"Caliber545x39", "5.45x39"},
            {"Caliber556x45NATO", "5.56x45"},
            {"Caliber762x35", ".300"},
            {"Caliber784x49", ".308"},
            {"Caliber68x51", "6.8x51"},
            {"Caliber762x39", "7.62x39"},
            {"Caliber762x51", "7.62x51"},
            {"Caliber762x54R", "7.62x54"},
            {"Caliber86x70", ".338"},
            {"Caliber9x39", "9x39"},
            {"Caliber366TKM", ".366"},
            {"Caliber127x55", "12.7x55"},
            {"Caliber12g", "12/70"},
            {"Caliber20g", "20/70"},
            {"Caliber23x75", "23x75"},
            {"Caliber127x33", ".50_Action"},
            {"Caliber93x64", "9.3x64"},
            {"Caliber127x99", ".50_BMG"}
        };

        calibers.TryGetValue(currentCaliber, out string? value);
        if(value is null)
        {
            gamblerData.logger.Debug($"[Gambler Trader] PresetCreator.CaliberConverter() failed to find ammo in conversion!");
        }
        return value;

        //return Calibers.TryGetValue(caliber, out string? value) ? value : null;
    }
}