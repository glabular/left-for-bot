using System.Security.Cryptography;

namespace left_4_bot.Rcon;

/// <summary>
/// In-memory reusable <c>/kick</c> roster snapshots keyed by chat and list id.
/// </summary>
public sealed class KickSelectionStore
{
    private readonly object _gate = new();
    private readonly TimeProvider _time;
    private readonly Dictionary<(long ChatId, string ListId), KickListState> _lists = new();
    private readonly Dictionary<long, string> _latestListIdByChat = new();
    private readonly HashSet<(long ChatId, string ListId)> _staleCallbackClaims = new();

    /// <summary>
    /// How long a kick list remains valid for selection.
    /// </summary>
    public static readonly TimeSpan SelectionTtl = TimeSpan.FromMinutes(1);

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
    /// Creates a new kick snapshot for the chat and marks it as the latest list.
    /// </summary>
    /// <param name="chatId">Telegram chat that received the list.</param>
    /// <param name="entriesByNumber">1-based rows printed in the list.</param>
    /// <returns>Opaque list id encoded into inline-button callbacks.</returns>
    public string SetEntries(
        long chatId,
        IReadOnlyDictionary<int, KickSelectionEntry> entriesByNumber)
    {
        ArgumentNullException.ThrowIfNull(entriesByNumber);

        lock (_gate)
        {
            PruneExpiredUnlocked();

            var listId = CreateListIdUnlocked();
            var slots = new Dictionary<int, KickSlot>();
            foreach (var pair in entriesByNumber)
            {
                slots[pair.Key] = new KickSlot(pair.Value, KickSlotState.Available);
            }

            _lists[(chatId, listId)] = new KickListState(slots, _time.GetUtcNow(), MessageId: null);
            _latestListIdByChat[chatId] = listId;
            return listId;
        }
    }

    /// <summary>
    /// Stores the Telegram message id for a previously created kick list.
    /// </summary>
    /// <param name="chatId">Chat that owns the list.</param>
    /// <param name="listId">List id returned by <see cref="SetEntries"/>.</param>
    /// <param name="messageId">Telegram message id of the roster message.</param>
    public void BindMessageId(long chatId, string listId, int messageId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(listId);

        lock (_gate)
        {
            if (!_lists.TryGetValue((chatId, listId), out var state))
            {
                return;
            }

            if (_time.GetUtcNow() - state.CreatedAt >= SelectionTtl)
            {
                RemoveListUnlocked(chatId, listId);
                return;
            }

            _lists[(chatId, listId)] = state with { MessageId = messageId };
        }
    }

    /// <summary>
    /// Atomically starts processing a 1-based index from the chat's latest list snapshot.
    /// </summary>
    public bool TryBegin(
        long chatId,
        int oneBasedIndex,
        out KickSelectionEntry? entry,
        out string? resolvedListId,
        out KickListLookupStatus status,
        out string errorMessage) =>
        TryBegin(
            chatId,
            listId: null,
            oneBasedIndex,
            out entry,
            out resolvedListId,
            out status,
            out errorMessage);

