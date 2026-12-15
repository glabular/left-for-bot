using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Options;

namespace left_4_bot.L4D2;

/// <summary>
/// Maintains the golden pool of favorite Left 4 Dead 2 campaigns, including
/// in-memory selection state for round-robin random picks and persistence of
/// pool membership to application settings.
/// </summary>
/// <remarks>
/// Pool membership is loaded from <see cref="GoldenPoolOptions"/> at construction
/// and updated through <see cref="TryToggle"/>. Round-robin pick state used by
/// <see cref="PickNextFavorite"/> is kept only in memory and is cleared when the
/// process restarts. Public operations are synchronized for concurrent callers.
/// </remarks>
public sealed class GoldenPoolService
{
    private static readonly JsonDocumentOptions JsonReadOptions = new()
    {
        AllowTrailingCommas = true,
    };

    private static readonly JsonSerializerOptions JsonWriteOptions = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    private readonly string _projectAppSettingsPath;
    private readonly string _runtimeAppSettingsPath;
    private List<string> _campaignNames;
    private readonly HashSet<string> _pickedThisRound = new(StringComparer.OrdinalIgnoreCase);
    private readonly object _sync = new();

    /// <summary>
    /// Initializes a new instance of the <see cref="GoldenPoolService"/> class
    /// from the configured golden pool options.
    /// </summary>
    /// <param name="options">
    /// The options that supply the initial list of campaign English names in the pool.
    /// </param>
    public GoldenPoolService(IOptions<GoldenPoolOptions> options)
    {
        _projectAppSettingsPath = AppSettingsPathResolver.ResolveProjectAppSettingsPath();
        _runtimeAppSettingsPath = AppSettingsPathResolver.ResolveRuntimeAppSettingsPath();
        _campaignNames = new List<string>(options.Value.Campaigns);
    }

    /// <summary>
    /// Returns the campaigns currently present in the golden pool that resolve
    /// against the official campaign catalog.
    /// </summary>
    /// <returns>
    /// A read-only list of resolved <see cref="L4d2Campaign"/> values in pool order.
    /// Names that do not match a catalog campaign are omitted. The list is empty
    /// when the pool contains no resolvable campaigns.
    /// </returns>
    public IReadOnlyList<L4d2Campaign> GetCampaigns()
    {
        lock (_sync)
        {
            var result = new List<L4d2Campaign>();

            foreach (var name in _campaignNames)
            {
                if (CampaignCatalog.TryGetByEnglishName(name, out var campaign))
                {
                    result.Add(campaign);
                }
            }

            return result;
        }
    }

    /// <summary>
    /// Selects the next favorite campaign at random without repeating a campaign
    /// until every resolvable pool campaign has been selected once in the current round.
    /// </summary>
    /// <returns>
    /// The selected campaign, or <see langword="null"/> when the pool contains no
    /// resolvable campaigns.
    /// </returns>
    /// <remarks>
    /// Selection prefers campaigns that have not yet been chosen in the current round.
    /// When none remain, the round resets and every resolvable pool campaign becomes
    /// eligible again. Round state is kept only in memory and is cleared when the
    /// process restarts. Newly added pool campaigns become eligible immediately;
    /// removed campaigns are no longer selected even if they remain in round history.
    /// </remarks>
    public L4d2Campaign? PickNextFavorite()
    {
        lock (_sync)
        {
            var remaining = new List<L4d2Campaign>();

            foreach (var name in _campaignNames)
            {
                if (_pickedThisRound.Contains(name))
                {
                    continue;
                }

                if (CampaignCatalog.TryGetByEnglishName(name, out var campaign))
                {
                    remaining.Add(campaign);
                }
            }

            if (remaining.Count == 0)
            {
                _pickedThisRound.Clear();

                foreach (var name in _campaignNames)
                {
                    if (CampaignCatalog.TryGetByEnglishName(name, out var campaign))
                    {
                        remaining.Add(campaign);
                    }
                }

                if (remaining.Count == 0)
                {
                    return null;
                }
            }

            var pick = RandomCampaignPicker.PickFrom(remaining)!.Value;
            _pickedThisRound.Add(pick.EnglishName);

            return pick;
        }
    }

