using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
namespace SPT_GamblerTrader_CSharp;

public class PresetModRandomizer(GamblerData gamblerData, string containerName, List<LootBoxData.Attachments> build, int rarityIndex)
{
    private readonly GamblerData gamblerData = gamblerData;
    private string containerName = containerName;
    // used as the tier when indexing into attachment randomization
    private int rarityIndex = rarityIndex;
    // receiverSlot holds the current slot name for the receiver
    string receiverSlot, itemSlot, randomModSlotName = "mod_scope";
    string weaponType;
    string? currentReceiverSlot = null; 
    private ModCategory? tier;
    private List<string> tieredSights = [];
    private List<string> tieredAllPossibleSights = [];
    private List<string> tieredFlashlights = [];
    private List<string> tieredForegrips = [];
    private List<LootBoxData.Attachments> build = build;
    private string[] variableScopeMounts =
        [
            // Mid game/Late game scope mounts
            "57c69dd424597774c03b7bbc", // Lobaev Arms 30mm scope mount
            "5b3b99265acfc4704b4a1afb", // Nightforce Magmount 30mm ring scope mount
            "5a37ca54c4a282000d72296a", // JP Enterprises Flat-Top 30mm ring scope mount
            // Early Game/Scav scope mounts
            "5c86592b2e2216000e69e77c", // IEA Mil-Optics KH/F 34mm one-piece magmount
            "5dff77c759400025ea5150cf" // Leapers UTG 25mm ring scope mount
        ];
    public List<LootBoxData.Attachments> RandomizeAttachments()
    {
        weaponType = DetermineWeapon(build[0]);
        //gamblerData.logger.Info($"rarityIndex = {rarityIndex}");
        tier = gamblerData.weaponModData.ModCategories[rarityIndex];
        tieredFlashlights = tier.Flashlights;
        tieredForegrips = tier.Foregrips;
        tieredSights = ModCategory.GetSightCategory(tier, weaponType, gamblerData.logger);
        tieredAllPossibleSights = ModCategory.GetAllSights(tier, weaponType, gamblerData.logger);
        //gamblerData.logger.Success($"tieredSight count = {tieredSights.Count} and tieredAllPossibleSights count = {tieredAllPossibleSights.Count}");
        RandomizeSight();
        RandomizeAttachment(["mod_flashlight", "mod_tactical"], tieredFlashlights);
        RandomizeAttachment(["mod_foregrip"], tieredForegrips);
        return build;
    }

    private void RandomizeAttachment(string[] itemSlots, List<string> tieredAttachments)
    {
        //gamblerData.logger.Success("RandomizeAttachment()...");
        List<LootBoxData.Attachments> newBuild = [];
        MongoId? itemReceiverTpl = null;
        MongoId? itemReceiverId = null;
        foreach (var currentItem in build)
        {
            if (itemReceiverTpl is null && tieredAttachments.Contains(currentItem._tpl))
            {
                itemReceiverTpl = GetItemTplFromId(build, currentItem.parentId);
                itemReceiverId = currentItem.parentId;
                itemSlot = currentItem.slotId;
                //gamblerData.logger.Success($"itemReceiverTpl = {itemReceiverTpl}");
            }
            else
            {
                newBuild.Add(currentItem);
            }
        }
        if (itemReceiverTpl is not null)
        {
            var compatibleAttachments = GetListOfPossibleAttachmentsFromReceiver((MongoId)itemReceiverTpl, tieredAttachments);
            if (compatibleAttachments.Count == 0)
            {
                //gamblerData.logger.Error("Compatible flashlights is empty!");
            }
            else
            {
                var randomAttachmentIndex = Random.Shared.Next(compatibleAttachments.Count);
                var newAttachment = compatibleAttachments[randomAttachmentIndex];
                var newAttachmentAttachment = LootBoxData.NewAttachment(new MongoId(), newAttachment, (MongoId)itemReceiverId, itemSlot);
                newBuild.Add(newAttachmentAttachment);

                var tables = gamblerData.templateTable;
                var sightInfo = tables.Items[newAttachment];
                var slotCount = sightInfo.Properties.Slots.Count();
                if (slotCount != 0)
                {
                    var secondItemAttachmentTpl = GenerateRandomAttachmentFromFilterSlot(newAttachment, itemSlots);
                    var secondItemAttachment = LootBoxData.NewAttachment(new MongoId(), secondItemAttachmentTpl, newAttachmentAttachment._id, randomModSlotName);
                    newBuild.Add(secondItemAttachment);
                }
            }
        }
        else
        {
            //gamblerData.logger.Error("Could not randomize flashlight attachment!");
            return;
        }
        build = newBuild;
    }

