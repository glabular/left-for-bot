using left_4_bot.Call;
using left_4_bot.L4D2;
using left_4_bot.Persistence;
using left_4_bot.Rcon;
using left_4_bot.ServerLogs;
using left_4_bot.Spy;
using left_4_bot.Whois;
using System.Globalization;
using Microsoft.Extensions.Logging;
using Telegram.Bot;
using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;
using Telegram.Bot.Types.ReplyMarkups;

namespace left_4_bot.Handlers;

public sealed class GroupCommandHandler
{
    private const string HelpText =
        """
        <b><u>Что умеет этот бот</u></b>

        🗺️ <b>Карты</b>
        /map — случайная карта из любимых.
        /map random | /map r — случайная карта из всех официальных.
        /favmaps — список любимых карт.
        /favmaps &lt;англ.&gt; — добавить или удалить карту из любимых.
        Названия кампаний — на английском (например: Dark Carnival).

        📣 <b>Созыв игроков</b>
        /call — созвать игроков из списка.
        /call @юзернейм — добавить или удалить ник из списка.
        /call "Го играть!" — добавить или удалить фразу созыва.
        Ответьте /call на сообщение человека — добавить/удалить если у него нет @юзернейма.

        📊 <b>Статистика</b>
        /stat —  игровая статистика за текущий день.
        /stat [дата] — игровая статистика за указанный день.
        /botstats — топ команд бота за всё время.

        🖥️ <b>Сервер</b>
        /status — статус сервера.
        /server — подсказка как прописать сервер в игре.
        /restart да | /restart yes — перезагрузить сервер.

        /kick — список игроков, которых можно кикнуть.

        /ban — игроки за последние 24 часа которых можно забанить.
        /ban N | /ban &lt;Steam&gt; [причина] — навсегда забанить.
        /unban — список банов на сервере.
        /unban N — снять бан с номером N.
        /unban info N | /unban info &lt;Steam&gt; — карточка бана.
        /unban &lt;Steam&gt; — снять бан по Steam.

        /ban ? | /unban ? | /kick ? — подробная справка.

        🔎 <b>Проверка игроков</b>
        Проверка часов и наличия VAC-блокировок
        /whois — включить или выключить автопроверку.
        /whois on | /whois off — явно вкл.\выкл.        
        /whois now — проверить всех, кто сейчас на сервере, включая приоритетных игроков.
        /whois status — показать, включена ли сейчас автопроверка.

        🕵️‍♂️ <b>Шпион</b>
        Шпионит за чатом другой команды. В начале игрового дня шпион сам выключается.
        /spy — включить или выключить пересылку командного чата.
        /spy on | /spy off — явно вкл.\выкл. 
        /spy status — показать, включён ли сейчас шпион.        

        🔗 <b>Привязка Steam</b>
        /link &lt;ссылка на профиль Steam&gt; — связать Telegram с Steam.

        ⚠️ <b>Тотализатор (в разработке)</b>
        /balance — баланс таблов.

        ℹ️ <b>Справка</b>
        /help — эта справка.
        """;

    private const string WhoisUsageText =
        """
        Использование:
            /whois — включить или выключить автопроверку
            /whois on — включить
            /whois off — выключить
            /whois now — проверить всех на сервере, включая приоритетных игроков
            /whois status — показать текущий статус автопроверки
        """;

    private const string SpyUsageText =
        """
        Использование:
            /spy — включить или выключить пересылку командного чата
            /spy on — включить
            /spy off — выключить
            /spy status — показать текущий статус

        Бот пересылает только командный чат (не общий).
        Сообщения приоритетных игроков не показываются.
        """;

    private const string LinkUsageText =
        """
        Использование:
            /link <ссылка на профиль Steam>

        Примеры:
            /link https://steamcommunity.com/profiles/76561198000000000
            /link https://steamcommunity.com/id/yourname
        """;

    private const string ServerSetupText =
        """
        <b>Как прописать сервер</b>

        1. Открыть консоль в игре (клавиша тильда, <b>~</b>)
        2. Ввести команду и нажать <b>Enter</b>:
            <code>mm_dedicated_force_servers 46.174.48.12:27217</code>
        3. В настройках лобби выбрать лучший доступный выделенный сервер.
        """;

    private static string EditLimitExceededText =>
        $"Превышен дневной лимит изменений золотого пула ({GoldenPoolEditLimiter.DailyLimit} в день). "
        + "Слишком много правок списка сегодня — попробуйте завтра.";

    private const string MapUsageText =
        """
        Использование:
            /map — случайная карта из любимых
            /map random | /map r — случайная карта из всех официальных
        """;

    private const string EmptyPoolText =
        "Золотой пул пуст.\n\nИспользуйте /favmaps <название на английском>\n\nНапример:\n    /favmaps Dark Carnival";

    private const string EmptyCallListText =
        """
        Список пуст.

        Добавить с ником:
            /call @ник
        Без ника — ответьте /call на сообщение человека
        """;

    private const string EmptyCallPhrasesText =
        """
        Нет фраз для созыва.

        Добавьте фразу:
            /call "Го играть!"
        """;

    private const string CallUsageText =
        """
        Использование:
            /call — созвать список
            /call @ник — добавить или удалить ник
            /call "фраза" — добавить или удалить фразу
            ответьте /call на сообщение — добавить/удалить без ника
        """;

    private const string CallPhraseUsageText =
        """
        Фраза должна быть в парных кавычках: "…", «…» или '…'.
        Внутри фразы кавычки можно использовать — важна только внешняя пара.

        Например:
            /call "Го играть!"
            /call "Есть "зачем" жить"
        """;

    private const string RestartInstructionText =
        """
        Во избежание случайной перезагрузки команде требуется параметр подтвержения.

        Чтобы перезагрузить сервер, отправьте:
            /restart да
        или
            /restart yes

        Команда /restart без параметра сервер не перезагружает.
        """;

    private const string BanHelpText =
        """
        <b>Бан игроков</b>

        /ban — список игроков за последние 24 часа
        /ban N — навсегда забанить игрока с номером N из этого списка
        /ban N причина — то же, с причиной
        /ban &lt;Steam&gt; — забанить по ссылке или Steam ID
        /ban &lt;Steam&gt; причина — то же, с причиной
        /ban ? — эта справка

        Причина пишется через пробел после цели, длина — как позволит Telegram.
        Steam: ссылка на профиль, 7656119… или STEAM_1:1:…
        Снять бан: /unban
        """;

    private const string UnbanHelpText =
        """
        <b>Снятие бана</b>

        /unban — список забаненных на сервере
        /unban N — снять бан с номером N из последнего списка
        /unban info N — карточка бана из последнего списка
        /unban info &lt;Steam&gt; — карточка по Steam
        /unban &lt;Steam&gt; — снять бан по ссылке или Steam ID
        /unban ? — эта справка

        После /unban N список нужно запросить снова (бот может сделать это сам).
        /unban info список не расходует.
        Steam: ссылка на профиль, 7656119… или STEAM_1:1:…
        """;

    private const string KickHelpText =
        """
        <b>Кик игроков</b>

        /kick — список игроков на сервере, которых можно кикнуть
        /kick N — кик N игрока из последнего списка
        /kick ? — эта справка

        Выберите игрока кнопкой с его номером. Один список можно использовать для нескольких киков.
        Список актуален 1 минуту.
        """;

    private const string KickCallbackUnavailableToast = "Кнопка недоступна.";

    private const string KickAccessDeniedText =
        "Команда /kick доступна только приоритетным игрокам с привязкой /link.";

    private readonly GoldenPoolService _goldenPool;
    private readonly GoldenPoolEditLimiter _editLimiter;
    private readonly CallListService _callList;
    private readonly PlayStatsService _playStats;
    private readonly ServerRconService _serverRcon;
    private readonly ServerRestartService _restartService;
    private readonly WhoisState _whoisState;
    private readonly WhoisService _whoisService;
    private readonly WhoisSessionTracker _whoisSessionTracker;
    private readonly SpyState _spyState;
    private readonly PlayersService _playersService;
    private readonly BotCommandUsageService _commandUsage;
    private readonly SteamPlayerProfileService _steamProfiles;
    private readonly BettingService _bettingService;
    private readonly HeavyCommandGate _heavyCommandGate;
    private readonly RecentPlayersService _recentPlayers;
    private readonly ServerBanService _serverBan;
    private readonly PlayerModerationSelectionStore _moderationSelection;
    private readonly KickSelectionStore _kickSelection;
    private readonly SteamIdResolveService _steamIdResolve;
    private readonly BanMetadataService _banMetadata;
    private readonly ILogger<GroupCommandHandler> _logger;

    public GroupCommandHandler(
        GoldenPoolService goldenPool,
        GoldenPoolEditLimiter editLimiter,
        CallListService callList,
        PlayStatsService playStats,
        ServerRconService serverRcon,
        ServerRestartService restartService,
        WhoisState whoisState,
        WhoisService whoisService,
        WhoisSessionTracker whoisSessionTracker,
        SpyState spyState,
        PlayersService playersService,
        BotCommandUsageService commandUsage,
        SteamPlayerProfileService steamProfiles,
        BettingService bettingService,
        HeavyCommandGate heavyCommandGate,
        RecentPlayersService recentPlayers,
        ServerBanService serverBan,
        PlayerModerationSelectionStore moderationSelection,
        KickSelectionStore kickSelection,
        SteamIdResolveService steamIdResolve,
        BanMetadataService banMetadata,
        ILogger<GroupCommandHandler> logger)
    {
        _goldenPool = goldenPool;
        _editLimiter = editLimiter;
        _callList = callList;
        _playStats = playStats;
        _serverRcon = serverRcon;
        _restartService = restartService;
        _whoisState = whoisState;
        _whoisService = whoisService;
        _whoisSessionTracker = whoisSessionTracker;
        _spyState = spyState;
        _playersService = playersService;
        _commandUsage = commandUsage;
        _steamProfiles = steamProfiles;
        _bettingService = bettingService;
        _heavyCommandGate = heavyCommandGate;
        _recentPlayers = recentPlayers;
        _serverBan = serverBan;
        _moderationSelection = moderationSelection;
        _kickSelection = kickSelection;
        _steamIdResolve = steamIdResolve;
        _banMetadata = banMetadata;
        _logger = logger;
    }