    /// <summary>
    /// Determines whether the golden pool contains a campaign with the specified
    /// English name.
    /// </summary>
    /// <param name="englishName">
    /// The English campaign name to look up. Comparison is case-insensitive.
    /// </param>
    /// <returns>
    /// <see langword="true"/> if the pool contains a matching name; otherwise,
    /// <see langword="false"/>.
    /// </returns>
    public bool Contains(string englishName)
    {
        lock (_sync)
        {
            return _campaignNames.Any(n => n.Equals(englishName, StringComparison.OrdinalIgnoreCase));
        }
    }

    /// <summary>
    /// Adds a campaign to the golden pool when it is absent, or removes it when
    /// it is already present, and attempts to persist the resulting membership.
    /// </summary>
    /// <param name="englishName">
    /// The English name of the campaign to toggle. The name must match an official
    /// catalog campaign; comparison is case-insensitive.
    /// </param>
    /// <returns>
    /// A <see cref="GoldenPoolToggleResult"/> value describing the outcome:
    /// <see cref="GoldenPoolToggleResult.Added"/> or
    /// <see cref="GoldenPoolToggleResult.Removed"/> on success,
    /// <see cref="GoldenPoolToggleResult.UnknownCampaign"/> when the name is not
    /// in the catalog, or <see cref="GoldenPoolToggleResult.SaveFailed"/> when the
    /// in-memory change could not be written to application settings. On save
    /// failure the in-memory pool is restored to its previous membership.
    /// </returns>
    public GoldenPoolToggleResult TryToggle(string englishName)
    {
        lock (_sync)
        {
            if (!CampaignCatalog.TryGetByEnglishName(englishName, out var campaign))
            {
                return GoldenPoolToggleResult.UnknownCampaign;
            }

            var index = _campaignNames.FindIndex(
                n => n.Equals(campaign.EnglishName, StringComparison.OrdinalIgnoreCase));

            if (index >= 0)
            {
                var removedName = _campaignNames[index];
                _campaignNames.RemoveAt(index);

                if (!TrySave())
                {
                    _campaignNames.Insert(index, removedName);
                    return GoldenPoolToggleResult.SaveFailed;
                }

                return GoldenPoolToggleResult.Removed;
            }

            _campaignNames.Add(campaign.EnglishName);

            if (!TrySave())
            {
                _campaignNames.RemoveAt(_campaignNames.Count - 1);
                return GoldenPoolToggleResult.SaveFailed;
            }

            return GoldenPoolToggleResult.Added;
        }
    }

    /// <summary>
    /// Writes the current golden pool campaign names to application settings.
    /// </summary>
    /// <returns>
    /// <see langword="true"/> when the settings files were updated successfully;
    /// <see langword="false"/> when reading, parsing, or writing settings failed
    /// with a <see cref="JsonException"/> or <see cref="IOException"/>.
    /// </returns>
    /// <remarks>
    /// The method updates the <c>GoldenPool:Campaigns</c> section. It writes the
    /// project application settings path and, when that path differs from the
    /// runtime path and the runtime file exists, also writes the runtime copy.
    /// </remarks>
    private bool TrySave()
    {
        try
        {
            var readPath = File.Exists(_projectAppSettingsPath)
                ? _projectAppSettingsPath
                : _runtimeAppSettingsPath;

            JsonObject root;

            if (File.Exists(readPath))
            {
                var json = File.ReadAllText(readPath);
                root = JsonNode.Parse(json, documentOptions: JsonReadOptions)?.AsObject()
                    ?? new JsonObject();
            }
            else
            {
                root = new JsonObject();
            }

            var campaignsArray = new JsonArray();

            foreach (var name in _campaignNames)
            {
                campaignsArray.Add(name);
            }

            root["GoldenPool"] = new JsonObject
            {
                ["Campaigns"] = campaignsArray
            };

            var output = root.ToJsonString(JsonWriteOptions);

            File.WriteAllText(_projectAppSettingsPath, output);

            if (!string.Equals(_projectAppSettingsPath, _runtimeAppSettingsPath, StringComparison.OrdinalIgnoreCase)
                && File.Exists(_runtimeAppSettingsPath))
            {
                File.WriteAllText(_runtimeAppSettingsPath, output);
            }

            return true;
        }
        catch (Exception ex) when (ex is JsonException or IOException)
        {
            return false;
        }
    }
}
