
-- Affinity: физическая схема базы данных
-- СУБД: PostgreSQL 18
-- Назначение: хранение пользователей, интересов,
-- чатов, сообщений, запросов сохранения и жалоб.

BEGIN;

-- 1. Анонимные пользователи


CREATE TABLE users (
                       id UUID PRIMARY KEY DEFAULT gen_random_uuid(),
                       nickname VARCHAR(24) NOT NULL,
                       created_at TIMESTAMPTZ NOT NULL DEFAULT now(),

                       CONSTRAINT users_nickname_format_check
                           CHECK (nickname ~ '^[A-Za-zА-Яа-яЁё0-9_]{3,24}$')
    );

-- Уникальность nickname без учёта регистра.
CREATE UNIQUE INDEX idx_users_nickname_lower
    ON users (lower(nickname));


-- 2. Анонимные сессии
-- Хранится только хеш секретного токена.
-- Срок жизни сессии определяется приложением (30 дней).

CREATE TABLE anonymous_sessions (
                                    id UUID PRIMARY KEY DEFAULT gen_random_uuid(),
                                    user_id UUID NOT NULL REFERENCES users(id),
                                    token_hash TEXT NOT NULL UNIQUE,
                                    expires_at TIMESTAMPTZ NOT NULL,
                                    created_at TIMESTAMPTZ NOT NULL DEFAULT now(),

                                    CONSTRAINT session_expiration_check
                                        CHECK (expires_at > created_at)
);


-- 3. Фиксированный каталог интересов

CREATE TABLE interests (
                           id INTEGER PRIMARY KEY,
                           name VARCHAR(60) NOT NULL UNIQUE,

                           CONSTRAINT interest_id_check
                               CHECK (id BETWEEN 1 AND 15)
);


-- 4. Выбранные интересы пользователя
-- Составной PK запрещает дублирование одного интереса.
-- Ограничение 1–5 интересов проверяется в приложении.

CREATE TABLE user_interests (
                                user_id UUID NOT NULL REFERENCES users(id),
                                interest_id INTEGER NOT NULL REFERENCES interests(id),

                                PRIMARY KEY (user_id, interest_id)
);


-- 5. Чат-сессии
-- Каждый чат соединяет ровно двух разных пользователей.
-- ended означает завершённый временный чат
-- или удалённое сохранённое знакомство.

CREATE TABLE chat_sessions (
                               id UUID PRIMARY KEY DEFAULT gen_random_uuid(),

                               user_one_id UUID NOT NULL REFERENCES users(id),
                               user_two_id UUID NOT NULL REFERENCES users(id),

                               status VARCHAR(10) NOT NULL DEFAULT 'active',
                               started_at TIMESTAMPTZ NOT NULL DEFAULT now(),
                               ended_at TIMESTAMPTZ,

                               CONSTRAINT different_chat_users
                                   CHECK (user_one_id <> user_two_id),

                               CONSTRAINT chat_status_check
                                   CHECK (status IN ('active', 'saved', 'ended')),

                               CONSTRAINT chat_end_time_check
                                   CHECK (
                                       (status = 'ended' AND ended_at IS NOT NULL)
                                           OR
                                       (status <> 'ended' AND ended_at IS NULL)
                                       ),

                               CONSTRAINT chat_time_order_check
                                   CHECK (ended_at IS NULL OR ended_at >= started_at)
);


-- 6. Сообщения
-- Длина исходного текста (включая пробелы) проверяется приложением
-- до trim по Unicode code points; БД проверяет уже сохранённое тело.
-- Автор должен быть участником чата.
-- Эта проверка выполняется в Chat Service.
-- Сообщения завершённых временных чатов удаляются,
-- если нет оснований для сохранения.

CREATE TABLE messages (
                          id UUID PRIMARY KEY DEFAULT gen_random_uuid(),

                          chat_id UUID NOT NULL REFERENCES chat_sessions(id),
                          sender_id UUID NOT NULL REFERENCES users(id),

                          body TEXT NOT NULL,
                          sent_at TIMESTAMPTZ NOT NULL DEFAULT now(),

                          CONSTRAINT message_length_check
                              CHECK (
                                  char_length(btrim(body)) BETWEEN 1 AND 2000
                                  )
);


-- 7. Предложения сохранить знакомство
-- Одно предложение на один временный чат.

