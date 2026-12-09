# Sequence Diagram — Отправка сообщения

## Описание

Диаграмма последовательности показывает процесс отправки текстового сообщения в Affinity.

Пользователь отправляет сообщение через REST API. Сервер проверяет анонимную сессию, права доступа к чату и корректность текста.

После успешного сохранения сообщения в PostgreSQL сервер уведомляет участников чата через SignalR.

Сценарий применим как к активным временным чатам, так и к сохранённым перепискам.

## Диаграмма

```mermaid
sequenceDiagram
    autonumber

    actor User as Пользователь
    participant Frontend
    participant API as REST API
    participant Chat as Chat Service
    participant Chats as ChatRepository
    participant Messages as MessageRepository
    participant DB as PostgreSQL
    participant Notifier as ChatNotifier
    participant Hub as SignalR (IHubContext)

    User->>Frontend: Отправляет сообщение
    Frontend->>API: POST /api/chats/{chatId}/messages

    API->>API: Проверка анонимной сессии

    alt Сессия недействительна
        API-->>Frontend: 401 Unauthorized
    else Сессия действительна
        API->>Chat: Создать сообщение
        Chat->>Chat: Проверить текст
        Chat->>Chats: Получить чат по chatId
        Chats->>DB: SELECT chat_sessions
        DB-->>Chats: Чат или null
        Chats-->>Chat: Данные чата
        Chat->>Chat: Проверить участника и статус

        alt Некорректный текст
            Chat-->>API: Ошибка валидации
            API-->>Frontend: 400 Bad Request
        else Чат недоступен
            Chat-->>API: Ошибка доступа
            API-->>Frontend: 404 Not Found
        else Чат завершён
            Chat-->>API: Недопустимое состояние
            API-->>Frontend: 409 Conflict
        else Отправка разрешена
            Chat->>Messages: Add(message)
            Messages->>DB: INSERT messages
            DB-->>Messages: Сообщение сохранено
            Messages-->>Chat: Message

            Chat->>Notifier: MessageCreatedAsync
            Notifier->>Hub: Отправить в группы участников
            Hub-->>Frontend: MessageCreated(chatId, messageId)

            Chat-->>API: Созданное сообщение
            API-->>Frontend: 201 Created + Message
            Frontend-->>User: Показать сообщение
        end
    end
```

## Пояснения

### Участники

- **Пользователь** — отправляет текстовое сообщение.
- **Frontend** — React-приложение, формирующее HTTP-запрос.
- **REST API** — принимает запрос и проверяет анонимную сессию.
- **Chat Service** — проверяет бизнес-правила отправки сообщения.
- **ChatRepository** — загружает чат для проверки доступа и состояния.
- **MessageRepository** — сохраняет сообщение через слой Data Access.
- **PostgreSQL** — хранит чаты и сообщения.
- **ChatNotifier** — отправляет уведомление через `IHubContext<ChatHub>` после записи в БД.
- **SignalR** — доставляет событие в персональные группы участников.

### Последовательность действий

1. Пользователь вводит текст и нажимает кнопку отправки.
2. Frontend отправляет `POST /api/chats/{chatId}/messages`.
3. REST API проверяет анонимную сессию по HttpOnly cookie.
4. Chat Service проверяет, что пользователь является участником чата и чат допускает отправку сообщений.
5. Проверяется исходная длина текста (до 2000 Unicode code points), отклоняются пустые и пробельные сообщения, затем удаляются крайние пробелы.
6. Chat Service получает чат через ChatRepository, а MessageRepository сохраняет сообщение в PostgreSQL.
7. После успешной записи сервер инициирует событие `MessageCreated` через SignalR.
8. REST API возвращает `201 Created` с данными сообщения.
9. Frontend отображает отправленное сообщение.

### Обработка ошибок

- `400 Bad Request` — сообщение пустое или нарушает ограничение длины.
- `401 Unauthorized` — отсутствует действительная анонимная сессия.
- `404 Not Found` — чат не существует или недоступен пользователю.
- `409 Conflict` — отправка запрещена из-за текущего состояния чата.
- `500 Internal Server Error` — внутренняя ошибка сервера, например сбой сохранения.

### Гарантии

- Сообщение сохраняется до подтверждения успешной отправки.
- Только участники чата могут отправлять сообщения.
- Сообщения завершённых чатов не принимаются.
- SignalR используется для уведомлений, а не для создания сообщений.
- После переподключения Frontend получает актуальную историю через REST API.
