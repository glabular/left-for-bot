using System.Globalization;
using System.Text.RegularExpressions;
using left_4_bot.Whois;
using Microsoft.Extensions.Logging;

namespace left_4_bot.Rcon;

/// <summary>
/// Bans and unbans Steam IDs on the game server via RCON.
/// </summary>
public sealed partial class ServerBanService
{
    private static readonly Regex ClassicSteamIdRegex = ClassicSteamIdPattern();

    private readonly IServerRconExecutor _rcon;
    private readonly ILogger<ServerBanService> _logger;
    private readonly SemaphoreSlim _mutex = new(1, 1);

    public ServerBanService(IServerRconExecutor rcon, ILogger<ServerBanService> logger)
    {
        _rcon = rcon;
        _logger = logger;
    }

    /// <summary>
    /// Loads the current Steam ID ban list from the server.
    /// </summary>
    public async Task<(bool IsSuccess, string Message, IReadOnlyList<ServerBanListEntry> Entries)> GetBanListAsync(
        CancellationToken cancellationToken)
    {
        var configError = _rcon.GetConfigurationError();
        if (configError is not null)
        {
            return (false, configError, []);
        }

        var result = await _rcon.TryExecuteAsync("listid", cancellationToken);
        if (!result.IsSuccess)
        {
            return (false, result.Message, []);
        }

        var parsed = BanIdListParser.ParseDetailed(result.Message);
        if (!parsed.IsReliable)
        {
            return (
                false,
                parsed.ErrorMessage ?? "Не удалось разобрать ответ listid.",
                []);
        }

        return (true, result.Message, parsed.Entries);
    }

    /// <summary>
    /// Permanently bans a Steam ID, confirms it in a fresh <c>listid</c>, then requests <c>writeid</c>.
    /// </summary>
    public async Task<ServerBanActionResult> BanAsync(
        string classicSteamId,
        CancellationToken cancellationToken)
    {
        var configError = _rcon.GetConfigurationError();
        if (configError is not null)
        {
            return new ServerBanActionResult(false, configError);
        }

        if (!TryNormalizeTargetSteamId(classicSteamId, out var canonical, out var banIdArgument))
        {
            return new ServerBanActionResult(false, "Некорректный Steam ID.");
        }

        if (!await _mutex.WaitAsync(0, cancellationToken))
        {
            return new ServerBanActionResult(
                false,
                "Уже выполняется другая команда бана/разбана. Подождите.");
        }

        try
        {
            _logger.LogInformation(
                "Ban requested for {SteamId}",
                canonical);

            var existing = await ReadBanListUnderLockAsync(cancellationToken);
            if (!existing.IsSuccess)
            {
                return new ServerBanActionResult(false, existing.Message);
            }

            if (FindExactBan(existing.Entries, canonical) is not null)
            {
                return new ServerBanActionResult(
                    false,
                    "Этот игрок уже в бане на сервере. Снимите бан через /unban.");
            }

            var banCommand = string.Create(
                CultureInfo.InvariantCulture,
                $"banid 0 {banIdArgument} kick");

            var ban = await _rcon.TryExecuteAsync(banCommand, cancellationToken);
            if (!ban.IsSuccess)
            {
                _logger.LogWarning(
                    "Ban RCON failed for {SteamId}: {Error}",
                    canonical,
                    ban.Message);
                return new ServerBanActionResult(false, ban.Message);
            }

            var afterBan = await ReadBanListUnderLockAsync(cancellationToken);
            if (!afterBan.IsSuccess)
            {
                _logger.LogWarning(
                    "Ban command sent for {SteamId}, but listid confirmation failed: {Error}",
                    canonical,
                    afterBan.Message);
                return new ServerBanActionResult(
                    false,
                    "Команда бана отправлена, но не удалось подтвердить результат по listid.\n"
                    + afterBan.Message
                    + "\nПроверьте /unban и не повторяйте бан, пока не будет ясно состояние списка.");
            }

            var confirmed = FindExactBan(afterBan.Entries, canonical);
            if (confirmed is null)
            {
                _logger.LogWarning(
                    "Ban command sent for {SteamId}, but listid does not contain the target",
                    canonical);
                return new ServerBanActionResult(
                    false,
                    "Команда бана отправлена, но игрок не появился в listid. Бан не подтверждён.");
            }

            if (ServerBanDurationClassifier.Classify(confirmed.DurationLabel)
                != ServerBanDurationKind.Permanent)
            {
                _logger.LogWarning(
                    "Ban for {SteamId} is present but not permanent: {Duration}",
                    canonical,
                    confirmed.DurationLabel);
                return new ServerBanActionResult(
                    false,
                    "Игрок появился в банлисте, но срок не permanent. Постоянный бан не подтверждён.");
            }

            var persist = await TryWriteIdAsync(cancellationToken);
            _logger.LogInformation(
                "Ban confirmed in memory for {SteamId}. PersistStatus={PersistStatus}",
                canonical,
                persist.Status);

            var detail = string.IsNullOrWhiteSpace(ban.Message)
                ? string.Empty
                : ban.Message.Trim();

            if (persist.Status == ServerBanPersistStatus.WriteCommandFailed)
            {
                var warning =
                    "Бан подтверждён в памяти сервера, но не удалось сохранить список (writeid): "
                    + persist.Message
                    + "\nБан может исчезнуть после перезапуска сервера.";
                if (!string.IsNullOrWhiteSpace(detail))
                {
                    warning = detail + "\n" + warning;
                }

                return new ServerBanActionResult(true, warning, persist.Status);
            }

            return new ServerBanActionResult(true, detail, persist.Status);
        }
        finally
        {
            _mutex.Release();
        }
    }

