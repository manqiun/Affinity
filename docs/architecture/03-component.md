# C4 Component — Affinity Backend

## Описание

Диаграмма показывает компоненты реализованного модульного монолита. Группы сервисов на диаграмме обозначают ответственность, а не отдельные процессы.

```mermaid
C4Component
  title Affinity Backend — компоненты
  Container(frontend, "Frontend", "React, TypeScript", "Чат и /admin")
  ContainerDb(db, "Database", "PostgreSQL 18", "Хранение данных")
  Container_Boundary(backend, "Backend / ASP.NET Core") {
    Component(api, "REST API", "Minimal API", "HTTP и проверка доступа")
    Component(hub, "ChatHub", "SignalR", "Персональные группы")
    Component(identity, "Identity and Interests", "C#", "SessionService, UserService, InterestService")
    Component(matching, "MatchingService", "C#", "Подбор собеседников")
    Component(chat, "Chat Services", "C#", "ChatService, ActiveChatService")
    Component(save, "SaveRequestService", "C#", "Взаимное согласие")
    Component(report, "ReportService", "C#", "Жалобы и решения")
    Component(admin, "AdminAuthorizationService", "C#", "Проверка ключа")
    Component(state, "Runtime State", "Singleton", "MatchQueue, PresenceService")
    Component(cleanup, "Cleanup Services", "C#", "DisconnectCleanupService, StartupCleanupService")
    Component(notifier, "ChatNotifier", "IHubContext", "Публикация уведомлений")
    Component(data, "Data Access", "EF Core", "Репозитории и AffinityDbContext")
  }
  Rel(frontend, api, "REST")
  Rel(frontend, hub, "SignalR")
  Rel(api, identity, "Сессии и интересы")
  Rel(api, matching, "Поиск")
  Rel(api, chat, "Чаты и сообщения")
  Rel(api, save, "Сохранение")
  Rel(api, report, "Жалобы")
  Rel(api, admin, "Проверка ключа")
  Rel(hub, identity, "Проверка cookie")
  Rel(hub, state, "Подключения и очередь")
  Rel(identity, state, "Проверка возможности изменения интересов")
  Rel(matching, state, "Очередь и синхронизация")
  Rel(matching, chat, "Следующий собеседник")
  Rel(cleanup, state, "Отключения")
  Rel(cleanup, chat, "Завершение чатов")
  Rel(chat, state, "Блокировка")
  Rel(save, state, "Блокировка")
  Rel(report, state, "Блокировка")
  Rel(identity, data, "Репозитории")
  Rel(matching, data, "Интересы и чаты")
  Rel(chat, data, "Чаты и сообщения")
  Rel(save, data, "Запросы сохранения")
  Rel(report, data, "Жалобы и доказательства")
  Rel(cleanup, data, "Поиск активных чатов")
  Rel(matching, notifier, "MatchFound")
  Rel(chat, notifier, "MessageCreated / ChatEnded")
  Rel(save, notifier, "SaveRequestCreated / Updated / ChatSaved")
  Rel(notifier, hub, "IHubContext, группы")
  Rel(data, db, "Npgsql")
  UpdateLayoutConfig($c4ShapeInRow="3", $c4BoundaryInRow="1")
```

## Ответственность компонентов

- **Presentation:** `Program.cs` содержит маршруты Minimal API, преобразование результатов в HTTP-ответы и проверку сессии или ключа. `ChatHub` проверяет cookie и регистрирует соединение в персональной группе.
- **Application:** `SessionService` управляет сессиями; `InterestService` — интересами; `MatchingService` — подбором; `ChatService` — сообщениями и завершением; `ActiveChatService` — чтением активного чата; `SaveRequestService` — взаимным сохранением; `ReportService` — жалобами; `AdminAuthorizationService` — проверкой ключа.
- **Runtime State:** `MatchQueue` содержит очередь и `SemaphoreSlim Gate`. `PresenceService` отслеживает соединения по пользователям. Состояние ограничено одним экземпляром Backend.
- **Cleanup:** `DisconnectCleanupService` проверяет отключения каждую секунду; по истечении 15 секунд завершает временный чат. `StartupCleanupService` завершает оставшиеся активные чаты перед приёмом запросов.
- **ChatNotifier:** отправляет события в группы обоих участников после записи в БД. Ошибка доставки не откатывает сохранённые данные.
- **Data Access:** интерфейсы и реализации репозиториев для пользователей, сессий, интересов, чатов, сообщений, сохранений и жалоб. `AffinityDbContext` отображает таблицы PostgreSQL; операции над несколькими связанными сущностями используют транзакции.

## Frontend

`App.tsx` и компоненты экранов используют `useAffinity.ts` для состояния и синхронизации, `services/api.ts` для REST и `services/signalr.ts` для подключения. `main.tsx` выбирает `AdminPanel` для `/admin`; панель использует `adminApi.ts` и не открывает SignalR-соединение. Подробнее: [дополнительная фича](../features/001-admin-panel.md).
