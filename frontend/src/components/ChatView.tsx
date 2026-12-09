import { useEffect, useRef, useState } from 'react'
import type { Chat, Message, Reason, SaveRequest } from '../types'
interface Props {
  chat: Chat
  userId: string
  messages: Message[]
  pending: SaveRequest | null
  declined: boolean
  busy: boolean
  online: boolean
  send: (_text: string) => Promise<boolean>
  end: () => void
  next: () => void
  back: () => void
  propose: () => void
  decide: (_id: string, _value: 'accepted' | 'declined') => void
  report: (_reason: Reason, _mid?: string) => Promise<boolean>
}
const reasons: { value: Reason; label: string }[] = [
  { value: 'insults', label: 'Оскорбления' },
  { value: 'spam', label: 'Спам' },
  { value: 'inappropriate_content', label: 'Неподобающий контент' },
  { value: 'other', label: 'Другое' },
]
export function ChatView(p: Props) {
  const [draft, setDraft] = useState('')
  const [reportTarget, setReportTarget] = useState<{ id?: string } | null>(null)
  const [reason, setReason] = useState<Reason>('insults')
  const bottom = useRef<HTMLDivElement>(null)
  const lastId = p.messages.at(-1)?.id
  useEffect(() => {
    bottom.current?.scrollIntoView({ block: 'nearest' })
  }, [lastId])
  const temporary = p.chat.status === 'active'
  const length = Array.from(draft).length
  return (
    <section className="chat-panel panel">
      <header className="chat-header">
        <div className="avatar">{p.chat.peerNickname.slice(0, 1).toUpperCase()}</div>
        <div className="grow">
          <h2>{p.chat.peerNickname}</h2>
          <small>{temporary ? 'Случайный собеседник' : 'Сохранённое знакомство'}</small>
        </div>
        <div className="actions compact">
          {temporary ? (
            <>
              <button disabled={p.busy || !p.online} onClick={p.next}>
                Следующий →
              </button>
              <button
                className="danger"
                disabled={p.busy}
                onClick={() => {
                  if (confirm('Завершить разговор?')) p.end()
                }}
              >
                Завершить
              </button>
            </>
          ) : (
            <>
              <button disabled={p.busy} onClick={p.back}>
                ← Знакомства
              </button>
              <button
                className="danger"
                disabled={p.busy}
                onClick={() => {
                  if (confirm('Удалить знакомство и закрыть переписку для обоих?')) p.end()
                }}
              >
                Удалить
              </button>
            </>
          )}
        </div>
      </header>
      {temporary && (
        <div className="chat-tools">
          {p.pending ? (
            p.pending.initiatedById === p.userId ? (
              <span>Запрос отправлен. Ждём ответа собеседника.</span>
            ) : (
              <>
                <span>Собеседник предлагает сохранить знакомство.</span>
                <button
                  className="primary"
                  disabled={p.busy}
                  onClick={() => p.decide(p.pending!.id, 'accepted')}
                >
                  Принять
                </button>
                <button disabled={p.busy} onClick={() => p.decide(p.pending!.id, 'declined')}>
                  Отклонить
                </button>
              </>
            )
          ) : (
            <button disabled={p.busy || p.declined} onClick={p.propose}>
              {p.declined ? 'Запрос отклонён' : '♡ Сохранить знакомство'}
            </button>
          )}
          <button className="ghost danger" disabled={p.busy} onClick={() => setReportTarget({})}>
            Пожаловаться
          </button>
        </div>
      )}
      <div className="messages" aria-live="polite">
        {!p.messages.length && (
          <div className="empty">
            Пока здесь тихо.
            <br />
            Напиши первое сообщение ✨
          </div>
        )}
        {p.messages.map((m) => {
          const mine = m.senderId === p.userId
          return (
            <div key={m.id} className={`message-row ${mine ? 'mine' : ''}`}>
              <div className="bubble">
                <div>{m.text}</div>
                <small>
                  {new Date(m.sentAt).toLocaleTimeString('ru-RU', {
                    hour: '2-digit',
                    minute: '2-digit',
                  })}
                </small>
              </div>
              {!mine && !temporary && (
                <button
                  className="report-message"
                  disabled={p.busy}
                  onClick={() => setReportTarget({ id: m.id })}
                  aria-label="Пожаловаться на сообщение"
                >
                  ⚑
                </button>
              )}
            </div>
          )
        })}
        <div ref={bottom} />
      </div>
      <form
        className="composer"
        onSubmit={async (e) => {
          e.preventDefault()
          if (!draft.trim() || length > 2000) return
          if (await p.send(draft)) setDraft('')
        }}
      >
        <label className="sr-only" htmlFor="message">
          Сообщение
        </label>
        <textarea
          id="message"
          placeholder="Напиши что-нибудь…"
          rows={2}
          value={draft}
          onChange={(e) => setDraft(e.target.value)}
          onKeyDown={(e) => {
            if (e.key === 'Enter' && !e.shiftKey && !e.nativeEvent.isComposing) {
              e.preventDefault()
              e.currentTarget.form?.requestSubmit()
            }
          }}
        />
        <div className="actions">
          <small className={length > 2000 ? 'danger' : 'muted'}>{length}/2000</small>
          <button className="primary" disabled={p.busy || !draft.trim() || length > 2000}>
            Отправить ↑
          </button>
        </div>
      </form>
      {reportTarget && (
        <div className="report-box" role="dialog" aria-label="Жалоба">
          <h3>Отправить жалобу</h3>
          <label htmlFor="reason">Причина</label>
          <select id="reason" value={reason} onChange={(e) => setReason(e.target.value as Reason)}>
            {reasons.map((r) => (
              <option key={r.value} value={r.value}>
                {r.label}
              </option>
            ))}
          </select>
          <div className="actions">
            <button disabled={p.busy} onClick={() => setReportTarget(null)}>
              Отмена
            </button>
            <button
              className="danger"
              disabled={p.busy}
              onClick={async () => {
                if (await p.report(reason, reportTarget.id)) setReportTarget(null)
              }}
            >
              Отправить жалобу
            </button>
          </div>
        </div>
      )}
    </section>
  )
}
