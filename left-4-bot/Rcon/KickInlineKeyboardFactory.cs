using System.Globalization;
using System.Text;
using Telegram.Bot.Types.ReplyMarkups;

namespace left_4_bot.Rcon;

/// <summary>
/// Builds the inline keyboard for a <c>/kick</c> roster message.
/// </summary>
public static class KickInlineKeyboardFactory
{
    private const int ButtonsPerRow = 5;
    private const string Checkmark = "✅";

    private static readonly string[] DigitKeycaps =
    [
        "0️⃣",
        "1️⃣",
        "2️⃣",
        "3️⃣",
        "4️⃣",
        "5️⃣",
        "6️⃣",
        "7️⃣",
        "8️⃣",
        "9️⃣",
    ];

    /// <summary>
    /// Creates an inline keyboard with emoji number buttons bound to the given list.
    /// </summary>
    /// <param name="listId">Opaque list identifier encoded into each button.</param>
    /// <param name="playerCount">Number of kick candidates; buttons are numbered 1..<paramref name="playerCount"/>.</param>
    /// <param name="kickedOneBasedNumbers">Numbers already kicked; those buttons show a checkmark.</param>
    /// <returns>Inline keyboard markup with up to five buttons per row.</returns>
    public static InlineKeyboardMarkup Create(
        string listId,
        int playerCount,
        IReadOnlySet<int>? kickedOneBasedNumbers = null)
    {
        if (string.IsNullOrWhiteSpace(listId))
        {
            throw new ArgumentException("List id is required.", nameof(listId));
        }

        if (playerCount < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(playerCount));
        }

        if (playerCount == 0)
        {
            return new InlineKeyboardMarkup();
        }

        kickedOneBasedNumbers ??= new HashSet<int>();
        var rows = new List<InlineKeyboardButton[]>();
        var currentRow = new List<InlineKeyboardButton>(ButtonsPerRow);

        for (var number = 1; number <= playerCount; number++)
        {
            var text = kickedOneBasedNumbers.Contains(number)
                ? Checkmark
                : FormatNumberLabel(number);

            currentRow.Add(
                InlineKeyboardButton.WithCallbackData(
                    text,
                    KickCallbackData.Format(listId, number)));

            if (currentRow.Count == ButtonsPerRow)
            {
                rows.Add(currentRow.ToArray());
                currentRow = new List<InlineKeyboardButton>(ButtonsPerRow);
            }
        }

        if (currentRow.Count > 0)
        {
            rows.Add(currentRow.ToArray());
        }

        return new InlineKeyboardMarkup(rows);
    }

    /// <summary>
    /// Formats a 1-based roster number as Telegram keycap emoji text.
    /// </summary>
    /// <param name="number">1-based number to display.</param>
    /// <returns>Emoji label such as <c>1️⃣</c>, <c>🔟</c>, or composed digits for larger values.</returns>
    public static string FormatNumberLabel(int number)
    {
        if (number < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(number));
        }

        if (number == 10)
        {
            return "🔟";
        }

        if (number is >= 1 and <= 9)
        {
            return DigitKeycaps[number];
        }

        var digits = number.ToString(CultureInfo.InvariantCulture);
        var builder = new StringBuilder(digits.Length * DigitKeycaps[0].Length);

        foreach (var ch in digits)
        {
            builder.Append(DigitKeycaps[ch - '0']);
        }

        return builder.ToString();
    }
}
