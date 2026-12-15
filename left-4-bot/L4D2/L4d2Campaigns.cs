namespace left_4_bot.L4D2;

/// <summary>
/// Holds the static list of official Left 4 Dead 2 campaigns known to the bot.
/// </summary>
public static class L4d2Campaigns
{
    /// <summary>
    /// The fixed list of official Left 4 Dead 2 campaigns. Each
    /// <see cref="L4d2Campaign"/> entry carries the official English name and
    /// the official Russian name.
    /// </summary>
    public static readonly L4d2Campaign[] All =
    [
        new("Dead Center", "Вымерший центр"),
        new("Dark Carnival", "Мрачный карнавал"),
        new("Swamp Fever", "Болотная лихорадка"),
        new("Hard Rain", "Ужасный ливень"),
        new("The Parish", "Приход"),
        new("The Passing", "Переход"),
        new("The Sacrifice", "Жертва"),
        new("Cold Stream", "Холодный ручей"),
        new("The Last Stand", "Последний рубеж"),
        new("No Mercy", "Нет милосердию"),
        new("Crash Course", "Роковой полёт"),
        new("Death Toll", "Похоронный звон"),
        new("Dead Air", "Смерть в воздухе"),
        new("Blood Harvest", "Кровавая жатва"),
    ];
}
