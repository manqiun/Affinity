using ChatApi.Data.Entities;

namespace ChatApi.Data.Repositories;

public interface IMessageRepository
{
    Task<List<Message>> GetByChatIdAsync(Guid chatId);

    Task<Message> CreateAsync(Message message);
}