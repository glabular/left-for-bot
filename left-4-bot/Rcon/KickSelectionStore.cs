namespace left_4_bot.Rcon;

/// <summary>
/// In-memory one-shot <c>/kick</c> roster snapshots keyed by chat, like <c>/unban</c> lists.
/// </summary>
public sealed class KickSelectionStore
{
    private readonly object _gate = new();
    private readonly TimeProvider _time;
    private readonly Dictionary<long, KickListState> _byChat = new();

    /// <summary>
    /// How long a kick list remains valid for <c>/kick N</c>.
    /// </summary>
    public static readonly TimeSpan SelectionTtl = TimeSpan.FromMinutes(2);     

    /// <summary>
    /// Creates a store that uses the system clock.
    /// </summary>
    public KickSelectionStore()
        : this(TimeProvider.System)
    {
    }

    /// <summary>
    /// Creates a store that uses the given clock (for tests).
    /// </summary>
    /// <param name="time">Clock used for TTL checks.</param>
    public KickSelectionStore(TimeProvider time)
    {
        _time = time;
    }

    /// <summary>
    /// Replaces the kick snapshot for the chat.
    /// </summary>
    /// <param name="chatId">Telegram chat that received the list.</param>
    /// <param name="entriesByNumber">1-based rows printed in the list.</param>
    public void SetEntries(
        long chatId,
        IReadOnlyDictionary<int, KickSelectionEntry> entriesByNumber)
    {
        ArgumentNullException.ThrowIfNull(entriesByNumber);

        lock (_gate)
        {
            PruneExpiredUnlocked();
            _byChat[chatId] = KickListState.Active(entriesByNumber, _time.GetUtcNow());
        }
    }

    /// <summary>
    /// Resolves and atomically consumes a 1-based index from the chat's active list snapshot.
    /// </summary>
    /// <param name="chatId">Chat of the selection command.</param>
    /// <param name="oneBasedIndex">1-based number from the list.</param>
    /// <param name="entry">Resolved entry when status is <see cref="KickListLookupStatus.Found"/>.</param>
    /// <param name="status">Lookup outcome.</param>
    /// <param name="errorMessage">Operator-facing error when not found.</param>
    /// <returns>
    /// <see langword="true"/> when status is <see cref="KickListLookupStatus.Found"/>; otherwise <see langword="false"/>.
    /// </returns>
    public bool TryClaim(
        long chatId,
        int oneBasedIndex,
        out KickSelectionEntry? entry,
        out KickListLookupStatus status,
        out string errorMessage)
    {
        lock (_gate)
        {
            if (_byChat.TryGetValue(chatId, out var state)
                && state.Kind == KickListStateKind.Active
                && _time.GetUtcNow() - state.CreatedAt > SelectionTtl)
            {
                _byChat.Remove(chatId);
                PruneExpiredUnlocked();
                entry = null;
                status = KickListLookupStatus.Expired;
                errorMessage = "Список устарел.";
                return false;
            }

            PruneExpiredUnlocked();

            if (!_byChat.TryGetValue(chatId, out state))
            {
                entry = null;
                status = KickListLookupStatus.Missing;
                errorMessage =
                    "Сначала отправьте /kick без параметров, чтобы получить пронумерованный список.";
                return false;
            }

            if (state.Kind == KickListStateKind.Used)
            {
                entry = null;
                status = KickListLookupStatus.AlreadyUsed;
                errorMessage = "Список уже использован.";

                return false;
            }

            if (oneBasedIndex < 1)
            {
                entry = null;
                status = KickListLookupStatus.InvalidIndex;
                errorMessage = "Номер должен быть от 1.";

                return false;
            }

            var entries = state.EntriesByNumber!;

            if (entries.Count == 0)
            {
                entry = null;
                status = KickListLookupStatus.InvalidIndex;
                errorMessage = "Список пуст.";

                return false;
            }

            if (!entries.TryGetValue(oneBasedIndex, out var found))
            {
                entry = null;
                status = KickListLookupStatus.InvalidIndex;
                errorMessage = $"Номера {oneBasedIndex} нет в списке.";
                return false;
            }

            _byChat[chatId] = KickListState.Used(_time.GetUtcNow());
            entry = found;
            status = KickListLookupStatus.Found;
            errorMessage = string.Empty;

            return true;
        }
    }

    private void PruneExpiredUnlocked()
    {
        var now = _time.GetUtcNow();
        var staleKeys = _byChat
            .Where(pair => now - pair.Value.CreatedAt > SelectionTtl)
            .Select(pair => pair.Key)
            .ToList();

        foreach (var key in staleKeys)
        {
            _byChat.Remove(key);
        }
    }

    private enum KickListStateKind
    {
        Active = 0,
        Used = 1,
    }

    private sealed record KickListState(
        KickListStateKind Kind,
        IReadOnlyDictionary<int, KickSelectionEntry>? EntriesByNumber,
        DateTimeOffset CreatedAt)
    {
        public static KickListState Active(
            IReadOnlyDictionary<int, KickSelectionEntry> entries,
            DateTimeOffset createdAt) =>
            new(KickListStateKind.Active, entries, createdAt);

        public static KickListState Used(DateTimeOffset createdAt) =>
            new(KickListStateKind.Used, null, createdAt);
    }
}
