namespace left_4_bot.L4D2;

/// <summary>
/// Provides lookup of official Left 4 Dead 2 campaigns by English name.
/// </summary>
public static class CampaignCatalog
{
    /// <summary>
    /// Attempts to resolve an official campaign by its English name.
    /// </summary>
    /// <param name="englishName">
    /// The English campaign name to look up. Comparison is case-insensitive.
    /// </param>
    /// <param name="campaign">
    /// When the method returns <see langword="true"/>, contains the matching
    /// <see cref="L4d2Campaign"/> from <see cref="L4d2Campaigns.All"/>.
    /// When the method returns <see langword="false"/>, contains the default value.
    /// </param>
    /// <returns>
    /// <see langword="true"/> if a campaign with the specified English name exists
    /// in <see cref="L4d2Campaigns.All"/>; otherwise, <see langword="false"/>.
    /// </returns>
    public static bool TryGetByEnglishName(string englishName, out L4d2Campaign campaign)
    {
        foreach (var candidate in L4d2Campaigns.All)
        {
            if (candidate.EnglishName.Equals(englishName, StringComparison.OrdinalIgnoreCase))
            {
                campaign = candidate;

                return true;
            }
        }

        campaign = default;

        return false;
    }
}