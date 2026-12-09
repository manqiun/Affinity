# C4 Code — Affinity Chat Service

Диаграмма классов показывает реализованный компонент чатов и его основные зависимости. Асинхронные контракты приведены без части технических деталей и конструкторов.

```mermaid
classDiagram
    direction LR
    class ChatService {
        +SendMessageAsync(userId, chatId, text) Task~MessageResponse~
        +GetMessagesAsync(userId, chatId) Task~List~
        +EndChatAsync(userId, chatId) Task
        ~EndChatCoreAsync(userId, chatId) Task
    }
    class ActiveChatService {
        +GetActiveForUserAsync(userId) Task~ActiveChatInfo~
    }
    class IChatRepository {
        <<interface>>
        +GetByIdAsync(chatId) Task~ChatSession~
        +GetActiveForUserAsync(userId) Task~ActiveChatInfo~
        +CreateAsync(userOneId, userTwoId) Task~Guid~
        +EndAsync(chatId) Task
        +GetSavedForUserAsync(userId) Task~List~
        +GetAvailableChatAsync(userId, chatId) Task~ActiveChatInfo~
        +GetAllActiveAsync() Task~List~
    }
    class IMessageRepository {
        <<interface>>
        +GetByChatIdAsync(chatId) Task~List~
        +CreateAsync(message) Task~Message~
    }
    class ISaveRequestRepository {
        <<interface>>
        +GetByChatIdAsync(chatId) Task~SaveRequest~
        +CreateAsync(request) Task
        +SetDecisionAsync(request, decision) Task
    }
    class ChatRepository
    class MessageRepository
    class SaveRequestRepository
    class AffinityDbContext
    class MatchQueue {
        ~SemaphoreSlim Gate
    }
    class ChatNotifier {
        +MessageCreatedAsync(userOneId, userTwoId, chatId, messageId) Task
        +ChatEndedAsync(userOneId, userTwoId, chatId) Task
        +SaveRequestUpdatedAsync(userOneId, userTwoId, chatId, requestId, status) Task
    }
    class ChatSession {
        +Guid Id
        +Guid UserOneId
        +Guid UserTwoId
        +string Status
        +DateTime StartedAt
        +DateTime? EndedAt
    }
    class Message {
        +Guid Id
        +Guid ChatId
        +Guid SenderId
        +string Body
        +DateTime SentAt
    }
    class SaveRequest
    ActiveChatService ..> IChatRepository
    ChatService ..> IChatRepository
    ChatService ..> IMessageRepository
    ChatService ..> ISaveRequestRepository
    ChatService ..> MatchQueue
    ChatService ..> ChatNotifier
    IChatRepository <|.. ChatRepository
    IMessageRepository <|.. MessageRepository
    ISaveRequestRepository <|.. SaveRequestRepository
    ChatRepository --> AffinityDbContext
    MessageRepository --> AffinityDbContext
    SaveRequestRepository --> AffinityDbContext
    IChatRepository ..> ChatSession
    IMessageRepository ..> Message
    ISaveRequestRepository ..> SaveRequest
    ChatSession "1" --> "0..*" Message : chat_id
    ChatSession "1" --> "0..1" SaveRequest : chat_id
```

## Пояснения

`ChatService` проверяет участника, состояние чата и текст сообщения, сохраняет сообщение через репозиторий и публикует уведомление. `EndChatAsync` захватывает общую блокировку; внутренний `EndChatCoreAsync` вызывается операциями, которые уже владеют блокировкой (например, следующий собеседник). `ChatRepository.EndAsync` транзакционно закрывает чат, отменяет ожидающие предложения и удаляет сообщения при отсутствии открытых жалоб.

Репозитории скрывают EF Core от бизнес-сервисов. `ChatNotifier` использует `IHubContext<ChatHub>`, отдельного интерфейса IChatEventPublisher в реализации нет. `ActiveChatInfo` — проекция для чтения метаданных активных и сохранённых чатов. Связи сущностей показаны по внешним ключам, не как обязательные навигационные свойства C#.

Сопоставление текста сообщения: **REST JSON `text` → DTO `Text` → сущность `Message.Body` → PostgreSQL `messages.body`**. Ответ API преобразует `Body` обратно в `text`.
