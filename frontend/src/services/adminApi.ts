import type { Message, Reason } from '../types'

export type ReportStatus = 'pending' | 'resolved' | 'rejected'
export interface Report {
  id: string
  chatId: string
  messageId: string | null
  reason: Reason
  status: ReportStatus
  createdAt: string
  reviewedAt: string | null
}
export interface ReportDetail {
  report: Report
  evidence: Message[]
}
export class AdminError extends Error {
  status: number
  constructor(status: number, message: string) {
    super(message)
    this.status = status
  }
}
async function request<T>(key: string, path = '', status?: 'resolved' | 'rejected'): Promise<T> {
  const response = await fetch(`/api/admin/reports${path}`, {
    method: status ? 'PATCH' : 'GET',
    headers: { 'X-Admin-Key': key, ...(status ? { 'Content-Type': 'application/json' } : {}) },
    body: status ? JSON.stringify({ status }) : undefined,
    cache: 'no-store',
  })
  if (!response.ok) {
    const body = await response.json().catch(() => null)
    throw new AdminError(
      response.status,
      response.status === 401
        ? 'Неверный ключ администратора.'
        : body?.message || `Ошибка HTTP ${response.status}`,
    )
  }
  return response.json() as Promise<T>
}
export const adminApi = {
  list: async (key: string) => (await request<{ reports: Report[] }>(key)).reports,
  detail: (key: string, id: string) => request<ReportDetail>(key, `/${encodeURIComponent(id)}`),
  review: (key: string, id: string, status: 'resolved' | 'rejected') =>
    request<Report>(key, `/${encodeURIComponent(id)}`, status),
}