    private void RandomizeSight()
    {
        List<LootBoxData.Attachments> newBuild = [];

        string[] scopeSlots = ["mod_scope", "mod_scope_000", "mod_scope_001"];
        string[] mountSlots = ["mod_mount_000", "mod_mount_001", "mod_mount_002", "mod_mount_003", "mod_mount_004"];
        // list of mounts where the parent is the receiver
        string[] shortSightMounts = 
        [
            "58d2664f86f7747fec5834f6", // DeltaPoint Cross Slot Mount base
            "5a33b2c9c4a282000c5a9511", // Trijicon RMR low profile mount
            "577d128124597739d65d0e56"  // Burris FastFire Weaver Base
        ];
        string? receiverId = null;
        receiverSlot = "mod_scope";
        // Determine the weapon type and sights to possibly query from
        //var sights = tieredSights;
        //gamblerData.logger.Info($"sight count for weapon type = {tieredSights.Count}");
        Dictionary<string, string> idSlotMap = [];
        // Remove all instances of mod_scope, mod_scope_000, mod_scope_001
        foreach (var currentItem in build)
        {
            idSlotMap.Add(currentItem._id, currentItem.slotId);
            MongoId? parentTpl = GetItemTplFromId(build, currentItem.parentId);
            // Receiver is a mod_scope
            if (scopeSlots.Contains(currentItem.slotId))
            {
                if (receiverId is null && currentItem.parentId == build[0]._id)
                {
                    // the first mod_scope is the receiver we must keep it.
                    // But it cannot be a variable scope as that can only roll variable scopes and no others
                    //gamblerData.logger.Info("mod_scope is the receiver!!!!");
                    if (IsMount(currentItem._tpl) && !variableScopeMounts.Contains(currentItem._tpl) && !shortSightMounts.Contains(currentItem._tpl)) // receiver is the mount
                    {
                        newBuild.Add(currentItem);
                        receiverId = currentItem._id;
                        receiverSlot = currentItem.slotId;
                    }
                    else // the receiver is the weapon
                    {
                        var parentItem = GetAttachmentFromId(build, currentItem.parentId);
                        receiverId = currentItem.parentId;
                    }
                }
                // receiver is the parent mod_mount
                // dont need to add the parent as it already exists in the list
                else if (receiverId is null && mountSlots.Contains(idSlotMap[currentItem.parentId]))
                {
                    var parentItem = GetAttachmentFromId(build, currentItem.parentId);
                    receiverId = currentItem.parentId;
                }
                // either current mod_scope or parent is receiver
                else if( receiverId is null && IsMount(currentItem._tpl))
                {
                    // Parent of current is the receiver if the current is a variable scope mount
                    if (parentTpl is not null && IsReceiver((MongoId)parentTpl))
                    {
                        // If both have mod_scope slots we always choose then current instead of parent
                        if(BothHaveModScopeSlots(currentItem._tpl, (MongoId)parentTpl))
                        {
                            // if the current is a variable scope mount we choose the parent instead
                            if (ModCategory.IsVariableScopeMount(currentItem._tpl))
                            {
                                var parentItem = GetAttachmentFromId(build, currentItem.parentId);
                                receiverId = currentItem.parentId;
                            }
                            else
                            {
                                receiverId = currentItem._id;
                                receiverSlot = currentItem.slotId;
                                newBuild.Add(currentItem);
                            }
                        }
                        else
                        {
                            var parentItem = GetAttachmentFromId(build, currentItem.parentId);
                            receiverId = currentItem.parentId;
                        }
                    }
                    // Parent of current is the mount if the current is a variable scope mount
                    else if (parentTpl is not null && IsMount((MongoId)parentTpl))
                    {
                        var parentItem = GetAttachmentFromId(build, currentItem.parentId);
                        receiverId = currentItem.parentId;
                    }
                    // current modscope is receiver
                    else
                    {
                        receiverId = currentItem._id;
                        receiverSlot = currentItem.slotId;
                        newBuild.Add(currentItem);
                    }
                }
                else if (receiverId is null && IsReceiver((MongoId)parentTpl))
                {
                    var parentItem = GetAttachmentFromId(build, currentItem.parentId);
                    receiverId = currentItem.parentId;
                }
                // sight parent is receiver
                else if (receiverId is null && tieredSights.Contains(currentItem._tpl))
                {
                    var parentItem = GetAttachmentFromId(build, currentItem.parentId);
                    // the first mod_scope is the receiver we must keep it.
                    receiverId = currentItem.parentId;
                }
            }
            else if (mountSlots.Contains(currentItem.slotId) && IsMountSight(currentItem._tpl))
            {
                // weapon base is the receiver and must set receiverSlot
                if (receiverId is null && currentItem.parentId == build[0]._id)
                {
                    receiverId = currentItem.parentId;
                    receiverSlot = currentItem.slotId;
                }
                // receiver is the parent which is not the base probably a dovetail mount
                else
                {
                    receiverId = currentItem.parentId;
                }
            }
            else
            {
                if(currentItem._tpl == "57486e672459770abd687134")
                {
                    //gamblerData.logger.Info($"mountSlots.Contains = {mountSlots.Contains(currentItem.slotId)}");
                    //gamblerData.logger.Info($"IsMountSight = {IsMountSight(currentItem._tpl)}");
                }
                newBuild.Add(currentItem);
            }
        }
        // Original Sight can't be changed
        if(receiverId is null)
        {
            //gamblerData.logger.Error("Weapon could not randomize Sight!");
            return;
        }
        // A sight existed now we randomize
        if(receiverId is not null)
        {
            MongoId newSightTpl;
            var receiverTpl = GetAttachmentFromId(build, receiverId)._tpl;
            //gamblerData.logger.Success($"receiverTpl = {receiverTpl}");
            //gamblerData.logger.Success($"receiverSlot = {receiverSlot}");
            //gamblerData.logger.Info($"\nGenerating first sight...");
            // Randomized sight generation needs to validate sights with receiver

            if (IsIntegralScopeMount(receiverTpl))
            {
                tieredSights = ModCategory.GetSightCategory(tier, "Variable_Scopes", gamblerData.logger);
                newSightTpl = GetRandomSight(receiverTpl);
            }
            else
            {
                newSightTpl = GetRandomSight(receiverTpl);
            }
            int randomSightIndex;
            //gamblerData.logger.Success($"new sight is {newSightTpl}");

            // generate a console print out of the build
            //LogPreset(newBuild);

            LootBoxData.Attachments? baseSightAttachment;
            if(receiverSlot != "mod_scope")
            {
                //gamblerData.logger.Info($"New Attachment is not a mod_scope it is {receiverSlot}");
                baseSightAttachment = LootBoxData.NewAttachment(new MongoId(), newSightTpl, receiverId, receiverSlot);
            }
            else
            {
                baseSightAttachment = LootBoxData.NewAttachment(new MongoId(), newSightTpl, receiverId, "mod_scope");
            }

            newBuild.Add(baseSightAttachment);
            //gamblerData.logger.Info($"New Sight = {newSightTpl}");
            var tables = gamblerData.templateTable;
            var sightInfo = tables.Items[newSightTpl];
            var slotCount = sightInfo.Properties.Slots.Count();

            // Sights that we don't want to generate more attachments
            List<string> opticsToSkip =
            [
                "5c82342f2e221644f31c060e", // BelOMO PSO-1 4x24 scope
                "576fd4ec2459777f0b518431", // BelOMO PSO-1M2 - 1 4x24 scope
                "5c82343a2e221644f31c0611", // BelOMO PSO-1M2 4x24 scope
                "5947db3f86f77447880cf76f",  // Axion Kobra EKP-8-02 reflex sight (Dovetail) 
                "591c4efa86f7741030027726",  // Axion Kobra EKP-8-18 reflex sight
                "5a7c74b3e899ef0014332c29",  // NSPU-M 3.5x dovetail night vision scope
                "57ac965c24597706be5f975c" // ELCAN SpecterDR 1x/4x scope
            ];

            // Either a variable scope mount or a scope that needs another attachment: bravo scope need dp, etc...
            if (slotCount == 1 && !opticsToSkip.Contains(newSightTpl))
            {
                //gamblerData.logger.Info("\nSlot Count = 1");
                var IsVariableScopeMount = ModCategory.IsVariableScopeMount(newSightTpl);
                // need to select a random variable scope from available scope of the current tier
                if (IsVariableScopeMount)
                {
                    //gamblerData.logger.Info("IsVariableScopeMount!");
                    // set tieredSights to variable scopes for GetListOfPossibleScopesFromReceiver
                    tieredSights = ModCategory.GetSightCategory(tier, "Variable_Scopes", gamblerData.logger);
                    //gamblerData.logger.Success($"tieredSights count = {tieredSights.Count}");
                    MongoId newVariableScope = GetRandomSight(newSightTpl);
                    //gamblerData.logger.Success($"randomModSlotName = {randomModSlotName}");
                    var variableScopeAttachment = LootBoxData.NewAttachment(new MongoId(), newVariableScope, baseSightAttachment._id, randomModSlotName);
                    newBuild.Add(variableScopeAttachment);
                }
                // Need to generate a random attachment from tiered sights of from filter slot
                // this can also be possibly a variable scope mount if the newSightTpl is a mount
                else
                {
                    //gamblerData.logger.Info($"Not a variable mount! generating sight...");
                    MongoId secondNewSight = GetRandomSight(newSightTpl);
                    //var secondNewSight = GenerateRandomModFromFilterSlots(newSightTpl);
                    //gamblerData.logger.Success($"randomModSlotName = {randomModSlotName}");
                    var secondScopeAttachment = LootBoxData.NewAttachment(new MongoId(), secondNewSight, baseSightAttachment._id, receiverSlot);
                    newBuild.Add(secondScopeAttachment);

                    IsVariableScopeMount = ModCategory.IsVariableScopeMount(secondNewSight);
                    // need to select a random variable scope from available scope of the current tier
                    if (IsVariableScopeMount)
                    {
                        //gamblerData.logger.Info("IsVariableScopeMount!");
                        // set tieredSights to variable scopes for GetListOfPossibleScopesFromReceiver
                        tieredSights = ModCategory.GetSightCategory(tier, "Variable_Scopes", gamblerData.logger);
                        MongoId newVariableScope = GetRandomSight(secondNewSight);
                        //gamblerData.logger.Success($"randomModSlotName = {randomModSlotName}");
                        //gamblerData.logger.Success($"receiverTpl = {receiverTpl}");
                        var variableScopeAttachment = LootBoxData.NewAttachment(new MongoId(), newVariableScope, secondScopeAttachment._id, receiverSlot);
                        newBuild.Add(variableScopeAttachment);
                    }
                    // could have possible slot opening must fill the remaining slots
                    else
                    {
                        // check if second sight is also another attachment example:  bravo -> akm mount -> need to generate final sight...
                        var secondSightInfo = tables.Items[secondNewSight];
                        var currentSlotCount = secondSightInfo.Properties.Slots.Count();
                        //var parentSight = baseSightAttachment._id;
                        var parentSight = secondScopeAttachment._id;
                        var currentSight = secondNewSight;

                        // For each added item we have to check if the it has an extra slot
                        // Keep generating until there are no more slots.
                        int counter = 0;
                        //gamblerData.logger.Info($"\n");
                        while (currentSlotCount != 0)
                        {
                            if(counter == 5)
                            {
                                throw new Exception("Had to break loop error!!!");
                            }
                            //gamblerData.logger.Error($"Generating extra sight...");
                            currentSight = GetRandomSight(secondNewSight);
                            //gamblerData.logger.Success($"randomModSlotName = {randomModSlotName}");
                            //gamblerData.logger.Info($"parent attachment tpl = {secondScopeAttachment._tpl} id = {secondScopeAttachment._id}");
                            var currentSightAttachment = LootBoxData.NewAttachment(new MongoId(), currentSight, parentSight, randomModSlotName);
                            newBuild.Add(currentSightAttachment);
                            parentSight = currentSightAttachment._id;
                            var currentSightInfo = tables.Items[currentSight];
                            currentSlotCount = currentSightInfo.Properties.Slots.Count();
                            //gamblerData.logger.Success($"newly Generated sight slot count = {currentSlotCount}");
                            // set the generated scope as the parent
                            secondNewSight = currentSight;
                            counter++;
                        }
                        //gamblerData.logger.Info($"\n");
                    }
                }
            }
            // Sight chosen is a JP Enterprises Flat-Top 30mm ring scope mount
            // Might have to alter this in the future but something to work with for now...
            else if (slotCount == 2)
            {
                //gamblerData.logger.Info("\nSlot Count = 2");
                //gamblerData.logger.Info($"sight applying more sights to = {newSightTpl}");
                tieredSights = ModCategory.GetSightCategory(tier, "Variable_Scopes", gamblerData.logger);
                //gamblerData.logger.Success($"tiered sights end.\n");
                MongoId newVariableScope = GetRandomSight(newSightTpl);
                var variableScopeAttachment = LootBoxData.NewAttachment(new MongoId(), newVariableScope, baseSightAttachment._id, "mod_scope_000");
                newBuild.Add(variableScopeAttachment);

                tieredSights = ModCategory.GetSightCategory(tier, weaponType, gamblerData.logger);
                currentReceiverSlot = "mod_scope_001";
                MongoId secondNewSight = GetRandomSight(newSightTpl);
                //gamblerData.logger.Error($"5 Generating from filter slots!");
                //gamblerData.logger.Success($"randomModSlotName = {randomModSlotName}");
                var secondScopeAttachment = LootBoxData.NewAttachment(new MongoId(), secondNewSight, baseSightAttachment._id, "mod_scope_001");
                newBuild.Add(secondScopeAttachment);
            }
        }

        //LogPreset(newBuild);
        build = newBuild;
        // Need to check the new sights filters and see if it needs more attachments
    }
    private void LogPreset(List<LootBoxData.Attachments> build)
    {
        gamblerData.logger.Success("\nLogPreset()...\n");
        foreach (var item in build)
        {
            gamblerData.logger.Success($"id = {item._id}");
            gamblerData.logger.Success($"tpl = {item._tpl}");
            gamblerData.logger.Success($"parentId = {item.parentId}");
            gamblerData.logger.Success($"slot_id = {item.slotId}\n");
        }
    }
    private MongoId GetRandomSight(MongoId sightTpl)
    {
        List<MongoId> rerollFilterSights = 
        [
            // M16 Generation randomize the sights again to help spawn more mounts
            "5c05293e0db83400232fff80", // Trijicon ACOG TA01NSN 4x32 scope (Black)
            "5c052a900db834001a66acbd", // Trijicon ACOG TA01NSN 4x32 scope(Tan)
            "59db7e1086f77448be30ddf3", // Trijicon ACOG TA11D 3.5x35 scope
            "5c1cdd512e22161b267d91ae"  // Kiba Arms Short Prism 2.5x scope
        ];
        var sights = GetListOfPossibleScopesFromReceiver(sightTpl);
        //gamblerData.logger.Info($"New sight count = {sights.Count}");
        MongoId newSight;
        int randomSightIndex;

        if (sights.Count == 0)
        {
            //gamblerData.logger.Error($"No possible sights! Generating from filter slots!");
            newSight = GenerateRandomModFromFilterSlots(sightTpl);
            if (rerollFilterSights.Contains(newSight))
            {
                //gamblerData.logger.Success("A reroll sight has be generated. Rerolling the sight again...");
                newSight = GenerateRandomModFromFilterSlots(sightTpl);
            }
            if (rerollFilterSights.Contains(newSight))
            {
                //gamblerData.logger.Success("A reroll sight has be generated. Rerolling the sight again...");
                newSight = GenerateRandomModFromFilterSlots(sightTpl);
            }
        }
        // Randomly choose a sight from all possible valid sights and mounts
        else
        {
            randomSightIndex = Random.Shared.Next(sights.Count);
            newSight = sights[randomSightIndex];
        }
        //gamblerData.logger.Success($"new sight = {newSight}");
        return newSight;
    }

