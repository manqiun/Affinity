# Sequence Diagram — Получение сообщения

## Описание

Диаграмма последовательности показывает процесс получения нового сообщения участником чата Affinity.

После сохранения сообщения в PostgreSQL сервер отправляет событие `MessageCreated` через SignalR.

Событие содержит идентификаторы чата и сообщения, но не сам текст. Получив уведомление, клиент запрашивает актуальную историю переписки через REST API.

Сценарий применим к активным временным и сохранённым чатам.

## Диаграмма

```mermaid
sequenceDiagram
    autonumber

    participant Chat as Chat Service
    participant Notifier as ChatNotifier
    participant Hub as SignalR (IHubContext)
    participant Frontend as Frontend получателя
    participant API as REST API
    participant Chats as ChatRepository
    participant Messages as MessageRepository
    participant DB as PostgreSQL
    actor User as Получатель

    Chat->>Notifier: MessageCreatedAsync
    Notifier->>Hub: Отправить в группы участников
    Hub-->>Frontend: MessageCreated(chatId, messageId)

    Frontend->>API: GET /api/chats/{chatId}/messages
    API->>API: Проверить анонимную сессию

    alt Сессия недействительна
        API-->>Frontend: 401 Unauthorized
        Frontend-->>User: Показать ошибку доступа
    else Сессия действительна
        API->>Chat: Получить сообщения
        Chat->>Chats: Получить чат по chatId
        Chats->>DB: SELECT chat_sessions
        DB-->>Chats: Чат или null
        Chats-->>Chat: Данные чата
        Chat->>Chat: Проверить участника и статус

        alt Чат недоступен
            Chat-->>API: Ресурс недоступен
            API-->>Frontend: 404 Not Found
            Frontend-->>User: Показать ошибку доступа
        else Доступ разрешён
            Chat->>Messages: GetByChatId(chatId)
            Messages->>DB: SELECT messages
            DB-->>Messages: История сообщений
            Messages-->>Chat: История сообщений
            Chat-->>API: Список сообщений
            API-->>Frontend: 200 OK + MessageList
            Frontend->>Frontend: Обновить историю без дубликатов
            Frontend-->>User: Показать новое сообщение
        end
    end

    opt Восстановление соединения
        Frontend->>API: GET /api/chats/{chatId}/messages
        API-->>Frontend: Актуальная история
        Frontend->>Frontend: Синхронизировать сообщения
    end
```

## Пояснения

### Участники

- **Chat Service** — инициирует уведомление после успешного сохранения сообщения.
- **SignalR Hub** — доставляет событие подключённым участникам чата.
- **Frontend получателя** — обрабатывает уведомление и обновляет переписку.
- **REST API** — принимает запрос на получение истории.
- **ChatRepository** — загружает чат для проверки прав доступа.
- **MessageRepository** — загружает историю сообщений через слой Data Access.
- **PostgreSQL** — хранит чаты и сообщения.
- **Получатель** — пользователь, которому отображается сообщение.

### Последовательность действий

1. Chat Service инициирует событие `MessageCreated` после успешной записи сообщения в PostgreSQL.
2. SignalR Hub доставляет событие получателю.
3. Frontend получает `chatId` и `messageId`.
4. Frontend отправляет `GET /api/chats/{chatId}/messages`.
5. REST API проверяет анонимную сессию пользователя.
6. Chat Service проверяет, что пользователь является участником доступного чата.
7. Chat Service обращается к ChatRepository для проверки доступа и к MessageRepository для загрузки сообщений из PostgreSQL.
8. REST API возвращает `200 OK` со списком сообщений.
9. Frontend обновляет переписку и отображает новое сообщение.

### Обработка ошибок

- `401 Unauthorized` — анонимная сессия недействительна.
- `404 Not Found` — чат не существует или недоступен пользователю.
- `500 Internal Server Error` — произошла ошибка при получении сообщений.

### Восстановление после отключения

SignalR не гарантирует получение событий во время отсутствия соединения. Клиент дополнительно сверяет состояние через REST каждые 5 секунд.

После восстановления подключения Frontend запрашивает актуальную историю через REST API и синхронизирует отображаемые сообщения.

Для предотвращения дублирования сообщения сравниваются по уникальному `messageId`.

Если временный чат завершился во время отключения, его история больше не предоставляется участникам.

### Гарантии

- Событие `MessageCreated` отправляется после сохранения сообщения.
- SignalR передаёт идентификаторы, а не содержимое сообщения.
- Содержимое загружается через REST API.
- Доступ к истории имеют только участники доступного чата.
- История сохранённых чатов доступна после повторного подключения.