    /// <summary>
    /// Handles inline-keyboard callbacks for group moderation actions.
    /// </summary>
    public async Task HandleCallbackQueryAsync(
        ITelegramBotClient bot,
        CallbackQuery callbackQuery,
        CancellationToken cancellationToken)
    {
        if (!KickCallbackData.TryParse(callbackQuery.Data, out var listId, out var index))
        {
            _logger.LogDebug(
                "Ignored unrecognized callback data from user {TelegramUserId}.",
                callbackQuery.From.Id);

            await bot.AnswerCallbackQuery(
                callbackQuery.Id,
                KickCallbackUnavailableToast,
                cancellationToken: cancellationToken);

            return;
        }

        await bot.AnswerCallbackQuery(callbackQuery.Id, cancellationToken: cancellationToken);

        var chatId = callbackQuery.Message?.Chat.Id;
        var rosterMessageId = callbackQuery.Message?.MessageId;

        if (chatId is null || rosterMessageId is null)
        {
            _logger.LogWarning(
                "Kick callback {ListId} had no accessible message for user {TelegramUserId}.",
                listId,
                callbackQuery.From.Id);

            return;
        }

        if (!IsKickOperator(callbackQuery.From.Id))
        {
            await bot.SendMessage(
                chatId.Value,
                KickAccessDeniedText,
                cancellationToken: cancellationToken);

            return;
        }

        await KickByListIndexAsync(
            bot,
            chatId.Value,
            callbackQuery.From.Id,
            listId,
            index,
            rosterMessageId.Value,
            cancellationToken);
    }

    public async Task HandleAsync(
        ITelegramBotClient bot,
        Message message,
        string command,
        string args,
        CancellationToken cancellationToken)
    {
        var handled = true;

        switch (command.ToLowerInvariant())
        {
            case "map":
                await HandleMapAsync(bot, message, args, cancellationToken);
                break;

            case "favmaps":
                await HandleFavMapsAsync(bot, message, args, cancellationToken);
                break;

            case "call":
                await HandleCallAsync(bot, message, args, cancellationToken);
                break;

            case "help":
                await HandleHelpAsync(bot, message, cancellationToken);
                break;

            case "stat":
                await HandleStatAsync(bot, message, args, cancellationToken);
                break;

            case "botstats":
                await HandleBotStatsAsync(bot, message, cancellationToken);
                break;

            case "status":
                await HandleStatusAsync(bot, message, cancellationToken);
                break;

            case "restart":
                await HandleRestartAsync(bot, message, args, cancellationToken);
                break;

            case "ban":
                await HandleBanAsync(bot, message, args, cancellationToken);
                break;

            case "unban":
                await HandleUnbanAsync(bot, message, args, cancellationToken);
                break;

            case "kick":
                await HandleKickAsync(bot, message, args, cancellationToken);
                break;

            case "server":
                await HandleServerSetupAsync(bot, message, cancellationToken);
                break;

            case "whois":
                await HandleWhoisAsync(bot, message, args, cancellationToken);
                break;

            case "spy":
                await HandleSpyAsync(bot, message, args, cancellationToken);
                break;
            case "link":
                await HandleLinkAsync(bot, message, args, cancellationToken);
                break;

            case "balance":
                await HandleBalanceAsync(bot, message, cancellationToken);
                break;

            default:
                handled = false;
                break;
        }

        if (handled)
        {
            if (message.From is not null)
            {
                await _commandUsage.RecordAsync(
                    message.From.Id,
                    FormatTelegramDisplayName(message.From),
                    command.ToLowerInvariant(),
                    cancellationToken);
            }

            await TryGrantCommandRewardAsync(message, command, args, cancellationToken);
        }
    }

    private async Task HandleCallAsync(
        ITelegramBotClient bot,
        Message message,
        string args,
        CancellationToken cancellationToken)
    {
        var repliedUser = message.ReplyToMessage?.From;

        if (string.IsNullOrWhiteSpace(args))
        {
            if (repliedUser is not null && !repliedUser.IsBot)
            {
                await ToggleCallListEntryFromReplyAsync(bot, message, repliedUser, cancellationToken);
                return;
            }

            var phrase = _callList.PickRandomCallPhrase();
            if (phrase is null)
            {
                await bot.SendMessage(
                    message.Chat.Id,
                    EmptyCallPhrasesText,
                    cancellationToken: cancellationToken);
                return;
            }

            var entries = _callList.GetCallListEntries();
            if (entries.Count == 0)
            {
                await bot.SendMessage(
                    message.Chat.Id,
                    EmptyCallListText,
                    cancellationToken: cancellationToken);
                return;
            }

            var mentions = string.Join(' ', entries.Select(FormatMentionHtml));
            var text = $"{StatReportFormatting.EscapeHtml(phrase)}\n\n{mentions}";
            await bot.SendMessage(
                message.Chat.Id,
                text,
                parseMode: ParseMode.Html,
                cancellationToken: cancellationToken);
            return;
        }

        if (CallListService.TryParseQuotedPhrase(args, out var phraseText, out var looksLikeQuoted))
        {
            var phraseResult = _callList.TryTogglePhrase(phraseText, out var phraseLabel);
            var phraseReply = phraseResult switch
            {
                CallToggleResult.Added => $"Добавлена фраза: {phraseLabel}",
                CallToggleResult.Removed => $"Удалена фраза: {phraseLabel}",
                CallToggleResult.Invalid => CallPhraseUsageText,
                CallToggleResult.SaveFailed => "Не удалось сохранить список в appsettings.Local.json.",
                _ => "Не удалось изменить список фраз.",
            };

            await bot.SendMessage(message.Chat.Id, phraseReply, cancellationToken: cancellationToken);
            return;
        }

        if (looksLikeQuoted)
        {
            await bot.SendMessage(
                message.Chat.Id,
                CallPhraseUsageText,
                cancellationToken: cancellationToken);
            return;
        }

        // Args without reply: toggle by @username only.
        var nickArg = args.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)[0];
        if (!CallListService.TryNormalizeUsername(nickArg, out var username))
        {
            var invalidReply = CallListService.LooksLikeUsernameAttempt(args)
                ? "Некорректный ник. Telegram username: 5–32 символов (латиница, цифры, _).\n\n" + CallUsageText
                : CallUsageText;

            await bot.SendMessage(
                message.Chat.Id,
                invalidReply,
                cancellationToken: cancellationToken);
            return;
        }

        var result = _callList.TryToggleUsername(username);
        var textResult = result switch
        {
            CallToggleResult.Added => $"Добавлен: @{username}",
            CallToggleResult.Removed => $"Удалён: @{username}",
            CallToggleResult.Invalid =>
                "Некорректный ник. Telegram username: 5–32 символов (латиница, цифры, _).\n\n" + CallUsageText,
            CallToggleResult.SaveFailed => "Не удалось сохранить список в appsettings.Local.json.",
            _ => "Не удалось изменить список.",
        };

