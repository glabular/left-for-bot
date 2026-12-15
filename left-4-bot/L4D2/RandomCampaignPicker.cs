using System.Security.Cryptography;

namespace left_4_bot.L4D2;

/// <summary>
/// Selects a Left 4 Dead 2 campaign at random from a provided list or from the
/// full official campaign set.
/// </summary>
public static class RandomCampaignPicker
{
    /// <summary>
    /// Selects a campaign at random from <see cref="L4d2Campaigns.All"/>.
    /// </summary>
    /// <returns>
    /// A randomly chosen official <see cref="L4d2Campaign"/>.
    /// </returns>
    public static L4d2Campaign Pick()
    {
        return PickFrom(L4d2Campaigns.All)!.Value;
    }

    /// <summary>
    /// Selects a campaign at random from the specified list.
    /// </summary>
    /// <param name="campaigns">
    /// The campaigns to choose from. Must not be <see langword="null"/>.
    /// </param>
    /// <returns>
    /// A randomly chosen campaign from <paramref name="campaigns"/>, or
    /// <see langword="null"/> when the list is empty.
    /// </returns>
    public static L4d2Campaign? PickFrom(IReadOnlyList<L4d2Campaign> campaigns)
    {
        if (campaigns.Count == 0)
        {
            return null;
        }

        return campaigns[RandomNumberGenerator.GetInt32(campaigns.Count)];
    }
}
