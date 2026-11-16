namespace SPT_GamblerTrader_CSharp;

public class LootBoxProps
{
    public string _id { get; set; }
    public string _name { get; set; }
    public string prefab { get; set; }
    public int width { get; set; }
    public int height { get; set; }
    public string name { get; set; }
    public string shortName { get; set; }
    public string desc { get; set; }

    public BarterProps? barter { get; set; }
}

public class BarterProps
{
    public Dictionary<string, int>? Items { get; set; }
}
public class LootBoxInfo
{
    public required Dictionary<string, LootBoxProps> Items { get; set; }

    public void DescEvaluation(Config config, GamblerData gamblerData)
    {
        try
        {
            foreach (var container in Items.Values)
            {
                string current = container.desc;
                // Skip if no description or empty
                if (string.IsNullOrEmpty(current)) continue;
                if (!config.Items.ContainsKey(container._name)) continue;

                var itemConfig = config.Items[container._name];

                // Safety check - skip if odds is null or empty (just keep original description)
                if (itemConfig.odds == null || itemConfig.odds.Count == 0)
                {
                    //gamblerData.logger.Debug($"Item '{container._name}' has no odds configured, keeping original description");
                    continue; // Skip replacement but don't crash
                }

                bool isProgressive = itemConfig.progressive;

                // Track loyalty level index for EACH unique placeholder name separately
                var placeholderIndexMap = new Dictionary<string, int>();

                var result = new System.Text.StringBuilder();
                int i = 0;

                while (i < current.Length)
                {
                    if (current[i] == '{')
                    {
                        // Find the closing bracket
                        int end = current.IndexOf('}', i);
                        if (end != -1)
                        {
                            string oddsWithBrackets = current.Substring(i, end - i + 1);

                            try
                            {
                                string oddsString = oddsWithBrackets.Substring(1, oddsWithBrackets.Length - 2);

                                // Get or initialize the loyalty level index for this placeholder name
                                int targetLoyaltyLevel;
                                if (placeholderIndexMap.ContainsKey(oddsString))
                                {
                                    targetLoyaltyLevel = placeholderIndexMap[oddsString];
                                }
                                else
                                {
                                    targetLoyaltyLevel = 0; // Start at level 0 for new placeholders
                                }

                                var oddsForLevel = itemConfig.odds[targetLoyaltyLevel];

                                if (oddsForLevel == null)
                                {
                                    result.Append(current[i]); // Keep original text
                                    i = end + 1;
                                    continue;
                                }

                                if (!oddsForLevel.ContainsKey(oddsString))
                                {
                                    //gamblerData.logger.Debug($"Item '{container._name}' has no odds for key '{oddsString}' at loyalty level {targetLoyaltyLevel}");
                                    result.Append(current[i]); // Keep original text
                                    i = end + 1;
                                    continue;
                                }

                                double? oddsValue = oddsForLevel[oddsString];

                                if (oddsValue.HasValue)
                                {
                                    result.Append(oddsValue.Value);

                                    // Increment loyalty level for this placeholder name AFTER using it
                                    if (isProgressive)
                                    {
                                        targetLoyaltyLevel++;
                                        if (targetLoyaltyLevel >= itemConfig.odds.Count)
                                        {
                                            targetLoyaltyLevel = 0; // Cycle back to start
                                        }
                                        placeholderIndexMap[oddsString] = targetLoyaltyLevel;
                                    }
                                }
                                else
                                {
                                    result.Append(current[i]); // Keep original text if value is null
                                    i = end + 1;
                                    continue;
                                }
                            }
                            catch (Exception ex)
                            {
                                result.Append(current[i]); // Keep original text on error
                                i = end + 1;
                                continue;
                            }

                            i = end + 1;
                        }
                        else
                        {
                            result.Append(current[i]);
                            i++;
                        }
                    }
                    else
                    {
                        result.Append(current[i]);
                        i++;
                    }
                }

                // Update the item's description with the new string
                Items[container._name].desc = result.ToString();
            }
        }
        catch (Exception ex)
        {
            //gamblerData.logger.Error($"Critical error in DescEvaluation: {ex.Message}");
        }
    }


}