    // Generates a list of flashlights for receiver from tieredFlashlights
    private List<string> GetListOfPossibleAttachmentsFromReceiver(MongoId receiverTpl, List<string> allPossibleAttachments)
    {
        List<string> validItems = [];
        var filter = GetItemFilterSlot(receiverTpl);

        foreach (var flashlight in allPossibleAttachments)
        {
            if (filter.Contains(flashlight))
            {
                validItems.Add(flashlight);
            }
        }

        if (validItems.Count == 0) gamblerData.logger.Debug($"GetListOfPossibleAttachmentsFromReceiver() {receiverTpl} No possible flashlight found...");
        return validItems;
    }

    // Generates a list of compatible sights for receiver from tieredSights or tieredAllSights
    private List<string> GetListOfPossibleScopesFromReceiver(MongoId receiverTpl)
    {
        List<string> validSights = [];
        var filter = GetScopeFilterSlot(receiverTpl);

        //gamblerData.logger.Success("\n");
        foreach (var scope in filter)
        {
            //gamblerData.logger.Success(scope);
        }


        foreach (var scope in tieredSights)
        {
            //gamblerData.logger.Error(scope);
            if (filter.Contains(scope))
            {
                validSights.Add(scope); 
            }
        }

        if (validSights.Count == 0)
        {
            //gamblerData.logger.Error($"GetListOfPossibleScopesFromReceiver() {receiverTpl} No possible scopes found in tieredSights. Generating from tieredAllSights...");
            foreach (var scope in tieredAllPossibleSights)
            {
                //gamblerData.logger.Error(scope);
                if (filter.Contains(scope)) validSights.Add(scope);
            }
        }
        //if(validSights.Count == 0) gamblerData.logger.Error($"GetListOfPossibleScopesFromReceiver() {receiverTpl} No possible scopes found in tieredSights or tieredAllSights. Must generate from filter slots...");
        return validSights;
    }

