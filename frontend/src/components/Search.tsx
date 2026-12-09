import { useEffect, useState } from 'react'
import type { Search as SearchState } from '../types'
export function Search({
  search,
  busy,
  expand,
  cancel,
}: {
  search: SearchState | null
  busy: boolean
  expand: () => void
  cancel: () => void
}) {
  const [now, setNow] = useState(() => Date.now())
  useEffect(() => {
    const timer = setInterval(() => setNow(Date.now()), 250)
    return () => clearInterval(timer)
  }, [])
  const left = search ? Math.max(0, Math.ceil((Date.parse(search.canExpandAt) - now) / 1000)) : 30
  const elapsed = search ? Math.max(0, Math.floor((now - Date.parse(search.startedAt)) / 1000)) : 0
  return (
    <section className="panel searching">
      <div className="radar" aria-hidden="true">
        <span>✦</span>
      </div>
      <span className="eyebrow">ПОИСК СОБЕСЕДНИКА</span>
      <h1>Ищем твоего человека…</h1>
      <p>
        {search?.expanded
          ? 'Расширенный поиск включён.'
          : 'Сначала ищем людей с общими интересами.'}
      </p>
      <div className="timer">
        {Math.floor(elapsed / 60)}:{String(elapsed % 60).padStart(2, '0')}
      </div>
      {!search?.expanded && (
        <button disabled={busy || !search || left > 0} onClick={expand}>
          {left > 0 ? `Расширить поиск через ${left} с` : 'Расширить поиск'}
        </button>
      )}
      <button className="ghost" disabled={busy} onClick={cancel}>
        Отменить поиск
      </button>
    </section>
  )
}