CREATE TABLE save_requests (
                               id UUID PRIMARY KEY DEFAULT gen_random_uuid(),

                               chat_id UUID NOT NULL UNIQUE
                                   REFERENCES chat_sessions(id),

                               initiated_by_id UUID NOT NULL REFERENCES users(id),

                               status VARCHAR(10) NOT NULL DEFAULT 'pending',
                               created_at TIMESTAMPTZ NOT NULL DEFAULT now(),

                               CONSTRAINT save_request_status_check
                                   CHECK (
                                       status IN (
                                                  'pending',
                                                  'accepted',
                                                  'declined',
                                                  'cancelled'
                                           )
                                       )
);


-- 8. Жалобы
-- Уникальность жалобы на один временный чат проверяет Report Service
-- атомарно вместе с созданием. Частичный уникальный индекс по
-- message_id IS NULL здесь неверен из-за ON DELETE SET NULL.
-- message_id может отсутствовать для жалобы
-- на собеседника во временном чате.
-- При удалении исходного сообщения ссылка очищается,
-- но метаданные жалобы сохраняются.

CREATE TABLE reports (
                         id UUID PRIMARY KEY DEFAULT gen_random_uuid(),

                         chat_id UUID NOT NULL REFERENCES chat_sessions(id),
                         reporter_id UUID NOT NULL REFERENCES users(id),

                         message_id UUID REFERENCES messages(id)
                                          ON DELETE SET NULL,

                         reason VARCHAR(30) NOT NULL,
                         status VARCHAR(10) NOT NULL DEFAULT 'pending',

                         created_at TIMESTAMPTZ NOT NULL DEFAULT now(),
                         reviewed_at TIMESTAMPTZ,

                         CONSTRAINT report_reason_check
                             CHECK (
                                 reason IN (
                                            'insults',
                                            'spam',
                                            'inappropriate_content',
                                            'other'
                                     )
                                 ),

                         CONSTRAINT report_status_check
                             CHECK (
                                 status IN ('pending', 'resolved', 'rejected')
                                 ),

                         CONSTRAINT report_review_time_check
                             CHECK (
                                 (status = 'pending' AND reviewed_at IS NULL)
                                     OR
                                 (status <> 'pending' AND reviewed_at IS NOT NULL)
                                 ),

                         CONSTRAINT report_time_order_check
                             CHECK (
                                 reviewed_at IS NULL
                                     OR reviewed_at >= created_at
                                 )
);


-- 9. Материалы жалоб
-- Хранят копии сообщений независимо от исходной истории.
-- original_message_id не является FK, поскольку исходное
-- сообщение может быть удалено.

CREATE TABLE report_evidence (
                                 id UUID PRIMARY KEY DEFAULT gen_random_uuid(),

                                 report_id UUID NOT NULL REFERENCES reports(id),
                                 original_message_id UUID NOT NULL,
                                 sender_id UUID NOT NULL REFERENCES users(id),

                                 body TEXT NOT NULL,
                                 sent_at TIMESTAMPTZ NOT NULL,

                                 CONSTRAINT unique_report_evidence
                                     UNIQUE (report_id, original_message_id)
);


-- Индексы для частых запросов

-- Поиск сессий пользователя и очистка истёкших сессий
CREATE INDEX idx_sessions_user
    ON anonymous_sessions(user_id);

CREATE INDEX idx_sessions_expiration
    ON anonymous_sessions(expires_at);

-- Получение чатов пользователя
CREATE INDEX idx_chats_user_one
    ON chat_sessions(user_one_id);

CREATE INDEX idx_chats_user_two
    ON chat_sessions(user_two_id);

-- Загрузка истории в хронологическом порядке
CREATE INDEX idx_messages_chat_time
    ON messages(chat_id, sent_at, id);

-- Получение жалоб по чату и для модерации
CREATE INDEX idx_reports_chat
    ON reports(chat_id);

CREATE INDEX idx_reports_status
    ON reports(status, created_at);

-- Получение материалов конкретной жалобы
CREATE INDEX idx_evidence_report
    ON report_evidence(report_id);


-- Заполнение фиксированного справочника интересов

INSERT INTO interests (id, name) VALUES
                                     (1, 'Музыка'),
                                     (2, 'Кино'),
                                     (3, 'Сериалы'),
                                     (4, 'Книги'),
                                     (5, 'Видеоигры'),
                                     (6, 'Программирование'),
                                     (7, 'Технологии'),
                                     (8, 'Спорт'),
                                     (9, 'Путешествия'),
                                     (10, 'Искусство'),
                                     (11, 'Психология'),
                                     (12, 'Наука'),
                                     (13, 'Мода'),
                                     (14, 'Кулинария'),
                                     (15, 'Изучение языков');

COMMIT;