    /// <summary>
    /// Applies a one-minute Steam ID ban with an immediate kick, confirms a finite timed row in
    /// <c>listid</c>, and checks whether the player left <c>status</c>.
    /// Does not call <c>writeid</c>, so <c>banned_user.cfg</c> is not rewritten.
    /// </summary>
    /// <param name="classicSteamId">Classic Steam ID of the target player.</param>
    /// <param name="cancellationToken">Token used to cancel the RCON sequence.</param>
    /// <returns>
    /// Success when a timed ban for the same Steam ID is confirmed in <c>listid</c>;
    /// <see cref="ServerBanPersistStatus.None"/> because no disk persist step runs.
    /// </returns>
    public async Task<ServerBanActionResult> BanOneMinuteAsync(
        string classicSteamId,
        CancellationToken cancellationToken)
    {
        var configError = _rcon.GetConfigurationError();

        if (configError is not null)
        {
            return new ServerBanActionResult(false, configError);
        }

        if (!TryNormalizeTargetSteamId(classicSteamId, out var canonical, out var banIdArgument))
        {
            return new ServerBanActionResult(false, "Некорректный Steam ID.");
        }

        if (!await _mutex.WaitAsync(0, cancellationToken))
        {
            return new ServerBanActionResult(
                false,
                "Уже выполняется другая команда бана/разбана. Подождите.");
        }

        try
        {
            _logger.LogInformation(
                "One-minute ban requested for {SteamId}",
                canonical);

            var existing = await ReadBanListUnderLockAsync(cancellationToken);

            if (!existing.IsSuccess)
            {
                return new ServerBanActionResult(false, existing.Message);
            }

            if (FindExactBan(existing.Entries, canonical) is not null)
            {
                return new ServerBanActionResult(
                    false,
                    "Этот игрок уже в бане на сервере.");
            }

            var banCommand = string.Create(
                CultureInfo.InvariantCulture,
                $"banid 1 {banIdArgument} kick");

            var ban = await _rcon.TryExecuteAsync(banCommand, cancellationToken);

            if (!ban.IsSuccess)
            {
                _logger.LogWarning(
                    "One-minute ban RCON failed for {SteamId}: {Error}",
                    canonical,
                    ban.Message);
                return new ServerBanActionResult(false, ban.Message);
            }

            var afterBan = await ReadBanListUnderLockAsync(cancellationToken);

            if (!afterBan.IsSuccess)
            {
                _logger.LogWarning(
                    "One-minute ban sent for {SteamId}, but listid confirmation failed: {Error}",
                    canonical,
                    afterBan.Message);
                return new ServerBanActionResult(
                    false,
                    "Команда минутного бана отправлена, но не удалось подтвердить результат по listid.\n"
                    + afterBan.Message
                    + "\nНе повторяйте команду, пока не будет ясно состояние списка.");
            }

            var confirmed = FindExactBan(afterBan.Entries, canonical);

            if (confirmed is null)
            {
                _logger.LogWarning(
                    "One-minute ban sent for {SteamId}, but listid does not contain the target",
                    canonical);
                return new ServerBanActionResult(
                    false,
                    "Команда минутного бана отправлена, но игрок не появился в listid. Бан не подтверждён.");
            }

            if (ServerBanDurationClassifier.Classify(confirmed.DurationLabel)
                != ServerBanDurationKind.Temporary)
            {
                _logger.LogWarning(
                    "One-minute ban for {SteamId} is present but not temporary: {Duration}",
                    canonical,
                    confirmed.DurationLabel);
                return new ServerBanActionResult(
                    false,
                    "Игрок появился в банлисте, но срок не временный. Минутный бан не подтверждён.");
            }

            var disconnectNote = await DescribeDisconnectConfirmationAsync(
                canonical,
                cancellationToken);

            _logger.LogInformation(
                "One-minute ban confirmed in memory for {SteamId}. {DisconnectNote}",
                canonical,
                disconnectNote);

            var detail = string.IsNullOrWhiteSpace(ban.Message)
                ? string.Empty
                : ban.Message.Trim();

            if (!string.IsNullOrWhiteSpace(disconnectNote))
            {
                detail = string.IsNullOrWhiteSpace(detail)
                    ? disconnectNote
                    : detail + "\n" + disconnectNote;
            }

            return new ServerBanActionResult(true, detail, ServerBanPersistStatus.None);
        }
        finally
        {
            _mutex.Release();
        }
    }

