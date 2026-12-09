import { useState } from 'react'
import type { Interest } from '../types'
export function Interests({
  catalog,
  selected,
  busy,
  save,
  back,
}: {
  catalog: Interest[]
  selected: number[]
  busy: boolean
  save: (_ids: number[]) => Promise<boolean>
  back: () => void
}) {
  const [ids, setIds] = useState(selected)
  return (
    <section className="panel">
      <span className="eyebrow">ТВОЯ ВОЛНА</span>
      <h1>Что тебе интересно?</h1>
      <p>Выбери от одного до пяти тем. Мы найдём собеседника с общими интересами.</p>
      <div className="interest-grid">
        {catalog.map((i) => (
          <button
            key={i.id}
            type="button"
            aria-pressed={ids.includes(i.id)}
            className={`chip ${ids.includes(i.id) ? 'chosen' : ''}`}
            disabled={busy || (!ids.includes(i.id) && ids.length === 5)}
            onClick={() =>
              setIds((old) => (old.includes(i.id) ? old.filter((x) => x !== i.id) : [...old, i.id]))
            }
          >
            {ids.includes(i.id) ? '✓ ' : '+ '}
            {i.name}
          </button>
        ))}
      </div>
      <div className="actions">
        <span className="muted">Выбрано {ids.length} / 5</span>
        <button className="primary" disabled={busy || !ids.length} onClick={() => void save(ids)}>
          Сохранить интересы
        </button>
        {selected.length > 0 && (
          <button onClick={back} disabled={busy}>
            Назад
          </button>
        )}
      </div>
    </section>
  )
}
