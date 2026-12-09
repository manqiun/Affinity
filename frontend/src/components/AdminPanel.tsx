import { useState } from 'react'
import type { FormEvent } from 'react'
import { adminApi, AdminError } from '../services/adminApi'
import type { Report, ReportDetail } from '../services/adminApi'
import './AdminPanel.css'

const reasons = {
  insults: 'Оскорбления',
  spam: 'Спам',
  inappropriate_content: 'Неподобающий контент',
  other: 'Другое',
}
const statuses = {
  pending: 'Ожидает рассмотрения',
  resolved: 'Подтверждена',
  rejected: 'Отклонена',
}
const date = (value: string) => new Date(value).toLocaleString('ru-RU')

export function AdminPanel() {
  const [key, setKey] = useState('')
  const [draft, setDraft] = useState('')
  const [reports, setReports] = useState<Report[]>([])
  const [detail, setDetail] = useState<ReportDetail | null>(null)
  const [filter, setFilter] = useState<'pending' | 'all'>('pending')
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState('')
  const [notice, setNotice] = useState('')
  function logout() {
    setKey('')
    setDraft('')
    setReports([])
    setDetail(null)
    setNotice('')
    setError('')
  }
  async function run(action: () => Promise<void>) {
    setBusy(true)
    setError('')
    setNotice('')
    try {
      await action()
    } catch (e) {
      if (e instanceof AdminError && e.status === 401) logout()
      setError(e instanceof Error ? e.message : 'Не удалось выполнить запрос')
    } finally {
      setBusy(false)
    }
  }
  function login(e: FormEvent<HTMLFormElement>) {
    e.preventDefault()
    const candidate = draft.trim()
    if (!candidate || busy) return
    void run(async () => {
      const list = await adminApi.list(candidate)
      setReports(list)
      setKey(candidate)
      setDraft('')
    })
  }
  function open(id: string) {
    void run(async () => setDetail(await adminApi.detail(key, id)))
  }
  function review(status: 'resolved' | 'rejected') {
    if (!detail || detail.report.status !== 'pending' || busy) return
    if (
      !window.confirm(
        `${status === 'resolved' ? 'Подтвердить' : 'Отклонить'} жалобу? Решение окончательное. Материалы могут быть удалены.`,
      )
    )
      return
    const id = detail.report.id
    void run(async () => {
      const updated = await adminApi.review(key, id, status)
      setReports((old) => old.map((r) => (r.id === id ? updated : r)))
      setDetail(null)
      setNotice(`Жалоба рассмотрена: ${statuses[status].toLowerCase()}.`)
      setReports(await adminApi.list(key))
    })
  }
  const visible = reports.filter((r) => filter === 'all' || r.status === 'pending')
  const senders = detail ? [...new Set(detail.evidence.map((m) => m.senderId))] : []
  return (
    <div className="shell admin-shell">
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
        <div className="admin-header-actions">
          <span className="eyebrow">ADMIN</span>
          {key && (
            <button disabled={busy} onClick={logout}>
              Выйти
            </button>
          )}
        </div>
      </header>
      <main>
        {error && (
          <div className="alert error" role="alert">
            {error}
          </div>
        )}
        {notice && (
          <div className="alert" role="status">
            {notice}
          </div>
        )}
        {!key ? (
          <section className="panel admin-login">
            <span className="eyebrow">МОДЕРАЦИЯ</span>
            <h1>Вход для администратора</h1>
            <p>Введите секретный ключ для доступа к жалобам.</p>
            <form onSubmit={login}>
              <label htmlFor="admin-key">Секретный ключ</label>
              <input
                id="admin-key"
                type="password"
                autoComplete="off"
                value={draft}
                onChange={(e) => setDraft(e.target.value)}
                required
                disabled={busy}
              />
              <button className="primary" disabled={busy || !draft.trim()}>
                {busy ? 'Проверяем…' : 'Войти ↗'}
              </button>
            </form>
            <a href="/">← Вернуться в Affinity</a>
          </section>
        ) : detail ? (
          <section className="panel admin-detail">
            <button disabled={busy} className="ghost" onClick={() => setDetail(null)}>
              ← Все жалобы
            </button>
            <h1>Материалы жалобы</h1>
            <div className="admin-meta">
              <strong>{reasons[detail.report.reason]}</strong>
              <span className={`admin-status ${detail.report.status}`}>
                {statuses[detail.report.status]}
              </span>
              <small>Создана: {date(detail.report.createdAt)}</small>
              {detail.report.reviewedAt && (
                <small>Рассмотрена: {date(detail.report.reviewedAt)}</small>
              )}
              <small>ID жалобы: {detail.report.id}</small>
              <small>ID чата: {detail.report.chatId}</small>
              {detail.report.messageId && <small>ID сообщения: {detail.report.messageId}</small>}
            </div>
            <h2>Сохранённые доказательства</h2>
            <div className="admin-evidence">
              {detail.evidence.length === 0 ? (
                <p>Нет доступных материалов.</p>
              ) : (
                detail.evidence.map((m) => (
                  <article key={m.id} className="admin-message">
                    <small className="admin-sender">
                      Участник {senders.indexOf(m.senderId) + 1} · {date(m.sentAt)}
                    </small>
                    <p>{m.text}</p>
                    <small className="muted">{m.senderId}</small>
                  </article>
                ))
              )}
            </div>
            {detail.report.status === 'pending' && (
              <div className="actions">
                <button className="danger" disabled={busy} onClick={() => review('rejected')}>
                  Отклонить жалобу
                </button>
                <button className="primary" disabled={busy} onClick={() => review('resolved')}>
                  Подтвердить
                </button>
              </div>
            )}
          </section>
        ) : (
          <section className="panel admin-list">
            <div className="admin-list-title">
              <h1>Модерация</h1>
              <button
                disabled={busy}
                onClick={() => void run(async () => setReports(await adminApi.list(key)))}
              >
                Обновить
              </button>
            </div>
            <div className="admin-stats">
              {(['pending', 'resolved', 'rejected'] as const).map((s) => (
                <div key={s}>
                  <strong>{reports.filter((r) => r.status === s).length}</strong>
                  <small>
                    {s === 'pending' ? 'Ожидают' : s === 'resolved' ? 'Подтверждены' : 'Отклонены'}
                  </small>
                </div>
              ))}
            </div>
            <div className="actions">
              <button
                className={filter === 'pending' ? 'primary' : ''}
                disabled={busy}
                onClick={() => setFilter('pending')}
              >
                Ожидающие
              </button>
              <button
                className={filter === 'all' ? 'primary' : ''}
                disabled={busy}
                onClick={() => setFilter('all')}
              >
                Все жалобы
              </button>
            </div>
            <div className="admin-reports">
              {visible.length === 0 ? (
                <p>Жалоб в этом разделе нет.</p>
              ) : (
                visible.map((r) => (
                  <button
                    key={r.id}
                    disabled={busy}
                    className="admin-report"
                    onClick={() => open(r.id)}
                  >
                    <div>
                      <strong>{reasons[r.reason]}</strong>
                      <small>
                        {r.messageId ? 'Жалоба на сообщение' : 'Жалоба на чат'} ·{' '}
                        {date(r.createdAt)}
                      </small>
                      <span className={`admin-status ${r.status}`}>{statuses[r.status]}</span>
                    </div>
                    <span aria-hidden="true">→</span>
                  </button>
                ))
              )}
            </div>
          </section>
        )}
      </main>
      <footer>affinity · панель модерации</footer>
    </div>
  )
}