    /// <summary>
    /// Removes a permanent ban by Steam ID after a fresh <c>listid</c> lookup, confirms removal,
    /// then requests <c>writeid</c>. Temporary and unknown-duration bans are refused.
    /// Never sends <c>removeid</c> with a numeric slot.
    /// </summary>
    public async Task<ServerBanActionResult> UnbanBySteamIdAsync(
        string classicSteamId,
        CancellationToken cancellationToken)
    {
        var configError = _rcon.GetConfigurationError();
        if (configError is not null)
        {
            return new ServerBanActionResult(false, configError);
        }

        if (!TryNormalizeTargetSteamId(classicSteamId, out var canonical, out _))
        {
            return new ServerBanActionResult(false, "Некорректный Steam ID.");
        }

        if (!await _mutex.WaitAsync(0, cancellationToken))
        {
            return new ServerBanActionResult(
                false,
                "Уже выполняется другая команда бана/разбана. Подождите.");
        }

        try
        {
            _logger.LogInformation(
                "Unban requested for {SteamId}",
                canonical);

            var before = await ReadBanListUnderLockAsync(cancellationToken);
            if (!before.IsSuccess)
            {
                return new ServerBanActionResult(false, before.Message);
            }

            var matches = before.Entries
                .Where(e => string.Equals(e.ClassicSteamId, canonical, StringComparison.Ordinal))
                .ToList();

            if (matches.Count == 0)
            {
                return new ServerBanActionResult(
                    false,
                    "Этот игрок не в бане на сервере.");
            }

            if (matches.Count > 1)
            {
                _logger.LogWarning(
                    "Unban aborted for {SteamId}: {Count} matching listid rows",
                    canonical,
                    matches.Count);
                return new ServerBanActionResult(
                    false,
                    "В listid несколько одинаковых записей для этого Steam ID. Разбан отменён.");
            }

            var target = matches[0];
            var durationKind = ServerBanDurationClassifier.Classify(target.DurationLabel);

            if (durationKind == ServerBanDurationKind.Temporary)
            {
                return new ServerBanActionResult(
                    false,
                    "Это временный бан — он истекает сам. Снятие через /unban отключено.");
            }

            if (durationKind != ServerBanDurationKind.Permanent)
            {
                return new ServerBanActionResult(
                    false,
                    "Срок бана неизвестен — разбан через бота отменён.");
            }

            if (!ClassicSteamIdRegex.IsMatch(target.RawSteamId))
            {
                return new ServerBanActionResult(
                    false,
                    "Сервер вернул некорректный Steam ID для разбана. Команда не отправлена.");
            }

            var removeCommand = "removeid " + target.RawSteamId;
            var remove = await _rcon.TryExecuteAsync(removeCommand, cancellationToken);
            if (!remove.IsSuccess)
            {
                _logger.LogWarning(
                    "Unban RCON failed for {SteamId}: {Error}",
                    canonical,
                    remove.Message);
                return new ServerBanActionResult(false, remove.Message);
            }

            if (LooksRemoveFailed(remove.Message))
            {
                return new ServerBanActionResult(
                    false,
                    string.IsNullOrWhiteSpace(remove.Message)
                        ? "Не удалось снять бан (removeid)."
                        : remove.Message.Trim());
            }

            var after = await ReadBanListUnderLockAsync(cancellationToken);
            if (!after.IsSuccess)
            {
                _logger.LogWarning(
                    "Unban command sent for {SteamId}, but listid confirmation failed: {Error}",
                    canonical,
                    after.Message);
                return new ServerBanActionResult(
                    false,
                    "Команда разбана отправлена, но не удалось подтвердить результат по listid.\n"
                    + after.Message
                    + "\nПроверьте /unban перед повтором.");
            }

            if (FindExactBan(after.Entries, canonical) is not null)
            {
                _logger.LogWarning(
                    "Unban command sent for {SteamId}, but listid still contains the target",
                    canonical);
                return new ServerBanActionResult(
                    false,
                    "Команда разбана отправлена, но игрок всё ещё есть в listid. Бан не снят.");
            }

            var persist = await TryWriteIdAsync(cancellationToken);
            _logger.LogInformation(
                "Unban confirmed in memory for {SteamId}. PersistStatus={PersistStatus}",
                canonical,
                persist.Status);

            if (persist.Status == ServerBanPersistStatus.WriteCommandFailed)
            {
                return new ServerBanActionResult(
                    true,
                    "Бан снят в памяти сервера, но не удалось сохранить список (writeid): "
                    + persist.Message
                    + "\nПосле перезапуска бан может вернуться.",
                    persist.Status);
            }

            return new ServerBanActionResult(true, string.Empty, persist.Status);
        }
        finally
        {
            _mutex.Release();
        }
    }