    // If both tpls have a mod_scope return true
    private bool BothHaveModScopeSlots(MongoId current, MongoId parent)
    {
        var tables = gamblerData.templateTable;
        var currentmodInfo = tables.Items[current];
        var currentSlots = currentmodInfo?.Properties?.Slots;
        var parentmodInfo = tables.Items[parent];
        var parentSlots = parentmodInfo?.Properties?.Slots;

        bool currentHasModScope = false;
        bool parentHasModScope = false;

        foreach (var slot in currentSlots)
        {
            if(slot.Name == "mod_scope") currentHasModScope = true;
        }
        foreach (var slot in parentSlots)
        {
            if(slot.Name == "mod_scope") parentHasModScope = true;
        }

        if(currentHasModScope && parentHasModScope) return true;
        return false;
    }

    private HashSet<MongoId>? GetItemFilterSlot(MongoId tpl)
    {
        var tables = gamblerData.templateTable;
        var modInfo = tables.Items[tpl];
        var slots = modInfo?.Properties?.Slots;

        foreach (var slot in slots)
        {
            if (itemSlot == slot.Name)
            {
                return slot.Properties?.Filters?.ElementAt(0).Filter;
            }
        }
        gamblerData.logger.Debug($"GetItemFilterSlot() slot could not be found in chosen receiver! {tpl}");
        return null;
    }

