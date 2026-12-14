namespace left_4_bot.Rcon;

/// <summary>
/// One Telegram message page of an <c>/unban</c> list and the selectable rows shown on that page.
/// </summary>
/// <param name="HtmlText">HTML body for the Telegram message.</param>
/// <param name="SelectableEntries">
/// Rows shown on this page, keyed by the 1-based list number printed in the message.
/// </param>
public sealed record UnbanListPage(
    string HtmlText,
    IReadOnlyDictionary<int, UnbanSelectionEntry> SelectableEntries);
