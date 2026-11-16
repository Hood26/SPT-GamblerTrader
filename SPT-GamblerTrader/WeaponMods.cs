using SPTarkov.Common.Models.Logging;
namespace SPT_GamblerTrader_CSharp;

public class WeaponMods
{
    public required List<ModCategory> ModCategories { get; set; }
}

public class ModCategory
{
    public required List<string> AssaultRifle_Sights { get; set; }
    public required List<string> SniperRifle_Sights { get; set; }
    public required List<string> MarksmanRifle_Sights { get; set; }
    public required List<string> All_Sights { get; set; }
    public required List<string> Variable_Scopes { get; set; }
    public required List<string> Flashlights { get; set; }
    public required List<string> Foregrips { get; set; }


    public static List<string> GetSightCategory(ModCategory tier, string weaponType, ISptLogger<GamblerTrader> logger)
    {
        List<string> sights;
        switch (weaponType)
        {
            case "AssaultRifle_Sights":
                sights = tier.AssaultRifle_Sights;
                break;
            case "SniperRifle_Sights":
                sights = tier.SniperRifle_Sights;
                break;
            case "MarksmanRifle_Sights":
                sights = tier.MarksmanRifle_Sights;
                break;
            case "Variable_Scopes":
                sights = tier.Variable_Scopes;
                break;
            default:
                sights = tier.All_Sights;
                break;
        }
        return sights;
    }

    // returns the tiered sights with all sights combined
    public static List<string> GetAllSights(ModCategory tier, string weaponType, ISptLogger<GamblerTrader> logger)
    {
        List<string> sightList = GetSightCategory(tier, weaponType, logger);
        List<string> combinedList = new List<string>(sightList);
        combinedList.AddRange(tier.All_Sights);
        return combinedList;
    }

    public static bool IsVariableScopeMount(string scopeTpl)
    {
        string[] scopeMounts = 
        [
            // Mid game/Late game scope mounts
            "57c69dd424597774c03b7bbc", // Lobaev Arms 30mm scope mount
            "5b3b99265acfc4704b4a1afb", // Nightforce Magmount 30mm ring scope mount
            "5a37ca54c4a282000d72296a", // JP Enterprises Flat-Top 30mm ring scope mount
            // Early Game/Scav scope mounts
            "5c86592b2e2216000e69e77c", // IEA Mil-Optics KH/F 34mm one-piece magmount
            "5dff77c759400025ea5150cf" // Leapers UTG 25mm ring scope mount
        ];

        if(scopeMounts.Contains(scopeTpl)) return true;
        return false;
    }

}
