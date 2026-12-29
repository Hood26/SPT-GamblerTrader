
using SPTarkov.Server.Core.Models.Spt.Mod;
using Range = SemanticVersioning.Range;

namespace SPT_GamblerTrader_CSharp;
public record ModMetadata : IModMetadata
{
    public string Name { get; init; } = "Hood's Gambler Trader";
    public string Author { get; init; } = "Hood";
    public List<string>? Contributors { get; init; }
    public SemanticVersioning.Version Version { get; init; } = new("2.1.0");
    public SemanticVersioning.Range SptVersion { get; init; } = new("~5.0.0");
    public List<string>? Incompatibilities { get; init; }
    public Dictionary<string, SemanticVersioning.Range>? ModDependencies { get; init; }
    public string? Url { get; init; } = "https://github.com/Hood26/SPT-GamblerTrader";
    public string? License { get; init; } = "MIT";
    public string ModGuid { get; init; } = "com.hood.gamblertrader";
    public bool HasPrepatcher { get; init; } = false;
}