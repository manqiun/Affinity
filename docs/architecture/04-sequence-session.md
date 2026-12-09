
# Создание и продление анонимной сессии

Диаграмма описывает идентификацию пользователя
без регистрации с использованием nickname,
HttpOnly cookie и PostgreSQL.

## Диаграмма последовательности

```mermaid
sequenceDiagram
  autonumber
  actor User as Пользователь
  participant API as REST API
  participant Service as SessionService
  participant Repo as AnonymousSessionRepository
  participant Users as UserRepository
  participant DB as PostgreSQL

  User->>API: POST /api/sessions (cookie, необязательный JSON)
  opt Cookie передана
    API->>Service: RenewAsync(token)
    Service->>Service: SHA-256(token)
    Service->>Repo: GetByTokenHashAsync(hash)
    Repo->>DB: SELECT anonymous_sessions
    DB-->>Repo: Сессия или null
    Repo-->>Service: Сессия или null
    opt Сессия существует и не истекла
      Service->>Users: GetByIdAsync(userId)
      Users->>DB: SELECT users
      DB-->>Users: Пользователь или null
      Users-->>Service: Пользователь или null
      opt Пользователь существует
        Service->>Repo: RenewAsync(session, expiresAt)
        Repo->>DB: UPDATE anonymous_sessions
        DB-->>Repo: Сохранено
        Service-->>API: SessionResult
        API-->>User: 200 OK + Set-Cookie
      end
    end
  end

  opt Нет действительной сессии
    alt Nickname отсутствует или неверный
      API-->>User: 400 Bad Request
    else Nickname корректен
      API->>Service: CreateAsync(nickname)
      Service->>Service: Проверить формат, сгенерировать токен и SHA-256
      Service->>Repo: CreateWithSessionAsync(nickname, hash, expiresAt)
      Repo->>DB: INSERT users + anonymous_sessions (одна транзакция)
      alt Nickname свободен
        DB-->>Repo: User
        Repo-->>Service: User
        Service-->>API: SessionResult
        API-->>User: 201 Created + Set-Cookie
      else Nickname занят
        DB-->>Repo: Нарушение уникальности
        Repo-->>Service: DbUpdateException
        Service-->>API: NicknameTakenException
        API-->>User: 409 Conflict
      end
    end
  end
```

## Правила

- Пользователь вводит nickname при первом посещении.
- Nickname уникален без учёта регистра.
- Сервер генерирует случайный секретный токен.
- В PostgreSQL сохраняется только SHA-256-хеш токена.
- Пользователь и сессия создаются атомарно.
- Срок действия сессии составляет 30 дней.
- При повторном запросе с действительной cookie
  сессия продлевается.
- Исходный токен не возвращается в JSON.
- При занятом nickname сервер возвращает 409 Conflict.

## Связь с архитектурой

REST API относится к Presentation Layer.

SessionService относится к Application Layer.

AnonymousSessionRepository, UserRepository и AffinityDbContext
относятся к Data Access Layer.

PostgreSQL является отдельным контейнером хранения данных.
