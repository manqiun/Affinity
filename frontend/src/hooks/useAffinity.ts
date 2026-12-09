import { useEffect, useRef, useState, useCallback } from 'react'
import { api, ApiError } from '../services/api'
import { createChatConnection } from '../services/signalr'
import type {
  Chat,
  Interest,
  Message,
  Reason,
  SaveRequest,
  Screen,
  Search,
  Session,
} from '../types'
const errorText = (e: unknown) => (e instanceof Error ? e.message : 'Неизвестная ошибка')
export function useAffinity() {
  const [session, setSession] = useState<Session | null>(null)
  const [loading, setLoading] = useState(true)
  const [screen, setScreen] = useState<Screen>('home')
  const [catalog, setCatalog] = useState<Interest[]>([])
  const [selected, setSelected] = useState<number[]>([])
  const [search, setSearch] = useState<Search | null>(null)
  const [chat, setChat] = useState<Chat | null>(null)
  const [saved, setSaved] = useState<Chat[]>([])
  const [messages, setMessages] = useState<Message[]>([])
  const [pending, setPending] = useState<SaveRequest | null>(null)
  const [declined, setDeclined] = useState<string[]>(() => {
    try {
      return JSON.parse(sessionStorage.getItem('affinity-declined') || '[]') as string[]
    } catch {
      return []
    }
  })
  useEffect(() => {
    sessionStorage.setItem('affinity-declined', JSON.stringify(declined))
  }, [declined])
  const [online, setOnline] = useState(false)
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState('')
  const [notice, setNotice] = useState('')
  const view = useRef<{ screen: Screen; chat: Chat | null }>({ screen: 'home', chat: null })
  const queue = useRef<Promise<void>>(Promise.resolve())
  const locked = useRef(false)
  const navigate = useCallback((next: Screen, current: Chat | null = null) => {
    if (view.current.chat?.id !== current?.id) {
      setMessages([])
      setPending(null)
    }
    view.current = { screen: next, chat: current }
    setScreen(next)
    setChat(current)
  }, [])
  const serial = useCallback((fn: () => Promise<void>) => {
    const result = queue.current.then(fn)
    queue.current = result.catch(() => undefined)
    return result
  }, [])
  const handleError = useCallback(
    (e: unknown) => {
      if (e instanceof ApiError && e.status === 401) {
        setSession(null)
        setOnline(false)
        navigate('home')
      }
      setError(errorText(e))
    },
    [navigate],
  )
  const refresh = useCallback(async () => {
    // Search may have matched between requests; read active after search.
    const [currentSearch, list] = await Promise.all([api.search(), api.saved()])
    const active = await api.active()
    setSaved(list)
    setSearch(active ? null : currentSearch)
    const previous = view.current
    let target: Chat | null = null
    if (active) target = active
    else if (currentSearch) navigate('search')
    else if (previous.chat?.status === 'saved') target = await api.chat(previous.chat.id)
    if (target) {
      navigate('chat', target)
      try {
        const [history, proposal] = await Promise.all([
          api.messages(target.id),
          target.status === 'active' ? api.pending(target.id) : Promise.resolve(null),
        ])
        setMessages(history)
        setPending(proposal)
      } catch (e) {
        if (e instanceof ApiError && e.status === 404) {
          navigate('home')
          setNotice('Разговор завершён.')
        } else throw e
      }
    } else if (!currentSearch) {
      if (previous.chat) {
        const wasSaved = list.some((c) => c.id === previous.chat?.id)
        navigate(wasSaved || previous.chat.status === 'saved' ? 'saved' : 'home')
        setNotice(wasSaved ? 'Знакомство сохранено!' : 'Разговор завершён.')
      } else if (previous.screen === 'search' || previous.screen === 'chat') navigate('home')
    }
  }, [navigate])
  useEffect(() => {
    let alive = true
    api
      .session()
      .then((s) => {
        if (alive) setSession(s)
      })
      .catch((e) => {
        if (alive && !(e instanceof ApiError && [400, 401, 422].includes(e.status)))
          setError(errorText(e))
      })
      .finally(() => {
        if (alive) setLoading(false)
      })
    return () => {
      alive = false
    }
  }, [])
  const userId = session?.userId
  useEffect(() => {
    if (!userId) return
    let alive = true
    let retry: ReturnType<typeof setTimeout> | undefined
    const connection = createChatConnection()
    const sync = () => {
      if (alive)
        void serial(async () => {
          if (alive) await refresh()
        }).catch((e) => {
          if (alive) handleError(e)
        })
    }
    connection.on('MatchFound', sync)
    connection.on('MessageCreated', sync)
    connection.on('ChatEnded', sync)
    connection.on('ChatSaved', sync)
    connection.on('SaveRequestCreated', sync)
    connection.on('SaveRequestUpdated', (event: { chatId: string; status: string }) => {
      if (event.status === 'declined') setDeclined((old) => [...new Set([...old, event.chatId])])
      sync()
    })
    const start = async () => {
      if (!alive) return
      try {
        await connection.start()
        if (alive) {
          setOnline(true)
          sync()
        }
      } catch {
        if (alive) {
          setOnline(false)
          retry = setTimeout(() => void start(), 3000)
        }
      }
    }
    connection.onreconnecting(() => {
      if (alive) setOnline(false)
    })
    connection.onreconnected(() => {
      if (alive) {
        setOnline(true)
        sync()
      }
    })
    connection.onclose(() => {
      if (alive) {
        setOnline(false)
        retry = setTimeout(() => void start(), 3000)
      }
    })
    void serial(async () => {
      const [items, ids] = await Promise.all([api.interests(), api.selected()])
      if (!alive) return
      setCatalog(items)
      setSelected(ids)
      if (!ids.length) navigate('interests')
      await refresh()
    }).catch((e) => {
      if (alive) handleError(e)
    })
    void start()
    // Poll as a fallback for missed events and concurrent browser tabs.
    const poll = setInterval(sync, 5000)
    return () => {
      alive = false
      clearTimeout(retry)
      clearInterval(poll)
      void connection.stop()
    }
  }, [userId, serial, refresh, navigate, handleError])
  const run = async (fn: () => Promise<void>): Promise<boolean> => {
    if (locked.current) return false
    locked.current = true
    setBusy(true)
    setError('')
    setNotice('')
    try {
      await serial(fn)
      return true
    } catch (e) {
      handleError(e)
      return false
    } finally {
      locked.current = false
      setBusy(false)
    }
  }
  return {
    session,
    loading,
    screen,
    catalog,
    selected,
    search,
    chat,
    saved,
    messages,
    pending,
    declined,
    online,
    busy,
    error,
    notice,
    dismiss: () => {
      setError('')
      setNotice('')
    },
    login: (nickname: string) =>
      run(async () => {
        setSession(await api.session(nickname))
      }),
    go: (next: Screen) =>
      run(async () => {
        navigate(next)
        if (next === 'saved') setSaved(await api.saved())
      }),
    choose: (ids: number[]) =>
      run(async () => {
        await api.select(ids)
        setSelected(ids)
        navigate('home')
      }),
    start: (next?: string) =>
      run(async () => {
        if (!online) throw new Error('Подключение ещё не восстановлено.')
        await api.start(next)
        navigate('search')
        await refresh()
      }),
    expand: () =>
      run(async () => {
        await api.expand()
        await refresh()
      }),
    cancel: () =>
      run(async () => {
        try {
          await api.cancel()
        } catch (e) {
          if (!(e instanceof ApiError && e.status === 404)) throw e
        }
        navigate('home')
        await refresh()
      }),
    open: (id: string) =>
      run(async () => {
        const c = await api.chat(id)
        if (!c || c.status !== 'saved') throw new Error('Знакомство недоступно.')
        navigate('chat', c)
        await refresh()
      }),
    send: (id: string, text: string) =>
      run(async () => {
        const message = await api.send(id, text)
        setMessages((old) => (old.some((m) => m.id === message.id) ? old : [...old, message]))
        try {
          await refresh()
        } catch (e) {
          handleError(e)
        }
      }),
    end: (id: string) =>
      run(async () => {
        await api.end(id)
        await refresh()
      }),
    propose: (id: string) =>
      run(async () => {
        try {
          await api.save(id)
        } catch (e) {
          if (e instanceof ApiError && e.status === 409) await refresh()
          throw e
        }
        await refresh()
      }),
    decide: (id: string, rid: string, decision: 'accepted' | 'declined') =>
      run(async () => {
        await api.decide(id, rid, decision)
        if (decision === 'declined') setDeclined((old) => [...new Set([...old, id])])
        await refresh()
      }),
    report: (id: string, reason: Reason, mid?: string) =>
      run(async () => {
        await api.report(id, reason, mid)
        setNotice('Жалоба отправлена модератору.')
      }),
  }
}
