import { useState } from 'react'
export function Welcome({
  busy,
  login,
}: {
  busy: boolean
  login: (_nickname: string) => Promise<boolean>
}) {
  const [nickname, setNickname] = useState('')
  return (
    <section className="welcome panel">
      <span className="eyebrow">ЗНАКОМСТВА ПО ИНТЕРЕСАМ</span>
      <h1>
        Хороший разговор
        <br />
        начинается с привет.
      </h1>
      <p>Найди человека на своей волне. Без регистрации, фотографий и лишних вопросов.</p>
      <form
        onSubmit={(e) => {
          e.preventDefault()
          void login(nickname)
        }}
      >
        <label htmlFor="nickname">Твой никнейм</label>
        <input
          id="nickname"
          autoComplete="off"
          value={nickname}
          onChange={(e) => setNickname(e.target.value)}
          minLength={3}
          maxLength={24}
          pattern="[A-Za-zА-Яа-яЁё0-9_]{3,24}"
          required
          placeholder="Например, moonlight"
        />
        <small>3–24 символа: буквы, цифры и подчёркивание.</small>
        <button
          className="primary"
          disabled={busy || !/^[A-Za-zА-Яа-яЁё0-9_]{3,24}$/.test(nickname)}
        >
          Начать общение →
        </button>
      </form>
      <small>
        Сессия хранится в браузере. При удалении cookie доступ к знакомствам может быть потерян.
      </small>
    </section>
  )
}