    /// <summary>
    /// Atomically starts processing a 1-based index from a specific list snapshot.
    /// </summary>
    /// <param name="chatId">Chat of the selection command or callback.</param>
    /// <param name="listId">
    /// List id from a callback; when <see langword="null"/>, the chat's latest list is used.
    /// </param>
    /// <param name="oneBasedIndex">1-based number from the list.</param>
    /// <param name="entry">Resolved entry when found or already kicked.</param>
    /// <param name="resolvedListId">List id that was selected when a snapshot was found.</param>
    /// <param name="status">Lookup outcome.</param>
    /// <param name="errorMessage">Operator-facing error when not found.</param>
    /// <returns>
    /// <see langword="true"/> when status is <see cref="KickListLookupStatus.Found"/>; otherwise <see langword="false"/>.
    /// </returns>
    public bool TryBegin(
        long chatId,
        string? listId,
        int oneBasedIndex,
        out KickSelectionEntry? entry,
        out string? resolvedListId,
        out KickListLookupStatus status,
        out string errorMessage)
    {
        lock (_gate)
        {
            if (!TryGetActiveStateUnlocked(
                    chatId,
                    listId,
                    out var activeListId,
                    out var listState,
                    out status,
                    out errorMessage))
            {
                entry = null;
                resolvedListId = string.IsNullOrEmpty(activeListId) ? null : activeListId;
                return false;
            }

            resolvedListId = activeListId;

            if (oneBasedIndex < 1)
            {
                entry = null;
                status = KickListLookupStatus.InvalidIndex;
                errorMessage = "Номер должен быть от 1.";
                return false;
            }

            if (listState.Slots.Count == 0)
            {
                entry = null;
                status = KickListLookupStatus.InvalidIndex;
                errorMessage = "Список пуст.";
                return false;
            }

            if (!listState.Slots.TryGetValue(oneBasedIndex, out var slot))
            {
                entry = null;
                status = KickListLookupStatus.InvalidIndex;
                errorMessage = $"Номера {oneBasedIndex} нет в списке.";
                return false;
            }

            switch (slot.State)
            {
                case KickSlotState.Available:
                    listState.Slots[oneBasedIndex] = slot with { State = KickSlotState.InProgress };
                    entry = slot.Entry;
                    status = KickListLookupStatus.Found;
                    errorMessage = string.Empty;
                    return true;

                case KickSlotState.InProgress:
                    entry = null;
                    status = KickListLookupStatus.InProgress;
                    errorMessage = "Кик этого игрока уже выполняется.";
                    return false;

                case KickSlotState.Kicked:
                    entry = slot.Entry;
                    status = KickListLookupStatus.AlreadyKicked;
                    errorMessage = string.Empty;
                    return false;

                default:
                    entry = null;
                    status = KickListLookupStatus.InvalidIndex;
                    errorMessage = "Не удалось выбрать игрока из списка.";
                    return false;
            }
        }
    }

    /// <summary>
    /// Returns an in-progress entry to the available state after a failed kick attempt.
    /// </summary>
    public void Release(long chatId, int oneBasedIndex) =>
        Release(chatId, listId: null, oneBasedIndex);

    /// <summary>
    /// Returns an in-progress entry to the available state after a failed kick attempt.
    /// </summary>
    public void Release(long chatId, string? listId, int oneBasedIndex)
    {
        lock (_gate)
        {
            if (!TryResolveListKeyUnlocked(chatId, listId, out var key, out var listState))
            {
                return;
            }

            if (_time.GetUtcNow() - listState.CreatedAt >= SelectionTtl)
            {
                RemoveListUnlocked(key.ChatId, key.ListId);
                return;
            }

            if (!listState.Slots.TryGetValue(oneBasedIndex, out var slot))
            {
                return;
            }

            if (slot.State == KickSlotState.InProgress)
            {
                listState.Slots[oneBasedIndex] = slot with { State = KickSlotState.Available };
            }
        }
    }

    /// <summary>
    /// Marks an in-progress entry as successfully kicked.
    /// </summary>
    public void Complete(long chatId, int oneBasedIndex) =>
        Complete(chatId, listId: null, oneBasedIndex);

    /// <summary>
    /// Marks an in-progress entry as successfully kicked.
    /// </summary>
    public void Complete(long chatId, string? listId, int oneBasedIndex)
    {
        lock (_gate)
        {
            if (!TryResolveListKeyUnlocked(chatId, listId, out var key, out var listState))
            {
                return;
            }

            if (_time.GetUtcNow() - listState.CreatedAt >= SelectionTtl)
            {
                RemoveListUnlocked(key.ChatId, key.ListId);
                return;
            }

            if (!listState.Slots.TryGetValue(oneBasedIndex, out var slot))
            {
                return;
            }

            if (slot.State == KickSlotState.InProgress)
            {
                listState.Slots[oneBasedIndex] = slot with { State = KickSlotState.Kicked };
            }
        }
    }

    /// <summary>
    /// Reads the current roster view for editing a Telegram message after a successful kick.
    /// </summary>
    public bool TryGetListView(long chatId, string listId, out KickListView? view)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(listId);

