import { useAffinity } from './hooks/useAffinity'
import { Welcome } from './components/Welcome'
import { Interests } from './components/Interests'
import { Search } from './components/Search'
import { ChatView } from './components/ChatView'
import { Saved } from './components/Saved'
import './App.css'
export default function App() {
  const a = useAffinity()
  const free =
    a.screen === 'home' ||
    a.screen === 'interests' ||
    a.screen === 'saved' ||
    (a.screen === 'chat' && a.chat?.status === 'saved')
  return (
    <div className="shell">
      <header className="topbar">
        <div className="brand-block">
          <div className="brand">
            <span className="brand-mark" aria-hidden="true">
              ✦
            </span>
            <span>
              affinity<span className="brand-dot">.</span>
            </span>
          </div>
          <p className="brand-hint">a little conversation, a new connection</p>
        </div>
        {a.session && (
          <div className="identity">
            <span className={`status-dot ${a.online ? 'online' : ''}`} />
            <span>{a.online ? 'На связи' : 'Подключение…'}</span>
            <strong>{a.session.nickname}</strong>
          </div>
        )}
      </header>
      {a.session && free && (
        <nav aria-label="Разделы">
          <button
            disabled={a.busy}
            className={a.screen === 'home' ? 'nav-active' : ''}
            onClick={() => void a.go('home')}
          >
            Главная
          </button>
          <button
            disabled={a.busy}
            className={a.screen === 'interests' ? 'nav-active' : ''}
            onClick={() => void a.go('interests')}
          >
            Интересы
          </button>
          <button
            disabled={a.busy}
            className={a.screen === 'saved' || a.chat?.status === 'saved' ? 'nav-active' : ''}
            onClick={() => void a.go('saved')}
          >
            Знакомства <span className="count">{a.saved.length}</span>
          </button>
        </nav>
      )}
      <main>
        {(a.error || a.notice) && (
          <div className={`alert ${a.error ? 'error' : ''}`} role={a.error ? 'alert' : 'status'}>
            <span>{a.error || a.notice}</span>
            <button onClick={a.dismiss} aria-label="Закрыть уведомление">
              ×
            </button>
          </div>
        )}
        {a.loading ? (
          <section className="panel">Восстанавливаем сессию…</section>
        ) : !a.session ? (
          <Welcome busy={a.busy} login={a.login} />
        ) : a.screen === 'interests' ? (
          <Interests
            key={a.selected.join(',')}
            catalog={a.catalog}
            selected={a.selected}
            busy={a.busy}
            save={a.choose}
            back={() => void a.go('home')}
          />
        ) : a.screen === 'search' ? (
          <Search
            search={a.search}
            busy={a.busy}
            expand={() => void a.expand()}
            cancel={() => void a.cancel()}
          />
        ) : a.screen === 'saved' ? (
          <Saved
            chats={a.saved}
            busy={a.busy}
            open={(id) => void a.open(id)}
            back={() => void a.go('home')}
          />
        ) : a.screen === 'chat' && a.chat ? (
          <ChatView
            key={a.chat.id}
            chat={a.chat}
            userId={a.session.userId}
            messages={a.messages}
            pending={a.pending}
            declined={a.declined.includes(a.chat.id)}
            busy={a.busy}
            online={a.online}
            send={(text) => a.send(a.chat!.id, text)}
            end={() => void a.end(a.chat!.id)}
            next={() => void a.start(a.chat!.id)}
            back={() => void a.go('saved')}
            propose={() => void a.propose(a.chat!.id)}
            decide={(id, d) => void a.decide(a.chat!.id, id, d)}
            report={(r, id) => a.report(a.chat!.id, r, id)}
          />
        ) : (
          <section className="panel home">
            <span className="eyebrow">СЛУЧАЙНЫЕ ВСТРЕЧИ, НЕСЛУЧАЙНЫЕ СВЯЗИ</span>
            <div className="orbit" aria-hidden="true">
              ✳
            </div>
            <h1>
              Кто сегодня
              <br />
              на твоей волне?
            </h1>
            <p>Один разговор может стать началом чего-то хорошего.</p>
            <div className="tags">
              {a.catalog
                .filter((i) => a.selected.includes(i.id))
                .map((i) => (
                  <span className="tag" key={i.id}>
                    {i.name}
                  </span>
                ))}
            </div>
            <div className="actions">
              <button
                className="primary"
                disabled={a.busy || !a.online || !a.selected.length}
                onClick={() => void a.start()}
              >
                Найти собеседника →
              </button>
              <button disabled={a.busy} onClick={() => void a.go('interests')}>
                {a.selected.length ? 'Изменить интересы' : 'Выбрать интересы'}
              </button>
            </div>
          </section>
        )}
      </main>
      <footer>affinity · общение начинается с общего интереса</footer>
    </div>
  )
}