        await bot.SendMessage(message.Chat.Id, textResult, cancellationToken: cancellationToken);
    }

    private async Task ToggleCallListEntryFromReplyAsync(
        ITelegramBotClient bot,
        Message message,
        User repliedUser,
        CancellationToken cancellationToken)
    {
        // Prefer username toggle when the replied user has one — avoid id+nick duplicates.
        if (!string.IsNullOrWhiteSpace(repliedUser.Username))
        {
            var result = _callList.TryToggleUsername(repliedUser.Username);
            var text = result switch
            {
                CallToggleResult.Added => $"Добавлен: @{repliedUser.Username}",
                CallToggleResult.Removed => $"Удалён: @{repliedUser.Username}",
                CallToggleResult.SaveFailed => "Не удалось сохранить список в appsettings.Local.json.",
                _ => "Не удалось изменить список.",
            };

            await bot.SendMessage(message.Chat.Id, text, cancellationToken: cancellationToken);
            return;
        }

        var displayName = FormatTelegramDisplayName(repliedUser);
        var userResult = _callList.TryToggleUser(repliedUser.Id, displayName, out var label);
        var userText = userResult switch
        {
            CallToggleResult.Added => $"Добавлен: {label}",
            CallToggleResult.Removed => $"Удалён: {label}",
            CallToggleResult.Invalid => "Не удалось определить имя пользователя Telegram.",
            CallToggleResult.SaveFailed => "Не удалось сохранить список в appsettings.Local.json.",
            _ => "Не удалось изменить список.",
        };

        await bot.SendMessage(message.Chat.Id, userText, cancellationToken: cancellationToken);
    }

    private static string FormatTelegramDisplayName(User user)
    {
        if (string.IsNullOrWhiteSpace(user.LastName))
        {
            return user.FirstName;
        }

        return $"{user.FirstName} {user.LastName}";
    }

    private static string FormatMentionHtml(CallListEntry entry)
    {
        if (!string.IsNullOrEmpty(entry.Username))
        {
            return "@" + entry.Username;
        }

        var id = entry.UserId
            ?? throw new InvalidOperationException("Call list entry has neither username nor user id.");
        var name = StatReportFormatting.EscapeHtml(entry.DisplayLabel);
        return $"<a href=\"tg://user?id={id}\">{name}</a>";
    }

    private async Task HandleMapAsync(
        ITelegramBotClient bot,
        Message message,
        string args,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(args))
        {
            var favorite = _goldenPool.PickNextFavorite();

            var favoriteText = favorite is null
                ? EmptyPoolText
                : favorite.Value.DisplayName;

            await bot.SendMessage(message.Chat.Id, favoriteText, cancellationToken: cancellationToken);
            
            return;
        }

        var firstToken = args.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)[0];

        if (firstToken.Equals("random", StringComparison.OrdinalIgnoreCase)
            || firstToken.Equals("r", StringComparison.OrdinalIgnoreCase))
        {
            var campaign = RandomCampaignPicker.Pick();

            await bot.SendMessage(
                message.Chat.Id,
                campaign.DisplayName,
                cancellationToken: cancellationToken);

            return;
        }

        await bot.SendMessage(message.Chat.Id, MapUsageText, cancellationToken: cancellationToken);
    }

    private async Task HandleFavMapsAsync(
        ITelegramBotClient bot,
        Message message,
        string args,
        CancellationToken cancellationToken)
    {
        if (!string.IsNullOrWhiteSpace(args))
        {
            var (allowed, result) = await TryEditGoldenPoolWithDailyLimitAsync(
                bot,
                message,
                () => _goldenPool.TryToggle(args),
                r => r is GoldenPoolToggleResult.Added or GoldenPoolToggleResult.Removed,
                cancellationToken);

            if (!allowed)
            {
                return;
            }

            var text = result switch
            {
                GoldenPoolToggleResult.Added when CampaignCatalog.TryGetByEnglishName(args, out var c)
                    => $"Добавлено в золотой пул: {c.DisplayName}",
                GoldenPoolToggleResult.Removed when CampaignCatalog.TryGetByEnglishName(args, out var c)
                    => $"Удалено из золотого пула: {c.DisplayName}",
                GoldenPoolToggleResult.UnknownCampaign
                    => $"Неизвестная кампания: {args}",
                GoldenPoolToggleResult.SaveFailed
                    => "Не удалось сохранить золотой пул в appsettings.Local.json.",
                _ => "Не удалось изменить золотой пул."
            };

            await bot.SendMessage(message.Chat.Id, text, cancellationToken: cancellationToken);

            return;
        }

        var campaigns = _goldenPool.GetCampaigns();

        if (campaigns.Count == 0)
        {
            await bot.SendMessage(
                message.Chat.Id,
                EmptyPoolText,
                cancellationToken: cancellationToken);
            return;
        }

        var lines = new List<string> { $"Золотой пул ({campaigns.Count}):" };

        for (var i = 0; i < campaigns.Count; i++)
        {
            lines.Add($"{i + 1}. {campaigns[i].DisplayName}");
        }

        await bot.SendMessage(
            message.Chat.Id,
            string.Join('\n', lines),
            cancellationToken: cancellationToken);
    }

    private async Task HandleBotStatsAsync(
        ITelegramBotClient bot,
        Message message,
        CancellationToken cancellationToken)
    {
        var ranking = await _commandUsage.GetAllTimeRankingAsync(cancellationToken);
        var text = BotCommandUsageReportFormatter.Format(ranking);

        await bot.SendMessage(
            message.Chat.Id,
            text,
            cancellationToken: cancellationToken);
    }

    private async Task HandleStatAsync(
        ITelegramBotClient bot,
        Message message,
        string args,
        CancellationToken cancellationToken)
    {
        DateOnly? gamingDay = null;

        if (!string.IsNullOrWhiteSpace(args))
        {
            var today = DateOnly.FromDateTime(GamingDay.NowMoscow());
            if (!StatDateParser.TryParse(args, today, out var parsedDay))
            {
                await bot.SendMessage(
                    message.Chat.Id,
                    """
                    Некорректная дата.

                    Напишите дату после команды. Варианты:
                    /stat 13 — 13 число текущего месяца
                    /stat 13.01 — 13 января текущего года
                    /stat 01.02.26 — 1 февраля 2026
                    /stat 01.02.2026 — полная дата

                    Без параметра — статистика за сегодня:
                    /stat
                    """,
                    cancellationToken: cancellationToken);

                return;
            }

            gamingDay = parsedDay;
        }

        if (!await _heavyCommandGate.TryEnterAsync(cancellationToken))
        {
            await bot.SendMessage(
                message.Chat.Id,
                "⚠️ Уже обрабатывается другая команда. Подождите окончания текущего запроса.",
                cancellationToken: cancellationToken);
            return;
        }

        try
        {
            var statsTask = gamingDay is { } day
                ? _playStats.GetStatsForGamingDayAsync(day, cancellationToken)
                : _playStats.GetCurrentGamingDayStatsAsync(cancellationToken);

            await bot.SendMessage(
                message.Chat.Id,
                "Обрабатываю логи...",
                cancellationToken: cancellationToken);

            var result = await statsTask;

            await PlayStatsMessageSender.SendStatMessagesAsync(
                bot,
                message.Chat.Id,
                result.Messages,
                cancellationToken);
        }
        finally
        {
            _heavyCommandGate.Exit();
        }
    }

    private async Task HandleRestartAsync(
        ITelegramBotClient bot,
        Message message,
        string args,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(args))
        {
            await bot.SendMessage(
                message.Chat.Id,
                RestartInstructionText,
                cancellationToken: cancellationToken);
            return;
        }

        if (!IsRestartConfirmation(args))
        {
            await bot.SendMessage(
                message.Chat.Id,
                $"Неверный параметр.\n\n{RestartInstructionText}",
                cancellationToken: cancellationToken);
            return;
        }

        var configError = _serverRcon.GetConfigurationError();
        if (configError is not null)
        {
            await bot.SendMessage(
                message.Chat.Id,
                configError,
                cancellationToken: cancellationToken);
            return;
        }

        var begin = await _restartService.TryBeginServerRestartAsync(
            message.From?.Id,
            message.From?.Username,
            cancellationToken);

        if (begin is not null)
        {
            await bot.SendMessage(
                message.Chat.Id,
                begin.UserMessage,
                cancellationToken: cancellationToken);
            return;
        }

        await bot.SendMessage(
            message.Chat.Id,
            "Команда перезагрузки успешно отправлена, жду поднятия сервера…",
            cancellationToken: cancellationToken);

        var chatId = message.Chat.Id;
        _ = WaitForRestartAndNotifyAsync(bot, chatId, cancellationToken);
    }

    private async Task WaitForRestartAndNotifyAsync(
        ITelegramBotClient bot,
        ChatId chatId,
        CancellationToken cancellationToken)
    {
        try
        {
            var outcome = await _restartService.WaitForServerOnlineAsync(cancellationToken);

            await bot.SendMessage(
                chatId,
                outcome.UserMessage,
                cancellationToken: cancellationToken);
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception)
        {
            await bot.SendMessage(
                chatId,
                "Не удалось дождаться поднятия сервера.",
                cancellationToken: CancellationToken.None);
        }
    }

    private static bool IsRestartConfirmation(string args) =>
        args.Trim().Equals("да", StringComparison.OrdinalIgnoreCase)
        || args.Trim().Equals("yes", StringComparison.OrdinalIgnoreCase);

    private async Task HandleBanAsync(
        ITelegramBotClient bot,
        Message message,
        string args,
        CancellationToken cancellationToken)
    {
        var trimmed = args.Trim();

        if (trimmed.Equals("?", StringComparison.Ordinal))
        {
            await bot.SendMessage(
                message.Chat.Id,
                BanHelpText,
                parseMode: ParseMode.Html,
                cancellationToken: cancellationToken);
            return;
        }

        if (string.IsNullOrWhiteSpace(trimmed))
        {
            await HandleBanListAsync(bot, message, cancellationToken);
            return;
        }

        if (!BanCommandArgsParser.TrySplitTargetAndReason(trimmed, out var target, out var reason))
        {
            await bot.SendMessage(
                message.Chat.Id,
                "Неверный параметр.\n\n" + BanHelpText,
                parseMode: ParseMode.Html,
                cancellationToken: cancellationToken);
            return;
        }

        if (TryParseOneBasedIndex(target, out var index))
        {
            await BanByListIndexAsync(bot, message, index, reason, cancellationToken);
            return;
        }

        var resolved = await _steamIdResolve.TryResolveClassicAsync(target, cancellationToken);
        if (!resolved.IsSuccess || resolved.ClassicSteamId is null)
        {
            await bot.SendMessage(
                message.Chat.Id,
                string.IsNullOrWhiteSpace(resolved.ErrorMessage)
                    ? "Неверный параметр.\n\n" + BanHelpText
                    : resolved.ErrorMessage + "\n\n" + BanHelpText,
                parseMode: ParseMode.Html,
                linkPreviewOptions: new LinkPreviewOptions { IsDisabled = true },
                cancellationToken: cancellationToken);
            return;
        }

        await BanBySteamIdAsync(bot, message, resolved.ClassicSteamId, reason, cancellationToken);
    }

    private async Task BanByListIndexAsync(
        ITelegramBotClient bot,
        Message message,
        int index,
        string? reason,
        CancellationToken cancellationToken)
    {
        if (!_moderationSelection.TryGetBanCandidate(index, out var candidate, out var selectionError)
            || candidate is null)
        {
            await bot.SendMessage(
                message.Chat.Id,
                selectionError,
                cancellationToken: cancellationToken);
            return;
        }

        await ExecuteBanAsync(
            bot,
            message,
            candidate.Name,
            candidate.ClassicSteamId,
            reason,
            cancellationToken);
    }

    private async Task BanBySteamIdAsync(
        ITelegramBotClient bot,
        Message message,
        string classicSteamId,
        string? reason,
        CancellationToken cancellationToken)
    {
        if (IsPrioritySteamId(classicSteamId))
        {
            await bot.SendMessage(
                message.Chat.Id,
                "Этого игрока нельзя забанить: он в приоритетном списке.",
                cancellationToken: cancellationToken);
            return;
        }

        var displayName = await ResolveDisplayNameAsync(classicSteamId, cancellationToken);
        await ExecuteBanAsync(bot, message, displayName, classicSteamId, reason, cancellationToken);
    }

    private async Task ExecuteBanAsync(
        ITelegramBotClient bot,
        Message message,
        string displayName,
        string classicSteamId,
        string? reason,
        CancellationToken cancellationToken)
    {
        _logger.LogInformation(
            "Ban requested in chat {ChatId} by user {TelegramUserId} -> {SteamId}",
            message.Chat.Id,
            message.From?.Id,
            classicSteamId);

        await bot.SendMessage(
            message.Chat.Id,
            ModerationListFormatter.FormatBanProgress(displayName, classicSteamId),
            parseMode: ParseMode.Html,
            linkPreviewOptions: new LinkPreviewOptions { IsDisabled = true },
            cancellationToken: cancellationToken);

        var result = await _serverBan.BanAsync(classicSteamId, cancellationToken);
        var reply = FormatBanActionReply(
            result,
            successHtml: ModerationListFormatter.FormatBanSuccess(displayName, classicSteamId));

        if (result.IsSuccess)
        {
            var saved = await _banMetadata.UpsertAsync(
                classicSteamId,
                reason,
                bannedByTelegramUserId: message.From?.Id ?? 0,
                bannedByDisplayName: message.From is null
                    ? null
                    : FormatTelegramDisplayName(message.From),
                cancellationToken);

            if (!saved)
            {
                reply += "\nНе удалось сохранить заметку о бане в базе бота.";
            }
        }

        await bot.SendMessage(
            message.Chat.Id,
            reply,
            parseMode: result.IsSuccess ? ParseMode.Html : default,
            linkPreviewOptions: result.IsSuccess
                ? new LinkPreviewOptions { IsDisabled = true }
                : null,
            cancellationToken: cancellationToken);
    }

    private async Task HandleBanListAsync(
        ITelegramBotClient bot,
        Message message,
        CancellationToken cancellationToken)
    {
        if (!await _heavyCommandGate.TryEnterAsync(cancellationToken))
        {
            await bot.SendMessage(
                message.Chat.Id,
                "⚠️ Уже обрабатывается другая команда. Подождите окончания текущего запроса.",
                cancellationToken: cancellationToken);
            return;
        }

        try
        {
            await bot.SendMessage(
                message.Chat.Id,
                "Собираю игроков за последние 24 часа…",
                cancellationToken: cancellationToken);

            var query = await _recentPlayers.GetPlayersLast24HoursAsync(cancellationToken);
            if (!query.IsSuccess)
            {
                await bot.SendMessage(
                    message.Chat.Id,
                    query.Message,
                    cancellationToken: cancellationToken);
                return;
            }

            if (query.Players.Count == 0)
            {
                _moderationSelection.SetBanCandidates([]);
                await bot.SendMessage(
                    message.Chat.Id,
                    "За последние 24 часа в логах не найдено игроков.",
                    cancellationToken: cancellationToken);
                return;
            }

            _moderationSelection.SetBanCandidates(query.Players);

            await bot.SendMessage(
                message.Chat.Id,
                ModerationListFormatter.FormatBanCandidates(query.Players),
                parseMode: ParseMode.Html,
                linkPreviewOptions: new LinkPreviewOptions { IsDisabled = true },
                cancellationToken: cancellationToken);
        }
        finally
        {
            _heavyCommandGate.Exit();
        }
    }

    private async Task HandleUnbanAsync(
        ITelegramBotClient bot,
        Message message,
        string args,
        CancellationToken cancellationToken)
    {
        var trimmed = args.Trim();

        if (trimmed.Equals("?", StringComparison.Ordinal))
        {
            await bot.SendMessage(
                message.Chat.Id,
                UnbanHelpText,
                parseMode: ParseMode.Html,
                cancellationToken: cancellationToken);
            return;
        }

        if (string.IsNullOrWhiteSpace(trimmed))
        {
            await HandleUnbanListAsync(bot, message, cancellationToken);
            return;
        }

        if (BanCommandArgsParser.TrySplitTargetAndReason(trimmed, out var head, out var infoArgs)
            && head.Equals("info", StringComparison.OrdinalIgnoreCase))
        {
            await HandleUnbanInfoAsync(bot, message, infoArgs ?? string.Empty, cancellationToken);
            return;
        }

        if (TryParseOneBasedIndex(trimmed, out var index))
        {
            await UnbanByListIndexAsync(bot, message, index, cancellationToken);
            return;
        }

        var resolved = await _steamIdResolve.TryResolveClassicAsync(trimmed, cancellationToken);
        if (!resolved.IsSuccess || resolved.ClassicSteamId is null)
        {
            await bot.SendMessage(
                message.Chat.Id,
                string.IsNullOrWhiteSpace(resolved.ErrorMessage)
                    ? "Неверный параметр.\n\n" + UnbanHelpText
                    : resolved.ErrorMessage + "\n\n" + UnbanHelpText,
                parseMode: ParseMode.Html,
                linkPreviewOptions: new LinkPreviewOptions { IsDisabled = true },
                cancellationToken: cancellationToken);
            return;
        }

        var displayName = await ResolveDisplayNameAsync(resolved.ClassicSteamId, cancellationToken);
        await ExecuteUnbanBySteamAsync(
            bot,
            message,
            displayName,
            resolved.ClassicSteamId,
            cancellationToken);
    }

    private async Task HandleUnbanInfoAsync(
        ITelegramBotClient bot,
        Message message,
        string infoArgs,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(infoArgs))
        {
            await bot.SendMessage(
                message.Chat.Id,
                "Укажите номер или Steam.\n\n" + UnbanHelpText,
                parseMode: ParseMode.Html,
                cancellationToken: cancellationToken);
            return;
        }

        if (TryParseOneBasedIndex(infoArgs, out var index))
        {
            if (!_moderationSelection.TryGetUnbanEntry(
                    message.Chat.Id,
                    index,
                    out var entry,
                    out var status,
                    out var selectionError)
                || entry is null)
            {
                var hint = status is UnbanListLookupStatus.AlreadyUsed
                    or UnbanListLookupStatus.Missing
                    or UnbanListLookupStatus.Expired
                    ? selectionError
                        + " Отправьте /unban без параметров или /unban info <Steam>."
                    : selectionError;

                await bot.SendMessage(
                    message.Chat.Id,
                    hint,
                    cancellationToken: cancellationToken);
                return;
            }

            await SendBanInfoCardAsync(
                bot,
                message,
                entry.DisplayName,
                entry.ClassicSteamId,
                cancellationToken);
            return;
        }

        var resolved = await _steamIdResolve.TryResolveClassicAsync(infoArgs, cancellationToken);
        if (!resolved.IsSuccess || resolved.ClassicSteamId is null)
        {
            await bot.SendMessage(
                message.Chat.Id,
                string.IsNullOrWhiteSpace(resolved.ErrorMessage)
                    ? "Неверный параметр.\n\n" + UnbanHelpText
                    : resolved.ErrorMessage + "\n\n" + UnbanHelpText,
                parseMode: ParseMode.Html,
                linkPreviewOptions: new LinkPreviewOptions { IsDisabled = true },
                cancellationToken: cancellationToken);
            return;
        }

        var displayName = await ResolveDisplayNameAsync(resolved.ClassicSteamId, cancellationToken);
        await SendBanInfoCardAsync(
            bot,
            message,
            displayName,
            resolved.ClassicSteamId,
            cancellationToken);
    }

    private async Task SendBanInfoCardAsync(
        ITelegramBotClient bot,
        Message message,
        string displayName,
        string classicSteamId,
        CancellationToken cancellationToken)
    {
        var (isSuccess, listError, entries) = await _serverBan.GetBanListAsync(cancellationToken);
        if (!isSuccess)
        {
            await bot.SendMessage(
                message.Chat.Id,
                listError,
                cancellationToken: cancellationToken);
            return;
        }

        var liveEntry = entries.FirstOrDefault(e =>
            string.Equals(e.ClassicSteamId, classicSteamId, StringComparison.Ordinal)
            || (SteamIdConverter.TryToCanonicalClassic(classicSteamId, out var canonical)
                && string.Equals(e.ClassicSteamId, canonical, StringComparison.Ordinal)));

        if (liveEntry is null)
        {
            await bot.SendMessage(
                message.Chat.Id,
                "Этот игрок сейчас не в бане на сервере.",
                cancellationToken: cancellationToken);
            return;
        }

        IReadOnlyDictionary<string, BanMetadata> metadataMap;
        try
        {
            metadataMap = await _banMetadata.GetBySteamIdsAsync(
                [liveEntry.ClassicSteamId],
                cancellationToken);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception)
        {
            metadataMap = new Dictionary<string, BanMetadata>();
        }

        metadataMap.TryGetValue(liveEntry.ClassicSteamId, out var metadata);

        string? bannedByHtml = null;
        if (metadata is not null)
        {
            var bannedByPlayer = _playersService.FindByTelegramUserId(metadata.BannedByTelegramUserId);
            bannedByHtml = BanInfoCardFormatter.FormatBannedByHtml(
                metadata.BannedByTelegramUserId,
                bannedByPlayer?.TelegramUsername,
                metadata.BannedByDisplayName);
        }

        var cardHtml = BanInfoCardFormatter.FormatHeaderHtml(
            displayName,
            liveEntry.ClassicSteamId,
            liveEntry.DurationLabel,
            metadata,
            bannedByHtml);

        await bot.SendMessage(
            message.Chat.Id,
            cardHtml,
            parseMode: ParseMode.Html,
            linkPreviewOptions: new LinkPreviewOptions { IsDisabled = true },
            cancellationToken: cancellationToken);
    }

    private async Task UnbanByListIndexAsync(
        ITelegramBotClient bot,
        Message message,
        int index,
        CancellationToken cancellationToken)
    {
        if (!_moderationSelection.TryGetUnbanEntry(
                message.Chat.Id,
                index,
                out var entry,
                out var status,
                out var selectionError)
            || entry is null)
        {
            if (status is UnbanListLookupStatus.AlreadyUsed
                or UnbanListLookupStatus.Missing
                or UnbanListLookupStatus.Expired)
            {
                await HandleUnbanListAsync(
                    bot,
                    message,
                    cancellationToken,
                    progressMessage: selectionError + " Запрашиваю список банов…");
            }
            else
            {
                await bot.SendMessage(
                    message.Chat.Id,
                    selectionError,
                    cancellationToken: cancellationToken);
            }

            return;
        }

        _moderationSelection.ConsumeUnbanList(message.Chat.Id);

        _logger.LogInformation(
            "Unban by list index {Index} in chat {ChatId} by user {TelegramUserId} -> {SteamId}",
            index,
            message.Chat.Id,
            message.From?.Id,
            entry.ClassicSteamId);

        await ExecuteUnbanBySteamAsync(
            bot,
            message,
            entry.DisplayName,
            entry.ClassicSteamId,
            cancellationToken);
    }

    private async Task ExecuteUnbanBySteamAsync(
        ITelegramBotClient bot,
        Message message,
        string displayName,
        string classicSteamId,
        CancellationToken cancellationToken)
    {
        _logger.LogInformation(
            "Unban by Steam requested in chat {ChatId} by user {TelegramUserId} -> {SteamId}",
            message.Chat.Id,
            message.From?.Id,
            classicSteamId);

        await bot.SendMessage(
            message.Chat.Id,
            ModerationListFormatter.FormatUnbanProgress(displayName, classicSteamId),
            parseMode: ParseMode.Html,
            linkPreviewOptions: new LinkPreviewOptions { IsDisabled = true },
            cancellationToken: cancellationToken);

        var result = await _serverBan.UnbanBySteamIdAsync(classicSteamId, cancellationToken);
        var reply = FormatBanActionReply(
            result,
            successHtml: ModerationListFormatter.FormatUnbanSuccess(displayName, classicSteamId));

        if (result.IsSuccess)
        {
            var deleted = await _banMetadata.DeleteAsync(classicSteamId, cancellationToken);
            if (!deleted)
            {
                reply += "\nНе удалось удалить заметку о бане в базе бота.";
            }
        }

        await bot.SendMessage(
            message.Chat.Id,
            reply,
            parseMode: result.IsSuccess ? ParseMode.Html : default,
            linkPreviewOptions: result.IsSuccess
                ? new LinkPreviewOptions { IsDisabled = true }
                : null,
            cancellationToken: cancellationToken);
    }

    private async Task HandleUnbanListAsync(
        ITelegramBotClient bot,
        Message message,
        CancellationToken cancellationToken,
        string? progressMessage = null)
    {
        await bot.SendMessage(
            message.Chat.Id,
            progressMessage ?? "Запрашиваю список банов…",
            cancellationToken: cancellationToken);

        var (isSuccess, messageText, entries) = await _serverBan.GetBanListAsync(cancellationToken);
        if (!isSuccess)
        {
            await bot.SendMessage(
                message.Chat.Id,
                messageText,
                cancellationToken: cancellationToken);
            return;
        }

        if (entries.Count == 0)
        {
            await bot.SendMessage(
                message.Chat.Id,
                "На сервере сейчас нет банов по Steam ID.",
                cancellationToken: cancellationToken);
            return;
        }

        IReadOnlyDictionary<string, string>? personaNames = null;
        try
        {
            personaNames = await _steamProfiles.GetPersonaNamesByClassicSteamIdAsync(
                entries.Select(e => e.ClassicSteamId).ToList(),
                cancellationToken);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception)
        {
            // Persona names are optional for the list.
        }

        IReadOnlyDictionary<string, BanMetadata> metadataBySteamId;
        try
        {
            metadataBySteamId = await _banMetadata.GetBySteamIdsAsync(
                entries.Select(e => e.ClassicSteamId).ToList(),
                cancellationToken);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception)
        {
            metadataBySteamId = new Dictionary<string, BanMetadata>();
        }

        var selection = entries
            .Select(e =>
            {
                var name = personaNames is not null
                    && personaNames.TryGetValue(e.ClassicSteamId, out var persona)
                    && !string.IsNullOrWhiteSpace(persona)
                        ? persona
                        : e.ClassicSteamId;

                metadataBySteamId.TryGetValue(e.ClassicSteamId, out var meta);

                return new UnbanSelectionEntry(
                    e.ClassicSteamId,
                    name,
                    e.DurationLabel,
                    meta?.Reason);
            })
            .ToList();

        var pages = ModerationListFormatter.FormatUnbanEntryPages(selection);
        if (pages.Count == 0)
        {
            await bot.SendMessage(
                message.Chat.Id,
                "Не удалось сформировать список банов для Telegram.",
                cancellationToken: cancellationToken);
            return;
        }

        var allSelectable = new Dictionary<int, UnbanSelectionEntry>();
        foreach (var page in pages)
        {
            foreach (var pair in page.SelectableEntries)
            {
                allSelectable[pair.Key] = pair.Value;
            }
        }

        _moderationSelection.SetUnbanEntries(message.Chat.Id, allSelectable);

        foreach (var page in pages)
        {
            await bot.SendMessage(
                message.Chat.Id,
                page.HtmlText,
                parseMode: ParseMode.Html,
                linkPreviewOptions: new LinkPreviewOptions { IsDisabled = true },
                cancellationToken: cancellationToken);
        }
    }

    private async Task HandleKickAsync(
        ITelegramBotClient bot,
        Message message,
        string args,
        CancellationToken cancellationToken)
    {
        if (message.From?.Id is not { } operatorId || !IsKickOperator(operatorId))
        {
            await bot.SendMessage(
                message.Chat.Id,
                KickAccessDeniedText,
                cancellationToken: cancellationToken);
            return;
        }

        var trimmed = args.Trim();

        if (trimmed.Equals("?", StringComparison.Ordinal))
        {
            await bot.SendMessage(
                message.Chat.Id,
                KickHelpText,
                parseMode: ParseMode.Html,
                cancellationToken: cancellationToken);
            return;
        }

        if (string.IsNullOrWhiteSpace(trimmed))
        {
            await HandleKickListAsync(bot, message.Chat.Id, operatorId, cancellationToken);
            return;
        }

        if (!TryParseOneBasedIndex(trimmed, out var index))
        {
            await bot.SendMessage(
                message.Chat.Id,
                "Неверный параметр.\n\n" + KickHelpText,
                parseMode: ParseMode.Html,
                cancellationToken: cancellationToken);
            return;
        }

        await KickByListIndexAsync(
            bot,
            message.Chat.Id,
            operatorId,
            listId: null,
            index,
            rosterMessageId: null,
            cancellationToken);
    }

    private async Task HandleKickListAsync(
        ITelegramBotClient bot,
        long chatId,
        long operatorUserId,
        CancellationToken cancellationToken)
    {
        var configError = _serverRcon.GetConfigurationError();
        if (configError is not null)
        {
            await bot.SendMessage(
                chatId,
                configError,
                cancellationToken: cancellationToken);
            return;
        }

        if (!IsKickOperator(operatorUserId))
        {
            await bot.SendMessage(
                chatId,
                KickAccessDeniedText,
                cancellationToken: cancellationToken);
            return;
        }

        var status = await _serverRcon.TryExecuteAsync("status", cancellationToken);
        if (!status.IsSuccess)
        {
            await bot.SendMessage(
                chatId,
                status.Message,
                cancellationToken: cancellationToken);
            return;
        }

        var parsed = ModerationStatusPlayerParser.ParseDetailed(status.Message);

        if (!parsed.IsReliable)
        {
            await bot.SendMessage(
                chatId,
                parsed.ErrorMessage ?? "Не удалось разобрать status.",
                cancellationToken: cancellationToken);
            return;
        }

        IReadOnlySet<string> priorityIds;

        try
        {
            priorityIds = _playersService.GetPrioritySteamIds();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to load priority Steam IDs for /kick");
            await bot.SendMessage(
                chatId,
                "Не удалось проверить приоритетный список. Кик отменён.",
                cancellationToken: cancellationToken);
            return;
        }

        var candidates = new List<KickSelectionEntry>();

        foreach (var player in parsed.Players)
        {
            if (IsPriorityCanonical(player.ClassicSteamId, priorityIds))
            {
                continue;
            }

            candidates.Add(new KickSelectionEntry(player.ClassicSteamId, player.Name));
        }

        if (candidates.Count == 0)
        {
            await bot.SendMessage(
                chatId,
                "На сервере нет игроков, которых можно кикнуть.",
                cancellationToken: cancellationToken);
            return;
        }

        var entriesByNumber = new Dictionary<int, KickSelectionEntry>();

        for (var i = 0; i < candidates.Count; i++)
        {
            entriesByNumber[i + 1] = candidates[i];
        }

        var listId = _kickSelection.SetEntries(chatId, entriesByNumber);
        var keyboard = KickInlineKeyboardFactory.Create(listId, candidates.Count);

        var sent = await bot.SendMessage(
            chatId,
            KickListFormatter.FormatRoster(candidates),
            parseMode: ParseMode.Html,
            replyMarkup: keyboard,
            linkPreviewOptions: new LinkPreviewOptions { IsDisabled = true },
            cancellationToken: cancellationToken);

        _kickSelection.BindMessageId(chatId, listId, sent.MessageId);
    }

    private async Task KickByListIndexAsync(
        ITelegramBotClient bot,
        long chatId,
        long operatorUserId,
        string? listId,
        int index,
        int? rosterMessageId,
        CancellationToken cancellationToken)
    {
        if (!_kickSelection.TryBegin(
                chatId,
                listId,
                index,
                out var entry,
                out var resolvedListId,
                out var status,
                out var selectionError))
        {
            if (status == KickListLookupStatus.Expired)
            {
                await HandleStaleKickListAsync(
                    bot,
                    chatId,
                    operatorUserId,
                    listId ?? resolvedListId,
                    rosterMessageId,
                    refresh: true,
                    cancellationToken);
                return;
            }

            if (status == KickListLookupStatus.Missing && listId is not null)
            {
                await HandleStaleKickListAsync(
                    bot,
                    chatId,
                    operatorUserId,
                    listId,
                    rosterMessageId,
                    refresh: false,
                    cancellationToken);
                return;
            }

            if (status == KickListLookupStatus.AlreadyKicked && entry is not null)
            {
                await bot.SendMessage(
                    chatId,
                    KickListFormatter.FormatAlreadyKicked(
                        entry.DisplayName,
                        entry.ClassicSteamId),
                    parseMode: ParseMode.Html,
                    linkPreviewOptions: new LinkPreviewOptions { IsDisabled = true },
                    cancellationToken: cancellationToken);
                return;
            }

            await bot.SendMessage(
                chatId,
                selectionError,
                cancellationToken: cancellationToken);
            return;
        }

        if (entry is null || resolvedListId is null)
        {
            if (resolvedListId is not null)
            {
                _kickSelection.Release(chatId, resolvedListId, index);
            }

            await bot.SendMessage(
                chatId,
                "Не удалось выбрать игрока из списка.",
                cancellationToken: cancellationToken);
            return;
        }

        IReadOnlySet<string> priorityIds;

        try
        {
            priorityIds = _playersService.GetPrioritySteamIds();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to load priority Steam IDs before /kick N");
            _kickSelection.Release(chatId, resolvedListId, index);
            await bot.SendMessage(
                chatId,
                "Не удалось проверить приоритетный список. Кик отменён.",
                cancellationToken: cancellationToken);
            return;
        }

        if (IsPriorityCanonical(entry.ClassicSteamId, priorityIds))
        {
            _kickSelection.Release(chatId, resolvedListId, index);
            await bot.SendMessage(
                chatId,
                "Этого игрока нельзя кикнуть: он в приоритетном списке.",
                cancellationToken: cancellationToken);
            return;
        }

        var configError = _serverRcon.GetConfigurationError();

        if (configError is not null)
        {
            _kickSelection.Release(chatId, resolvedListId, index);
            await bot.SendMessage(
                chatId,
                configError,
                cancellationToken: cancellationToken);
            return;
        }

        var statusResult = await _serverRcon.TryExecuteAsync("status", cancellationToken);

        if (!statusResult.IsSuccess)
        {
            _kickSelection.Release(chatId, resolvedListId, index);
            await bot.SendMessage(
                chatId,
                statusResult.Message,
                cancellationToken: cancellationToken);
            return;
        }

        var parsed = ModerationStatusPlayerParser.ParseDetailed(statusResult.Message);

        if (!parsed.IsReliable)
        {
            _kickSelection.Release(chatId, resolvedListId, index);
            await bot.SendMessage(
                chatId,
                parsed.ErrorMessage ?? "Не удалось разобрать status.",
                cancellationToken: cancellationToken);
            return;
        }

        var matchCount = ModerationStatusPlayerParser.CountByCanonicalSteamId(
            parsed.Players,
            entry.ClassicSteamId);

        if (matchCount == 0)
        {
            _kickSelection.Release(chatId, resolvedListId, index);
            await bot.SendMessage(
                chatId,
                "Игрок уже не на сервере.",
                cancellationToken: cancellationToken);
            return;
        }

        if (matchCount > 1)
        {
            _kickSelection.Release(chatId, resolvedListId, index);
            await bot.SendMessage(
                chatId,
                "В status несколько одинаковых Steam ID. Кик отменён.",
                cancellationToken: cancellationToken);
            return;
        }

        var live = ModerationStatusPlayerParser.FindUniqueByCanonicalSteamId(
            parsed.Players,
            entry.ClassicSteamId);
        if (live is null)
        {
            _kickSelection.Release(chatId, resolvedListId, index);
            await bot.SendMessage(
                chatId,
                "Игрок уже не на сервере.",
                cancellationToken: cancellationToken);
            return;
        }

        _logger.LogInformation(
            "Kick requested in chat {ChatId} by user {TelegramUserId} -> {SteamId}",
            chatId,
            operatorUserId,
            entry.ClassicSteamId);

        var result = await _serverBan.BanOneMinuteAsync(entry.ClassicSteamId, cancellationToken);

        if (!result.IsSuccess)
        {
            _kickSelection.Release(chatId, resolvedListId, index);
            await bot.SendMessage(
                chatId,
                result.Message,
                cancellationToken: cancellationToken);
            return;
        }

        _kickSelection.Complete(chatId, resolvedListId, index);
        await TryUpdateKickRosterMessageAsync(bot, chatId, resolvedListId, cancellationToken);

        var successHtml = KickListFormatter.FormatSuccess(
            live.Name,
            entry.ClassicSteamId,
            result.Message);

        await bot.SendMessage(
            chatId,
            successHtml,
            parseMode: ParseMode.Html,
            linkPreviewOptions: new LinkPreviewOptions { IsDisabled = true },
            cancellationToken: cancellationToken);
    }

    private async Task HandleStaleKickListAsync(
        ITelegramBotClient bot,
        long chatId,
        long operatorUserId,
        string? listId,
        int? rosterMessageId,
        bool refresh,
        CancellationToken cancellationToken)
    {
        if (listId is not null && !_kickSelection.TryClaimStaleCallback(chatId, listId))
        {
            return;
        }

        if (rosterMessageId is int messageId)
        {
            await TryClearKickKeyboardAsync(bot, chatId, messageId, cancellationToken);
        }
        else if (listId is not null
            && _kickSelection.TryGetMessageId(chatId, listId, out var storedMessageId))
        {
            await TryClearKickKeyboardAsync(bot, chatId, storedMessageId, cancellationToken);
        }

        if (refresh)
        {
            await bot.SendMessage(
                chatId,
                KickListFormatter.FormatListExpiredRefresh(),
                cancellationToken: cancellationToken);
            await HandleKickListAsync(bot, chatId, operatorUserId, cancellationToken);
            return;
        }

        await bot.SendMessage(
            chatId,
            KickListFormatter.FormatListUnavailable(),
            cancellationToken: cancellationToken);
    }

    private async Task TryUpdateKickRosterMessageAsync(
        ITelegramBotClient bot,
        long chatId,
        string listId,
        CancellationToken cancellationToken)
    {
        if (!_kickSelection.TryGetListView(chatId, listId, out var view) || view is null)
        {
            return;
        }

        if (view.MessageId is not int messageId)
        {
            return;
        }

        var kickedNumbers = view.Rows
            .Where(row => row.IsKicked)
            .Select(row => row.Number)
            .ToHashSet();

        try
        {
            await bot.EditMessageText(
                chatId,
                messageId,
                KickListFormatter.FormatRoster(view),
                parseMode: ParseMode.Html,
                replyMarkup: KickInlineKeyboardFactory.Create(
                    listId,
                    view.Rows.Count,
                    kickedNumbers),
                linkPreviewOptions: new LinkPreviewOptions { IsDisabled = true },
                cancellationToken: cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(
                ex,
                "Failed to edit kick roster message {MessageId} in chat {ChatId} for list {ListId}",
                messageId,
                chatId,
                listId);
        }
    }

    private async Task TryClearKickKeyboardAsync(
        ITelegramBotClient bot,
        long chatId,
        int messageId,
        CancellationToken cancellationToken)
    {
        try
        {
            await bot.EditMessageReplyMarkup(
                chatId,
                messageId,
                replyMarkup: new InlineKeyboardMarkup(),
                cancellationToken: cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogDebug(
                ex,
                "Failed to clear kick keyboard on message {MessageId} in chat {ChatId}",
                messageId,
                chatId);
        }
    }

    private bool IsKickOperator(long userId)
    {
        try
        {
            var player = _playersService.FindByTelegramUserId(userId);

            return player is { IsPriority: true };
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "Failed to resolve kick access for Telegram user {TelegramUserId}",
                userId);

            return false;
        }
    }

    private static bool IsPriorityCanonical(
        string classicSteamId,
        IReadOnlySet<string> priorityIds)
    {
        if (!SteamIdConverter.TryToCanonicalClassic(classicSteamId, out var canonical))
        {
            canonical = classicSteamId;
        }

        foreach (var priorityId in priorityIds)
        {
            if (!SteamIdConverter.TryToCanonicalClassic(priorityId, out var priorityCanonical))
            {
                priorityCanonical = priorityId;
            }

            if (string.Equals(canonical, priorityCanonical, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    private static string FormatBanActionReply(ServerBanActionResult result, string successHtml)
    {
        if (!result.IsSuccess)
        {
            return result.Message;
        }

        if (string.IsNullOrWhiteSpace(result.Message))
        {
            return successHtml;
        }

        // Memory change confirmed; Message carries persist warning or RCON detail.
        return successHtml + "\n" + StatReportFormatting.EscapeHtml(result.Message);
    }

    private static bool TryParseOneBasedIndex(string args, out int index)
    {
        index = 0;
        var token = args.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (token.Length != 1)
        {
            return false;
        }

        return int.TryParse(token[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out index);
    }

    private bool IsPrioritySteamId(string classicSteamId)
    {
        if (!SteamIdConverter.TryToCanonicalClassic(classicSteamId, out var canonical))
        {
            canonical = classicSteamId;
        }

        foreach (var priorityId in _playersService.GetPrioritySteamIds())
        {
            if (!SteamIdConverter.TryToCanonicalClassic(priorityId, out var priorityCanonical))
            {
                priorityCanonical = priorityId;
            }

            if (string.Equals(canonical, priorityCanonical, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    private async Task<string> ResolveDisplayNameAsync(
        string classicSteamId,
        CancellationToken cancellationToken)
    {
        try
        {
            var names = await _steamProfiles.GetPersonaNamesByClassicSteamIdAsync(
                [classicSteamId],
                cancellationToken);

            if (names.TryGetValue(classicSteamId, out var persona)
                && !string.IsNullOrWhiteSpace(persona))
            {
                return persona;
            }
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception)
        {
            // Persona name is optional for moderation messages.
        }

        return classicSteamId;
    }

    private async Task HandleStatusAsync(
        ITelegramBotClient bot,
        Message message,
        CancellationToken cancellationToken)
    {
        await bot.SendMessage(
            message.Chat.Id,
            "Получаю статус сервера…",
            cancellationToken: cancellationToken);

        var result = await _serverRcon.GetStatusAsync(cancellationToken);

        if (!result.IsSuccess)
        {
            await bot.SendMessage(
                message.Chat.Id,
                result.Message,
                cancellationToken: cancellationToken);
            return;
        }

        var text = $"<pre>{StatReportFormatting.EscapeHtml(result.Message)}</pre>";

        await bot.SendMessage(
            message.Chat.Id,
            text,
            parseMode: ParseMode.Html,
            cancellationToken: cancellationToken);
    }

    private async Task HandleWhoisAsync(
        ITelegramBotClient bot,
        Message message,
        string args,
        CancellationToken cancellationToken)
    {
        var trimmed = args.Trim();

        if (string.IsNullOrEmpty(trimmed))
        {
            if (!_whoisState.Enabled && !_whoisService.HasApiKey)
            {
                await bot.SendMessage(
                    message.Chat.Id,
                    WhoisService.MissingApiKeyMessage,
                    cancellationToken: cancellationToken);
                return;
            }

            var enabled = _whoisState.ToggleAutoCheckEnabled();
            var feedback = enabled
                ? "Проверка игроков включена.\nБот будет писать в группу при подключении новых игроков."
                : "Проверка игроков выключена.";

            await bot.SendMessage(
                message.Chat.Id,
                feedback,
                cancellationToken: cancellationToken);
            return;
        }

        if (trimmed.Equals("now", StringComparison.OrdinalIgnoreCase))
        {
            await HandleWhoisNowAsync(bot, message, cancellationToken);
            return;
        }

        if (trimmed.Equals("on", StringComparison.OrdinalIgnoreCase))
        {
            if (!_whoisService.HasApiKey)
            {
                await bot.SendMessage(
                    message.Chat.Id,
                    WhoisService.MissingApiKeyMessage,
                    cancellationToken: cancellationToken);
                return;
            }

            _whoisState.Set(true);
            await bot.SendMessage(
                message.Chat.Id,
                "Проверка игроков включена.\nБот будет писать в группу при подключении новых игроков.",
                cancellationToken: cancellationToken);
            return;
        }

        if (trimmed.Equals("off", StringComparison.OrdinalIgnoreCase))
        {
            _whoisState.Set(false);
            await bot.SendMessage(
                message.Chat.Id,
                "Проверка игроков выключена.",
                cancellationToken: cancellationToken);
            return;
        }

        if (trimmed.Equals("status", StringComparison.OrdinalIgnoreCase) ||
            trimmed.Equals("s", StringComparison.OrdinalIgnoreCase))
        {
            var statusText = _whoisState.Enabled
                ? "\U0001f7e2 Статус команды whois: автопроверка заходов сейчас включена."
                : "⛔ Статус команды whois: автопроверка заходов сейчас выключена.";

            await bot.SendMessage(
                message.Chat.Id,
                statusText,
                cancellationToken: cancellationToken);
            return;
        }

        await bot.SendMessage(
            message.Chat.Id,
            WhoisUsageText,
            cancellationToken: cancellationToken);
    }

    private async Task HandleSpyAsync(
        ITelegramBotClient bot,
        Message message,
        string args,
        CancellationToken cancellationToken)
    {
        var trimmed = args.Trim();

        if (string.IsNullOrEmpty(trimmed))
        {
            var enabled = _spyState.Toggle();
            var feedback = enabled
                ? "Шпион включён.\nБот будет беззвучно пересылать командный чат (кроме приоритетных игроков)."
                : "Шпион выключен.";

            await bot.SendMessage(
                message.Chat.Id,
                feedback,
                cancellationToken: cancellationToken);
            return;
        }

        if (trimmed.Equals("on", StringComparison.OrdinalIgnoreCase))
        {
            _spyState.Set(true);
            await bot.SendMessage(
                message.Chat.Id,
                "Шпион включён.\nБот будет беззвучно пересылать командный чат (кроме приоритетных игроков).",
                cancellationToken: cancellationToken);
            return;
        }

        if (trimmed.Equals("off", StringComparison.OrdinalIgnoreCase))
        {
            _spyState.Set(false);
            await bot.SendMessage(
                message.Chat.Id,
                "Шпион выключен.",
                cancellationToken: cancellationToken);
            return;
        }

        if (trimmed.Equals("status", StringComparison.OrdinalIgnoreCase) ||
            trimmed.Equals("s", StringComparison.OrdinalIgnoreCase))
        {
            var statusText = _spyState.Enabled
                ? "\U0001f7e2 Статус команды spy: пересылка командного чата сейчас включена."
                : "⛔ Статус команды spy: пересылка командного чата сейчас выключена.";

            await bot.SendMessage(
                message.Chat.Id,
                statusText,
                cancellationToken: cancellationToken);
            return;
        }

        await bot.SendMessage(
            message.Chat.Id,
            SpyUsageText,
            cancellationToken: cancellationToken);
    }

    private async Task HandleWhoisNowAsync(
        ITelegramBotClient bot,
        Message message,
        CancellationToken cancellationToken)
    {
        if (!_whoisService.HasApiKey)
        {
            await bot.SendMessage(
                message.Chat.Id,
                WhoisService.MissingApiKeyMessage,
                cancellationToken: cancellationToken);
            return;
        }

        var configError = _serverRcon.GetConfigurationError();
        if (configError is not null)
        {
            await bot.SendMessage(
                message.Chat.Id,
                configError,
                cancellationToken: cancellationToken);
            return;
        }

        await bot.SendMessage(
            message.Chat.Id,
            "Проверяю игроков на сервере…",
            cancellationToken: cancellationToken);

        var result = await _serverRcon.TryExecuteAsync("status", cancellationToken);
        if (!result.IsSuccess)
        {
            await bot.SendMessage(
                message.Chat.Id,
                result.Message,
                cancellationToken: cancellationToken);
            return;
        }

        var players = RconStatusPlayerParser.Parse(result.Message);
        await _whoisService.SendWhoisReportAsync(
            bot,
            message.Chat.Id,
            players,
            cancellationToken,
            includePriorityPlayers: true);

        // Auto-check never announces priority players, so only mark non-priority as announced.
        var announced = _whoisService.ExcludePriorityPlayers(players);
        _whoisSessionTracker.MarkAnnounced(announced.Select(p => p.ClassicSteamId));
    }

    private static async Task HandleHelpAsync(
        ITelegramBotClient bot,
        Message message,
        CancellationToken cancellationToken)
    {
        await bot.SendMessage(
            message.Chat.Id,
            HelpText,
            parseMode: ParseMode.Html,
            cancellationToken: cancellationToken);
    }

    private static async Task HandleServerSetupAsync(
        ITelegramBotClient bot,
        Message message,
        CancellationToken cancellationToken)
    {
        await bot.SendMessage(
            message.Chat.Id,
            ServerSetupText,
            parseMode: ParseMode.Html,
            cancellationToken: cancellationToken);
    }

    private async Task HandleBalanceAsync(
        ITelegramBotClient bot,
        Message message,
        CancellationToken cancellationToken)
    {
        if (message.From is null)
        {
            return;
        }

        var result = await _playersService.GetOrClaimStarterBalanceAsync(
            message.From.Id,
            cancellationToken);

        var reply = result.Status switch
        {
            BalanceClaimStatus.NeedLink =>
                WithToteFooter(
                    """
                    Сначала привяжи Steam:
                        /link &lt;ссылка на профиль Steam&gt;
                    """),
            BalanceClaimStatus.Joined =>
                WithToteFooter(
                    $"""
                    🎉 Поздравляем! 🎉

                    На счёт зачислено {ToteEconomy.StarterTabs} таблов 💊 💊 💊 
                    💰 Текущий баланс: {result.Balance} таблов.
                    """),
            BalanceClaimStatus.AlreadyJoined =>
                WithToteFooter($"💰 Твой текущий баланс: {result.Balance} таблов."),
            _ => WithToteFooter("Не удалось получить баланс."),
        };

        await bot.SendMessage(
            message.Chat.Id,
            reply,
            parseMode: ParseMode.Html,
            cancellationToken: cancellationToken);
    }

    private const string BetMiniHelpText =
        """
        Как сделать ставку:
            /bet <номер> <сумма>
        Пример: /bet 3 100

        Отменить ставку:
            /bet cancel

        Частые вопросы:
            /bet FAQ
        """;

    private const string ToteInDevelopmentFooter = "⚠️ Тотализатор в разработке";

    private static string WithToteFooter(string body) =>
        $"{body.TrimEnd()}\n\n{ToteInDevelopmentFooter}";

    private static string BetDayIntroText =>
        $"Сейчас можно поставить таблы на то, кто займёт 1 место по «{BettingMarket.CategoryTitle}» за игровой день.";

    private async Task HandleBetAsync(
        ITelegramBotClient bot,
        Message message,
        string args,
        CancellationToken cancellationToken)
    {
        if (message.From is null)
        {
            return;
        }

        var trimmed = args.Trim();
        var telegramUserId = message.From.Id;

        if (string.IsNullOrEmpty(trimmed))
        {
            await SendBetListAsync(bot, message, telegramUserId, errorLine: null, cancellationToken);
            return;
        }

        if (trimmed.Equals("FAQ", StringComparison.OrdinalIgnoreCase))
        {
            await bot.SendMessage(
                message.Chat.Id,
                BetFaqText.Build(),
                cancellationToken: cancellationToken);
            return;
        }

        if (trimmed.Equals("cancel", StringComparison.OrdinalIgnoreCase))
        {
            var cancelResult = await _bettingService.CancelAsync(telegramUserId, cancellationToken);
            var cancelNames = await ResolveBetDisplayNamesAsync(cancelResult.PriorityTargets, cancellationToken);
            await bot.SendMessage(
                message.Chat.Id,
                FormatBetActionReply(cancelResult, cancelNames),
                cancellationToken: cancellationToken);
            return;
        }

        var parts = trimmed.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts.Length != 2
            || !int.TryParse(parts[0], out var index)
            || !int.TryParse(parts[1], out var amount))
        {
            await SendBetListAsync(
                bot,
                message,
                telegramUserId,
                errorLine: "Не понял формат. Нужны номер из списка и сумма таблов.",
                cancellationToken);
            return;
        }

        var result = await _bettingService.PlaceOrReplaceAsync(
            telegramUserId,
            index,
            amount,
            cancellationToken);

        var names = await ResolveBetDisplayNamesAsync(result.PriorityTargets, cancellationToken);
        await bot.SendMessage(
            message.Chat.Id,
            FormatBetActionReply(result, names),
            cancellationToken: cancellationToken);
    }

    private async Task SendBetListAsync(
        ITelegramBotClient bot,
        Message message,
        long telegramUserId,
        string? errorLine,
        CancellationToken cancellationToken)
    {
        var targets = _bettingService.GetPriorityTargets();
        var current = await _bettingService.TryGetCurrentBetAsync(telegramUserId, cancellationToken);
        var names = await ResolveBetDisplayNamesAsync(targets, cancellationToken);
        var text = FormatBetListMessage(targets, current, errorLine, names);

        await bot.SendMessage(
            message.Chat.Id,
            text,
            cancellationToken: cancellationToken);
    }

    private async Task<IReadOnlyDictionary<string, string>> ResolveBetDisplayNamesAsync(
        IReadOnlyList<Player> targets,
        CancellationToken cancellationToken)
    {
        if (targets.Count == 0)
        {
            return new Dictionary<string, string>(StringComparer.Ordinal);
        }

        var personaBySteamId = await _steamProfiles.GetPersonaNamesByClassicSteamIdAsync(
            targets.Select(t => t.SteamId).ToList(),
            cancellationToken);

        var display = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach (var target in targets)
        {
            display[target.SteamId] = BuildBetDisplayName(target, personaBySteamId);
        }

        return display;
    }

    private static string BuildBetDisplayName(
        Player player,
        IReadOnlyDictionary<string, string> personaBySteamId)
    {
        if (personaBySteamId.TryGetValue(player.SteamId, out var personaName)
            && !string.IsNullOrWhiteSpace(personaName))
        {
            return personaName;
        }

        if (!string.IsNullOrWhiteSpace(player.TelegramUsername))
        {
            return player.TelegramUsername!;
        }

        return "Игрок без публичного ника";
    }

    private static string FormatBetListMessage(
        IReadOnlyList<Player> targets,
        DailyBet? currentBet,
        string? errorLine,
        IReadOnlyDictionary<string, string> displayNames)
    {
        var builder = new System.Text.StringBuilder();

        // The market description belongs to the plain /bet help only, not to error replies.
        if (string.IsNullOrEmpty(errorLine))
        {
            builder.AppendLine(BetDayIntroText);
            builder.AppendLine();
        }
        else
        {
            builder.AppendLine(errorLine);
            builder.AppendLine();
        }

        if (currentBet is not null)
        {
            var targetLabel = displayNames.TryGetValue(currentBet.TargetSteamId, out var name)
                ? name
                : "выбранный игрок";
            builder.AppendLine(
                $"Твоя ставка сейчас: {currentBet.Amount} таблов на {targetLabel} (1 место по «{BettingMarket.CategoryTitle}»).");
            builder.AppendLine();
        }

        if (targets.Count == 0)
        {
            builder.AppendLine("Пока некого выбрать: в приоритетном списке никого нет.");
        }
        else
        {
            builder.AppendLine("Выбери игрока по номеру:");
            for (var i = 0; i < targets.Count; i++)
            {
                builder.AppendLine(FormatPriorityTargetLine(i + 1, targets[i], displayNames));
            }
        }

        builder.AppendLine();
        builder.Append(BetMiniHelpText);
        builder.AppendLine();
        builder.AppendLine(ToteInDevelopmentFooter);
        return builder.ToString();
    }

    private static string FormatPriorityTargetLine(
        int number,
        Player player,
        IReadOnlyDictionary<string, string> displayNames)
    {
        var label = displayNames.TryGetValue(player.SteamId, out var name)
            ? name
            : BuildBetDisplayName(player, displayNames);
        return $"{number}. {label}";
    }

    private static string FormatBetActionReply(
        BetActionResult result,
        IReadOnlyDictionary<string, string> displayNames)
    {
        switch (result.Status)
        {
            case BetActionStatus.Placed:
                return WithToteFooter(
                    $"""
                    Готово! Ты поставил {result.Bet!.Amount} таблов на то, что {FormatTargetLabel(result.Bet.TargetSteamId, result.PriorityTargets, displayNames)} займёт 1 место по «{BettingMarket.CategoryTitle}».
                    Остаток на счёте: {result.Balance} таблов.
                    """);

            case BetActionStatus.Replaced:
                return WithToteFooter(
                    $"""
                    Ставка обновлена: {result.Bet!.Amount} таблов на то, что {FormatTargetLabel(result.Bet.TargetSteamId, result.PriorityTargets, displayNames)} займёт 1 место по «{BettingMarket.CategoryTitle}».
                    Остаток на счёте: {result.Balance} таблов.
                    """);

            case BetActionStatus.Cancelled:
                return WithToteFooter(
                    $"""
                    Ставка отменена. {result.Bet!.Amount} таблов вернулись на счёт.
                    Сейчас на счёте: {result.Balance} таблов.
                    """);

            case BetActionStatus.NeedLink:
                return WithToteFooter(
                    $"""
                    Сначала привяжи Steam:
                        /link <ссылка на профиль Steam>

                    {BetMiniHelpText}
                    """);

            case BetActionStatus.NeedStarter:
                return WithToteFooter(
                    $"""
                    Сначала получи стартовые таблы:
                        /balance

                    {BetMiniHelpText}
                    """);

            case BetActionStatus.WindowClosed:
                return WithToteFooter(
                    $"""
                    Приём ставок уже закрыт (после {ToteEconomy.BetWindowCloseHourMsk}:00 по Москве).
                    Ждём итог игрового дня по «{BettingMarket.CategoryTitle}».

                    {BetMiniHelpText}
                    """);

            case BetActionStatus.NoPriorityTargets:
                return WithToteFooter(
                    $"""
                    Пока некого выбрать: в приоритетном списке никого нет.

                    {BetMiniHelpText}
                    """);

            case BetActionStatus.NothingToCancel:
                return WithToteFooter(
                    $"""
                    У тебя нет активной ставки, которую можно отменить.

                    {FormatTargetsAndHelp(result.PriorityTargets, result.Bet, displayNames)}
                    """);

            case BetActionStatus.InvalidTargetIndex:
                return WithToteFooter(
                    $"""
                    Такого номера в списке нет. Возьми номер из списка ниже.

                    {FormatTargetsAndHelp(result.PriorityTargets, result.Bet, displayNames)}
                    """);

            case BetActionStatus.InvalidAmount:
                return WithToteFooter(
                    $"""
                    Минимальная ставка — {ToteEconomy.MinBetTabs} таблов.

                    {FormatTargetsAndHelp(result.PriorityTargets, result.Bet, displayNames)}
                    """);

            case BetActionStatus.InsufficientBalance:
                return WithToteFooter(
                    $"""
                    Не хватает таблов (сейчас на счёте: {result.Balance}).

                    {FormatTargetsAndHelp(result.PriorityTargets, result.Bet, displayNames)}
                    """);

            default:
                return WithToteFooter(
                    $"""
                    Не удалось обработать ставку.

                    {BetMiniHelpText}
                    """);
        }
    }

    private static string FormatTargetLabel(
        string steamId,
        IReadOnlyList<Player> targets,
        IReadOnlyDictionary<string, string> displayNames)
    {
        if (displayNames.TryGetValue(steamId, out var name))
        {
            return name;
        }

        for (var i = 0; i < targets.Count; i++)
        {
            if (targets[i].SteamId == steamId)
            {
                return BuildBetDisplayName(targets[i], displayNames);
            }
        }

        return "этот игрок";
    }

    private static string FormatTargetsAndHelp(
        IReadOnlyList<Player> targets,
        DailyBet? currentBet,
        IReadOnlyDictionary<string, string> displayNames)
    {
        var builder = new System.Text.StringBuilder();

        if (currentBet is not null)
        {
            var targetLabel = displayNames.TryGetValue(currentBet.TargetSteamId, out var name)
                ? name
                : "выбранный игрок";
            builder.AppendLine(
                $"Твоя ставка сейчас: {currentBet.Amount} таблов на {targetLabel} (1 место по «{BettingMarket.CategoryTitle}»).");
            builder.AppendLine();
        }

        if (targets.Count == 0)
        {
            builder.AppendLine("Пока некого выбрать: в приоритетном списке никого нет.");
        }
        else
        {
            builder.AppendLine("Выбери игрока по номеру:");
            for (var i = 0; i < targets.Count; i++)
            {
                builder.AppendLine(FormatPriorityTargetLine(i + 1, targets[i], displayNames));
            }
        }

        builder.AppendLine();
        builder.Append(BetMiniHelpText);
        return builder.ToString();
    }

    private async Task TryGrantCommandRewardAsync(
        Message message,
        string command,
        string args,
        CancellationToken cancellationToken)
    {
        if (message.From is null)
        {
            return;
        }

        var tabsAmount = CommandRewardPolicy.Resolve(command, args);
        if (tabsAmount <= 0)
        {
            return;
        }

        await _playersService.TryGrantCommandRewardAsync(
            message.From.Id,
            tabsAmount,
            cancellationToken);
    }

    private async Task HandleLinkAsync(
        ITelegramBotClient bot,
        Message message,
        string args,
        CancellationToken cancellationToken)
    {
        if (message.From is null)
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(args))
        {
            await bot.SendMessage(
                message.Chat.Id,
                LinkUsageText,
                linkPreviewOptions: new LinkPreviewOptions { IsDisabled = true },
                cancellationToken: cancellationToken);
            return;
        }

        var resolved = await _steamIdResolve.TryResolveClassicAsync(args, cancellationToken);
        if (!resolved.IsSuccess || resolved.ClassicSteamId is null)
        {
            await bot.SendMessage(
                message.Chat.Id,
                resolved.ErrorMessage ?? "Не удалось разобрать Steam ID из ссылки.",
                linkPreviewOptions: new LinkPreviewOptions { IsDisabled = true },
                cancellationToken: cancellationToken);
            return;
        }

        var classicSteamId = resolved.ClassicSteamId;

        var telegramUsername = message.From.Username is { } username
            ? $"@{username}"
            : null;

        var result = await _playersService.LinkAsync(
            message.From.Id,
            telegramUsername,
            classicSteamId,
            cancellationToken);

        var reply = result.Status switch
        {
            LinkPlayerStatus.Linked =>
                $"Готово. Telegram связан со Steam.\nSteam: <code>{classicSteamId}</code>",
            LinkPlayerStatus.AlreadyLinked =>
                $"Уже связано.\nSteam: <code>{classicSteamId}</code>",
            LinkPlayerStatus.TelegramBoundToOtherSteam =>
                $"Этот Telegram уже привязан к другому Steam:\n<code>{result.Player?.SteamId}</code>",
            LinkPlayerStatus.SteamBoundToOtherTelegram =>
                "Этот Steam уже привязан к другому Telegram-аккаунту.",
            _ => "Не удалось выполнить привязку.",
        };

        await bot.SendMessage(
            message.Chat.Id,
            reply,
            parseMode: ParseMode.Html,
            cancellationToken: cancellationToken);
    }

    private async Task<(bool Allowed, T Result)> TryEditGoldenPoolWithDailyLimitAsync<T>(
        ITelegramBotClient bot,
        Message message,
        Func<T> applyEdit,
        Func<T, bool> editSucceeded,
        CancellationToken cancellationToken)
    {
        if (message.From?.Id is not { } userId)
        {
            return (true, applyEdit());
        }

        T result = default!;
        if (!_editLimiter.TryApplyEdit(userId, () =>
        {
            result = applyEdit();
            return editSucceeded(result);
        }))
        {
            await bot.SendMessage(message.Chat.Id, EditLimitExceededText, cancellationToken: cancellationToken);
            return (false, default!);
        }

        return (true, result);
    }
}