    private HashSet<MongoId>? GetScopeFilterSlot(MongoId tpl)
    {
        //gamblerData.logger.Info("GetScopeFilterSlot()...");
        //gamblerData.logger.Info($"tpl = {tpl} & receiver slot = {receiverSlot}");
        string[] scopeSlots = ["mod_scope", "mod_scope_000", "mod_scope_001"];
        string[] modMountSlots = ["mod_mount", "mod_mount_000", "mod_mount_001", "mod_mount_002", "mod_mount_003", "mod_mount_004", "mod_tactical"];
        var tables = gamblerData.templateTable;
        var modInfo = tables.Items[tpl];
        var slots = modInfo?.Properties?.Slots;
        Slot? scopeSlot = null;

        // used when scope is jp mount to get secondary slot
        if(currentReceiverSlot is not null)
        {
            scopeSlots = [currentReceiverSlot];
        }
        // iterate over scops slots first then modMounts if not found
        foreach (var slot in slots)
        {
            if (scopeSlot is null && scopeSlots.Contains(slot.Name))
            {
                scopeSlot = slot;
                receiverSlot = slot.Name;
                //gamblerData.logger.Info($"GetScopeFilterSlot() {tpl} has detected ScopeSlot = {scopeSlot.Name}");
            }
        }
        foreach (var slot in slots)
        {
            if (scopeSlot is null && modMountSlots.Contains(slot.Name))
            {
                scopeSlot = slot;
                receiverSlot = slot.Name;
                //gamblerData.logger.Info($"GetScopeFilterSlot() {tpl} has detected ScopeSlot = {scopeSlot.Name}");
            }
        }
        if (scopeSlot is null)
        {
            gamblerData.logger.Debug($"GetScopeFilterSlot() {receiverSlot} could not be found in chosen receiver! {tpl}");
            return null;
        }
        return scopeSlot?.Properties?.Filters?.ElementAt(0).Filter;
    }

