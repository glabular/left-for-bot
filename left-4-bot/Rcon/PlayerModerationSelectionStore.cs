using left_4_bot.ServerLogs;

namespace left_4_bot.Rcon;

/// <summary>
/// In-memory numbered lists for the last successful <c>/ban</c> reply and for one-shot <c>/unban</c> lists per chat.
/// Ban candidate lists expire after <see cref="SelectionTtl"/>. Unban lists are consumed after one valid number selection
/// and also expire after <see cref="SelectionTtl"/> when left unused.
/// </summary>
public sealed class PlayerModerationSelectionStore
{
    /// <summary>
    /// How long a numbered list stays valid for <c>/ban N</c> and unused <c>/unban</c> snapshots.
    /// </summary>
    public static readonly TimeSpan SelectionTtl = TimeSpan.FromMinutes(10);

    private readonly object _gate = new();
    private readonly TimeProvider _time;

    private IReadOnlyList<RecentPlayerEntry>? _banCandidates;
    private DateTimeOffset _banCreatedAt;

    private readonly Dictionary<long, UnbanChatState> _unbanByChat = new();

    public PlayerModerationSelectionStore()
        : this(TimeProvider.System)
    {
    }

    public PlayerModerationSelectionStore(TimeProvider time)
    {
        _time = time;
    }

    /// <summary>
    /// Replaces the ban candidate list shown after a successful empty <c>/ban</c>.
    /// </summary>
    public void SetBanCandidates(IReadOnlyList<RecentPlayerEntry> candidates)
    {
        ArgumentNullException.ThrowIfNull(candidates);

        lock (_gate)
        {
            _banCandidates = candidates;
            _banCreatedAt = _time.GetUtcNow();
        }
    }

    /// <summary>
    /// Stores the selectable <c>/unban</c> rows for a chat, replacing any previous active or used snapshot.
    /// </summary>
    /// <param name="chatId">Telegram chat that received the list.</param>
    /// <param name="entriesByNumber">
    /// All rows from the current list request, keyed by the 1-based numbers printed in the messages.
    /// </param>
    public void SetUnbanEntries(
        long chatId,
        IReadOnlyDictionary<int, UnbanSelectionEntry> entriesByNumber)
    {
        ArgumentNullException.ThrowIfNull(entriesByNumber);

        lock (_gate)
        {
            PruneExpiredUnbanStatesUnlocked();
            _unbanByChat[chatId] = UnbanChatState.Active(entriesByNumber, _time.GetUtcNow());
        }
    }

    /// <summary>
    /// Marks the chat's unban list as used after a valid number was selected.
    /// </summary>
    /// <param name="chatId">Telegram chat whose list was consumed.</param>
    public void ConsumeUnbanList(long chatId)
    {
        lock (_gate)
        {
            if (_unbanByChat.TryGetValue(chatId, out var state) && state.Kind == UnbanChatStateKind.Active)
            {
                _unbanByChat[chatId] = UnbanChatState.Used(_time.GetUtcNow());
            }
        }
    }

    /// <summary>
    /// Resolves a 1-based index from the last ban candidate list.
    /// </summary>
    public bool TryGetBanCandidate(
        int oneBasedIndex,
        out RecentPlayerEntry? entry,
        out string errorMessage)
    {
        lock (_gate)
        {
            if (!EnsureFresh(ref _banCandidates, _banCreatedAt, "ban", out errorMessage))
            {
                entry = null;
                return false;
            }

            return TryGetIndexed(_banCandidates, oneBasedIndex, "ban", out entry, out errorMessage);
        }
    }

    /// <summary>
    /// Resolves a 1-based index from the current one-shot <c>/unban</c> list for the chat.
    /// </summary>
    /// <param name="chatId">Chat that owns the list snapshot.</param>
    /// <param name="oneBasedIndex">1-based number printed in the list.</param>
    /// <param name="entry">Resolved entry when status is <see cref="UnbanListLookupStatus.Found"/>.</param>
    /// <param name="status">Lookup outcome.</param>
    /// <param name="errorMessage">Operator-facing error when the lookup did not find an entry.</param>
    public bool TryGetUnbanEntry(
        long chatId,
        int oneBasedIndex,
        out UnbanSelectionEntry? entry,
        out UnbanListLookupStatus status,
        out string errorMessage)
    {
        lock (_gate)
        {
            if (_unbanByChat.TryGetValue(chatId, out var state)
                && state.Kind == UnbanChatStateKind.Active
                && _time.GetUtcNow() - state.CreatedAt > SelectionTtl)
            {
                _unbanByChat.Remove(chatId);
                PruneExpiredUnbanStatesUnlocked();
                entry = null;
                status = UnbanListLookupStatus.Expired;
                errorMessage = "Список устарел.";
                return false;
            }

            PruneExpiredUnbanStatesUnlocked();

            if (!_unbanByChat.TryGetValue(chatId, out state))
            {
                entry = null;
                status = UnbanListLookupStatus.Missing;
                errorMessage = "Списка банов ещё нет.";
                return false;
            }

            if (state.Kind == UnbanChatStateKind.Used)
            {
                entry = null;
                status = UnbanListLookupStatus.AlreadyUsed;
                errorMessage = "Этот список уже использован.";
                return false;
            }

            if (oneBasedIndex < 1)
            {
                entry = null;
                status = UnbanListLookupStatus.InvalidIndex;
                errorMessage = "Номер должен быть от 1.";
                return false;
            }

            var entries = state.EntriesByNumber!;
            if (entries.Count == 0)
            {
                entry = null;
                status = UnbanListLookupStatus.InvalidIndex;
                errorMessage = "Список пуст.";
                return false;
            }

            if (!entries.TryGetValue(oneBasedIndex, out var found))
            {
                entry = null;
                status = UnbanListLookupStatus.InvalidIndex;
                errorMessage = $"Номера {oneBasedIndex} нет в списке.";
                return false;
            }

            entry = found;
            status = UnbanListLookupStatus.Found;
            errorMessage = string.Empty;
            return true;
        }
    }

