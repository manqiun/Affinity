import type { Chat, Interest, Message, Reason, SaveRequest, Search, Session } from '../types'
export class ApiError extends Error {
  readonly status: number
  constructor(status: number, message: string) {
    super(message)
    this.status = status
  }
}
async function request<T>(path: string, method = 'GET', body?: unknown): Promise<T> {
  const response = await fetch(`/api${path}`, {
    method,
    credentials: 'same-origin',
    cache: 'no-store',
    ...(body === undefined
      ? {}
      : { headers: { 'Content-Type': 'application/json' }, body: JSON.stringify(body) }),
  })
  if (!response.ok) {
    const data = await response.json().catch(() => null)
    throw new ApiError(response.status, data?.message || `Ошибка HTTP ${response.status}`)
  }
  return (response.status === 204 ? undefined : await response.json()) as T
}
async function optional<T>(promise: Promise<T>): Promise<T | null> {
  try {
    return await promise
  } catch (e) {
    if (e instanceof ApiError && e.status === 404) return null
    throw e
  }
}
const chatPath = (id: string) => `/chats/${encodeURIComponent(id)}`
export const api = {
  session: (nickname?: string) =>
    request<Session>('/sessions', 'POST', nickname === undefined ? {} : { nickname }),
  interests: async () => (await request<{ interests: Interest[] }>('/interests')).interests,
  selected: async () =>
    (await request<{ interestIds: number[] }>('/users/me/interests')).interestIds,
  select: (interestIds: number[]) => request('/users/me/interests', 'PUT', { interestIds }),
  start: (nextChatId?: string) =>
    request<Search>('/match-searches', 'POST', nextChatId ? { nextChatId } : {}),
  search: () => optional(request<Search>('/match-searches/current')),
  expand: () => request<Search>('/match-searches/current', 'PATCH', { expanded: true }),
  cancel: () => request<void>('/match-searches/current', 'DELETE'),
  active: () => optional(request<Chat>('/chats/active')),
  saved: async () => (await request<{ chats: Chat[] }>('/chats')).chats,
  chat: (id: string) => optional(request<Chat>(chatPath(id))),
  messages: async (id: string) =>
    (await request<{ messages: Message[] }>(`${chatPath(id)}/messages`)).messages,
  send: (id: string, text: string) =>
    request<Message>(`${chatPath(id)}/messages`, 'POST', { text }),
  end: (id: string) => request<void>(chatPath(id), 'DELETE'),
  pending: (id: string) => optional(request<SaveRequest>(`${chatPath(id)}/save-requests`)),
  save: (id: string) => request<SaveRequest>(`${chatPath(id)}/save-requests`, 'POST'),
  decide: (id: string, rid: string, decision: 'accepted' | 'declined') =>
    request<SaveRequest>(`${chatPath(id)}/save-requests/${rid}`, 'PATCH', { decision }),
  report: (chatId: string, reason: Reason, messageId?: string) =>
    request('/reports', 'POST', { chatId, reason, ...(messageId ? { messageId } : {}) }),
}