    private MongoId GenerateRandomAttachmentFromFilterSlot(MongoId tpl, string[] itemSlots)
    {
        HashSet<MongoId>? filterSlot = [];
        var tables = gamblerData.templateTable;
        var modInfo = tables.Items[tpl];
        foreach (var currentSlot in modInfo.Properties.Slots)
        {
            if (itemSlots.Contains(currentSlot.Name))
            {
                filterSlot = currentSlot.Properties.Filters.ElementAt(0).Filter;
                randomModSlotName = currentSlot.Name;
                break;
            }
        }
        if (filterSlot?.Count == 0) throw new Exception($"GenerateRandomAttachmentFromFilterSlot() cannot find possible filter slot for {tpl} attachment generation");

        var indexFilterMods = Random.Shared.Next(filterSlot.Count);
        var newMod = filterSlot.ElementAt(indexFilterMods);
        //gamblerData.logger.Success($"Randomly generated from filter slot is {newMod}");
        return newMod;
    }

    // Returns a random sight from a receivers filter slot
    private MongoId GenerateRandomModFromFilterSlots(string tpl)
    {
        //gamblerData.logger.Success($"GenerateRandomModFromFilterSlots() tpl = {tpl}");
        string[] scopeSlots = ["mod_scope", "mod_scope_000", "mod_scope_001", "mod_mount", "mod_tactical"];
        // used when scope is jp mount to get secondary slot
        if (currentReceiverSlot is not null)
        {
            scopeSlots = [currentReceiverSlot];
        }
        MongoId[] badSights = 
        [
            "5a71e1868dc32e00094b97f3", // glock sight cap
            "688a0bf28cdd409ce60911ce", // A.R.M.S. #22 30mm ring scope mount
            "67641a851b2899700609901a", // Cyclone Shakhin mount
            "6567e751a715f85433025998", // SIG Sauer ALPHA4 30mm ring scope mount
            "62811f461d5df4475f46a332", // AI AX-50 34mm scope mount
            "6477772ea8a38bb2050ed4db", // SIG Sauer ROMEO7 1x30 reflex sight (Prototype)
            "6478641c19d732620e045e17", // SIG Sauer ECHO1 1 - 2x30mm 30Hz thermal reflex scope
            "63fc449f5bd61c6cf3784a88", // Armasight Zeus universal base
            "6478641c19d732620e045e17", // SIG Sauer ECHO1 1-2x30mm 30Hz thermal reflex scope
            "5a1ead28fcdbcb001912fa9f", // UNV DLOC-IRD sight mount
            "61714b2467085e45ef140b2c", // Recknagel Era-Tac Sunshade mount for Aimpoint T-1 sights
            "6171407e50224f204c1da3c5", // Recknagel Era - Tac 30mm ring scope mount
            "61713cc4d8e3106d9806c109", // Recknagel Era - Tac 34mm ring scope mount
            "5aa66a9be5b5b0214e506e89", // Nightforce Magmount 34mm ring scope mount
            "5aa66c72e5b5b00016327c93", // Nightforce Magmount 34mm ring scope mount with Ruggedized Accessory Platform
            "5d0a29fed7ad1a002769ad08", // KMZ 1P69 Weaver mount
            "618b9643526131765025ab35", // Geissele Super Precision 30mm ring scope mount
            "618bab21526131765025ab3f", // Geissele Super Precision 30mm ring scope mount(DDC)
            "5b3b6dc75acfc47a8773fb1e", // Armasight Vulcan universal base
            "615d8d878004cc50514c3233", // B & T QD NAR mount for Aimpoint ACRO
            "5b2389515acfc4771e1be0c0", // Burris AR - P.E.P.R. 30mm ring scope mount
            "5d1b5e94d7ad1a2b865a96b0", // FLIR RS-32 2.25-9x 35mm 60Hz thermal riflescope
            "609bab8b455afd752b2e6138", // Torrey Pines Logic T12W 30Hz thermal reflex sight
            "5dfe6104585a0c3e995c7b82", // NcSTAR ADO P4 Sniper 3-9x42 riflescope
            "544a3d0a4bdc2d1b388b4567" // Nightforce NXS 2.5 - 10x24 scope
        ];
        HashSet<MongoId>? filterSlot = [];
        var tables = gamblerData.templateTable;
        var modInfo = tables.Items[tpl];
        foreach(var currentSlot in modInfo.Properties.Slots)
        {
            if (scopeSlots.Contains(currentSlot.Name))
            {
                filterSlot = currentSlot.Properties.Filters.ElementAt(0).Filter;
                randomModSlotName = currentSlot.Name;
                break;
            }
        }
        if(filterSlot?.Count == 0) throw new Exception($"GenerateRandomModFromFilterSlots() cannot find possible filter slot for {tpl} sight generation");

        List<string> currentValidSights = [];
        foreach ( var sight in filterSlot)
        {
            if (!badSights.Contains(sight))
            {
                currentValidSights.Add(sight);
            }
        }
        var indexFilterMods = Random.Shared.Next(currentValidSights.Count);
        var newMod = currentValidSights.ElementAt(indexFilterMods);
        //gamblerData.logger.Success($"Randomly generated from filter slot is {newMod}");
        return newMod;
    }

