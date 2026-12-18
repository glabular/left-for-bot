namespace left_4_bot.Rcon;

/// <summary>
/// In-memory reusable <c>/kick</c> roster snapshots keyed by chat.
/// </summary>
public sealed class KickSelectionStore
{
    private readonly object _gate = new();
    private readonly TimeProvider _time;
    private readonly Dictionary<long, KickListState> _byChat = new();

    /// <summary>
    /// How long a kick list remains valid for <c>/kick N</c>.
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

            var slots = new Dictionary<int, KickSlot>();
            foreach (var pair in entriesByNumber)
            {
                slots[pair.Key] = new KickSlot(pair.Value, KickSlotState.Available);
            }

            _byChat[chatId] = new KickListState(slots, _time.GetUtcNow());
        }
    }

    /// <summary>
    /// Atomically starts processing a 1-based index from the chat's active list snapshot.
    /// </summary>
    /// <param name="chatId">Chat of the selection command.</param>
    /// <param name="oneBasedIndex">1-based number from the list.</param>
    /// <param name="entry">Resolved entry when status is <see cref="KickListLookupStatus.Found"/>
    /// or <see cref="KickListLookupStatus.AlreadyKicked"/>.</param>
    /// <param name="status">Lookup outcome.</param>
    /// <param name="errorMessage">Operator-facing error when not found.</param>
    /// <returns>
    /// <see langword="true"/> when status is <see cref="KickListLookupStatus.Found"/>; otherwise <see langword="false"/>.
    /// </returns>
    public bool TryBegin(
        long chatId,
        int oneBasedIndex,
        out KickSelectionEntry? entry,
        out KickListLookupStatus status,
        out string errorMessage)
    {
        lock (_gate)
        {
            if (!TryGetActiveStateUnlocked(chatId, out var listState, out status, out errorMessage))
            {
                entry = null;
                return false;
            }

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
    /// <param name="chatId">Chat that owns the snapshot.</param>
    /// <param name="oneBasedIndex">1-based number that was started.</param>
    public void Release(long chatId, int oneBasedIndex)
    {
        lock (_gate)
        {
            if (!_byChat.TryGetValue(chatId, out var listState))
            {
                return;
            }

            if (_time.GetUtcNow() - listState.CreatedAt >= SelectionTtl)
            {
                _byChat.Remove(chatId);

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
    /// <param name="chatId">Chat that owns the snapshot.</param>
    /// <param name="oneBasedIndex">1-based number that was started.</param>
    public void Complete(long chatId, int oneBasedIndex)
    {
        lock (_gate)
        {
            if (!_byChat.TryGetValue(chatId, out var listState))
            {
                return;
            }

            if (_time.GetUtcNow() - listState.CreatedAt >= SelectionTtl)
            {
                _byChat.Remove(chatId);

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

    private bool TryGetActiveStateUnlocked(
        long chatId,
        out KickListState listState,
        out KickListLookupStatus status,
        out string errorMessage)
    {
        if (_byChat.TryGetValue(chatId, out listState!)
            && _time.GetUtcNow() - listState.CreatedAt >= SelectionTtl)
        {
            _byChat.Remove(chatId);
            PruneExpiredUnlocked();
            status = KickListLookupStatus.Expired;
            errorMessage = "Список устарел.";

            return false;
        }

        PruneExpiredUnlocked();

        if (!_byChat.TryGetValue(chatId, out listState!))
        {
            status = KickListLookupStatus.Missing;
            errorMessage =
                "Сначала отправьте /kick без параметров, чтобы получить пронумерованный список.";

            return false;
        }

        status = KickListLookupStatus.Found;
        errorMessage = string.Empty;

        return true;
    }

    private void PruneExpiredUnlocked()
    {
        var now = _time.GetUtcNow();
        var staleKeys = _byChat
            .Where(pair => now - pair.Value.CreatedAt >= SelectionTtl)
            .Select(pair => pair.Key)
            .ToList();

        foreach (var key in staleKeys)
        {
            _byChat.Remove(key);
        }
    }

    private enum KickSlotState
    {
        Available = 0,
        InProgress = 1,
        Kicked = 2,
    }

    private sealed record KickSlot(KickSelectionEntry Entry, KickSlotState State);

    private sealed class KickListState
    {
        public KickListState(
            Dictionary<int, KickSlot> slots,
            DateTimeOffset createdAt)
        {
            Slots = slots;
            CreatedAt = createdAt;
        }

        public Dictionary<int, KickSlot> Slots { get; }

        public DateTimeOffset CreatedAt { get; }
    }
}