    /// <summary>
    /// Gets the current ban candidate count (0 when no list or expired).
    /// </summary>
    public int BanCandidateCount
    {
        get
        {
            lock (_gate)
            {
                if (!EnsureFresh(ref _banCandidates, _banCreatedAt, "ban", out _))
                {
                    return 0;
                }

                return _banCandidates?.Count ?? 0;
            }
        }
    }

    /// <summary>
    /// Gets how many chats currently have an active (unused, unexpired) unban list.
    /// </summary>
    public int ActiveUnbanListCount
    {
        get
        {
            lock (_gate)
            {
                PruneExpiredUnbanStatesUnlocked();
                return _unbanByChat.Count(pair => pair.Value.Kind == UnbanChatStateKind.Active);
            }
        }
    }

    private void PruneExpiredUnbanStatesUnlocked()
    {
        var now = _time.GetUtcNow();
        var expiredKeys = _unbanByChat
            .Where(pair =>
                pair.Value.Kind == UnbanChatStateKind.Active
                && now - pair.Value.CreatedAt > SelectionTtl)
            .Select(pair => pair.Key)
            .ToList();

        foreach (var key in expiredKeys)
        {
            _unbanByChat.Remove(key);
        }

        // Used markers are short-lived enough via next SetUnbanEntries; drop very old used markers too.
        var staleUsedKeys = _unbanByChat
            .Where(pair =>
                pair.Value.Kind == UnbanChatStateKind.Used
                && now - pair.Value.CreatedAt > SelectionTtl)
            .Select(pair => pair.Key)
            .ToList();

        foreach (var key in staleUsedKeys)
        {
            _unbanByChat.Remove(key);
        }
    }

    private bool EnsureFresh<T>(
        ref IReadOnlyList<T>? list,
        DateTimeOffset createdAt,
        string commandName,
        out string errorMessage)
    {
        errorMessage = string.Empty;

        if (list is null)
        {
            return true;
        }

        if (_time.GetUtcNow() - createdAt <= SelectionTtl)
        {
            return true;
        }

        list = null;
        errorMessage =
            $"Сначала отправьте /{commandName} без параметров, чтобы получить пронумерованный список.";
        return false;
    }

    private static bool TryGetIndexed<T>(
        IReadOnlyList<T>? list,
        int oneBasedIndex,
        string commandName,
        out T? entry,
        out string errorMessage)
        where T : class
    {
        entry = null;
        errorMessage = string.Empty;

        if (list is null)
        {
            errorMessage =
                $"Сначала отправьте /{commandName} без параметров, чтобы получить пронумерованный список.";
            return false;
        }

        if (oneBasedIndex < 1)
        {
            errorMessage =
                $"Номер должен быть от 1. Отправьте /{commandName} без параметров, чтобы посмотреть список.";
            return false;
        }

        if (list.Count == 0)
        {
            errorMessage =
                $"Список пуст. Отправьте /{commandName} без параметров ещё раз.";
            return false;
        }

        if (oneBasedIndex > list.Count)
        {
            errorMessage =
                $"Номера {oneBasedIndex} нет в списке. "
                + $"Отправьте /{commandName} без параметров, чтобы посмотреть список.";
            return false;
        }

        entry = list[oneBasedIndex - 1];
        return true;
    }

    private enum UnbanChatStateKind
    {
        Active = 0,
        Used = 1,
    }

    private sealed record UnbanChatState(
        UnbanChatStateKind Kind,
        IReadOnlyDictionary<int, UnbanSelectionEntry>? EntriesByNumber,
        DateTimeOffset CreatedAt)
    {
        public static UnbanChatState Active(
            IReadOnlyDictionary<int, UnbanSelectionEntry> entries,
            DateTimeOffset createdAt) =>
            new(UnbanChatStateKind.Active, entries, createdAt);

        public static UnbanChatState Used(DateTimeOffset createdAt) =>
            new(UnbanChatStateKind.Used, null, createdAt);
    }
}