    // Iterates over a build and returns a specific attachment from a chosen id
    private LootBoxData.Attachments? GetAttachmentFromId(List<LootBoxData.Attachments> build, MongoId id)
    {
        foreach (var item in build)
        {
            if (id == item._id) return item;
        }
        //gamblerData.logger.Error("GetAttachmentFromId() returned NULL!");
        return null;
    }

    // Iterates over a build and returns the tpl from a specific item id
    private MongoId? GetItemTplFromId(List<LootBoxData.Attachments> build, MongoId id)
    {
        foreach (var item in build)
        {
            if (id == item._id) return item._tpl;
        }
        //gamblerData.logger.Error("GetItemTplFromId() returned NULL!");
        return null;
    }

    private bool IsReceiver(MongoId tpl){
        //gamblerData.logger.Success($"IsReceiver() tpl = {tpl}");
        var filterInfo = GetScopeFilterSlot(tpl);
        if (filterInfo is not null)
        {
            return true;
        }
        return false;
    }

    private bool IsMount(MongoId tpl){
        var tables = gamblerData.templateTable;
        var itemInfo = tables.Items[tpl];
        var parent = itemInfo.Parent;
        var mountId = "55818b224bdc2dde698b456f";
        if (parent == mountId) return true;
        return false;

    }