    private async Task<(bool IsSuccess, string Message, IReadOnlyList<ServerBanListEntry> Entries)>
        ReadBanListUnderLockAsync(CancellationToken cancellationToken)
    {
        var result = await _rcon.TryExecuteAsync("listid", cancellationToken);
        if (!result.IsSuccess)
        {
            return (false, result.Message, []);
        }

        var parsed = BanIdListParser.ParseDetailed(result.Message);
        if (!parsed.IsReliable)
        {
            return (
                false,
                parsed.ErrorMessage ?? "Не удалось разобрать ответ listid.",
                []);
        }

        return (true, result.Message, parsed.Entries);
    }

    private async Task<(ServerBanPersistStatus Status, string Message)> TryWriteIdAsync(
        CancellationToken cancellationToken)
    {
        var write = await _rcon.TryExecuteAsync("writeid", cancellationToken);
        if (!write.IsSuccess)
        {
            return (ServerBanPersistStatus.WriteCommandFailed, write.Message);
        }

        return (ServerBanPersistStatus.WriteCommandSucceeded, write.Message);
    }

    private async Task<string> DescribeDisconnectConfirmationAsync(
        string canonicalSteamId,
        CancellationToken cancellationToken)
    {
        var status = await _rcon.TryExecuteAsync("status", cancellationToken);
        if (!status.IsSuccess)
        {
            return "Минутный бан подтверждён в listid, но не удалось проверить status: "
                + status.Message;
        }

        var parsed = ModerationStatusPlayerParser.ParseDetailed(status.Message);

        if (!parsed.IsReliable)
        {
            return "Минутный бан подтверждён в listid, но не удалось надёжно проверить status: "
                + (parsed.ErrorMessage ?? "ответ status не разобран.");
        }

        var stillPresent = ModerationStatusPlayerParser.CountByCanonicalSteamId(
            parsed.Players,
            canonicalSteamId);

        if (stillPresent > 0)
        {
            return "Минутный бан подтверждён в listid, но игрок всё ещё виден в status.";
        }

        return string.Empty;
    }

    private static ServerBanListEntry? FindExactBan(
        IReadOnlyList<ServerBanListEntry> entries,
        string canonicalSteamId) =>
        entries.FirstOrDefault(e =>
            string.Equals(e.ClassicSteamId, canonicalSteamId, StringComparison.Ordinal));

    private static bool TryNormalizeTargetSteamId(
        string classicSteamId,
        out string canonical,
        out string commandArgument)
    {
        canonical = string.Empty;
        commandArgument = string.Empty;

        if (string.IsNullOrWhiteSpace(classicSteamId))
        {
            return false;
        }

        var trimmed = classicSteamId.Trim();
        if (!SteamIdConverter.TryToCanonicalClassic(trimmed, out canonical))
        {
            return false;
        }

        if (!ClassicSteamIdRegex.IsMatch(canonical))
        {
            return false;
        }

        commandArgument = canonical;
        return true;
    }

    private static bool LooksRemoveFailed(string response)
    {
        if (string.IsNullOrWhiteSpace(response))
        {
            return false;
        }

        return response.Contains("couldn't find", StringComparison.OrdinalIgnoreCase)
            || response.Contains("could not find", StringComparison.OrdinalIgnoreCase)
            || response.Contains("invalid", StringComparison.OrdinalIgnoreCase)
            || response.Contains("failed", StringComparison.OrdinalIgnoreCase);
    }

    [GeneratedRegex(
        @"^STEAM_[01]:[01]:\d+$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
    private static partial Regex ClassicSteamIdPattern();
}