        lock (_gate)
        {
            if (!_lists.TryGetValue((chatId, listId), out var state)
                || _time.GetUtcNow() - state.CreatedAt >= SelectionTtl)
            {
                view = null;
                return false;
            }

            var rows = state.Slots
                .OrderBy(pair => pair.Key)
                .Select(pair => new KickListViewRow(
                    pair.Key,
                    pair.Value.Entry,
                    pair.Value.State == KickSlotState.Kicked))
                .ToList();

            view = new KickListView(listId, state.MessageId, rows);
            return true;
        }
    }

    /// <summary>
    /// Claims exclusive handling of a stale callback for the given list exactly once.
    /// </summary>
    /// <remarks>
    /// Used so concurrent expired/missing callbacks do not each refresh or spam notices.
    /// </remarks>
    public bool TryClaimStaleCallback(long chatId, string listId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(listId);

        lock (_gate)
        {
            PruneExpiredUnlocked();
            return _staleCallbackClaims.Add((chatId, listId));
        }
    }

    /// <summary>
    /// Reads the Telegram message id for a list when present.
    /// </summary>
    public bool TryGetMessageId(long chatId, string listId, out int messageId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(listId);

        lock (_gate)
        {
            if (_lists.TryGetValue((chatId, listId), out var state)
                && state.MessageId is int id)
            {
                messageId = id;
                return true;
            }

            messageId = 0;
            return false;
        }
    }

    private bool TryGetActiveStateUnlocked(
        long chatId,
        string? listId,
        out string resolvedListId,
        out KickListState listState,
        out KickListLookupStatus status,
        out string errorMessage)
    {
        resolvedListId = string.Empty;
        listState = null!;

        if (!TryResolveListKeyUnlocked(chatId, listId, out var key, out listState))
        {
            status = KickListLookupStatus.Missing;
            errorMessage =
                "Сначала отправьте /kick без параметров, чтобы получить пронумерованный список.";
            return false;
        }

        if (_time.GetUtcNow() - listState.CreatedAt >= SelectionTtl)
        {
            RemoveListUnlocked(key.ChatId, key.ListId);
            PruneExpiredUnlocked();
            resolvedListId = key.ListId;
            status = KickListLookupStatus.Expired;
            errorMessage = "Список устарел.";
            return false;
        }

        PruneExpiredUnlocked();

        if (!_lists.TryGetValue(key, out listState!))
        {
            status = KickListLookupStatus.Missing;
            errorMessage =
                "Сначала отправьте /kick без параметров, чтобы получить пронумерованный список.";
            return false;
        }

        resolvedListId = key.ListId;
        status = KickListLookupStatus.Found;
        errorMessage = string.Empty;
        return true;
    }

    private bool TryResolveListKeyUnlocked(
        long chatId,
        string? listId,
        out (long ChatId, string ListId) key,
        out KickListState listState)
    {
        key = default;
        listState = null!;

        string? resolvedListId = listId;
        if (string.IsNullOrWhiteSpace(resolvedListId))
        {
            if (!_latestListIdByChat.TryGetValue(chatId, out resolvedListId))
            {
                return false;
            }
        }

        key = (chatId, resolvedListId);
        return _lists.TryGetValue(key, out listState!);
    }

    private void RemoveListUnlocked(long chatId, string listId)
    {
        _lists.Remove((chatId, listId));

        if (_latestListIdByChat.TryGetValue(chatId, out var latest)
            && string.Equals(latest, listId, StringComparison.Ordinal))
        {
            _latestListIdByChat.Remove(chatId);
        }
    }

    private void PruneExpiredUnlocked()
    {
        var now = _time.GetUtcNow();
        var staleKeys = _lists
            .Where(pair => now - pair.Value.CreatedAt >= SelectionTtl)
            .Select(pair => pair.Key)
            .ToList();

        foreach (var key in staleKeys)
        {
            RemoveListUnlocked(key.ChatId, key.ListId);
        }

        if (_staleCallbackClaims.Count > 64)
        {
            _staleCallbackClaims.Clear();
        }
    }

    private string CreateListIdUnlocked()
    {
        Span<byte> bytes = stackalloc byte[8];
        RandomNumberGenerator.Fill(bytes);
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }

    private enum KickSlotState
    {
        Available = 0,
        InProgress = 1,
        Kicked = 2,
    }

    private sealed record KickSlot(KickSelectionEntry Entry, KickSlotState State);

    private sealed record KickListState(
        Dictionary<int, KickSlot> Slots,
        DateTimeOffset CreatedAt,
        int? MessageId);
}