    // The item is designated as a mount sight ie: okp7 dovetail...
    private bool IsMountSight(MongoId tpl)
    {
        var tables = gamblerData.templateTable;
        var itemInfo = tables.Items[tpl];
        var parent = itemInfo.Parent;
        //                     Collimator                   OpticScope
        MongoId[] sightIds = ["55818ad54bdc2ddc698b4569", "55818ae44bdc2dde698b456c"];
        if (sightIds.Contains(parent)) return true;
        return false;
    }

    private static bool IsIntegralScopeMount(MongoId tpl)
    {
        // M700 30mm integral ring scope mount
        return tpl == "5bfebc5e0db834001a6694e5";
    }

    private string DetermineWeapon(LootBoxData.Attachments weapon)
    {
        var tables = gamblerData.templateTable;
        var weaponInfo = tables.Items[weapon._tpl];
        var parentInfo = tables.Items[weaponInfo.Parent];
        var weaponType = parentInfo.Name;
        string[] determinedCatergories = ["AssaultRifle", "SniperRifle", "MarksmanRifle"];
        // VSS will generate sniper scopes
        if(weapon._tpl == "57838ad32459774a17445cd2") weaponType = "AssaultRifle";
        // mp-18 will generate sniper scopes
        if(weapon._tpl == "61f7c9e189e6fb1a5e3ea78d") weaponType = "SniperRifle";
        // "AssaultCarbine" 
        if (weaponType == "5447b5fc4bdc2d87278b4567") weaponType = "AssaultRifle";
        //
        if (!determinedCatergories.Contains(weaponType)) weaponType = "All";
        return weaponType + "_Sights";

    }
}