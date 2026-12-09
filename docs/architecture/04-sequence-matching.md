# Sequence Diagram — Подбор собеседников

```mermaid
sequenceDiagram
    actor A as Пользователь A
    participant UI as Frontend A
    participant API as REST API
    participant Match as MatchingService
    participant State as MatchQueue / PresenceService
    participant Repo as Репозитории
    participant DB as PostgreSQL
    participant Notify as ChatNotifier
    participant B as Frontend B
    A->>UI: Найти собеседника
    UI->>API: POST /api/match-searches
    API->>API: Проверка cookie
    API->>Match: StartAsync
    Match->>State: Gate.WaitAsync / IsOnline
    Match->>Repo: Интересы и активный чат
    Repo->>DB: SELECT
    Match->>State: Добавить заявку / выбрать кандидата
    alt Кандидат найден
        Match->>Repo: CreateAsync
        Repo->>DB: INSERT chat_sessions
        Match->>State: Удалить обе заявки
        Match->>Notify: MatchFoundAsync
        Notify-->>UI: MatchFound(chatId)
        Notify-->>B: MatchFound(chatId)
    else Нет кандидата
        Note over Match,State: Заявка остаётся в памяти
    end
    Match->>State: Gate.Release
    Match-->>API: MatchSearchInfo
    API-->>UI: 201 Created
    UI->>API: GET /api/chats/active
    UI->>API: GET /api/match-searches/current
```

Подбор использует максимальное пересечение интересов, затем время ожидания. При равенстве применяется дополнительное стабильное сравнение ID. Без общих интересов оба участника должны разрешить расширение после 30 секунд. Ответ 201 может прийти после MatchFound; клиент сверяет активный чат и текущую заявку. Очередь и блокировка находятся в памяти одного сервера. При отключении последнего соединения заявка удаляется. При перезапуске очередь теряется, а оставшиеся временные чаты завершаются.
