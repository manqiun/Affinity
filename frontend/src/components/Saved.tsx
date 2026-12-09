import type { Chat } from '../types'
export function Saved({
  chats,
  busy,
  open,
  back,
}: {
  chats: Chat[]
  busy: boolean
  open: (_id: string) => void
  back: () => void
}) {
  return (
    <section className="panel">
      <span className="eyebrow">ТВОИ ЛЮДИ</span>
      <h1>Сохранённые знакомства</h1>
      <p>Разговоры, к которым хочется возвращаться.</p>
      {chats.length ? (
        <div className="saved-list">
          {chats.map((c) => (
            <button className="saved-row" key={c.id} disabled={busy} onClick={() => open(c.id)}>
              <span className="avatar">{c.peerNickname[0]?.toUpperCase()}</span>
              <span className="grow">
                {c.peerNickname}
                <small>Знакомство от {new Date(c.startedAt).toLocaleDateString('ru-RU')}</small>
              </span>
              <span>→</span>
            </button>
          ))}
        </div>
      ) : (
        <div className="empty">
          Пока нет сохранённых знакомств.
          <br />В новом разговоре предложи сохранить знакомство.
        </div>
      )}
      <button disabled={busy} onClick={back}>
        ← На главную
      </button>
    </section>
  )
}
