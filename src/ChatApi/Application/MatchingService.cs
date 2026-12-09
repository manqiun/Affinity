using ChatApi.Application.Models;
using ChatApi.Data.Models;
using ChatApi.Data.Repositories;

namespace ChatApi.Application;

public sealed class MatchingService
{
    private readonly MatchQueue _queue;
    private readonly IInterestRepository _interests;
    private readonly IChatRepository _chats;
    private readonly ChatNotifier _notifier;
    private readonly ChatService _chatService;
    private readonly PresenceService _presence;

    public MatchingService(
        MatchQueue queue,
        IInterestRepository interests,
        IChatRepository chats,
        ChatNotifier notifier,
        ChatService chatService,
        PresenceService presence)
    {
        _queue = queue;
        _interests = interests;
        _chats = chats;
        _notifier = notifier;
        _chatService = chatService;
        _presence = presence;
    }

    public async Task<MatchSearchInfo> StartAsync(
        Guid userId,
        Guid? nextChatId = null)
    {
        await _queue.Gate.WaitAsync();

        try
        {
            if (!_presence.IsOnline(userId))
            {
                throw new InvalidOperationException(
                    "Для запуска поиска необходимо подключиться к SignalR.");
            }

            if (_queue.Entries.ContainsKey(userId))
            {
                throw new InvalidOperationException(
                    "Поиск уже запущен.");
            }

            List<int> interestIds =
                await _interests.GetUserInterestIdsAsync(
                    userId);

            if (interestIds.Count < 1 ||
                interestIds.Count > 5)
            {
                throw new InvalidOperationException(
                    "Сначала необходимо выбрать интересы.");
            }

            ActiveChatInfo? activeChat =
                await _chats.GetActiveForUserAsync(userId);

            if (nextChatId is not null)
            {
                if (activeChat is null ||
                    activeChat.Id != nextChatId.Value)
                {
                    throw new InvalidOperationException(
                        "Указанный чат не является текущим.");
                }

                await _chatService.EndChatCoreAsync(
                    userId,
                    nextChatId.Value);
            }
            else if (activeChat is not null)
            {
                throw new InvalidOperationException(
                    "У пользователя уже есть активный чат.");
            }

            MatchSearchEntry entry = new MatchSearchEntry(
                userId,
                Guid.NewGuid(),
                interestIds,
                DateTime.UtcNow,
                false);

            _queue.Entries.Add(userId, entry);

            try
            {
                await TryMatchAsync(entry);
            }
            catch
            {
                _queue.Entries.Remove(userId);
                throw;
            }

            return ToInfo(entry);
        }
        finally
        {
            _queue.Gate.Release();
        }
    }

    public async Task<MatchSearchInfo?> GetCurrentAsync(
        Guid userId)
    {
        await _queue.Gate.WaitAsync();

        try
        {
            return _queue.Entries.TryGetValue(
                userId, out MatchSearchEntry? entry)
                ? ToInfo(entry)
                : null;
        }
        finally
        {
            _queue.Gate.Release();
        }
    }

    public async Task<MatchSearchInfo> ExpandAsync(
        Guid userId)
    {
        await _queue.Gate.WaitAsync();

        try
        {
            if (!_presence.IsOnline(userId))
            {
                throw new InvalidOperationException(
                    "Для расширения поиска необходимо подключиться к SignalR.");
            }

            if (!_queue.Entries.TryGetValue(
                userId, out MatchSearchEntry? entry))
            {
                throw new KeyNotFoundException(
                    "Активный поиск не найден.");
            }

            if (DateTime.UtcNow < entry.CanExpandAt)
            {
                throw new InvalidOperationException(
                    "Расширение доступно через 30 секунд.");
            }

            MatchSearchEntry updated = entry with
            {
                Expanded = true,
            };

            _queue.Entries[userId] = updated;

            try
            {
                await TryMatchAsync(updated);
            }
            catch
            {
                _queue.Entries[userId] = entry;
                throw;
            }

            return ToInfo(updated);
        }
        finally
        {
            _queue.Gate.Release();
        }
    }

    public async Task<bool> CancelAsync(Guid userId)
    {
        await _queue.Gate.WaitAsync();

        try
        {
            return _queue.Entries.Remove(userId);
        }
        finally
        {
            _queue.Gate.Release();
        }
    }

    private async Task TryMatchAsync(
        MatchSearchEntry current)
    {
        var candidates = _queue.Entries.Values
            .Where(other =>
                other.UserId != current.UserId)
            .Select(other => new
            {
                Entry = other,

                Score = current.InterestIds
                    .Intersect(other.InterestIds)
                    .Count(),
            })
            .Where(candidate =>
                candidate.Score > 0 ||
                (current.Expanded &&
                 candidate.Entry.Expanded))
            .OrderByDescending(candidate =>
                candidate.Score)
            .ThenBy(candidate =>
                candidate.Entry.StartedAt)
            .ThenBy(candidate =>
                candidate.Entry.Id)
            .ToList();

        foreach (var candidate in candidates)
        {
            MatchSearchEntry other = candidate.Entry;
            if (!_presence.IsOnline(other.UserId))
            {
                _queue.Entries.Remove(other.UserId);
                continue;
            }

            if (await _chats.GetActiveForUserAsync(
                other.UserId) is not null)
            {
                _queue.Entries.Remove(other.UserId);
                continue;
            }

            Guid chatId = await _chats.CreateAsync(
                current.UserId,
                other.UserId);

            _queue.Entries.Remove(current.UserId);
            _queue.Entries.Remove(other.UserId);

            await _notifier.MatchFoundAsync(
                current.UserId,
                other.UserId,
                chatId);

            return;
        }
    }

    private static MatchSearchInfo ToInfo(
        MatchSearchEntry entry)
    {
        return new MatchSearchInfo(
            entry.Id,
            "searching",
            entry.Expanded,
            entry.StartedAt,
            entry.CanExpandAt);
    }
}